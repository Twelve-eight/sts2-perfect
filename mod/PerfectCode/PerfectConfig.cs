using BaseLib.Config;

namespace Perfect.PerfectCode;

/// <summary>
/// Runtime toggles (Settings -> Mod Settings), AutoAnthonyRelicsConfig pattern.
/// SimpleModConfig auto-generates the page from the public static properties below;
/// each one also needs matching eng/zhs settings_ui keys (PERFECT-<SLUG>.title +
/// .hover.desc), which is why every switch is a plain serializable bool.
///
/// CHANGE SEMANTICS (F07-perfect-closure, 2026-10-02): all four switches are
/// process-level. Pool registration (Cards/Perfect.cs static gate), Harmony patch
/// installation (pool gate + optional AFTP capability) and the AfterCreated
/// pre-enchantment gate all read the process snapshot once and are never re-run, so a
/// changed value takes effect on the NEXT GAME START. Within a running process nothing
/// re-reads these values to swap installed patches or pool membership; this is
/// deliberate (a deterministic pool must not mutate mid-run). The per-card behavior
/// checks in Cards/Perfect.cs (OnPlay / TryModifyEnergyCostInCombatLate) read the SAME
/// latched snapshot (PerfectConfig.MasterEnabled), so a settings toggle never changes
/// an owned copy's play-time behavior mid-process either.
///
/// "Content group off" cannot mean "do not construct the model": the engine's
/// ModelDb.Init runs AFTER every mod initializer and calls Activator.CreateInstance
/// on every AbstractModel subtype, including ours, so the instances always exist
/// (old saves keep resolving their ModelIds). What the switches DO gate is:
///   * whether the card type is pre-marked before BaseLib autoAdd, so it is never
///     appended to the colorless pool registration list (card/enchantment groups),
///   * whether newly created copies get their pre-attached enchantment (AfterCreated),
///   * whether our Harmony patches are installed (master switch; the pool filter is
///     installed even when the master switch is off, as a removal-only backstop), and
///   * whether the optional AFTP capability is bound (its own group).
/// </summary>
[ConfigHoverTipsByDefault]
internal class PerfectConfig : SimpleModConfig
{
    /// <summary>
    /// Master switch. Default true preserves the pre-toggle behavior. When false:
    /// Cards/Perfect.cs pre-marks its own type before BaseLib autoAdd, so the card is
    /// never registered into the colorless pool; MainFile still installs the
    /// removal-only pool filter as a fail-closed backstop but no other Harmony patch,
    /// and never binds the optional AFTP capability. Already-constructed ModelDb models
    /// and already-owned deck copies stay valid for save compatibility; owned copies
    /// stop executing their effects because Cards/Perfect.cs reads the same latched
    /// snapshot (MasterEnabled), so the change takes effect at the NEXT GAME START.
    /// </summary>
    public static bool EnablePerfect { get; set; } = true;

    /// <summary>
    /// Perfect card content group. Default true. When false, the card type is not
    /// registered into the colorless pool (Cards/Perfect.cs static gate) and the pool
    /// filter also strips it from every CardPoolModel.GetUnlockedCards result as a
    /// backstop, so it is not offered by rewards, shops, transforms or events; newly
    /// created copies also skip the pre-enchantment. Existing deck copies keep their
    /// current card-level behavior. Cannot unregister the already-constructed model
    /// (see class doc).
    /// </summary>
    public static bool EnablePerfectCard { get; set; } = true;

    /// <summary>
    /// Perfect enchantment content group. Default true. The Perfect enchantment only
    /// exists to pre-enchant the Perfect card, so when false the card type is not
    /// registered into the colorless pool and newly created copies skip the
    /// pre-enchantment: a pool offering a Perfect card that would come pre-enchanted
    /// with a disabled enchantment would violate the card's own design contract.
    /// Deserialized copies keep the enchantment stored in their save. Cannot unregister
    /// the already-constructed enchantment model (see class doc).
    /// </summary>
    public static bool EnablePerfectEnchantment { get; set; } = true;

    /// <summary>
    /// Optional AFTP compatibility group (TimeWarpPlayerOwnedPatch). Default true
    /// preserves the pre-toggle behavior. When false, MainFile skips the optional
    /// capability entirely: the patch class is never materialized, no AFTP member is
    /// touched, and the terminal outcome is DisabledByConfig. Has no effect on the
    /// card/pool behavior above.
    /// </summary>
    public static bool EnableAftpCompatibility { get; set; } = true;

    // --- multiplayer identity (r3, 2026-10-03) -----------------------------------
    // These four switches are PROCESS-LEVEL gameplay state: the pool gate, the
    // pre-enchantment gate and the optional AFTP capability all change what can
    // appear in a multiplayer run and when it appears. The engine handshake,
    // however, only carries game version, the loaded-mod list and the ModelDb id
    // hash (PeerVersionInfo.cs:24-43,50-59; HandshakeManager.cs:100-137), and
    // ModelIdSerializationCache.Hash is built from ModelDb.All only, not from this
    // config. Identical mod versions with different switch snapshots therefore
    // still pass the handshake: the engine protocol has no mod-config field and
    // this project has no local handshake extension code. The identity fingerprint
    // below is the mod's own comparable snapshot of those switches; it is logged
    // for diagnosis and exposed for future explicit negotiation, but it is NOT
    // transmitted by the vanilla handshake. Until a safe transport exists, two
    // players must keep all four switches identical; nothing in this process can
    // detect a remote mismatch. Do not claim this fingerprint is negotiated.
    internal const string MpIdentityNotice =
        "Perfect: the four content switches are not part of the engine handshake (version + mod list + ModelDb hash only); " +
        "multiplayer players must keep them identical. Different snapshots are not detected and are not negotiated.";

    private static bool _identityFingerprintLatched;
    private static string _identityFingerprint = "unlatched";

    /// <summary>
    /// Stable textual fingerprint of the four latched switches. Diagnostic only:
    /// see MpIdentityNotice - the engine handshake has no field that can carry it.
    /// </summary>
    internal static string IdentityFingerprint
    {
        get
        {
            if (!_identityFingerprintLatched)
            {
                return "unlatched";
            }
            return _identityFingerprint;
        }
    }

    /// <summary>
    /// True when the fingerprint reflects the latched process snapshot.
    /// </summary>
    internal static bool IdentityFingerprintLatched => _identityFingerprintLatched;
    // --- computed gate helpers (not serialized, not shown in UI) -----------------
    // Single source of truth for every consumer. Fail closed: any future/unknown
    // group returns false rather than silently enabling content.

    /// <summary>Content-group identifiers for the single gate API.</summary>
    internal enum PerfectContentGroup
    {
        Card,
        Enchantment,
        AftpCompatibility,
    }

    // --- process snapshot (F02-rerun, 2026-10-02) --------------------------------
    // Contract: "运行中不得半途改变确定性池或存档身份" plus "配置变化使用下局或
    // 进程重启语义". The pool filter runs on every pool query, so reading the LIVE
    // properties there would let a settings toggle change a deterministic pool
    // mid-run. MainFile therefore latches the four switches ONCE per process,
    // immediately after ModConfigRegistry.Register loaded the cfg file, and every
    // gate consumer reads this snapshot. The settings UI still writes the live
    // properties (and the cfg file) immediately; the new value takes effect at the
    // NEXT GAME START.
    //
    // Fail closed: before the latch runs, every group is disabled. No consumer can
    // observe an unlatched state because the only consumers (pool filter install,
    // optional AFTP install, master check) all run inside MainFile.Initialize after
    // the latch; the default-false state is a guard, not a behavior.
    private static bool _latchedEnablePerfect;
    private static bool _latchedEnablePerfectCard;
    private static bool _latchedEnablePerfectEnchantment;
    private static bool _latchedEnableAftpCompatibility;
    private static bool _snapshotLatched;

    /// <summary>
    /// Freeze the user's switches for this process. Called exactly once from
    /// MainFile.Initialize AFTER ModConfigRegistry.Register (whose constructor loads
    /// the cfg file into the live properties). Idempotent: a second call is ignored,
    /// so no consumer can ever observe a mid-process re-latch.
    /// </summary>
    internal static void LatchProcessSnapshot()
    {
        if (_snapshotLatched)
        {
            return;
        }
        _latchedEnablePerfect = EnablePerfect;
        _latchedEnablePerfectCard = EnablePerfectCard;
        _latchedEnablePerfectEnchantment = EnablePerfectEnchantment;
        _latchedEnableAftpCompatibility = EnableAftpCompatibility;
        _snapshotLatched = true;

        // Diagnostic identity snapshot (r3, 2026-10-03): comparable across two
        // processes, but deliberately NOT part of any wire format. The engine
        // handshake has no mod-config field (see MpIdentityNotice).
        _identityFingerprint =
            $"master={(_latchedEnablePerfect ? 1 : 0)};" +
            $"card={(_latchedEnablePerfectCard ? 1 : 0)};" +
            $"enchantment={(_latchedEnablePerfectEnchantment ? 1 : 0)};" +
            $"aftp={(_latchedEnableAftpCompatibility ? 1 : 0)}";
        _identityFingerprintLatched = true;
    }

    /// <summary>
    /// Latched master switch (false before the snapshot is latched: fail closed).
    /// </summary>
    [ConfigIgnore]
    internal static bool MasterEnabled => _latchedEnablePerfect;

    /// <summary>
    /// Single gate API, reading the PROCESS SNAPSHOT (never the live properties).
    /// Card and Enchantment both additionally require the master switch; the AFTP
    /// group requires the master switch AND its own switch. Unknown groups return
    /// false (fail closed).
    /// </summary>
    internal static bool IsEnabled(PerfectContentGroup group) => group switch
    {
        PerfectContentGroup.Card => _latchedEnablePerfect && _latchedEnablePerfectCard,
        PerfectContentGroup.Enchantment => _latchedEnablePerfect && _latchedEnablePerfectEnchantment,
        PerfectContentGroup.AftpCompatibility => _latchedEnablePerfect && _latchedEnableAftpCompatibility,
        _ => false,
    };
}
