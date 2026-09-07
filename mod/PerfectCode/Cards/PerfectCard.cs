using BaseLib.Abstracts;
using BaseLib.Extensions;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.CardPools;
using Perfect.PerfectCode.Extensions;
/// <summary>
/// Base class for Perfect-mod cards. Carries the official colorless pool tag so concrete cards
/// need no [Pool] attribute of their own (Spire1Card pattern, DEVELOP.md Sec 2.15).
/// </summary>
[Pool(typeof(ColorlessCardPool))]
public abstract class PerfectCard(int cost, CardType type, CardRarity rarity, TargetType target)
    : CustomCardModel(cost, type, rarity, target)
{
    public override string CustomPortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".BigCardImagePath();
    public override string PortraitPath =>
        $"{Id.Entry.RemovePrefix().ToLowerInvariant()}.png".CardImagePath();

    // NOTE on keywords: AddKeyword writes into the (possibly just-materialized) LocalKeywords
    // set directly, so upgrades that add a keyword must NOT clear the keyword cache - the
    // cache re-materializes from CanonicalKeywords, which would drop the added keyword.
}
