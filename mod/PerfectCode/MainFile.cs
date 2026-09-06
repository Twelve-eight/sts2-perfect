using System.Reflection;
using BaseLib.Patches.Localization;
using Godot;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;

namespace Perfect.PerfectCode;

[ModInitializer(nameof(Initialize))]
public partial class MainFile : Node
{
    public const string ModId = "Perfect"; // res://Perfect and id prefix PERFECT-
    public const string ResPath = $"res://{ModId}";

    public static MegaCrit.Sts2.Core.Logging.Logger Log { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        // BaseLib SimpleLoc: enables !D!/!B!/*word* token conversion for our cards.json at load.
        SimpleLoc.EnableSimpleLoc(ModId);
        // Register C# scripts referenced by scenes shipped in the .pck (none yet, but cheap + future-proof).
        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());

        // No Harmony patches of our own in v0.1: pre-enchanted rejection is guaranteed by the
        // engine's own CanEnchant one-enchantment rule (see DEVELOP.md §2.4). If a patch becomes
        // necessary later, apply per-type with try/catch the way Spire1.MainFile does — never
        // PatchAll (one bad patch silently strips the rest).
        Log.Info("[Perfect] initialized — one card, perfectly.");
    }
}
