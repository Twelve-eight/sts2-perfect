using BaseLib.Abstracts;
using BaseLib.Extensions;
using MegaCrit.Sts2.Core.Entities.Cards;
using Perfect.PerfectCode.Extensions;
namespace Perfect.PerfectCode.Enchantments;

/// <summary>
/// "Perfect" - the enchantment Perfect carries from the moment it is created.
///
/// The card comes pre-enchanted in AfterCreated() (Cards/Perfect.cs). Because the engine enforces
/// one-enchantment-per-card (EnchantmentModel.CanEnchant rule: existing different-type enchantment
/// => false; all engine enchantments are IsStackable=false), every other enchantment source
/// (SelfHelpBook, RoyalStamp, BeautifulBracelet, WingCharm, ... - all pre-filter with CanEnchant)
/// can never touch it. We do not need to patch anything to "reject" them.
///
/// The enchantment itself is intentionally inert in the numbers pipeline: the card's whole text
/// lives in its own vars/description. This model exists so the card shows a proper enchantment
/// tab with icon + tooltip, serializes across saves, and blocks other enchantments.
/// </summary>
public class PerfectEnchantment : CustomEnchantmentModel
{
    // res://Perfect/images/enchantments/perfect_enchantment.png (falls back to engine missing icon).
    protected override string? CustomIconPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".EnchantmentImagePath();
}
