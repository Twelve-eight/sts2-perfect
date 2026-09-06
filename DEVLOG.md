# DEVLOG.md — sts2-perfect

## Session 1 — 2026-09-06: birth of Perfect

**Goal** (user order): new StS2 mod adding ONE colorless card "Perfect 完美" — Attack, cost 2,
6 dmg + 6 block, +2 dmg per other Attack in deck, +2 block per other Skill in deck, every
Power card in deck triggers on play, pre-enchanted with its own "Perfect" enchantment
(rejecting all others), infinitely upgradable with +2/+2 per level, and a cumulative upgrade
ladder (L1 Innate + draw-top; then 5-slot cycling ladder: debuff / energy+ramp / steal-buff /
gold / kill-transfer→donor-mechanics; debuff + donor slots rotate rosters in later cycles).

### Research (scout reports, all cited engine facts verified)

- **EnchantScout** (agent://EnchantScout): `CardCmd.Enchant` overloads throw on CanEnchant
  failure; ALL gameplay callers pre-filter with CanEnchant; one-enchantment-per-card is the
  engine's own invariant ⇒ pre-enchanted card rejects everything else for FREE. Pre-attach
  path: `AfterCreated()` (called by every creation path; deserialization restores from save).
- **UpgradeScout** (agent://ExoticPony): `MaxUpgradeLevel => int.MaxValue` works engine-wide —
  Title auto "+N" (CardModel.cs:119-122), smith/events/relics gate on IsUpgradable (repeatable
  forever), save replays per-level, OnUpgrade is per-level semantics. MP binary serialization
  wraps level modulo 256 (accepted). Zero engine cards use >1 — we are first.
- **CombatScout** (agent://CombatScout): CalculatedVar family (`MakeCalculatedDamage(name,...)`
  — one UNNAMED calc var per card limit ⇒ NAMED versions for our two), `PlayerCombatState.AllCards`
  (5-pile union), power-trigger = clone + `CardCmd.AutoPlay` (ImitationLearning pattern),
  PowerCmd apply/remove/instance-Apply (Misery clone pattern for steal), `EnergyNextTurnPower`
  precedent (10 engine callers), `PlayerCmd.GainGold` in combat (HandOfGreed), draw-pile-top =
  `GetResultLocationForCardPlay` redirect (ShiningStrike), kill detection =
  `DamageResult.WasTargetKilled` + IsDead timing, per-combat counter = DynamicVar (Rampage
  pattern; static-lambda requirement).

### Implementation

- Scaffold copied from sts2-spire1 (csproj/props/NuGet/pck toolchain), single dependency
  BaseLib 3.4.5, `affects_gameplay: true`.
- `PerfectCard` base + `Perfect` card + `PerfectEnchantment` + loc eng/zhs
  (cards.json + enchantments.json — enchantment keys live in the `enchantments` table).
- Core: two named CalculatedVars (PerfectDamage/PerfectBlock) with deck-count bonus lambdas
  (static) + RampBonus IntVar riding both lambdas; unlimited upgrade ladder implemented as a
  cumulative per-level loop `(L-2)%5` slots with `(L-2)/5` cycles; DebuffRoster
  (Poison/Frail/NoBlock/Shrink/Constrict) and DonorRoster (Hegemony/Sunder/KnockoutBlow/
  HandOfGreed/EchoingSlash — each a hand-mirrored mechanic of the named engine card).

### Review (PerfectReview agent, full report in session log; 11 findings, ALL accepted)

- **P1 FIXED**: OnPlay early-exited on `IsOverOrEnding` after the attack — when Perfect killed
  the last enemy, the whole ladder (gold!) was skipped. Removed; slots guard locally
  (engine precedent: kill rewards don't gate on combat end).
- **P2 FIXED**: runtime-injected feature text used `*X*` SimpleLoc syntax (never converted at
  runtime) → now `[gold]X[/gold]`; features hardcoded English → bilingual via
  `LocManager.Instance.Language`; `{Features}` glued to base sentence → leading `\n`;
  `Distinct()` collapsed stacking-slot lines at L8+ → removed (full per-level lines, capped at
  12 + "...and N more"); out-of-combat preview shows base-only → documented as accepted
  deviation (matches engine PerfectedStrike).
- **P3 FIXED**: dead `ResetKeywordCache` removed (comment corrected — AddKeyword path must NOT
  clear cache); `ApplyDebuffSlot` switch got `default: throw` (roster extension fails loudly);
  enchantment icon fallback path corrected to engine's real `res://images/enchantments/
  missing_enchantment.png`; fallback `card.png`/`big/card.png` shipped in pck.
- Reviewer also verified as safe: infinite-upgrade serialization, dual CalculatedVar chain,
  AfterCreated enchantment lifecycle, TriggerPowerCards recursion bounds, kill-transfer
  semantics, steal-buff instance apply, Innate keyword cache timing, loc keys, csproj/manifest.
- Note for testers: the dev console `enchant` command is the ONLY caller that doesn't
  pre-filter — enchanting Perfect via console throws InvalidOperationException by design;
  use shop/event enchant screens to verify graceful rejection.

### Verification

- `dotnet build` 0 errors 0 warnings; deployed to game mods dir (dll+pdb+json+pck).
- Smoke run 1 (seed PERF00001, pre-fix build): mod loads (initializer called, pck loaded,
  IntentGraph searched), full 48-floor autoslay run completed to victory with the mod
  installed; the only mod-adjacent error is AutoAnthony's pre-existing "Expected 65 Colorless
  cards, found 77" tolerance failure (Spire1's 8 colorless cards + our 1; AA catches it and
  continues — not ours to fix, noted for ecosystem awareness).
- Smoke run 2 (PERF00002) killed by reboot; final run (PERF00003, post-fix build) loading.
- Not yet observed in-run: the card actually being drafted/played (colorless cards are rare
  in chaos pools; RandomEnemy autoslay needs a shop/colorless-reward hit). Card-level
  behavior verified by code review against engine sources; in-game acquisition remains
  user-verifiable (open question logged in DEVELOP §6).

### Docs

- DEVELOP.md updated: §2.1 out-of-combat deviation, §2.5 mod-256 wraparound wording,
  §2.13 donor roster = 5 entries, §5.3 console-enchant caveat, §6 open questions refresh.
