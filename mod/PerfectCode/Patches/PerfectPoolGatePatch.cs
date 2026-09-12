using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace Perfect.PerfectCode.Patches;

/// <summary>
/// Enable/disable gate (user order 2026-09-09: Perfect reaches feature parity with
/// AutoAnthonyRelics, which has a BaseLib settings page with a master toggle).
///
/// TARGET FIX (astra-advice item 6, 2026-09-12): the patch used to target
/// ColorlessCardPool.GetUnlockedCards, but that method is DECLARED on the base
/// CardPoolModel (engine dllsrc CardPoolModel.cs:101, non-virtual, no overrides in
/// any derived pool) - Harmony resolved no target on the derived class and the
/// patch class threw "Undefined target method", which PatchAll's single
/// try/catch then turned into "no patches at all" (see MainFile's per-class
/// installer). Patching the base declaration covers every pool, colorless
/// included; Perfect is only ever offered through the colorless pool, so the
/// filter is a no-op for other pools.
///
/// Cards have no per-card IsAllowed surface (unlike relics): every obtainment path
/// (combat rewards, shops, transform options, event card gifts) reads the pool
/// through CardPoolModel.GetUnlockedCards. The postfix removes Perfect from the
/// results when EnablePerfect is false - the card stops being offered everywhere
/// while existing deck copies stay intact (OnPlay/cost hooks gate on the same
/// flag, so owned copies do nothing).
///
/// SINGLE-TARGET patch class (dual-target classes patch only the last target -
/// AutoAnthonyRelics RunSeedTrackPatch history, offline-repro verified).
/// </summary>
[HarmonyPatch(typeof(CardPoolModel), nameof(CardPoolModel.GetUnlockedCards))]
internal static class PerfectPoolGatePatch
{
    private static void Postfix(ref IEnumerable<CardModel> __result)
    {
        if (PerfectConfig.EnablePerfect)
        {
            return;
        }
        __result = __result.Where(c => c is not Cards.Perfect);
    }
}
