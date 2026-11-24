# DEVELOP.md - sts2-perfect (Slay the Spire 2 mod: the card "Perfect 完美")

> Authoritative design + contracts. Chronological log -> `DEVLOG.md`. Shared conventions -> `../AGENTS.md`.
> Engine facts cited from `../sts2-spire1/research/engine-dllsrc/` (decompiled StS2 v0.111.x) and
> BaseLib v3.4.5 source `../sts2-spire1/research/BaseLib-StS2/`. Scout reports: UpgradeScout
> (agent://ExoticPony), EnchantScout (agent://EnchantScout), CombatScout (agent://CombatScout).

## 0. One-liner

Adds ONE colorless card: **Perfect (完美)** - Attack, cost 2, 6 damage + 6 block, infinitely
upgradable, carries its own enchantment (and therefore can never be enchanted by anything else).

## 1. Card spec (user requirements, verbatim semantics)

| Field | Value |
|---|---|
| Name | Perfect / 完美 |
| Type | Attack, colorless pool, TargetType.AnyEnemy |
| Cost | 2 |
| Base | 6 damage, 6 block |
| Enchantment | Comes into play pre-enchanted with its own `Perfect` enchantment => rejects ALL other enchantments |
| Scaling | +2 damage per OTHER Attack card in deck; +2 block per OTHER Skill card in deck; each Power card in deck -> its effect triggers immediately when Perfect is played |
| Upgrades | Unlimited. Each level: +2 base damage AND +2 base block |

### Upgrade ladder (level -> granted feature, all cumulative)

| Lv | Feature |
|---|
| +1 | Innate. After playing, place on top of the draw pile. |
| +2 | Apply 1 Vulnerable + 1 Weak to the target. |
| +3 | On play: gain 1 Energy next turn. Each play this combat: +5 damage and +5 block (permanent within combat). |
| +4 | On play: remove the target's most-recent Buff power and apply it to the player. |
| +5 | On play: gain 50 gold. |
| +6 | On kill: the attack transfers to each other living enemy (one hit each, no re-chain). |
| +7.. | Cycle repeats over slots 2-6. Slot 2 in later cycles applies a DIFFERENT debuff (cycling roster). Slot 6 in later cycles (cycle >= 2) instead grants a borrowed attack mechanic from another game card (fixed ordered roster, cycling when exhausted). Slot 3/4/5 repeat as-is. |

Slot math (level L >= 2): `slot = (L - 2) % 5` (0=debuff, 1=energy+grow, 2=steal, 3=gold,
4=transfer/donor), `cycle = (L - 2) / 5`.
- Debuff slot, cycle 0: Vulnerable 1 + Weak 1. Cycle c >= 1: roster D[(c-1) % D.Count] (1 stack).
- Transfer slot, cycle 0: kill-transfer. Cycle c >= 1: donor mechanic M[(c-1) % M.Count].
- **Cumulative semantics**: every reached level 2..N fires its slot on EACH play (L8 = two
  energy+ramp stacks, L10 = 100 gold per play, ...). Slots 1/2/3 stack per cycle; slot 0/4
  add a new roster entry per cycle. (User wording "随后重复+2~+6的循环" read as cumulative.)

## 2. Design decisions (interpretation + engine grounding)

1. **"Deck" for scaling = all combat piles.** Count OTHER cards (reference != this instance) with
   matching `CardType` across all combat piles (PlayerCombatState.AllCards = hand+draw+discard+
   exhaust+play). **Accepted deviation (review F6): out-of-combat previews show base only** -
   the engine's CalculatedVar forces multiplier=0 outside combat, same as the engine's own
   PerfectedStrike in the library. In-combat display and damage are fully live.
2. **Scaling is a bonus, not base.** Two NAMED calculated vars (PerfectDamage/PerfectBlock)
   with deck-count bonus lambdas (static - required) and RampBonus riding both; base grows via
   `OnUpgrade` -> `UpgradeValueBy(2m)` per level (per-level semantics, UpgradeScout Sec 1/Sec 6).
   Resolved session 1 (CombatScout Q1): MakeCalculatedDamage/Block with custom names.
3. **Power triggering**: on play, for each OTHER Power card present in the player's combat piles,
   trigger its effect once via clone + free `CardCmd.AutoPlay` (ImitationLearningPower pattern,
   CombatScout Q2 - resolved). Clones vanish after play (result pile None).
4. **Pre-enchanted**: `AfterCreated()` override -> `CardCmd.Enchant<PerfectEnchantment>(this, 1m)`
   (EnchantScout Sec 3.5; RunState.CreateCard / CreateForNewRun / CombatState.CreateCard all call
   AfterCreated; deserialization restores enchantment from save so no double-apply). Rejection of
   all other enchantments is FREE: base `CanEnchant` rule 4 (one-enchantment-per-card) +
   every engine caller pre-filters with CanEnchant (EnchantScout Sec 4). Zero patching needed.
   Do NOT ever call `CardCmd.ClearEnchantment` on it. (Dev-console `enchant` is the only
   unpre-filtered caller and throws by design - see Sec 5.3.)
5. **Infinite upgrades**: `MaxUpgradeLevel => int.MaxValue` (UpgradeScout Sec 1: Title auto "+N",
   smith/events/relics/reward-roll all gate on IsUpgradable => repeatable; save replays per-level;
   MP binary serialization wraps the level modulo 256 - documented, accepted; JSON singleplayer
   unlimited).
6. **OnUpgrade is per-level**: only the flat +2/+2 and (at L1) keyword add happen there. All other
   ladder features are play-time behavior in the cumulative per-level loop.
7. **Keyword cache pit - RESOLVED (review F7)**: AddKeyword writes into the materialized
   LocalKeywords set directly; do NOT clear the cache after adding (re-materialization reads
   CanonicalKeywords and would drop the keyword).
8. **L3 combat growth**: RampBonus IntVar rides both calculated-var lambdas; +5 per reached
   slot-1 level per play, on the combat clone (natural reset at combat end). Per reached
   slot-1 level +1 Energy next turn via `PowerCmd.Apply<EnergyNextTurnPower>`.
9. **L1 draw-pile-top**: `GetResultLocationForCardPlay()` override redirecting Discard->Draw/Top
   (ShiningStrike precedent - resolved session 1).
10. **L4 steal**: remove target's most-recent Buff (`Creature.Powers.LastOrDefault`, application
    order), clone + instance `PowerCmd.Apply` to the player (Misery pattern - resolved).
11. **L6 transfer**: when the play's target is dead after our attack, hit every OTHER living
    enemy once with the full calculated damage (single wave, no re-chain; bounded - resolved).
12. **Debuff roster (slot 0, cycles >= 1)**: Poison, Frail, NoBlock, Shrink, Constrict - all
    verified engine debuffs applicable to enemies. Fixed order, cycling.
13. **Donor roster (slot 4, cycles >= 1)**: 5 entries - Hegemony (next turn +2 Energy, the user's
    Regent example), Sunder (kill +3 Energy), KnockoutBlow (kill +5 Stars), HandOfGreed
    (kill +50 gold), EchoingSlash (kill -> hit all others). Fixed order, cycling (5, not ~10 -
    trimmed for v0.1; extension = add cases + DonorCount).
14. **Loc**: single `PERFECT-PERFECT.title/.description` key (no upgrade variants exist in this
    engine - Title getter appends +N itself; UpgradeScout Sec 7). Multi-level feature list rendered
    through a `Features` string var injected via `AddExtraArgsToDescription` override (virtual,
    CardModel.cs:1545), so one loc key serves all levels. Enchantment loc:
    `PERFECT-PERFECT_ENCHANTMENT.title/.description` (+ extraCardText) in table `enchantments`.
15. **Pool & rarity**: `[Pool(typeof(ColorlessCardPool))]` (official colorless pool; shop
    Uncommon/Rare slot x1.15 price; DingyRug/event consumers - UpgradeScout Sec 5). Rarity Uncommon.
16. **IDs**: namespace root `Perfect` => prefix `PERFECT-`. Card class `Perfect` -> `PERFECT-PERFECT`.
    Enchantment class `PerfectEnchantment` -> `PERFECT-PERFECT_ENCHANTMENT`.

17. **Ethereal zero-cost (user directive 2026-09-07)**: `TryModifyEnergyCostInCombatLate`
    override on the card itself - while `Keywords.Contains(CardKeyword.Ethereal)` (any
    source: MusicBox copy, HexPower global grant, other mod effects), the card costs 0.
    Engine grounding: cards in any combat pile are hook listeners
    (`CombatState.IterateHookListeners` adds every CardModel, `CardEnergyCost.GetWithModifiers`
    consults `Hook.ModifyEnergyCostInCombat` -> Late pass = FreeAttackPower pattern). Late
    pass chosen so "free" wins over ordinary cost reducers. Reads the full `Keywords` set
    (local + global via `KeywordSources.All`), so every Ethereal application route is
    covered. Out of combat the hook never fires - library/collection still shows cost 2.
    Static closure 2026-10-26 (engine v0.111 decompile, all citations re-read):
    - Reachability: `AbstractModel.TryModifyEnergyCostInCombatLate` (AbstractModel.cs:2049);
      the Late pass iterates `state.IterateHookListeners()` (CardCostHelper.cs:110-115) and
      `Hook.ModifyEnergyCostInCombat` does the same (Hook.cs:1595-1598).
    - Listener membership: `CardModel.ShouldReceiveCombatHooks => Pile?.IsCombatPile ?? false`
      (CardModel.cs:1046); `CombatState.IterateHookListeners` adds every pile's cards
      (CombatState.cs:411-450). A card in hand is therefore a listener.
    - SPEND path (not just display): `CardModel` spends
      `EnergyCost.GetAmountToSpend()` -> `GetWithModifiers(All)` (CardModel.cs:1810,
      CardEnergyCost.cs:134-141), and `GetWithModifiers` applies the Global hook pass
      (CardEnergyCost.cs:115-119). So the 0 really is charged.
    - DISPLAY: `NCard.UpdateEnergyCostVisuals` renders the same `GetWithModifiers(All)`
      value (NCard.cs:972-992), so an in-combat Ethereal card shows 0; canonical/library
      instances short-circuit before hooks (CardEnergyCost.cs:96-98), which is why the
      card library keeps showing 2.
    - Global keyword source: `CardModel.Keywords => GetKeywordsWithSources(KeywordSources.All)`
      (CardModel.cs:526) and that method calls `Hook.ModifyKeywordsInCombat`
      (CardModel.cs:1153-1181); `HexPower.TryModifyKeywordsInCombat` (HexPower.cs:23-35)
      grants Ethereal to Hexed cards, so the any-source claim is engine-real.
    - Ordering: every engine Late cost hook only lowers the cost to 0 (FreeAttackPower,
      FreePowerPower, FreeSkillPower, BrilliantScarf, VoidFormPower, MockFreeCardsPower,
      CorruptionPower). No Late hook raises it, so a later listener cannot undo our 0.
18. **Content switches are a process snapshot, and the pool gate covers every obtainment
    path** (F07/F02, code in the working tree 2026-10-26 review):
    - Latched once in `MainFile.Initialize` after `ModConfigRegistry.Register`
      (`PerfectConfig.LatchProcessSnapshot`); changes apply at the next game start.
    - Registration gate: `Cards/Perfect.cs` static ctor calls
      `CustomContentDictionary.RegisterType(typeof(Perfect))` before the base constructor
      runs, and `CustomContentDictionary.AddModel` early-returns when
      `RegisterType` returns false (BaseLib ContentPatches.cs:50-68), so BaseLib autoAdd
      never appends the card to the colorless pool list.
    - Runtime backstop: postfix on `CardPoolModel.GetUnlockedCards(UnlockState,
      CardMultiplayerConstraint) : IEnumerable<CardModel>` (CardPoolModel.cs:101; no derived
      override). Callers re-derived 2026-10-26: combat rewards via
      `CardCreationOptions.GetPossibleCards` (CardCreationOptions.cs:134-139) used by
      `CardFactory.CreateForReward` (CardFactory.cs:89-108,214-218), shops
      (MerchantInventory.cs:101 colored, :116 colorless), transforms
      (CardFactory.cs:172-174), and ~40 card-generated / event colorless reads
      (JackOfAllTrades, BundleOfJoy, Quasar, ManifestAuthority, Laughing..., EndlessConveyor,
      AllStar, LeadPaperweight, ...). All of them read the gated method.
    - Non-goals (documented, not bugs): the model still exists in `ModelDb` (old saves keep
      resolving their `PERFECT-PERFECT` ModelId), the card LIBRARY still lists it, and
      `CardCreationOptions.TryGetSingleRarityInPool` reads `AllCards`
      (CardCreationOptions.cs:187) for a rarity-odds probe only - it filters nothing.
19. **Optional AFTP capability binds after ALL mods are loaded** (fix 2026-10-26):
    `ModManager` loads AND initializes mods one at a time in its dependency-sorted order
    (`TryLoadMod` loop ModManager.cs:123-127, initializer call :843-853), so at our own
    initializer a mod that loads later is simply not in the AppDomain. Treating that as
    "AFTP absent" silently disabled the Time Warp patch for every saved mod order that put
    Perfect before ActsFromThePast. Contract now: presence test at init -> bind immediately
    if loaded; otherwise keep `Pending` and arm ONE postfix on
    `ModelDb.Init(Type[])` (ModelDb.cs:423), which `OneTimeInitialization.ExecuteEssential`
    calls (OneTimeInitialization.cs:81) only after NGame awaited `ExecuteVeryEarly`
    (NGame.cs:651 then :661) and that method called `ModManager.Initialize`
    (OneTimeInitialization.cs:55). The deferred check binds or commits the terminal
    `DefinitivelyAbsent` exactly once. Fail closed in every failure branch: nothing patched
    means vanilla TimeWarp behavior stays in force.

## 3. Contracts

- Toolchain identical to sts2-spire1: .NET 9 SDK, Godot.NET.Sdk/4.5.1, BaseLib 3.4.5 NuGet,
  Publicizer, PckPacker; NuGet cache on G (`NuGet.config`).
- Deploy target (`Sts2PathDiscovery.props`, updated 2026-10-26): `$(Sts2TestPath)` first, then
  `E:/Slay the Spire 2`, then `G:/omp works/Sts/_runtime/sts2-test-client-B`; the props no longer
  fall back to a Steam library and the csproj errors out when `$(Sts2DataDir)` is missing, so a
  misconfigured machine fails the build instead of writing into the user's game. Copies go to
  `$(ModsPath)Perfect/` = `<test copy>/mods/Perfect/`. Only an explicit `/p:Sts2Path=...`
  may name another install.
- One dependency: BaseLib. `affects_gameplay: true`.
- Effects via commands only (`CommonActions`/`*Cmd`), never direct state mutation.
- Localization eng + zhs for every content class (STS001 analyzer).
- No writes to C:. Language hygiene per AGENTS Sec 5.
- Workers write code only; main session builds centrally.

## 4. Repo layout

```
G:/omp works/Sts/sts2-perfect/
|-- DEVELOP.md  DEVLOG.md  NuGet.config
|-- mod/
|   |-- Perfect.csproj  Perfect.json  Directory.Build.props  Sts2PathDiscovery.props
|   |-- project.godot  export_presets.cfg
|   |-- PerfectCode/  MainFile.cs  Cards/Perfect.cs  Enchantments/PerfectEnchantment.cs  Patches/
|   `-- Perfect/  images/card_portraits/{perfect,big/perfect}.png  localization/{eng,zhs}/*.json
`-- .tmp/ (scratch, gitignored)
```

## 5. Verification

1. `dotnet build` 0 errors (in mod/), artifacts deployed to mods dir. [x] (session 1)
2. Static gates: STS001 loc completeness (analyzer), own text-hygiene check. [x]
3. Smoke: `--autoslay` runs with the mod installed - mod loads (initializer, pck,
   IntentGraph), character select, full runs complete with no Perfect-originated errors
   (session 1: PERF00001 full run; PERF00003 post-fix load+run; SpineClickInteractor errors
   belong to Mesugaki, damagemeter upload errors to Skada, colorless-count to AutoAnthony).
   NOTE: dev-console `enchant` on Perfect throws InvalidOperationException by engine design
   (only unpre-filtered caller) - verify rejection via shop/event enchant screens instead.
   In-game acquisition/draft of the card itself not yet observed (colorless rarity in chaos
   pools) - card-level behavior verified by reviewer against engine sources; user in-game
   confirmation remains open.
   2026-10-26 static closure (no game launched): Ethereal-0, pool-gate path coverage and the
   AFTP binding timing were re-derived from the v0.111 decompile - see Sec 2.17-2.19 and the
   2026-10-26 DEVLOG entry, which carries the exact live smoke checklist (console commands,
   log greps, pass/fail). The console route replaces the old "wait for a colorless roll":
   `card PERFECT-PERFECT [deck|hand]` (CardConsoleCmd.cs:44-70, ModelDb.AllCards lookup, not
   pool-gated) and `afflict`/`power HEX_POWER` for the Ethereal grant.
4. Reviewer subagent pass before final integration. [x] (PerfectReview, 11 findings, all fixed
   - see DEVLOG.)

## 6. Open questions

- [ ] In-game acquisition + play of the card (draft/shop hit in a normal or autoslay run) -
      user-verifiable; all mechanics code-reviewed against engine sources.
      Status 2026-09-12: still not covered. The autoslay harness never picked the card up in
      the archived runs (it is a colorless pool card and the smoke seeds did not roll it), so
      the last mile remains a manual check.
      Status 2026-10-26: the FAST route no longer needs a colorless roll - the engine dev
      console is created unconditionally (NGame.cs:652) and toggles on `, ', *, ^ or Shift+8
      (NDevConsole.cs:386-410). `card PERFECT-PERFECT deck` acquires it in a run, and
      `card PERFECT-PERFECT hand` spawns it mid-combat through CombatState.CreateCard ->
      AfterCreated (CombatState.cs:176-181), i.e. WITH the pre-attached enchantment.
      Exact steps + log greps: DEVLOG 2026-10-26 smoke checklist.
- [x] Research questions resolved session 1 (see DEVLOG Sec Research; scout reports at
      agent://EnchantScout, agent://ExoticPony, agent://CombatScout).
- [x] AddKeyword at upgrade: safe - writes into materialized LocalKeywords directly; do NOT
      clear the keyword cache after (re-materialization reads CanonicalKeywords and drops
      the added keyword).
- [x] Card-level result-pile override exists: `GetResultLocationForCardPlay()` (ShiningStrike
      precedent) - used for L1 draw-pile-top.

## 2026-10-05 Workshop quick PCK 来源契约

- 本项目的 PackPck producer独立于 CopyToModsFolderOnBuild, no-deploy Release build也必须生成相邻 .pck.sha256. Begin记录真实Utc起点并作废旧摘要, Write只接受实际pack退出0且非skip; 缺失/空包/PCK早于pack或DLL/摘要回读不一致均中止. 不手工补摘要或伪造mtime.
- disabled或inner-export不运行producer, 不重标旧包. 现有包target对显式inner-export仍可能重写PCK, 该调用在此项目没有当前调用方; 可能留下旧摘要不匹配, consumer必须fail-closed拒绝. 不是已经验证的inner游戏导出路径.
- 本机Roslyn工厂Fragment的自动尾部为return Success, Success默认true. 新增ReadPckMetadata成功路径不显式return true, missing/exception保留false, 不通过suppress隐藏CS0162.
- 中央构建显式 CopyToModsFolderOnBuild=false 和 Sts2Path=E:\Slay the Spire 2; 不部署游戏, 所有cache/TEMP在G:. 构建/来源门禁不等于本mod新增游戏/UI/多人验收.
- 全量发布契约和监督入口: G:\omp works\Sts\sts2-spire1\docs\WORKSHOP-PREPARATION-CONTRACT-20261005.md 与 G:\omp works\Sts\sts2-spire1\docs\reports\workshop-prep-20261004. 正式全量VerifyOnly/GuardsOnly另记最终原始输出, 本段不预称它们通过.
