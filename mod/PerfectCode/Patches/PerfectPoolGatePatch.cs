using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;

namespace Perfect.PerfectCode.Patches;

/// <summary>
/// Content gate for the Perfect card and its pre-attached enchantment (F07-perfect-closure,
/// 2026-10-02). Replaces the old single EnablePerfect check with the mod's content
/// group API. This class is installed BOTH while the master switch is on (as the core
/// capability) and while it is off (as the fail-closed protective gate): the postfix is
/// a pure removal over the process snapshot, so it can never enable content.
///
/// GROUP SEMANTICS (fail closed):
///   * EnablePerfectCard=false          -> strip Perfect from every pool result.
///   * EnablePerfectEnchantment=false   -> strip Perfect too: the card is defined as
///     "comes into play pre-enchanted with its own Perfect enchantment", so offering
///     the card while its enchantment is disabled would violate that contract.
///   * Both on (default)                -> no filtering, unchanged 0.2.3 behavior.
///
/// TARGET (astra-advice item 6, 2026-09-12): the patch targets the DECLARED method on
/// the base CardPoolModel (engine dllsrc CardPoolModel.cs:101; no derived pool
/// overrides it). The original derived-class target (ColorlessCardPool) resolved no
/// method, and Harmony's "Undefined target method" then aborted the whole patch scan
/// under the old single PatchAll. Patching the base declaration covers every pool;
/// Perfect only ever appears in the colorless pool, so the filter is a no-op for
/// other pools.
///
/// Cards have no per-card IsAllowed surface (unlike relics): every obtainment path
/// (combat rewards, shops, transform options, event card gifts) reads the pool
/// through CardPoolModel.GetUnlockedCards. Existing deck copies are intentionally NOT
/// touched here - save compatibility requires their ModelIds to keep resolving, and
/// their card-level behavior is governed by Cards/Perfect.cs (AfterCreated reads the
/// same process snapshot; deserialization restores saved enchantments without it).
///
/// SINGLE-TARGET patch class (dual-target classes patch only the last target -
/// AutoAnthonyRelics RunSeedTrackPatch history, offline-repro verified).
/// </summary>
[HarmonyPatch(typeof(CardPoolModel), nameof(CardPoolModel.GetUnlockedCards))]
internal static class PerfectPoolGatePatch
{
    private static void Postfix(ref IEnumerable<CardModel> __result)
    {
        // Single gate API over the PROCESS SNAPSHOT (latched in MainFile.Initialize;
        // never the live properties, so a settings toggle cannot change a
        // deterministic pool mid-run). True only when the master switch is on AND
        // both the card and the enchantment groups are enabled. Any unknown/future
        // group state returns false (fail closed). With the master switch off this
        // postfix is still installed as the protective gate and every group is false,
        // so it can only strip Perfect from pool results (see MainFile).
        bool cardAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Card);
        bool enchantmentAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Enchantment);
        if (cardAllowed && enchantmentAllowed)
        {
            return;
        }
        __result = __result.Where(c => c is not Cards.Perfect);
    }
}
