using BaseLib.Config;

namespace Perfect.PerfectCode;

/// <summary>
/// Runtime toggles (Settings -> Mod Settings), AutoAnthonyRelicsConfig pattern.
/// SimpleModConfig auto-generates the page: EnablePerfect becomes a toggle,
/// plus a Restore Defaults button.
/// </summary>
[ConfigHoverTipsByDefault]
internal class PerfectConfig : SimpleModConfig
{
    /// <summary>
    /// Master switch. When false: the Perfect card stops being offered/obtainable
    /// (IsAllowed false keeps it out of colorless reward pools) and already-owned
    /// copies stop executing their effects (OnPlay/TryModifyEnergyCost hooks gate
    /// on it). The card still renders (deck/save integrity) but does nothing.
    /// </summary>
    public static bool EnablePerfect { get; set; } = true;
}
