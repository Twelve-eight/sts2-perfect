using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BaseLib.Abstracts;
using BaseLib.Patches.Content;
using BaseLib.Utils;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Powers;
using Perfect.PerfectCode.Enchantments;

namespace Perfect.PerfectCode.Cards;

/// <summary>
/// "Perfect" (完美) - colorless Attack, cost 2.
///
/// Base: 6 damage + 6 block; every upgrade level adds +2 base damage and +2 base block.
/// Deck scaling (live, all combat piles - PlayerCombatState.AllCards):
///   +2 damage per OTHER Attack, +2 block per OTHER Skill.
///   (Out of combat the engine's CalculatedVar shows base only - same as engine
///   PerfectedStrike in the library; accepted, DEVELOP.md Sec 2.1.)
/// Power synergy: on play, every OTHER Power card in the combat piles has its effect triggered
/// once (clone + free CardCmd.AutoPlay - the engine's own ImitationLearning pattern).
/// Enchantment: pre-enchanted with PerfectEnchantment in AfterCreated => rejects all other
/// enchantments via the engine's one-enchantment CanEnchant rule.
/// Upgrades: unlimited (MaxUpgradeLevel = int.MaxValue; Title auto-appends +N; every engine
/// upgrade entrance gates on IsUpgradable so smith/events/relics keep offering it; MP binary
/// serialization wraps the level modulo 256 - accepted).
///
/// Ladder (DEVELOP.md Sec 1), cumulative - every reached level 2..N fires its feature on each play.
/// Kill rewards resolve even when the attack ends the combat (engine precedent: HandOfGreed /
/// Sunder / KnockoutBlow do not gate on IsOverOrEnding):
///   L1  Innate + on top of draw pile after play.
///   slot s = (L-2)%5, cycle c = (L-2)/5:
///   s0 debuff   - c0: Vulnerable 1 + Weak 1; c>=1: one stack of DebuffRoster[(c-1)%len].
///   s1 vitality - +1 Energy next turn AND +5 dmg/blk growth this combat, per reached s1 level.
///   s2 steal    - remove target's latest Buff, gain it yourself.
///   s3 greed    - +50 gold.
///   s4 finale   - c0: kill => attack transfers to each other enemy; c>=1: DonorRoster mechanic.
/// </summary>
public class Perfect() : PerfectCard(2, CardType.Attack, CardRarity.Uncommon, TargetType.AnyEnemy)
{
    // ---- registration boundary (F07-perfect-closure, 2026-10-02) ---------------------
    // The only reliable pre-pool boundary this file controls. BaseLib's CustomCardModel
    // constructor autoAdds every card type the first time the type is instantiated:
    // CustomContentDictionary.AddModel -> RegisterType -> (if newly added)
    // ModHelper.AddModelToPool. ModelDb.Init (which constructs every AbstractModel
    // subtype) runs AFTER all mod initializers, so this static constructor runs BEFORE
    // the base constructor's autoAdd call and before any pool can be frozen, while the
    // settings file has already been loaded by ModConfigRegistry.Register in MainFile.
    //
    // The base constructor call below happens AFTER this static constructor in CLR
    // order, so adding our own type to RegisteredTypes here makes the autoAdd call in
    // the base constructor a no-op (RegisterType returns false, AddModel returns early):
    // the model is still constructed and its ModelId still resolves (save compatibility),
    // but it is never appended to the ColorlessCardPool registration list, so no pool
    // query can surface it regardless of pool caching or autoAdd timing.
    //
    // GATE CONTRACT: the pre-registration below happens ONLY when a group is off; with
    // all groups on (default) this static constructor intentionally does nothing, so the
    // base constructor's autoAdd performs the normal ColorlessCardPool registration and
    // the default behavior is byte-for-byte the pre-toggle behavior. Fail closed: any
    // unknown or unlatched state makes IsEnabled return false, which blocks the autoAdd
    // instead of enabling it.
    static Perfect()
    {
        bool cardAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Card);
        bool enchantmentAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Enchantment);
        if (!cardAllowed || !enchantmentAllowed)
        {
            // Mark our own type as already registered so the base constructor's
            // CustomContentDictionary.AddModel(GetType()) returns early and never calls
            // ModHelper.AddModelToPool. The model is still constructed by ModelDb.Init
            // (ModelId keeps resolving for old saves) but it is absent from the pool
            // registration list, so it can never be offered - independent of pool cache
            // state and independent of the protective Harmony postfix in MainFile.
            CustomContentDictionary.RegisterType(typeof(Perfect));
            MainFile.Log.Info($"[Perfect] card/enchantment group disabled in the process snapshot (card={cardAllowed}, enchantment={enchantmentAllowed}); Perfect is NOT registered into the colorless pool this process.");
        }
    }

    /// <summary>
    /// FALLBACK POOL RESOLUTION (2026-10-03). The card pool gate deliberately keeps
    /// the canonical Perfect model OUT of every pool registration list while the
    /// card/enchantment group is off (the static ctor above pre-registers the type so
    /// BaseLib autoAdd never appends it), while old saves keep resolving the same
    /// ModelId. The engine's CardModel.Pool getter resolves pool membership by scanning
    /// ModelDb.AllCardPools and THROWS InvalidProgramException when the id is in none of
    /// them (engine-dllsrc MegaCrit.Sts2.Core.Models/CardModel.cs:298-317). Consumers
    /// that read Pool on a copy from an old save (NCard.Model.FrameMaterial, NTinyCard,
    /// portrait paths, CardFactory transform, NCardLibraryGrid sort) would therefore
    /// crash exactly when the group is disabled. Perfect is canonically a colorless
    /// card, so when this process gated it out of pool registration we answer with
    /// ColorlessCardPool directly (same condition as the static ctor, read from the
    /// process snapshot). With every group on, the default path is unchanged: base.Pool
    /// runs exactly as before.
    /// </summary>
    public override CardPoolModel Pool
    {
        get
        {
            bool cardAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Card);
            bool enchantmentAllowed = PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Enchantment);
            if (!cardAllowed || !enchantmentAllowed)
            {
                return ModelDb.CardPool<ColorlessCardPool>();
            }
            return base.Pool;
        }
    }

    /// <summary>
    /// True when this process may inject the Perfect enchantment into newly created
    /// cards (AfterCreated). Reads the PROCESS SNAPSHOT via PerfectConfig.IsEnabled,
    /// never the live property, so a settings change takes effect at the next game
    /// start, matching the pool-registration contract. Master off, card group off, or
    /// enchantment group off all return false (fail closed): with the card group off a
    /// newly created Perfect must not receive card-owned content either.
    /// </summary>
    internal static bool ShouldAutoEnchant() =>
        PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Card)
        && PerfectConfig.IsEnabled(PerfectConfig.PerfectContentGroup.Enchantment);

    // ---- constants ------------------------------------------------------------------
    public const int BaseDamage = 6;
    public const int BaseBlock = 6;
    public const int PerLevelDamage = 2;
    public const int PerLevelBlock = 2;
    public const int PerAttackBonus = 2;
    public const int PerSkillBonus = 2;
    public const int GrowPerPlay = 5;
    public const int GoldAmount = 50;

    /// <summary>Debuff roster for slot 0 in cycles >= 1 (cycle 0 = Vulnerable+Weak, user spec).</summary>
    private static readonly Type[] DebuffRoster =
    [
        typeof(PoisonPower),
        typeof(FrailPower),
        typeof(NoBlockPower),
        typeof(ShrinkPower),
        typeof(ConstrictPower),
    ];

    /// <summary>Donor-mechanic count for slot 4 in cycles >= 1 (cycle 0 = kill-transfer).</summary>
    private const int DonorCount = 5;

    // ---- vars ------------------------------------------------------------------------
    // Two NAMED calculated vars (engine allows only one UNNAMED CalculatedVar per card):
    //   PerfectDamage = PerfectDamageBase + PerfectDamageExtra * (other Attacks) [+ RampBonus]
    //   PerfectBlock  = PerfectBlockBase  + PerfectBlockExtra  * (other Skills)  [+ RampBonus]
    // RampBonus (L3+ growth) rides inside the bonus lambdas so they stay STATIC
    // (non-static lambdas crash during reward-clone re-evaluation - DEVLOG lesson).
    //
    // CALCULATED-VAR CACHING CONTRACT (PERFECT-1, measure-first gate) - read before
    // "optimizing" anything below. The deck-scaling and relic bonuses are DELIBERATE
    // LIVE SCANS re-run on every calculated read (UI refresh, damage/block resolution,
    // reward-clone re-evaluation). docs/project/STS-PERFORMANCE-PLAN-2026-09-15.md (task
    // PERFECT-1) gates any caching behind BOTH of the following; neither was met, so
    // NO cache exists here and none may be added without meeting both:
    //
    //   Gate 1 (measurement): a recorded before/after hot-path gain on the calculated-
    //   var read path. A cache keyed only by card count or frame number is never
    //   acceptable on its own.
    //
    //   Gate 2 (invalidation proof): the key must observe EVERY mutation below, each
    //   of which changes the correct value while leaving the pile COUNT unchanged:
    //     - same-count create/transform swaps (1:1 transforms, reward replacement);
    //     - in-combat CardType changes on an existing card (Attack <-> Skill <-> Power);
    //     - exile / return-to-pile / consume-on-play (membership churn without net
    //       count change);
    //     - owner changes and MP card transfers (a DIFFERENT
    //       PlayerCombatState.AllCards is the correct source afterwards);
    //     - keyword grant/revoke with zero count change (Unplayable flips change
    //       TriggerPowerCards' filter; Ethereal flips change
    //       TryModifyEnergyCostInCombatLate);
    //     - relic gain/loss mid-combat (ChemicalXBonus reads the live relic list).
    //
    //   A safe implementation must hang off a complete combat-state revision counter
    //   that increments on ANY membership/type/keyword/owner/relic mutation; no such
    //   mechanism is verified in this engine revision. Until both gates are met, keep
    //   the live scans exactly as they are.
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        .. CustomCardModel.MakeCalculatedDamage("PerfectDamage", BaseDamage,
            static (card, _) => DeckAttackBonus(card) + ChemicalXBonus(card) + card.DynamicVars["RampBonus"].BaseValue),
        .. CustomCardModel.MakeCalculatedBlock("PerfectBlock", BaseBlock,
            static (card, _) => DeckSkillBonus(card) + ChemicalXBonus(card) + card.DynamicVars["RampBonus"].BaseValue),
        new IntVar("RampBonus", 0),
    ];

    // Live scan - see the calculated-var caching contract above. No count- or
    // frame-keyed cache is valid here (same-count mutations change the result).
    private static decimal DeckAttackBonus(CardModel card)
        => card.Owner?.PlayerCombatState?.AllCards.Count(c => c != card && c.Type == CardType.Attack)
           * PerAttackBonus ?? 0m;

    // Live scan - see the calculated-var caching contract above. No count- or
    // frame-keyed cache is valid here (same-count mutations change the result).
    private static decimal DeckSkillBonus(CardModel card)
        => card.Owner?.PlayerCombatState?.AllCards.Count(c => c != card && c.Type == CardType.Skill)
           * PerSkillBonus ?? 0m;

    /// <summary>
    /// ChemicalX synergy (user directive 2026-09-11): while the owner holds Chemical X,
    /// Perfect's damage AND block each gain the relic's Increase value (default +2).
    /// Chemical X natively only modifies X values (ModifyXValue, gated on CostsX /
    /// HasStarCostX in CardModel.ResolveEnergyXValue/ResolveStarXValue) - Perfect is a
    /// fixed 2-cost card and never passes that gate, so we read the relic's Increase
    /// DynamicVar directly. Out of combat Owner.PlayerCombatState is null and the bonus
    /// reads 0, matching the other deck-synergy bonuses.
    /// Live relic scan - see the calculated-var caching contract above; the relic
    /// list itself changes mid-combat (gain/loss), so caching this read needs the
    /// same invalidation proof as the deck scans.
    /// </summary>
    private static decimal ChemicalXBonus(CardModel card)
    {
        var owner = card.Owner;
        if (owner?.PlayerCombatState == null)
            return 0m;
        var chemicalX = owner.Relics.FirstOrDefault(r => r is MegaCrit.Sts2.Core.Models.Relics.ChemicalX);
        return chemicalX?.DynamicVars["Increase"].BaseValue ?? 0m;
    }

    // ---- keywords -----------------------------------------------------------------------

    /// <summary>
    /// Eternal: the card cannot be removed from the deck by any means (CardModel.IsRemovable
    /// is `!Keywords.Contains(Eternal)`, consumed by shop purge, rest-site removal, events and
    /// transform effects). Perfect is, after all, perfect - it stays with you forever.
    /// (User directive 2026-09-07.)
    public override IEnumerable<CardKeyword> CanonicalKeywords => [CardKeyword.Eternal];

    /// <summary>
    /// Unlimited upgrades (user spec Sec 1). The base default is 1 - without this
    /// override IsUpgradable goes false after the first smith visit, which is exactly
    /// the "can't upgrade twice in one run" bug the user reported 2026-09-08. int.MaxValue
    /// (not a smaller cap) so ladder slots keep cycling; CurrentUpgradeLevel setter also
    /// gates on MaxUpgradeLevel, so this single override unblocks every entrance.
    /// </summary>
    public override int MaxUpgradeLevel => int.MaxValue;

    /// <summary>
    /// Strike AND Defend tags: Perfect counts as both, so effects that upgrade or operate on
    /// all Strikes / all Defends include it (user directive 2026-09-07). Tags are pure metadata
    /// (CardTag.cs: "behavior-less metadata that other models use to look things up") - no
    /// engine code grants automatic behavior from tags, so this only widens lookup results.
    /// Note: most starter-card effects additionally gate on CardRarity.Basic, which we are not,
    /// so PandorasBox/Tezcatara-style transforms still ignore us - matching vanilla colorless
    /// SeekerStrike/UltimateDefend behavior.
    /// </summary>
    protected override HashSet<CardTag> CanonicalTags =>
        [CardTag.Strike, CardTag.Defend];

    /// <summary>
    /// Ethereal synergy (user directive 2026-09-07): while this card has the Ethereal
    /// keyword from ANY source (MusicBox copy, HexPower global grant, mod effects), it
    /// costs 0 energy. Late pass so it resolves after normal cost modifiers
    /// (FreeAttackPower pattern); setting 0 regardless of prior modifiers is the intended
    /// "free" semantics. Reads the full Keywords set (local + global), so both keyword
    /// application routes are covered (KeywordSources / CardModel.Keywords). Out of combat
    /// the hook never runs, so the library still shows the canonical cost.
    /// </summary>
    public override bool TryModifyEnergyCostInCombatLate(CardModel card, decimal originalCost,
        out decimal modifiedCost)
    {
        modifiedCost = originalCost;
        if (card != this || !PerfectConfig.MasterEnabled || !Keywords.Contains(CardKeyword.Ethereal))
        {
            return false;
        }
        modifiedCost = 0m;
        return true;
    }

    protected override void OnUpgrade()
    {
        DynamicVars["PerfectDamageBase"].UpgradeValueBy(PerLevelDamage);
        DynamicVars["PerfectBlockBase"].UpgradeValueBy(PerLevelBlock);

        // L1 adds Innate. AddKeyword writes into the (possibly just-materialized) LocalKeywords
        // set directly - do NOT clear the keyword cache afterwards: re-materialization reads
        // CanonicalKeywords, which does not contain Innate, and would silently drop the keyword.
        if (CurrentUpgradeLevel == 1)
        {
            AddKeyword(CardKeyword.Innate);
        }
    }

    // ---- pre-enchanted -----------------------------------------------------------------

    /// <summary>
    /// Attach our own enchantment at creation. Every creation path calls AfterCreated
    /// (RunState.CreateCard / CreateForNewRun / CombatState.CreateCard / CardFactory rewards &
    /// shop); deserialization restores the enchantment from the save instead, so no
    /// double-apply. From then on the engine's CanEnchant one-enchantment rule rejects every
    /// other enchantment for free.
    /// </summary>
    public override void AfterCreated()
    {
        base.AfterCreated();
        // Content-group gate (F07-perfect-closure): direct-creation paths
        // (RunState.CreateCard / CreateForNewRun / CombatState.CreateCard / CardFactory)
        // call AfterCreated, so this is where a card constructed OUTSIDE pool queries
        // would otherwise still receive the disabled enchantment. The gate reads the
        // PROCESS SNAPSHOT: master off, card group off, or enchantment group off all
        // skip the injection (fail closed). Deserialization does NOT call AfterCreated
        // (CardModel.FromSerializable restores the saved enchantment directly), so old
        // saves keep their enchantment and their ModelId keeps resolving.
        if (Enchantment == null && ShouldAutoEnchant())
        {
            CardCmd.Enchant<PerfectEnchantment>(this, 1m);
        }
    }

    // ---- play ---------------------------------------------------------------------------

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay play)
    {
        if (!PerfectConfig.MasterEnabled)
        {
            // Master toggle off: play only the vanilla-numeric attack/block so an owned
            // copy stays playable-but-inert (never bricked) while the card is disabled.
            await DamageCmd.Attack(DamageVar).FromCard(this, play)
                .Targeting(play.Target!)
                .Execute(choiceContext);
            await CommonActions.CardBlock(this, BlockVar, play);
            return;
        }
        // Core attack + block. Calculated vars carry deck scaling and this-combat ramp.
        await DamageCmd.Attack(DamageVar).FromCard(this, play)
            .Targeting(play.Target!)
            .WithHitFx("vfx/vfx_attack_slash", null, "slash_attack.mp3")
            .Execute(choiceContext);
        await CommonActions.CardBlock(this, BlockVar, play);

        // NOTE: no IsOverOrEnding early-exit after the attack. When the attack kills the last
        // enemy the flag flips during the attack await, but unconditional rewards (gold,
        // next-turn energy, ramp) must still resolve - engine precedents (HandOfGreed / Sunder /
        // KnockoutBlow) pay kill rewards without gating on combat end. Slots that need a living
        // target or further attacks guard locally (IsAlive checks; AttackCommand's own internal
        // IsOverOrEnding checks; PowerCmd.Apply checks IsEnding itself).

        // Power synergy: trigger every OTHER Power card's effect once (free clone + AutoPlay;
        // AutoPlay checks IsOverOrEnding internally per clone).
        await TriggerPowerCards(choiceContext);

        // Ladder - two passes:
        // PASS 1 (steal first): all reached STEAL slots fire before any debuff is applied,
        // so debuffs never consume the target's Artifact stacks before the steal lands
        // (user directive 2026-09-07: e.g. 1 Vulnerable would eat 1 Artifact and the stolen
        // buff would come back one stack short).
        // PASS 2 (everything else, ladder order): debuff / vitality / gold / finale.
        for (int lvl = 2; lvl <= CurrentUpgradeLevel; lvl++)
        {
            if ((lvl - 2) % 5 == 2)
            {
                await StealLatestBuff(choiceContext, play.Target);
            }
        }
        for (int lvl = 2; lvl <= CurrentUpgradeLevel; lvl++)
        {
            int slot = (lvl - 2) % 5;
            int cycle = (lvl - 2) / 5;
            switch (slot)
            {
                case 0:
                    await ApplyDebuffSlot(choiceContext, play.Target!, cycle);
                    break;
                case 1:
                    await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, 1m,
                        Owner.Creature, this);
                    DynamicVars["RampBonus"].BaseValue += GrowPerPlay;
                    break;
                case 2:
                    break; // handled in the steal-first pass above
                case 3:
                    await PlayerCmd.GainGold(GoldAmount, Owner);
                    break;
                case 4:
                    if (cycle == 0)
                    {
                        await KillTransfer(choiceContext, play);
                    }
                    else
                    {
                        await ApplyDonorMechanic(choiceContext, play, (cycle - 1) % DonorCount);
                    }
                    break;
            }
        }
    }

    private CalculatedDamageVar DamageVar =>
        DynamicVars["PerfectDamage"] as CalculatedDamageVar
        ?? throw new InvalidOperationException("Perfect card is missing its PerfectDamage var.");

    private CalculatedBlockVar BlockVar =>
        DynamicVars["PerfectBlock"] as CalculatedBlockVar
        ?? throw new InvalidOperationException("Perfect card is missing its PerfectBlock var.");

    // ---- helpers -------------------------------------------------------------------------

    /// <summary>
    /// Trigger every OTHER Power card in the combat piles: clone + free AutoPlay
    /// (ImitationLearningPower pattern). Power clones vanish after play (result pile None).
    /// Live scan - see the calculated-var caching contract above; Unplayable keyword
    /// grant/revoke changes this filter with zero pile-count change.
    /// </summary>
    private async Task TriggerPowerCards(PlayerChoiceContext choiceContext)
    {
        List<CardModel>? powers = Owner.PlayerCombatState?.AllCards
            .Where(c => c != this
                        && c.Type == CardType.Power
                        && !c.Keywords.Contains(CardKeyword.Unplayable))
            .ToList();
        if (powers == null)
        {
            return;
        }
        foreach (CardModel powerCard in powers)
        {
            if (CombatManager.Instance.IsOverOrEnding)
            {
                return;
            }
            CardModel clone = powerCard.CreateCloneForPlayer(Owner);
            await CardCmd.AutoPlay(choiceContext, clone, null, skipCardPileVisuals: true);
        }
    }

    private async Task ApplyDebuffSlot(PlayerChoiceContext choiceContext, Creature target, int cycle)
    {
        if (target?.IsAlive != true)
        {
            return;
        }
        if (cycle == 0)
        {
            await PowerCmd.Apply<VulnerablePower>(choiceContext, target, 1m, Owner.Creature, this);
            await PowerCmd.Apply<WeakPower>(choiceContext, target, 1m, Owner.Creature, this);
            return;
        }
        // Type-safe dispatch (no reflection: PowerCmd.Apply has multiple 6-param generic
        // overloads; reflection dispatch is ambiguous). Default throws so a future roster
        // extension fails loudly instead of silently no-op-ing.
        switch (DebuffRoster[(cycle - 1) % DebuffRoster.Length].Name)
        {
            case nameof(PoisonPower):
                await PowerCmd.Apply<PoisonPower>(choiceContext, target, 1m, Owner.Creature, this);
                break;
            case nameof(FrailPower):
                await PowerCmd.Apply<FrailPower>(choiceContext, target, 1m, Owner.Creature, this);
                break;
            case nameof(NoBlockPower):
                await PowerCmd.Apply<NoBlockPower>(choiceContext, target, 1m, Owner.Creature, this);
                break;
            case nameof(ShrinkPower):
                await PowerCmd.Apply<ShrinkPower>(choiceContext, target, 1m, Owner.Creature, this);
                break;
            case nameof(ConstrictPower):
                await PowerCmd.Apply<ConstrictPower>(choiceContext, target, 1m, Owner.Creature, this);
                break;
            default:
                throw new InvalidOperationException(
                    $"Perfect DebuffRoster entry {DebuffRoster[(cycle - 1) % DebuffRoster.Length].Name} has no ApplyDebuffSlot case.");
        }
    }

    /// <summary>
    /// Steal: remove the target's most recently applied Buff power and apply the same power
    /// with the same stacks to the player (Misery's clone + instance-Apply pattern; latest =
    /// last entry of Creature.Powers, which is application order).
    /// </summary>
    private async Task StealLatestBuff(PlayerChoiceContext choiceContext, Creature? target)
    {
        if (target?.IsAlive != true)
        {
            MainFile.Log.Info(
                $"[Perfect] steal skipped: target alive={target?.IsAlive}");
            return;
        }
        PowerModel? latestBuff = target.Powers
            .LastOrDefault(p => p.TypeForCurrentAmount == PowerType.Buff);
        if (latestBuff == null)
        {
            MainFile.Log.Info(
                $"[Perfect] steal: no buff on {target.Name} (powers: {string.Join(",", target.Powers.Select(p => p.Id.Entry + ":" + p.TypeForCurrentAmount))})");
            return;
        }
        MainFile.Log.Info(
            $"[Perfect] steal: taking {latestBuff.Id.Entry} x{latestBuff.Amount} from {target.Name}");
        int amount = latestBuff.Amount;
        PowerModel clone = (PowerModel)latestBuff.ClonePreservingMutability();
        await PowerCmd.Remove(latestBuff);
        await PowerCmd.Apply(choiceContext, clone, Owner.Creature, amount, Owner.Creature, this);
    }

    /// <summary>
    /// Kill-transfer: if the target is dead by now (our attack killed it this play), hit every
    /// OTHER living enemy once with the full calculated damage. Single wave, no re-chain.
    /// </summary>
    private async Task KillTransfer(PlayerChoiceContext choiceContext, CardPlay play)
    {
        if (play.Target is not { IsDead: true })
        {
            return;
        }
        await HitOtherEnemies(choiceContext, play, play.Target);
    }

    private async Task HitOtherEnemies(PlayerChoiceContext choiceContext, CardPlay play,
        Creature deadTarget)
    {
        List<Creature>? others = CombatState?.HittableEnemies
            .Where(e => e != deadTarget && e.IsAlive)
            .ToList();
        if (others is not { Count: > 0 })
        {
            return;
        }
        foreach (Creature enemy in others)
        {
            if (CombatManager.Instance.IsOverOrEnding)
            {
                return;
            }
            await DamageCmd.Attack(DamageVar).FromCard(this, play)
                .Targeting(enemy)
                .WithHitFx("vfx/vfx_attack_slash", null, "slash_attack.mp3")
                .Execute(choiceContext);
        }
    }

    /// <summary>
    /// Borrowed mechanics (slot 4, cycle >= 1). Each entry mirrors one engine attack card;
    /// the donor's name is in the case label. All "on kill" checks use the play's target
    /// being dead at execution time (our attack or an earlier slot killed it).
    /// </summary>
    private async Task ApplyDonorMechanic(PlayerChoiceContext choiceContext, CardPlay play, int donor)
    {
        switch (donor)
        {
            case 0: // Hegemony (Regent): next turn +2 Energy.
                await PowerCmd.Apply<EnergyNextTurnPower>(choiceContext, Owner.Creature, 2m,
                    Owner.Creature, this);
                break;
            case 1: // Sunder: on kill, +3 Energy.
                if (play.Target is { IsDead: true })
                {
                    await PlayerCmd.GainEnergy(3, Owner);
                }
                break;
            case 2: // KnockoutBlow: on kill, +5 Stars.
                if (play.Target is { IsDead: true })
                {
                    await PlayerCmd.GainStars(5, Owner);
                }
                break;
            case 3: // HandOfGreed: on kill, +50 gold.
                if (play.Target is { IsDead: true })
                {
                    await PlayerCmd.GainGold(50, Owner);
                }
                break;
            case 4: // EchoingSlash: on kill, hit all other enemies once.
                if (play.Target is { IsDead: true } and { } dead)
                {
                    await HitOtherEnemies(choiceContext, play, dead);
                }
                break;
        }
    }

    // ---- L1: draw-pile-top after play -----------------------------------------------------

    /// <summary>
    /// L1: after playing, go on TOP of the draw pile instead of discard
    /// (ShiningStrike.GetResultLocationForCardPlay pattern - pile redirect, no manual Add).
    /// </summary>
    protected override CardLocation GetResultLocationForCardPlay()
    {
        CardLocation location = base.GetResultLocationForCardPlay();
        if (CurrentUpgradeLevel >= 1 && location.pileType == PileType.Discard)
        {
            location.pileType = PileType.Draw;
            location.position = CardPilePosition.Top;
        }
        return location;
    }

    // ---- description features line ----------------------------------------------------------

    /// <summary>
    /// Inject the earned-features list into the description as {Features}. One loc key serves
    /// every level (engine has no per-level loc variants; Title appends +N by itself).
    /// Text is bilingual (LocManager.Instance.Language) and uses Godot rich-text [gold]
    /// tags directly - SimpleLoc only converts loc-table text at load, never runtime strings.
    /// Stacking slots show their per-play totals (not Distinct-ed single lines), capped at
    /// MaxFeatureLines with an "and N more" summary so infinite levels can't overflow the card.
    /// </summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("Features", DescribeFeatures());
    }

    private const int MaxFeatureLines = 12;

    private string DescribeFeatures()
    {
        bool zhs = LocManager.Instance.Language == "zhs";
        var lines = new List<string>();
        int level = CurrentUpgradeLevel;
        if (level >= 1)
        {
            lines.Add(zhs
                ? "[gold]固有[/gold].打出后置于抽牌堆顶部."
                : "[gold]Innate[/gold]. After playing, place on top of your draw pile.");
        }
        for (int lvl = 2; lvl <= level; lvl++)
        {
            int slot = (lvl - 2) % 5;
            int cycle = (lvl - 2) / 5;
            switch (slot)
            {
                case 0:
                    if (cycle == 0)
                    {
                        lines.Add(zhs
                            ? "施加 1 层[gold]易伤[/gold]和 1 层[gold]虚弱[/gold]."
                            : "Apply 1 [gold]Vulnerable[/gold] and 1 [gold]Weak[/gold].");
                    }
                    else
                    {
                        string debuff = DebuffName(DebuffRoster[(cycle - 1) % DebuffRoster.Length]);
                        lines.Add(zhs
                            ? $"施加 1 层[gold]{debuff}[/gold]."
                            : $"Apply 1 [gold]{debuff}[/gold].");
                    }
                    break;
                case 1:
                    lines.Add(zhs
                        ? "下回合获得 1 点能量.本场战斗每次打出:伤害与格挡 +5."
                        : "Next turn, gain 1 Energy. Each play this combat: +5 damage and +5 Block.");
                    break;
                case 2:
                    lines.Add(zhs
                        ? "移除目标的最近一个增益,转由你获得."
                        : "Remove the target's latest Buff and gain it yourself.");
                    break;
                case 3:
                    lines.Add(zhs ? "获得 50 金币." : "Gain 50 gold.");
                    break;
                case 4:
                    if (cycle == 0)
                    {
                        lines.Add(zhs
                            ? "斩杀时,攻击传递至其余每个敌人."
                            : "On kill, the attack transfers to each other enemy.");
                    }
                    else
                    {
                        lines.Add(donor(cycle) switch
                        {
                            0 => zhs
                                ? "借用[gold]霸权[/gold]:下回合获得 2 点能量."
                                : "Borrowed [gold]Hegemony[/gold]: next turn, gain 2 Energy.",
                            1 => zhs
                                ? "借用[gold]裂地[/gold]:斩杀时获得 3 点能量."
                                : "Borrowed [gold]Sunder[/gold]: on kill, gain 3 Energy.",
                            2 => zhs
                                ? "借用[gold]击倒之拳[/gold]:斩杀时获得 5 颗星."
                                : "Borrowed [gold]Knockout Blow[/gold]: on kill, gain 5 Stars.",
                            3 => zhs
                                ? "借用[gold]贪婪之手[/gold]:斩杀时获得 50 金币."
                                : "Borrowed [gold]Hand of Greed[/gold]: on kill, gain 50 gold.",
                            4 => zhs
                                ? "借用[gold]回响斩[/gold]:斩杀时攻击其余所有敌人."
                                : "Borrowed [gold]Echoing Slash[/gold]: on kill, hit all other enemies.",
                            _ => "",
                        });
                    }
                    break;
            }
        }

        if (lines.Count == 0)
        {
            return "";
        }

        // Cap displayed lines; the ladder keeps stacking past MaxFeatureLines.
        List<string> shown = lines;
        if (lines.Count > MaxFeatureLines)
        {
            shown = lines.Take(MaxFeatureLines).ToList();
            int rest = lines.Count - MaxFeatureLines;
            shown.Add(zhs ? $"......以及另外 {rest} 条特性." : $"...and {rest} more features.");
        }
        // Leading newline separates the feature list from the base description sentence.
        return "\n" + string.Join("\n", shown);
    }

    private static string DebuffName(Type t)
    {
        bool zhs = LocManager.Instance.Language == "zhs";
        return t.Name switch
        {
            nameof(PoisonPower) => zhs ? "中毒" : "Poison",
            nameof(FrailPower) => zhs ? "脆弱" : "Frail",
            nameof(NoBlockPower) => zhs ? "无法格挡" : "No Block",
            nameof(ShrinkPower) => zhs ? "缩小" : "Shrink",
            nameof(ConstrictPower) => zhs ? "紧缚" : "Constrict",
            _ => t.Name.Replace("Power", ""),
        };
    }

    private int donor(int cycle) => (cycle - 1) % DonorCount;
}
