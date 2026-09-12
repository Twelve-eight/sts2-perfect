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

        // Per-class Harmony installer (astra-advice item 6, 2026-09-12): the old
        // single PatchAll inside one try/catch meant the FIRST failing patch
        // class aborted every subsequent one - when AFTP is absent the TimeWarp
        // class cannot resolve its target and the pool gate silently died with
        // it, logged only as a blanket "AFTP absent?" line. Each class now
        // installs (or fails) independently and the failure names the class and
        // the capability that is disabled - failures stay where they happened.
        var harmony = new HarmonyLib.Harmony(ModId);
        int patchedClasses = 0;
        foreach (var type in Assembly.GetExecutingAssembly().GetTypes())
        {
            if (type.GetCustomAttributes(typeof(HarmonyLib.HarmonyPatch), false).Length == 0)
            {
                continue;
            }
            try
            {
                harmony.CreateClassProcessor(type).Patch();
                patchedClasses++;
            }
            catch (Exception e)
            {
                Log.Error($"[Perfect] Harmony patch class {type.Name} failed and its capability is DISABLED: {e.Message}");
            }
        }
        Log.Info($"[Perfect] Harmony: {patchedClasses} patch class(es) applied.");

        Log.Info("[Perfect] initialized - one card, perfectly.");
    }
}
