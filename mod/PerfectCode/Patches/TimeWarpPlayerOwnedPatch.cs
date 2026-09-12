using System.Threading.Tasks;
using ActsFromThePast;
using ActsFromThePast.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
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
/// of enemies. EndTurn stays fire-and-forget because the original fires it
/// without awaiting (semantic preservation). Enemy-owned instances fall through
/// to the original method.
/// (User directive 2026-09-07: "时间扭曲......被转移后,施加的力量应当给予玩家".)
/// </summary>
[HarmonyPatch(typeof(TimeWarpPower), nameof(TimeWarpPower.AfterCardPlayed))]
public static class TimeWarpPlayerOwnedPatch
{
    private const int StrengthAmount = 2; // mirrors TimeWarpPower's private const

    private const string CardCountKey = "CardCount";
    private const string CountdownKey = "Countdown";

    public static bool Prefix(TimeWarpPower __instance, PlayerChoiceContext choiceContext, ref Task __result)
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

    private static async Task PlayerOwnedTriggerAsync(TimeWarpPower power, PlayerChoiceContext choiceContext)
    {
        try
        {
            // Countdown reset + feedback, same as the original trigger.
            power.DynamicVars[CardCountKey].BaseValue = 0m;
            power.InvokeDisplayAmountChanged();
            power.Flash();
            AFTPModAudio.Play("time_eater", "time_warp");
            BorderFlashEffect.PlayGold();
            var effect = TimeWarpTurnEndEffect.Create();
            NCombatRoom.Instance?.CombatVfxContainer.AddChildSafely(effect);

            // Turn end: same as original - every player's turn ends. The
            // original fires EndTurn without awaiting; mirrored.
            foreach (var player in power.Owner.CombatState.Players)
            {
                PlayerCmd.EndTurn(player, false);
            }

            // Strength: to the power's owner (the player), not to enemies.
            await PowerCmd.Apply<StrengthPower>(choiceContext, power.Owner,
                StrengthAmount, power.Owner, null);
        }
        catch (Exception e)
        {
            MainFile.Log.Error($"[Perfect] TimeWarp player-owned trigger failed: {e}");
        }
    }
}
