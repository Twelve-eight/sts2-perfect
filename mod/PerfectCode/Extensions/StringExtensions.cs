using Godot;

namespace Perfect.PerfectCode.Extensions;

// Asset-path utilities for the Perfect mod (Spire1 StringExtensions pattern, scoped to our pck).
public static class StringExtensions
{
    public static string CardImagePath(this string path)
    {
        path = Path.Join(MainFile.ResPath, "images", "card_portraits", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Log.Info("Could not find card image path: " + path);
        return Path.Join(MainFile.ResPath, "images", "card_portraits", "card.png");
    }

    public static string BigCardImagePath(this string path)
    {
        path = Path.Join(MainFile.ResPath, "images", "card_portraits", "big", path);
        if (ResourceLoader.Exists(path)) return path;

        MainFile.Log.Info("Could not find big card image path: " + path);
        return Path.Join(MainFile.ResPath, "images", "card_portraits", "big", "card.png");
    }

    public static string EnchantmentImagePath(this string path)
    {
        path = Path.Join(MainFile.ResPath, "images", "enchantments", path);
        if (ResourceLoader.Exists(path)) return path;

        // Engine's real missing-icon path (EnchantmentModel.MissingIconPath - no "packed/" segment).
        return "res://images/enchantments/missing_enchantment.png";
    }
}
