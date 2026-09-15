using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BaseLib.Config;
using BaseLib.Patches.Localization;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Perfect.PerfectCode;

/// <summary>
/// Marks a Harmony patch class whose Harmony TARGET TYPE lives in an OPTIONAL mod
/// assembly (today: ActsFromThePast, referenced by TimeWarpPlayerOwnedPatch's
/// [HarmonyPatch(typeof(TimeWarpPower), ...)] attribute).
///
/// Discovery isolation contract (astra round-4 PERF-R4-01, 2026-09-14): materializing
/// that attribute resolves TimeWarpPower and therefore the optional ActsFromThePast
/// assembly - when the mod is absent this threw FileNotFoundException OUTSIDE the old
/// per-class try and aborted the whole patch scan. A marked class is therefore
/// classified by this marker (type metadata of OUR assembly only: base-type chain +
/// interface list; no custom attribute is ever materialized for classification), and
/// its attribute is touched only after MainFile confirmed the optional assembly is
/// already loaded via a side-effect-free presence test.
///
/// This interface is declared in MainFile.cs because that file is always compiled;
/// the patch class file it marks is included by the csproj only when the AFTP
/// reference exists at build time, so the marker cannot live there.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
internal sealed class OptionalAftpPatchAttribute : Attribute
{
}

// NOTE (coordinator fix, CS0714): the marker is an ATTRIBUTE, not an interface -
// Harmony patch classes are static and a static class cannot implement an
// interface. IsDefined on our own attribute materializes only THIS assembly's
// attribute type (no AFTP reference), so classification still never resolves
// the optional assembly.

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "Perfect"; // res://Perfect and id prefix PERFECT-
    public const string ResPath = $"res://{ModId}";

    public static MegaCrit.Sts2.Core.Logging.Logger Log { get; } = new(ModId, LogType.Generic);

    // ---- capability discovery / installation (PERF-R4-01 isolation) -------------------
    // Core and optional capabilities are discovered and installed through separate
    // boundaries; see InstallPatchCapabilities for the full contract.

    /// <summary>Simple (load-context) name of the optional assembly behind the marked capability.</summary>
    private const string AftpAssemblyName = "ActsFromThePast";

    /// <summary>
    /// Terminal install outcomes for the optional AFTP capability. Pending exists only
    /// before discovery runs (or when no marked class was compiled in); every install
    /// path commits exactly one terminal value and nothing ever resets it, so no code
    /// path observes or retries after a terminal outcome.
    /// </summary>
    private enum CapabilityOutcome
    {
        Pending,
        Bound,
        DefinitivelyAbsent,
        Failed,
        /// <summary>
        /// The patch class declined itself: its Prepare() returned false, so Harmony applied
        /// nothing and Patch() returned an empty list instead of throwing. Distinct from
        /// Failed (which means an exception) because nothing is broken - but also distinct
        /// from Bound, which would claim a patch exists when none does.
        /// </summary>
        PreparedFalse,
        /// <summary>
        /// Assembly.GetTypes() threw, so no marked class could be found at all. Terminal, and
        /// deliberately distinct from DefinitivelyAbsent: absent means "we looked and the
        /// optional assembly is not installed", whereas this means "we could not look". The
        /// capability set is decided (empty either way) but for a different reason, and only
        /// this one is an error worth surfacing.
        /// </summary>
        DiscoveryFailed,
    }

    /// <summary>
    /// One-shot guard: capability discovery + installation runs at most once per
    /// process (ModInitializer contract). Re-entry is refused, so no capability can
    /// ever be installed twice.
    /// </summary>
    private static bool _capabilitiesInstalled;

    /// <summary>Terminal outcome of the optional AFTP capability install; never reset.</summary>
    private static CapabilityOutcome _aftpCapabilityOutcome = CapabilityOutcome.Pending;

    public static void Initialize()
    {
        // Settings -> Mod Settings page (BaseLib auto-UI).
        ModConfigRegistry.Register(ModId, new PerfectConfig());
        // BaseLib SimpleLoc: enables !D!/!B!/*word* token conversion for our cards.json at load.
        SimpleLoc.EnableSimpleLoc(ModId);
        // Register C# scripts referenced by scenes shipped in the .pck (none yet, but cheap + future-proof).
        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());

        var harmony = new HarmonyLib.Harmony(ModId);
        InstallPatchCapabilities(harmony);

        Log.Info("[Perfect] initialized - one card, perfectly.");
    }

    /// <summary>
    /// Patch-capability discovery and installation.
    ///
    /// History: (astra-advice item 6, 2026-09-12) the original single PatchAll inside
    /// one try/catch let the FIRST failing patch class abort every subsequent one, so
    /// installation moved into a per-class boundary. (astra round-4 PERF-R4-01,
    /// 2026-09-14) DISCOVERY still ran outside that boundary: with AFTP absent,
    /// materializing TimeWarpPlayerOwnedPatch's [HarmonyPatch(typeof(TimeWarpPower), ...)]
    /// attribute threw FileNotFoundException and aborted the whole scan after only
    /// PerfectPoolGatePatch. Core and optional discovery are now separate:
    ///
    ///   1. Classification first: optional-dependent classes are found via the
    ///      OptionalAftpPatchAttribute marker. IsDefined reads only this attribute's presence +
    ///      interface list (this assembly / hard dependencies); no custom attribute is
    ///      materialized, so no optional assembly is ever requested during
    ///      classification.
    ///   2. Core classes keep ONE per-class failure boundary around attribute
    ///      discovery AND installation: a failure disables exactly that class and
    ///      never aborts the remaining classes.
    ///   3. Optional classes get a presence test FIRST (AppDomain.CurrentDomain.
    ///      GetAssemblies() - lists only already-loaded assemblies, never triggers
    ///      resolution or probing). Absent: terminal DefinitivelyAbsent, one Info
    ///      line, no exception, no retry, and a later-loading AFTP is NOT
    ///      retro-patched this session. Loaded: attribute materialization and binding
    ///      share ONE capability-level try; Bound commits only after Patch() succeeds,
    ///      Failed only after the exception is caught.
    ///
    /// Absent AFTP therefore leaves base Perfect (card + pool gate) fully functional
    /// with zero startup exception spam, and every capability installs at most once.
    /// </summary>
    private static void InstallPatchCapabilities(HarmonyLib.Harmony harmony)
    {
        if (_capabilitiesInstalled)
        {
            Log.Info("[Perfect] capability discovery already ran; refusing re-entry (each capability installs at most once).");
            return;
        }
        _capabilitiesInstalled = true;

        Type[] modTypes;
        try
        {
            modTypes = Assembly.GetExecutingAssembly().GetTypes();
        }
        catch (Exception e)
        {
            // Enumeration boundary: without the type list no capability can be found.
            // This is NOT optional-assembly related (GetTypes resolves only base-type
            // chains and interface closures, which are all hard dependencies here);
            // logged once, then discovery ends. The Perfect card itself is data-driven
            // and stays functional.
            //
            // P3-F4: this path used to return with the outcome still Pending, so the value was
            // permanently Pending - never terminal - and the class doc's "every path commits a
            // terminal outcome" claim was false for it. Commit a terminal outcome here too: the
            // capability set is decided (empty), it just failed to be discovered.
            _aftpCapabilityOutcome = CapabilityOutcome.DiscoveryFailed;
            Log.Error($"[Perfect] patch type enumeration failed; Harmony capabilities are DISABLED: {Describe(e)}");
            return;
        }

        // Lifecycle (core capability PerfectPoolGatePatch):
        //   producer       - this scan, via Harmony's ClassProcessor
        //   owner          - the Harmony instance under ModId; the postfix lives on
        //                    CardPoolModel.GetUnlockedCards
        //   first consumer - every pool read (combat rewards, shops, transforms, event
        //                    card gifts)
        //   cleanup        - none: Harmony patches persist for the process lifetime and
        //                    are never unpatched.
        int coreInstalled = 0;
        var optionalPatchTypes = new List<Type>();
        foreach (var type in modTypes)
        {
            // STEP 1 - classification. Must never materialize custom attributes for a
            // marked class (that is the PERF-R4-01 failure); the marker check reads
            // only this assembly's own type metadata.
            if (type.IsDefined(typeof(OptionalAftpPatchAttribute), inherit: false))
            {
                optionalPatchTypes.Add(type);
                continue;
            }

            // STEP 2 - core class: discovery (attribute materialization) and
            // installation share this per-class failure boundary.
            try
            {
                if (type.GetCustomAttributes(typeof(HarmonyLib.HarmonyPatch), false).Length == 0)
                {
                    continue;
                }
                // P2-F2 (found by the 2026-09-15 review): this loop was result-blind - it counted
                // the class as installed no matter what Patch() returned, so an empty or all-null
                // result made the summary claim a core patch class was applied while the target
                // had zero patches. Counted on non-null replacements for the same reason as the
                // optional path (see InstallOptionalCapability): Harmony stores a null
                // replacement when a per-target Prepare(MethodBase) declines, and
                // GetReplacements() does not filter them out.
                var coreResult = harmony.CreateClassProcessor(type).Patch();
                var coreApplied = coreResult?.Count(m => m != null) ?? 0;
                if (coreApplied > 0)
                {
                    coreInstalled++;
                }
                else
                {
                    Log.Error($"[Perfect] Harmony patch class {type.Name} installed NO patches (Prepare declined, no patch methods declared, or every target declined) and its capability is DISABLED.");
                }
            }
            catch (Exception e)
            {
                Log.Error($"[Perfect] Harmony patch class {type.Name} failed and its capability is DISABLED: {Describe(e)}");
            }
        }

        foreach (var type in optionalPatchTypes)
        {
            InstallOptionalCapability(harmony, type);
        }

        string optionalState = optionalPatchTypes.Count == 0
            ? "no optional capability compiled in"
            : $"optional capability outcome: {_aftpCapabilityOutcome}";
        Log.Info($"[Perfect] Harmony: {coreInstalled} core patch class(es) applied; {optionalState}.");
    }

    /// <summary>
    /// Bind ONE optional capability (an IOptionalAftpPatch-marked class) after its
    /// dependency presence test. Terminal outcomes are committed only after their
    /// determining event, and never revisited (no observation, no retry).
    /// </summary>
    private static void InstallOptionalCapability(HarmonyLib.Harmony harmony, Type patchType)
    {
        // Lifecycle (optional capability TimeWarpPlayerOwnedPatch):
        //   producer       - this method, after the presence test below succeeds
        //   owner          - the Harmony instance under ModId; the prefix lives on
        //                    ActsFromThePast's TimeWarpPower.AfterCardPlayed
        //   first consumer - the engine card-play pipeline that awaits the Task
        //                    returned by AfterCardPlayed (see the patch class doc)
        //   cleanup        - none: the Harmony patch persists for the process lifetime,
        //                    is never unpatched, and the outcome below is terminal for
        //                    this session.
        //
        // PRESENCE TEST FIRST: GetAssemblies() lists only ALREADY-LOADED assemblies and
        // never triggers assembly resolution or probing, so with AFTP absent nothing
        // requests ActsFromThePast here (the perfect-optional-preflight fixture's
        // dependencyRequests must stay empty). The simple-name match mirrors how mod
        // loaders register mods; no strong-name check is needed.
        bool aftpLoaded = AppDomain.CurrentDomain.GetAssemblies().Any(
            a => string.Equals(a.GetName().Name, AftpAssemblyName, StringComparison.Ordinal));
        if (!aftpLoaded)
        {
            // Terminal outcome DEFINITIVELY ABSENT (for this session): one Info line,
            // no exception spam, no retry, no late binding if AFTP loads afterwards.
            // Base Perfect (card, pool gate) is unaffected.
            _aftpCapabilityOutcome = CapabilityOutcome.DefinitivelyAbsent;
            Log.Info($"[Perfect] optional dependency '{AftpAssemblyName}' is not loaded; capability '{patchType.Name}' stays disabled this session (base Perfect unaffected).");
            return;
        }

        try
        {
            // Optional assembly confirmed loaded: NOW attribute materialization (inside
            // CreateClassProcessor) and target binding are safe. Discovery and
            // installation share this single capability-level failure boundary (astra
            // round-4 recommendation).
            //
            // B4 (found by the 2026-09-15 review, reproduced with real execution): Patch()
            // does NOT throw when the patch class's Prepare() returns false - it returns an
            // EMPTY list (HarmonyLib.PatchClassProcessor.Patch: RunMethod<HarmonyPrepare>
            // false -> RunMethod<HarmonyCleanup> + return new List<MethodInfo>()). Committing
            // Bound on a bare call therefore reported success for a capability that applied
            // no patch at all, and the probe proved it: "patched methods before=1 after=1"
            // with outcome Bound. An empty result is now its own terminal outcome.
            //
            // P2-F1 (found by the follow-up review, verified against the Harmony 2.4.2 source):
            // the result is ALSO non-empty when only a per-target Prepare(MethodBase) declines.
            // ProcessPatchJob sets `replacement = null` and stores it unconditionally
            // (`job.replacement = replacement`), and GetReplacements returns
            // `state.Values.Select(job => job.replacement).ToList()` with NO null filter. So the
            // list can be [null] while nothing was patched - `Count > 0` would have committed
            // Bound and logged "1 method(s) patched" for zero installed patches. Success is
            // therefore counted over NON-NULL entries, which is what "a patch actually exists"
            // means. Nulls are counted separately only to report them.
            var applied = harmony.CreateClassProcessor(patchType).Patch();
            var installed = applied?.Count(m => m != null) ?? 0;
            var declinedTargets = (applied?.Count ?? 0) - installed;
            if (installed > 0)
            {
                _aftpCapabilityOutcome = CapabilityOutcome.Bound; // committed only after a patch actually exists
                Log.Info($"[Perfect] optional capability '{patchType.Name}' bound against loaded '{AftpAssemblyName}' ({installed} method(s) patched{(declinedTargets > 0 ? $", {declinedTargets} target(s) declined by Prepare" : "")}).");
            }
            else
            {
                // Nothing was installed: either the class's Prepare() declined, or it declared no
                // patch methods at all (in which case Prepare is never called), or every target's
                // Prepare(MethodBase) declined. All three leave no patch, so Bound would be a lie;
                // this is terminal for the session and never retried, like the other terminal
                // outcomes. P3-F3: the log names the observed condition rather than asserting
                // "declined by its own Prepare()", which was wrong for the no-patch-methods case.
                _aftpCapabilityOutcome = CapabilityOutcome.PreparedFalse;
                Log.Info($"[Perfect] optional capability '{patchType.Name}' installed no patches against '{AftpAssemblyName}' (class Prepare() declined, no patch methods declared, or every target declined{(declinedTargets > 0 ? $" - {declinedTargets} target(s) reported null" : "")}) - capability stays disabled this session.");
            }
        }
        catch (Exception e)
        {
            // Terminal outcome FAILED (e.g. incompatible AFTP version: missing type or
            // renamed method): one named error, no retry, no scan abort.
            _aftpCapabilityOutcome = CapabilityOutcome.Failed;
            Log.Error($"[Perfect] optional capability '{patchType.Name}' failed to bind against '{AftpAssemblyName}' and is DISABLED: {Describe(e)}");
        }
    }

    /// <summary>Single-line, cause-named exception text (ReflectionTypeLoadException keeps its loader causes).</summary>
    private static string Describe(Exception e)
    {
        if (e is ReflectionTypeLoadException reflection
            && reflection.LoaderExceptions is { Length: > 0 } loaderExceptions)
        {
            return $"{reflection.Message} [loader causes: {string.Join(" | ", loaderExceptions.Select(le => le?.GetType().Name ?? "unknown"))}]";
        }
        return e.Message;
    }
}
