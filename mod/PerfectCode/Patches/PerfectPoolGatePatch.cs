using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace Perfect.PerfectCode.Patches;

/// <summary>
/// Enable/disable gate (user order 2026-09-09: Perfect reaches feature parity with
/// AutoAnthonyRelics, which has a BaseLib settings page with a master toggle).
///
/// Cards have no per-card IsAllowed surface (unlike relics): every obtainment path
/// (combat rewards, shops, transform options, event card gifts) reads the pool through
/// CardPoolModel.GetUnlockedCards. A postfix on the engine ColorlessCardPool's
/// GetUnlockedCards removes Perfect from the results when EnablePerfect is false -
/// the card stops being offered everywhere while existing deck copies stay intact
/// (OnPlay/cost hooks gate on the same flag, so owned copies do nothing).
///
/// SINGLE-TARGET patch class (dual-target classes patch only the last target -
/// AutoAnthonyRelics RunSeedTrackPatch history, offline-repro verified).
/// </summary>
[HarmonyPatch(typeof(ColorlessCardPool), nameof(ColorlessCardPool.GetUnlockedCards))]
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
