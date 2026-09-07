using ActsFromThePast.Powers;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models.Powers;

namespace Perfect.PerfectCode.Patches;

/// <summary>
/// Stolen Time Warp (AFTP) should reward its new owner, not punish them.
///
/// Vanilla TimeWarpPower.AfterCardPlayed, on trigger (12 cards played): ends every
/// player's turn, then gives +2 Strength to every living ENEMY - written for the
/// Time Eater holding the power. When Perfect steals Time Warp onto the player,
/// that enemy-strength grant is inverted against the thief.
///
/// This prefix fully re-implements the trigger for player-owned instances -
/// identical countdown bookkeeping (increment, threshold check, reset, flash),
/// same turn-end, but +2 Strength goes to the power's OWNER (the player) instead
/// of enemies. Enemy-owned instances fall through to the original method.
/// (User directive 2026-09-07: "时间扭曲......被转移后，施加的力量应当给予玩家".)
/// </summary>
[HarmonyPatch(typeof(TimeWarpPower), nameof(TimeWarpPower.AfterCardPlayed))]
public static class TimeWarpPlayerOwnedPatch
{
    private const int StrengthAmount = 2; // mirrors TimeWarpPower's private const

    private const string CardCountKey = "CardCount";
    private const string CountdownKey = "Countdown";

    public static bool Prefix(TimeWarpPower __instance, PlayerChoiceContext choiceContext)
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
            return false; // not triggered yet; skip original (would re-increment)
        }

        PlayerOwnedTrigger(__instance, choiceContext);
        return false; // skip original
    }

    private static void PlayerOwnedTrigger(TimeWarpPower power, PlayerChoiceContext choiceContext)
    {
        try
        {
            // Countdown reset + flash, same as original.
            power.DynamicVars[CardCountKey].BaseValue = 0m;
            power.InvokeDisplayAmountChanged();
            power.Flash();

            // Turn end: same as original - every player's turn ends.
            foreach (var player in power.Owner.CombatState.Players)
            {
                PlayerCmd.EndTurn(player, false, null);
            }

            // Strength: to the power's owner (the player), not to enemies.
            // Synchronous wait is safe here: Godot mono has no SynchronizationContext,
            // so the task continuation runs on the thread pool, not the game thread.
            PowerCmd.Apply<StrengthPower>(choiceContext, power.Owner,
                StrengthAmount, power.Owner, null, false).GetAwaiter().GetResult();
        }
        catch (Exception e)
        {
            MainFile.Log.Error($"[Perfect] TimeWarp player-owned trigger failed: {e}");
        }
    }
}