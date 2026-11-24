using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Perfect.PerfectCode.Patches;

/// <summary>
/// Stolen Time Warp (AFTP) should reward its new owner, not punish them.
///
/// Vanilla TimeWarpPower.AfterCardPlayed, on trigger (12 cards played): ends every
/// player's turn, then gives +2 Strength to every living ENEMY - written for the
/// Time Eater holding the power. When Perfect steals Time Warp onto the player,
/// that enemy-strength grant is inverted against the thief.
///
/// TASK FIX (astra-advice item 7, 2026-09-12): the hook returns Task and this
/// prefix skips the original (return false) - a skipped Task hook MUST assign
/// __result, or the first trigger hands the caller a null Task to await. The
/// old code neither assigned __result nor provided one.
///
/// ASYNC FIX (same item): the old trigger blocked on
/// PowerCmd.Apply(...).GetAwaiter().GetResult() from inside the hook. Apply's
/// chain can resume through engine timers/effects, so blocking the hook thread
/// inside the engine's own await pipeline risks deadlock. The trigger is now a
/// real async flow whose Task IS the hook result: the engine awaits the full
/// effect (turn end + strength) before continuing, no thread is parked.
///
/// Countdown bookkeeping and feedback mirror the original exactly (increment,
/// threshold, reset, flash, time-warp audio/gold flash/vfx); only the strength
/// TARGET differs: +2 Strength goes to the power's OWNER (the player) instead
/// of enemies. `PlayerCmd.EndTurn(Player, bool, Func<Task>? = null)` returns void
/// (engine PlayerCmd.cs:279), so "not awaited" in the original simply means the
/// turn-end request is issued without a task to wait on - mirrored here verbatim.
/// Enemy-owned instances fall through to the original method.
/// (User directive 2026-09-07: a transferred Time Warp must grant its Strength to the player.)
///
/// OPTIONAL-ASSEMBLY BOUNDARY (B02-perfect-optional, 2026-10-02): this file must
/// compile to IL that contains NO TypeRef/AssemblyRef to the optional
/// ActsFromThePast assembly. The previous revision named TimeWarpPower in the
/// [HarmonyPatch(typeof(...))] attribute and in method signatures, so the built
/// main DLL hard-referenced AFTP; any scanner that materialized those attributes
/// before MainFile's post-hoc presence check (proved by
/// archive/astra-advice-evidence/2026-09-14/round4/perfect-optional-preflight.json)
/// threw FileNotFoundException and could abort startup when AFTP was absent.
///
/// Current binding contract:
///   producer - MainFile binds only after the optional assembly is loaded, either at
///              our initializer or at the one post-all-mods ModelDb.Init check.
///   prepare  - all four types must belong to that same loaded assembly. Methods
///              must match declaring type, generic arity zero, static/instance,
///              full parameter list and return type before anything is patched.
///   runtime  - cached typed delegates call optional feedback without reflection
///              wrapping or per-trigger argument arrays. The returned Task awaits
///              the real owner Strength command; execution failures propagate to
///              the host's await, never become a successful partial trigger.
///   cleanup  - the patch and terminal installation outcome last for the process.
///
/// AFTP absent after all mods loaded or incompatible at Prepare: no optional patch;
/// base Perfect and its pool gate remain unaffected. Failure during an installed
/// consumer is not dependency absence and is not silently downgraded.
/// </summary>
[HarmonyPatch]
[OptionalAftpPatch]
public static class TimeWarpPlayerOwnedPatch
{
    private const int StrengthAmount = 2; // mirrors TimeWarpPower's private const

    private const string CardCountKey = "CardCount";
    private const string CountdownKey = "Countdown";

    // Optional assembly surface, addressed by name only. Keep these strings in sync
    // with the observed ActsFromThePast build (workshop 3746969593, 2026-08-23).
    private const string AftpPowerTypeName = "ActsFromThePast.Powers.TimeWarpPower";
    private const string AftpPowerMethodName = "AfterCardPlayed";
    private const string AftpAudioTypeName = "ActsFromThePast.AFTPModAudio";
    private const string AftpAudioMethodName = "Play";
    private const string AftpBorderFlashTypeName = "ActsFromThePast.BorderFlashEffect";
    private const string AftpBorderFlashMethodName = "PlayGold";
    private const string AftpTurnEndEffectTypeName = "ActsFromThePast.TimeWarpTurnEndEffect";
    private const string AftpTurnEndEffectMethodName = "Create";

    private static MethodInfo? _targetMethod;
    private static Action<string, string, float, float, float>? _audioPlay;
    private static Action? _borderFlashPlayGold;
    private static Func<Node?>? _turnEndEffectCreate;
    private static bool _surfaceResolved;
    private static bool _surfaceAvailable;

    /// <summary>
    /// Resolve the optional AFTP surface once, by name only. Called by Prepare()
    /// before Harmony binds the target and reused by TargetMethod(); the result is
    /// cached for the process lifetime (no retry, matching MainFile's terminal
    /// capability outcomes). Any missing member fails the capability closed: nothing
    /// is patched, original TimeWarp behavior is preserved, and exactly one
    /// diagnostic Error names every missing member.
    /// </summary>
    private static bool TryResolveOptionalSurface()
    {
        if (_surfaceResolved)
        {
            return _surfaceAvailable;
        }
        _surfaceResolved = true;

        var missing = new List<string>();
        Assembly? aftpAssembly = null;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!string.Equals(assembly.GetName().Name, MainFile.AftpAssemblyName, StringComparison.Ordinal))
            {
                continue;
            }
            if (aftpAssembly != null)
            {
                missing.Add($"multiple loaded '{MainFile.AftpAssemblyName}' assemblies");
                aftpAssembly = null;
                break;
            }
            aftpAssembly = assembly;
        }

        var powerType = ResolveType(aftpAssembly, AftpPowerTypeName);
        _targetMethod = ResolveMethod(powerType, AftpPowerMethodName, false, typeof(Task),
            typeof(PlayerChoiceContext), typeof(CardPlay));
        if (powerType == null || _targetMethod == null
            || !typeof(PowerModel).IsAssignableFrom(powerType)
            || !_targetMethod.IsVirtual
            || _targetMethod.GetBaseDefinition().DeclaringType != typeof(AbstractModel))
        {
            _targetMethod = null;
            missing.Add($"{AftpPowerTypeName}.{AftpPowerMethodName}({nameof(PlayerChoiceContext)}, {nameof(CardPlay)}) -> override Task");
        }

        var audio = ResolveMethod(ResolveType(aftpAssembly, AftpAudioTypeName),
            AftpAudioMethodName, true, typeof(void),
            typeof(string), typeof(string), typeof(float), typeof(float), typeof(float));
        if (audio == null)
        {
            missing.Add($"{AftpAudioTypeName}.{AftpAudioMethodName}(string, string, float, float, float) -> static void");
        }
        else
        {
            _audioPlay = audio.CreateDelegate<Action<string, string, float, float, float>>();
        }

        var border = ResolveMethod(ResolveType(aftpAssembly, AftpBorderFlashTypeName),
            AftpBorderFlashMethodName, true, typeof(void));
        if (border == null)
        {
            missing.Add($"{AftpBorderFlashTypeName}.{AftpBorderFlashMethodName}() -> static void");
        }
        else
        {
            _borderFlashPlayGold = border.CreateDelegate<Action>();
        }

        var effectType = ResolveType(aftpAssembly, AftpTurnEndEffectTypeName);
        var effect = effectType == null || !typeof(Node).IsAssignableFrom(effectType)
            ? null
            : ResolveMethod(effectType, AftpTurnEndEffectMethodName, true, effectType);
        if (effect == null)
        {
            missing.Add($"{AftpTurnEndEffectTypeName}.{AftpTurnEndEffectMethodName}() -> static {AftpTurnEndEffectTypeName} (Godot.Node)");
        }
        else
        {
            _turnEndEffectCreate = effect.CreateDelegate<Func<Node?>>();
        }

        _surfaceAvailable = missing.Count == 0;
        if (!_surfaceAvailable)
        {
            MainFile.Log.Error(
                $"[Perfect] optional capability '{nameof(TimeWarpPlayerOwnedPatch)}' is DISABLED: " +
                $"the loaded AFTP does not match the supported surface; missing {string.Join(", ", missing)}. " +
                "No patch was installed; original TimeWarp behavior is preserved.");
        }
        return _surfaceAvailable;
    }

    private static Type? ResolveType(Assembly? assembly, string name)
    {
        var type = assembly?.GetType(name, throwOnError: false, ignoreCase: false);
        return type != null && type.Assembly == assembly && !type.ContainsGenericParameters ? type : null;
    }

    // GetMethod(name, parameterTypes) alone can select an open generic zero-argument
    // method or become ambiguous with a generic overload. These APIs are arity-zero;
    // match the complete callable shape instead of taking a name-only first match.
    private static MethodInfo? ResolveMethod(Type? type, string name, bool isStatic,
        Type returnType, params Type[] parameterTypes)
    {
        if (type == null || type.ContainsGenericParameters)
        {
            return null;
        }
        MethodInfo? result = null;
        foreach (var method in type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
            | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            if (!string.Equals(method.Name, name, StringComparison.Ordinal)
                || method.DeclaringType != type
                || method.IsStatic != isStatic
                || method.IsAbstract
                || method.IsGenericMethod
                || method.ContainsGenericParameters
                || method.ReturnType != returnType
                || (method.CallingConvention & CallingConventions.VarArgs) != 0)
            {
                continue;
            }
            var parameters = method.GetParameters();
            if (parameters.Length != parameterTypes.Length)
            {
                continue;
            }
            bool matches = true;
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i].ParameterType != parameterTypes[i])
                {
                    matches = false;
                    break;
                }
            }
            if (!matches)
            {
                continue;
            }
            if (result != null)
            {
                return null; // ambiguous metadata is not a usable optional surface
            }
            result = method;
        }
        return result;
    }

    /// <summary>Harmony Prepare: decide BEFORE any target binding whether the capability is installable.</summary>
    [HarmonyPrepare]
    private static bool Prepare()
    {
        return TryResolveOptionalSurface();
    }

    /// <summary>
    /// Harmony dynamic target: resolved by name at bind time only (never a compile-time
    /// AFTP reference). Returns null only if Prepare already failed - in that case
    /// Harmony never reaches this method, because Patch() returns before target
    /// resolution when Prepare declines.
    /// </summary>
    [HarmonyTargetMethod]
    private static MethodBase? TargetMethod()
    {
        return TryResolveOptionalSurface() ? _targetMethod : null;
    }

    internal static bool IsInstalled(string owner)
    {
        if (!_surfaceAvailable || _targetMethod == null)
        {
            return false;
        }
        var prefix = typeof(TimeWarpPlayerOwnedPatch).GetMethod(nameof(Prefix),
            BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly,
            null, new[] { typeof(PowerModel), typeof(PlayerChoiceContext), typeof(Task).MakeByRefType() }, null);
        var info = Harmony.GetPatchInfo(_targetMethod);
        if (prefix == null || prefix.ContainsGenericParameters || info == null)
        {
            return false;
        }
        int installed = 0;
        foreach (var patch in info.Prefixes)
        {
            if (string.Equals(patch.owner, owner, StringComparison.Ordinal) && patch.PatchMethod == prefix)
            {
                installed++;
            }
        }
        return installed == 1;
    }

    [HarmonyPrefix]
    public static bool Prefix(PowerModel __instance, PlayerChoiceContext choiceContext, ref Task __result)
    {
        if (!__instance.Owner.IsPlayer)
        {
            return true; // enemy-owned: original behavior
        }

        // Countdown bookkeeping identical to the original: increment, and only
        // trigger once CardCount reaches the countdown threshold.
        var cardCount = __instance.DynamicVars[CardCountKey];
        cardCount.BaseValue += 1m;
        __instance.InvokeDisplayAmountChanged();
        if (cardCount.IntValue < __instance.DynamicVars[CountdownKey].IntValue)
        {
            __result = Task.CompletedTask; // not triggered yet; skip original (would re-increment)
            return false;
        }

        __result = PlayerOwnedTriggerAsync(__instance, choiceContext);
        return false; // skip original; the engine awaits our full flow
    }

    private static async Task PlayerOwnedTriggerAsync(PowerModel power, PlayerChoiceContext choiceContext)
    {
        var owner = power.Owner;
        var combatState = owner.CombatState
            ?? throw new InvalidOperationException("TimeWarp player-owned trigger has no combat state.");

        // Same feedback and turn-end requests as AFTP. A bound helper throwing is
        // an execution error, not optional-dependency absence: let this Task fault.
        power.DynamicVars[CardCountKey].BaseValue = 0m;
        power.InvokeDisplayAmountChanged();
        power.Flash();
        _audioPlay!("time_eater", "time_warp", 0f, 0f, 1f);
        _borderFlashPlayGold!();
        var effect = _turnEndEffectCreate!();
        NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(effect);

        foreach (var player in combatState.Players)
        {
            PlayerCmd.EndTurn(player, false);
        }

        // Preserve the host command's await and exception identity. Only the
        // recipient changes from AFTP's living enemies to this power's owner.
        await PowerCmd.Apply<StrengthPower>(choiceContext, owner,
            StrengthAmount, owner, null);
    }
}
