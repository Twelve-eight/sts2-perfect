using System.Reflection;
using BaseLib.Config;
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
        // Settings -> Mod Settings page (BaseLib auto-UI).
        ModConfigRegistry.Register(ModId, new PerfectConfig());
        // BaseLib SimpleLoc: enables !D!/!B!/*word* token conversion for our cards.json at load.
        SimpleLoc.EnableSimpleLoc(ModId);
        // Register C# scripts referenced by scenes shipped in the .pck (none yet, but cheap + future-proof).
        Godot.Bridge.ScriptManagerBridge.LookupScriptsInAssembly(Assembly.GetExecutingAssembly());

        // Targeted Harmony patches, applied per-type with try/catch - never PatchAll
        // (one bad patch silently strips the rest). Missing AFTP just skips this one.
        try
        {
            var harmony = new HarmonyLib.Harmony(ModId);
            harmony.PatchAll(Assembly.GetExecutingAssembly());
            // ^ PatchAll here only ever sees our own [HarmonyPatch] classes because this IS
            // our assembly; AFTP/other assemblies' patches are not touched.
            Log.Info("[Perfect] TimeWarp player-owned patch applied.");
        }
        catch (Exception e)
        {
            Log.Error($"[Perfect] Harmony patch failed (AFTP absent?): {e.Message}");
        }

        Log.Info("[Perfect] initialized - one card, perfectly.");
    }
}
