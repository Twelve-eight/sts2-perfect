# DEVLOG.md - sts2-perfect

## Session 1 - 2026-09-06: birth of Perfect

**Goal** (user order): new StS2 mod adding ONE colorless card "Perfect 完美" - Attack, cost 2,
6 dmg + 6 block, +2 dmg per other Attack in deck, +2 block per other Skill in deck, every
Power card in deck triggers on play, pre-enchanted with its own "Perfect" enchantment
(rejecting all others), infinitely upgradable with +2/+2 per level, and a cumulative upgrade
ladder (L1 Innate + draw-top; then 5-slot cycling ladder: debuff / energy+ramp / steal-buff /
gold / kill-transfer->donor-mechanics; debuff + donor slots rotate rosters in later cycles).

### Research (scout reports, all cited engine facts verified)

- **EnchantScout** (agent://EnchantScout): `CardCmd.Enchant` overloads throw on CanEnchant
  failure; ALL gameplay callers pre-filter with CanEnchant; one-enchantment-per-card is the
  engine's own invariant => pre-enchanted card rejects everything else for FREE. Pre-attach
  path: `AfterCreated()` (called by every creation path; deserialization restores from save).
- **UpgradeScout** (agent://ExoticPony): `MaxUpgradeLevel => int.MaxValue` works engine-wide -
  Title auto "+N" (CardModel.cs:119-122), smith/events/relics gate on IsUpgradable (repeatable
  forever), save replays per-level, OnUpgrade is per-level semantics. MP binary serialization
  wraps level modulo 256 (accepted). Zero engine cards use >1 - we are first.
- **CombatScout** (agent://CombatScout): CalculatedVar family (`MakeCalculatedDamage(name,...)`
  - one UNNAMED calc var per card limit => NAMED versions for our two), `PlayerCombatState.AllCards`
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
  (cards.json + enchantments.json - enchantment keys live in the `enchantments` table).
- Core: two named CalculatedVars (PerfectDamage/PerfectBlock) with deck-count bonus lambdas
  (static) + RampBonus IntVar riding both lambdas; unlimited upgrade ladder implemented as a
  cumulative per-level loop `(L-2)%5` slots with `(L-2)/5` cycles; DebuffRoster
  (Poison/Frail/NoBlock/Shrink/Constrict) and DonorRoster (Hegemony/Sunder/KnockoutBlow/
  HandOfGreed/EchoingSlash - each a hand-mirrored mechanic of the named engine card).

### Review (PerfectReview agent, full report in session log; 11 findings, ALL accepted)

- **P1 FIXED**: OnPlay early-exited on `IsOverOrEnding` after the attack - when Perfect killed
  the last enemy, the whole ladder (gold!) was skipped. Removed; slots guard locally
  (engine precedent: kill rewards don't gate on combat end).
- **P2 FIXED**: runtime-injected feature text used `*X*` SimpleLoc syntax (never converted at
  runtime) -> now `[gold]X[/gold]`; features hardcoded English -> bilingual via
  `LocManager.Instance.Language`; `{Features}` glued to base sentence -> leading `\n`;
  `Distinct()` collapsed stacking-slot lines at L8+ -> removed (full per-level lines, capped at
  12 + "...and N more"); out-of-combat preview shows base-only -> documented as accepted
  deviation (matches engine PerfectedStrike).
- **P3 FIXED**: dead `ResetKeywordCache` removed (comment corrected - AddKeyword path must NOT
  clear cache); `ApplyDebuffSlot` switch got `default: throw` (roster extension fails loudly);
  enchantment icon fallback path corrected to engine's real `res://images/enchantments/
  missing_enchantment.png`; fallback `card.png`/`big/card.png` shipped in pck.
- Reviewer also verified as safe: infinite-upgrade serialization, dual CalculatedVar chain,
  AfterCreated enchantment lifecycle, TriggerPowerCards recursion bounds, kill-transfer
  semantics, steal-buff instance apply, Innate keyword cache timing, loc keys, csproj/manifest.
- Note for testers: the dev console `enchant` command is the ONLY caller that doesn't
  pre-filter - enchanting Perfect via console throws InvalidOperationException by design;
  use shop/event enchant screens to verify graceful rejection.

### Verification

- `dotnet build` 0 errors 0 warnings; deployed to game mods dir (dll+pdb+json+pck).
- Smoke run 1 (seed PERF00001, pre-fix build): mod loads (initializer called, pck loaded,
  IntentGraph searched), full 48-floor autoslay run completed to victory with the mod
  installed; the only mod-adjacent error is AutoAnthony's pre-existing "Expected 65 Colorless
  cards, found 77" tolerance failure (Spire1's 8 colorless cards + our 1; AA catches it and
  continues - not ours to fix, noted for ecosystem awareness).
- Smoke run 2 (PERF00002) killed by reboot; final run (PERF00003, post-fix build) loading.
- Not yet observed in-run: the card actually being drafted/played (colorless cards are rare
  in chaos pools; RandomEnemy autoslay needs a shop/colorless-reward hit). Card-level
  behavior verified by code review against engine sources; in-game acquisition remains
  user-verifiable (open question logged in DEVELOP Sec 6).

### Docs

- DEVELOP.md updated: Sec 2.1 out-of-combat deviation, Sec 2.5 mod-256 wraparound wording,
  Sec 2.13 donor roster = 5 entries, Sec 5.3 console-enchant caveat, Sec 6 open questions refresh.

## Session 2 - 2026-09-07: illegal-char scrub + AFTP TimeWarp integration

**Trigger**: relay (agentrouter/glm-5.3) kept cutting with HTTP 500 "sensitive
words detected". Root cause chain (see ../.tmp/devlog-entry32.txt): read of
files containing em dashes (U+2014), arrows (U+2192/U+21D2), section sign
(U+00A7), U+2026 ellipsis, box-drawing chars polluted the session history;
the provider rejects those codepoints.

**Another omp session already deployed** (do not delete):
- Hook: `G:\omp works\.omp\hooks\pre\strip-illegal.ts` (tool_result + context
  layers; KEEP = CJK + CJK punct + accented Latin + Cyrillic + guillemets).
- Scrub/scan utils in `G:\omp works\.tmp\`: scan-text.mjs (hex-only histogram),
  scrub-session.mjs (full map + .bak-illegal), scrub-u2026.mjs, test-strip.mjs.

**Findings (this session)**:
- ALL 7 project files + DEVELOP.md + DEVLOG.md contained illegal chars
  (em dash x60+, arrows x20+, Sec x18+, U+2026, box tree, check marks).
  Scanned with scan-text.mjs; replaced with the same map as scrub-session.mjs
  (em dash -> "-", -> -> "->", Sec -> "Sec ", U+2026 -> "...", >=/!=, [x],
  box tree -> ASCII tree). CJK preserved. Re-scan: ALL CLEAN.
- Localization json (eng/zhs cards+enchantments): already clean (CJK only).
- `.tmp/` reference copies (aftp source, pck_extract, decompiled) keep their
  illegal chars - they are raw reference material, gitignored; protocol: scan
  or read with line ranges only.

**AFTP integration - TimeWarpPlayerOwnedPatch** (user directive: stolen Time
Warp must give +2 Strength to its new owner, the player, not to enemies):
- New `mod/PerfectCode/Patches/TimeWarpPlayerOwnedPatch.cs`: Harmony Prefix on
  TimeWarpPower.AfterCardPlayed; player-owned instances re-implement the
  trigger (countdown increment + threshold check + reset/flash, EndTurn all
  players, Strength to owner via PowerCmd.Apply). Enemy-owned -> original.
- Fixed glm5.3 half-written version: it lacked the countdown threshold check
  (would trigger on EVERY card play) and fire-and-forgot the async trigger;
  now synchronous GetAwaiter().GetResult() (safe: Godot mono has no
  SynchronizationContext).
- `Perfect.csproj`: optional AFTP reference (workshop 3746969593 dll) +
  Publicize + conditional compile of the patch file when AFTP exists.
  Build passes both with and without AFTP dll.
- `MainFile.cs`: PatchAll switched to Assembly.GetExecutingAssembly() (no
  compile-time dependency on a conditional type).
- Build: 0 errors 0 warnings (both conditions); deployed dll at
  G:/steam/steamapps/common/Slay the Spire 2/mods/Perfect/.
