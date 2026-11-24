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
/// assembly (today: ActsFromThePast). The historical hard reference was
/// [HarmonyPatch(typeof(TimeWarpPower), ...)]; B02 removed it in favor of
/// name-based late binding, and this marker keeps classification safe regardless.
///
/// Discovery isolation contract (astra round-4 PERF-R4-01, 2026-09-14): materializing
/// that attribute resolves TimeWarpPower and therefore the optional ActsFromThePast
/// assembly - when the mod is absent this threw FileNotFoundException OUTSIDE the old
/// per-class try and aborted the whole patch scan. A marked class is therefore
/// classified by this marker (type metadata of OUR assembly only: the attribute's
/// presence is read with IsDefined; no custom attribute is ever materialized for
/// classification), and its attribute is touched only after MainFile confirmed the
/// optional assembly is already loaded via a side-effect-free presence test.
///
/// This marker attribute is declared in MainFile.cs because that file is always
/// compiled; the patch class file it marks (TimeWarpPlayerOwnedPatch.cs) is compiled
/// unconditionally since B02 removed the build-time AFTP reference. Keeping the
/// marker here avoids any dependency of the marker itself on optional assemblies.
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
    internal const string AftpAssemblyName = "ActsFromThePast";

    /// <summary>
    /// Terminal install outcomes for the optional AFTP capability. Pending exists only
    /// before discovery runs, no marked class was compiled in, or the capability is waiting
    /// for the ONE deferred post-all-mods re-check (see InstallDeferredOptionalCheck); every
    /// install path commits exactly one terminal value and nothing ever resets it, so no
    /// code path observes or retries after a terminal outcome.
    /// </summary>
    private enum CapabilityOutcome
    {
        Pending,
        Bound,
        /// <summary>
        /// The deferred post-all-mods check ran and the optional assembly was still not
        /// loaded, i.e. the user does not have the mod installed. Terminal: no further
        /// presence test ever runs this session.
        /// </summary>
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
        /// <summary>
        /// EnableAftpCompatibility=false (or the master switch off). F02-rerun terminal
        /// outcome: the optional patch class is never materialized, no AFTP member is
        /// touched, and no patch is installed. Distinct from DefinitivelyAbsent (which
        /// means no matching assembly was loaded after all mod initializers) and from
        /// PreparedFalse/Failed (which mean installation was attempted).
        /// </summary>
        DisabledByConfig,
    }

    /// <summary>
    /// One-shot guard: capability discovery + installation runs at most once per
    /// process (ModInitializer contract). Re-entry is refused, so no capability can
    /// ever be installed twice.
    /// </summary>
    private static bool _capabilitiesInstalled;

    /// <summary>
    /// One-shot guard for the pool gate (the ONE capability installed on BOTH master
    /// paths). Harmony does not de-duplicate patch entries (PatchInfo.Add appends), so
    /// re-running Initialize in one process must not stack a second postfix.
    /// </summary>
    private static bool _poolGateInstallAttempted;

    /// <summary>
    /// True only after Harmony.GetPatchInfo proves our postfix is really attached to
    /// CardPoolModel.GetUnlockedCards. A non-null Patch() result alone is not proof.
    /// </summary>
    private static bool _poolGateVerified;

    /// <summary>Terminal outcome of the optional AFTP capability install; never reset.</summary>
    private static CapabilityOutcome _aftpCapabilityOutcome = CapabilityOutcome.Pending;

    /// <summary>
    /// Optional patch classes found during classification (marker types only), reused by the
    /// deferred post-all-mods check so classification never has to run twice.
    /// </summary>
    private static readonly List<Type> _optionalPatchTypes = new();

    /// <summary>One-shot guard: the ModelDb.Init postfix that carries the deferred check is armed at most once.</summary>
    private static bool _deferredOptionalCheckInstalled;

    /// <summary>One-shot guard: the deferred check itself runs at most once per process.</summary>
    private static bool _deferredOptionalCheckRan;

    /// <summary>
    /// True only after Harmony.GetPatchInfo verifies our exact ModelDb.Init postfix,
    /// so the init summary cannot claim a re-check that was never scheduled.
    /// </summary>
    private static bool _deferredOptionalCheckArmed;

    public static void Initialize()
    {
        // Settings -> Mod Settings page (BaseLib auto-UI). The ModConfig constructor
        // loads the cfg file into the live properties, so the process snapshot MUST be
        // latched after this call (F02-rerun: "next game start" semantics, no mid-run
        // deterministic-pool changes).
        ModConfigRegistry.Register(ModId, new PerfectConfig());
        PerfectConfig.LatchProcessSnapshot();
        // r3 (2026-10-03): the four switches are latched here, but the engine
        // handshake (PeerVersionInfo / HandshakeManager) has no mod-config field:
        // it compares game version, the loaded-mod list and the ModelDb id hash
        // only. This line makes the latched identity comparable between two
        // players' logs; it is NOT transmitted and nothing can detect a remote
        // mismatch. See PerfectConfig.MpIdentityNotice for the contract.
        Log.Info($"[Perfect] switch snapshot latched: {PerfectConfig.IdentityFingerprint}. {PerfectConfig.MpIdentityNotice}");
        // BaseLib SimpleLoc: enables !D!/!B!/*word* token conversion for our cards.json at load.
        SimpleLoc.EnableSimpleLoc(ModId);
        // Register C# scripts referenced by scenes shipped in the .pck (none yet, but cheap + future-proof).
        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());

        // Master switch contract (F07-perfect-closure, 2026-10-02): when the master
        // switch is off, the engine still constructs the Perfect model (ModelDb.Init runs
        // after every mod initializer) and BaseLib autoAdd may already have queued the
        // card for the colorless pool at construction time. The task contract requires a
        // FAIL CLOSED runtime guarantee, so we deliberately install the protective pool
        // filter even with the master switch off: it is a pure removal postfix, reads the
        // process snapshot (all groups false), and therefore cannot enable anything - it
        // can only strip the card from every pool query. The optional AFTP capability is
        // NOT installed in this path (no AFTP member is touched).
        //
        // Cards/Perfect.cs adds a second, earlier boundary: when card or enchantment is
        // off (including the master switch off, where both are off), its static
        // constructor pre-registers the type so BaseLib autoAdd never appends it to the
        // colorless pool list. The pool filter here is the runtime backstop for any path
        // that bypasses that registration (e.g. an already-cached pool).
        if (!PerfectConfig.MasterEnabled)
        {
            _aftpCapabilityOutcome = CapabilityOutcome.DisabledByConfig;
            InstallProtectivePoolGate();
            Log.Info("[Perfect] master switch is OFF: only the fail-closed pool filter is installed; no other Harmony patch is applied. The card is not registered into the colorless pool (Cards/Perfect.cs static gate) and every pool query strips it. Owned copies stay inert via Cards/Perfect.cs. Takes effect at game start.");
            Log.Info("[Perfect] initialized (disabled by config) - protective pool gate only.");
            return;
        }

        var harmony = new HarmonyLib.Harmony(ModId);
        InstallPatchCapabilities(harmony);

        Log.Info("[Perfect] initialized - one card, perfectly.");
    }

    /// <summary>
    /// Fail-closed protective install for the master-switch-off path (F07-perfect-closure,
    /// 2026-10-02). Installs ONLY the PerfectPoolGatePatch postfix, and never the optional
    /// AFTP capability. The postfix reads the process snapshot, where every group is false
    /// when the master switch is off, so it can only REMOVE Cards.Perfect from pool results.
    ///
    /// Failure semantics: if the target method drifts or the patch cannot be applied, this
    /// logs an error and returns without pretending the gate exists. There is no second
    /// fallback patch to install; the caller stays fail closed because the type was also
    /// pre-registration-gated in Cards/Perfect.cs (with card or enchantment off, the type
    /// is marked registered before autoAdd runs, so it is absent from the pool list).
    /// </summary>
    private static void InstallProtectivePoolGate()
    {
        if (_poolGateInstallAttempted)
        {
            Log.Info($"[Perfect] protective pool gate already attempted this process (verified={_poolGateVerified}); refusing re-entry.");
            return;
        }
        _poolGateInstallAttempted = true;
        try
        {
            var harmony = new HarmonyLib.Harmony(ModId);
            var applied = harmony.CreateClassProcessor(typeof(Patches.PerfectPoolGatePatch)).Patch();
            var installed = applied?.Count(m => m != null) ?? 0;
            _poolGateVerified = VerifyPoolGateInstalled();
            if (installed > 0 && _poolGateVerified)
            {
                Log.Info($"[Perfect] protective pool gate installed and verified ({installed} method(s) patched, owner '{ModId}' present on CardPoolModel.GetUnlockedCards).");
            }
            else if (installed > 0)
            {
                Log.Error($"[Perfect] protective pool gate reported {installed} replacement(s) but GetPatchInfo found NO postfix owned by '{ModId}' on CardPoolModel.GetUnlockedCards; treating it as NOT installed. Pool protection relies on the Cards/Perfect.cs pre-registration gate only.");
            }
            else
            {
                Log.Error("[Perfect] protective pool gate installed NO patches (Prepare declined, no patch methods declared, or every target declined); pool protection relies on the Cards/Perfect.cs pre-registration gate only.");
            }
        }
        catch (Exception e)
        {
            Log.Error($"[Perfect] protective pool gate failed to install and is DISABLED: {Describe(e)}; pool protection relies on the Cards/Perfect.cs pre-registration gate only.");
        }
    }

    /// <summary>
    /// Independently prove the pool postfix is really attached. Harmony's Patch()
    /// return value is a replacement list, not proof: it can be non-empty while a
    /// per-target Prepare(MethodBase) declined (null replacement), and PatchInfo.Add
    /// never de-duplicates, so counting alone can both over- and under-report. The
    /// authoritative check reads Harmony.GetPatchInfo for the DECLARED target method
    /// and looks for a Postfix owned by this mod whose patch method is declared by
    /// PerfectPoolGatePatch.
    /// </summary>
    private static bool VerifyPoolGateInstalled()
    {
        try
        {
            var target = HarmonyLib.AccessTools.Method(typeof(CardPoolModel), nameof(CardPoolModel.GetUnlockedCards));
            if (target == null)
            {
                Log.Error("[Perfect] pool gate verification failed: CardPoolModel.GetUnlockedCards could not be resolved (target drift).");
                return false;
            }
            var patches = HarmonyLib.Harmony.GetPatchInfo(target);
            if (patches == null)
            {
                return false;
            }
            return patches.Postfixes.Any(p =>
                p != null
                && string.Equals(p.owner, ModId, StringComparison.Ordinal)
                && p.PatchMethod?.DeclaringType == typeof(Patches.PerfectPoolGatePatch));
        }
        catch (Exception e)
        {
            Log.Error($"[Perfect] pool gate verification failed: {Describe(e)}");
            return false;
        }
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
    ///      OptionalAftpPatchAttribute marker. IsDefined reads only this attribute's
    ///      presence in this assembly's own metadata; no custom attribute is
    ///      materialized, so no optional assembly is ever requested during
    ///      classification.
    ///   2. Core classes keep ONE per-class failure boundary around attribute
    ///      discovery AND installation: a failure disables exactly that class and
    ///      never aborts the remaining classes.
    ///   3. Optional classes get a presence test (AppDomain.CurrentDomain.
    ///      GetAssemblies() - lists only already-loaded assemblies, never triggers
    ///      resolution or probing). Loaded at mod-init: attribute materialization and
    ///      binding share ONE capability-level try; Bound commits only after Patch()
    ///      succeeds, Failed only after the exception is caught. NOT loaded at mod-init:
    ///      that is NOT evidence of absence, because ModManager initializes mods one at a
    ///      time in its sorted order (engine ModManager.cs:123-127 with the initializer
    ///      call at :843-853) - the outcome stays Pending and ONE deferred re-check runs
    ///      from a postfix on ModelDb.Init, which happens only after every mod loaded
    ///      (OneTimeInitialization.cs:81, reached from NGame.cs:661 after :651 awaited
    ///      ModManager.Initialize at OneTimeInitialization.cs:55). The deferred check
    ///      binds if the assembly is loaded by then and otherwise commits the terminal
    ///      DefinitivelyAbsent; nothing is retried afterwards.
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
        // F02-rerun content-group contract: the core pool filter is the enforcement
        // point for the card/enchantment groups, so it is installed whenever the
        // master switch is on (the master-off path returned above). The postfix then
        // reads the PROCESS SNAPSHOT latched above and strips Perfect when EITHER
        // the card group OR the enchantment group is off (fail closed by group; a
        // settings toggle cannot change a deterministic pool mid-run).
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
                // The pool gate is installed on BOTH master paths; if the protective
                // path already handled it in this process, never stack a second postfix
                // (Harmony PatchInfo.Add does not de-duplicate).
                if (type == typeof(Patches.PerfectPoolGatePatch) && _poolGateInstallAttempted)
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
                    // P2-F02-HARMONY-1 (2026-10-03): the pool gate is the one capability
                    // installed on BOTH master paths and the fail-closed backstop for the
                    // card/enchantment groups. Count it only after GetPatchInfo proves the
                    // postfix is really attached under our owner.
                    if (type == typeof(Patches.PerfectPoolGatePatch))
                    {
                        _poolGateInstallAttempted = true;
                        _poolGateVerified = VerifyPoolGateInstalled();
                        if (!_poolGateVerified)
                        {
                            Log.Error($"[Perfect] Harmony patch class {type.Name} reported {coreApplied} replacement(s) but GetPatchInfo found NO postfix owned by '{ModId}' on CardPoolModel.GetUnlockedCards; treating it as NOT installed. Pool protection relies on the Cards/Perfect.cs pre-registration gate only.");
                            continue;
                        }
                    }
                    coreInstalled++;
                }
                else
                {
                    if (type == typeof(Patches.PerfectPoolGatePatch))
                    {
                        _poolGateInstallAttempted = true;
                        _poolGateVerified = false;
                    }
                    Log.Error($"[Perfect] Harmony patch class {type.Name} installed NO patches (Prepare declined, no patch methods declared, or every target declined) and its capability is DISABLED.");
                }
            }
            catch (Exception e)
            {
                if (type == typeof(Patches.PerfectPoolGatePatch))
                {
                    _poolGateInstallAttempted = true;
                    _poolGateVerified = false;
                }
                Log.Error($"[Perfect] Harmony patch class {type.Name} failed and its capability is DISABLED: {Describe(e)}");
            }
        }

        _optionalPatchTypes.AddRange(optionalPatchTypes);
        foreach (var type in optionalPatchTypes)
        {
            // F02-rerun content-group gate: when the AFTP compatibility group is off
            // in the process snapshot, the optional class is never materialized and no
            // AFTP member is touched. The outcome is terminal for this session and
            // named in the log below. NOTE: the class still appears in
            // optionalPatchTypes because classification only reads our own marker;
            // skipping here is what guarantees "no AFTP member is touched".
            if (!PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.AftpCompatibility))
            {
                _aftpCapabilityOutcome = CapabilityOutcome.DisabledByConfig;
                Log.Info($"[Perfect] optional capability '{type.Name}' is DISABLED by config (EnableAftpCompatibility=false); not materialized, no patch installed this session.");
                continue;
            }

            // LOAD-ORDER FIX (2026-10-26). ModManager loads AND initializes mods one at a
            // time in its dependency-sorted order (engine ModManager.cs:123-127 TryLoadMod
            // loop, initializers called at :843-853), so a mod that happens to load AFTER
            // this one is simply not in the AppDomain yet. "Not loaded right now" therefore
            // does NOT mean "not installed": committing DefinitivelyAbsent here silently
            // disabled the Time Warp capability for every launch whose saved mod order put
            // Perfect before ActsFromThePast. Keep Pending and re-check exactly once after
            // EVERY mod has loaded - ModelDb.Init is that point, because it is called from
            // OneTimeInitialization.ExecuteEssential (OneTimeInitialization.cs:81), which
            // NGame runs only after ExecuteVeryEarly awaited ModManager.Initialize
            // (NGame.cs:651,661; ModManager invocation at OneTimeInitialization.cs:55).
            if (!IsOptionalAssemblyLoaded())
            {
                Log.Info($"[Perfect] optional dependency '{AftpAssemblyName}' is not loaded yet at mod-init; capability '{type.Name}' check DEFERRED to after all mods are loaded (one re-check on ModelDb.Init).");
                continue;
            }
            InstallOptionalCapability(harmony, type);
        }

        // Arm the one-shot post-all-mods re-check only while a capability is still undecided.
        if (_aftpCapabilityOutcome == CapabilityOutcome.Pending && _optionalPatchTypes.Count > 0)
        {
            InstallDeferredOptionalCheck(harmony);
        }

        string optionalState = optionalPatchTypes.Count == 0
            ? "no optional capability compiled in"
            : _aftpCapabilityOutcome == CapabilityOutcome.Pending
                ? $"optional capability outcome: {_aftpCapabilityOutcome} ({(_deferredOptionalCheckArmed ? "one re-check armed for after all mods are loaded" : "re-check could NOT be armed; capability stays disabled")})"
                : $"optional capability outcome: {_aftpCapabilityOutcome}";
        Log.Info($"[Perfect] Harmony: {coreInstalled} core patch class(es) applied; {optionalState}.");
    }

    /// <summary>
    /// Side-effect-free presence test for the optional assembly. GetAssemblies() lists only
    /// ALREADY-LOADED assemblies and never triggers assembly resolution or probing, so with
    /// AFTP absent nothing requests ActsFromThePast (the perfect-optional-preflight
    /// fixture's dependencyRequests stays empty). The simple-name match mirrors how mod
    /// loaders register mods; no strong-name check is needed.
    /// </summary>
    private static bool IsOptionalAssemblyLoaded() =>
        AppDomain.CurrentDomain.GetAssemblies().Any(
            a => string.Equals(a.GetName().Name, AftpAssemblyName, StringComparison.Ordinal));

    /// <summary>
    /// Arm the ONE deferred optional-capability check: a postfix on ModelDb.Init, the first
    /// engine point at which ModManager has loaded and initialized every mod
    /// (OneTimeInitialization.cs:55 vs :81). Without it, the optional capability could only
    /// bind when the user's mod order happened to put ActsFromThePast before Perfect.
    ///
    /// Fail closed: if the hook cannot be armed or verified, one error is logged and the
    /// capability stays unbound - vanilla TimeWarp behavior remains in force, base Perfect
    /// (card + pool gate) is unaffected.
    ///
    /// Lifecycle: producer = this method (installed once); owner = the ModId Harmony
    /// instance; first consumer = ModelDb.Init's single call during engine startup; cleanup
    /// = none (process lifetime), and the check itself is one-shot.
    /// </summary>
    private static void InstallDeferredOptionalCheck(HarmonyLib.Harmony harmony)
    {
        if (_deferredOptionalCheckInstalled)
        {
            Log.Info("[Perfect] deferred optional-capability check already armed; refusing re-entry.");
            return;
        }
        _deferredOptionalCheckInstalled = true;
        try
        {
            // Match generic arity as well as parameters: a same-named Init<T>(Type[])
            // must not make the supported non-generic entry ambiguous or be patched.
            var target = typeof(ModelDb).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
                .SingleOrDefault(m => m.Name == nameof(ModelDb.Init) && !m.IsGenericMethod
                    && !m.ContainsGenericParameters && m.ReturnType == typeof(void)
                    && m.GetParameters() is { Length: 1 } parameters
                    && parameters[0].ParameterType == typeof(Type[]));
            var postfix = typeof(MainFile).GetMethod(nameof(OnAllModsLoaded),
                BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, Type.EmptyTypes, null);
            if (target == null || postfix == null
                || target.DeclaringType != typeof(ModelDb)
                || !target.IsStatic || target.IsGenericMethod || target.ContainsGenericParameters
                || target.ReturnType != typeof(void)
                || postfix.IsGenericMethod || postfix.ContainsGenericParameters
                || postfix.ReturnType != typeof(void) || postfix.GetParameters().Length != 0)
            {
                _aftpCapabilityOutcome = CapabilityOutcome.Failed;
                Log.Error($"[Perfect] deferred optional-capability check could not be armed (ModelDb.Init resolved={target != null}, postfix resolved={postfix != null}); the optional capability is disabled this session.");
                return;
            }
            harmony.Patch(target, postfix: new HarmonyLib.HarmonyMethod(postfix));
            var info = HarmonyLib.Harmony.GetPatchInfo(target);
            _deferredOptionalCheckArmed = info != null && info.Postfixes.Count(p =>
                p != null
                && string.Equals(p.owner, ModId, StringComparison.Ordinal)
                && p.PatchMethod == postfix) == 1;
            if (_deferredOptionalCheckArmed)
            {
                Log.Info("[Perfect] deferred optional-capability check armed (postfix on ModelDb.Init; runs after every mod has loaded).");
            }
            else
            {
                _aftpCapabilityOutcome = CapabilityOutcome.Failed;
                Log.Error("[Perfect] deferred optional-capability check did not verify exactly one owned postfix on ModelDb.Init; the optional capability is disabled this session.");
            }
        }
        catch (Exception e)
        {
            _aftpCapabilityOutcome = CapabilityOutcome.Failed;
            Log.Error($"[Perfect] deferred optional-capability check failed to arm and is DISABLED: {Describe(e)}");
        }
    }

    /// <summary>
    /// Harmony postfix on ModelDb.Init: the one deferred re-check. Terminal outcomes committed
    /// earlier (bound, config-disabled, Prepare declined, failed) are final and this returns
    /// without touching anything; otherwise the still-undecided capability is resolved here
    /// and the outcome becomes terminal either way.
    /// </summary>
    private static void OnAllModsLoaded()
    {
        if (_deferredOptionalCheckRan)
        {
            return;
        }
        _deferredOptionalCheckRan = true;

        if (_aftpCapabilityOutcome != CapabilityOutcome.Pending)
        {
            Log.Info($"[Perfect] deferred optional-capability check skipped; outcome already terminal ({_aftpCapabilityOutcome}).");
            return;
        }
        if (_optionalPatchTypes.Count == 0)
        {
            return;
        }
        if (!IsOptionalAssemblyLoaded())
        {
            _aftpCapabilityOutcome = CapabilityOutcome.DefinitivelyAbsent;
            Log.Info($"[Perfect] deferred optional-capability check: '{AftpAssemblyName}' is still not loaded after every mod loaded (not installed); optional capability stays disabled this session (terminal). Base Perfect is unaffected.");
            return;
        }
        Log.Info($"[Perfect] deferred optional-capability check: '{AftpAssemblyName}' is loaded now; binding the deferred capability.");
        var harmony = new HarmonyLib.Harmony(ModId);
        foreach (var type in _optionalPatchTypes)
        {
            InstallOptionalCapability(harmony, type);
        }
    }

    /// <summary>
    /// Bind ONE optional capability (an OptionalAftpPatch-marked class). The caller proves
    /// IsOptionalAssemblyLoaded() first (both the mod-init fast path and the deferred
    /// post-all-mods check do). Terminal outcomes are committed only after their determining
    /// event, and never revisited (no observation, no retry).
    /// </summary>
    private static void InstallOptionalCapability(HarmonyLib.Harmony harmony, Type patchType)
    {
        if (_aftpCapabilityOutcome != CapabilityOutcome.Pending)
        {
            return;
        }
        // Lifecycle (optional capability TimeWarpPlayerOwnedPatch):
        //   producer       - this method, after the CALLER proved IsOptionalAssemblyLoaded()
        //   owner          - the Harmony instance under ModId; the prefix lives on
        //                    ActsFromThePast's TimeWarpPower.AfterCardPlayed
        //   first consumer - the engine card-play pipeline that awaits the Task
        //                    returned by AfterCardPlayed (see the patch class doc)
        //   cleanup        - none: the Harmony patch persists for the process lifetime,
        //                    is never unpatched, and the outcome below is terminal for
        //                    this session.
        try
        {
            // Optional assembly confirmed loaded by the caller: NOW attribute materialization
            // (inside CreateClassProcessor) and target binding are safe. Discovery and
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
            // list can be [null] while nothing was patched.
            // Bound also requires the actual target inventory below. A replacement
            // is installation output, not independent proof that our exact prefix
            // is present once on the method the consumer will execute.
            var applied = harmony.CreateClassProcessor(patchType).Patch();
            var installed = applied?.Count(m => m != null) ?? 0;
            var declinedTargets = (applied?.Count ?? 0) - installed;
            if (installed > 0 && patchType == typeof(Patches.TimeWarpPlayerOwnedPatch)
                && Patches.TimeWarpPlayerOwnedPatch.IsInstalled(ModId))
            {
                _aftpCapabilityOutcome = CapabilityOutcome.Bound;
                Log.Info($"[Perfect] optional capability '{patchType.Name}' bound against loaded '{AftpAssemblyName}' ({installed} method(s) patched; exact owned TimeWarp prefix verified once).");
            }
            else if (installed == 0)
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
            else
            {
                _aftpCapabilityOutcome = CapabilityOutcome.Failed;
                Log.Error($"[Perfect] optional capability '{patchType.Name}' reported {installed} replacement(s) but its exact owned TimeWarp prefix was not verified once; installation is not accepted and no retry will run.");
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
