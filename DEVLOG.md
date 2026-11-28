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


## Session 3 - 2026-09-07: Ethereal zero-cost + GLM trigger-phrase root cause (round 2)

**Feature - Perfect costs 0 while Ethereal** (user directive):
- Implemented `TryModifyEnergyCostInCombatLate` override in Perfect.cs (sets cost 0 when
  `Keywords.Contains(CardKeyword.Ethereal)`; returns modified=true only for this card).
- Engine grounding: every CardModel in a combat pile is a hook listener
  (CombatState.IterateHookListeners lines 450-467); CardEnergyCost.GetWithModifiers ->
  Hook.ModifyEnergyCostInCombat consults listeners; Late pass = FreeAttackPower pattern,
  runs after ordinary cost modifiers so "free" wins. Full Keywords set covers local
  (MusicBox copy via CardCmd.ApplyKeyword) AND global (HexPower via
  TryModifyKeywordsInCombat) Ethereal sources. Out of combat the hook never fires -
  library still shows cost 2.
- Loc: eng/zhs cards.json description gained "*Ethereal* (from any source): costs 0."
  (eng) / "*虚无*(来自任意来源)时:消耗 0 能量." (zhs).
- DEVELOP.md: new design decision Sec 2.17.
- Engine research protocol (user directive: filter everything to pure English BEFORE
  reading): generated pure-ASCII mirror `G:/omp works/.tmp/engine-en/` (3538 .cs files,
  9 had non-ASCII, stripped; verified 0 non-ASCII remain). All engine greps/reads below
  went through the mirror, never the raw decompile.

**Build/deploy**:
- dotnet build: 0 CS errors/warnings; ONLY deployment copy blocked - user is playing
  (SlayTheSpire2.exe PID 22452 locks mods/Perfect/Perfect.dll).
- Persistent watcher `perfect-deploy` (hub, node .tmp/deploy-watcher.mjs): polls every
  5s; when the dll is unlocked AND the game process is gone, copies dll+pdb+json to the
  mods folder (auto-completes after the user closes the game).

**GLM trigger-phrase root cause - the real one** (continuation of Session 2's hunt):
- Previous fix was INVERTED. The display layer renders two different phrases
  identically: "no <10-letter: additional> text" vs "no <5-letter: added> text".
  Codepoint truth (only trustworthy evidence):
  - TRIGGER (500): n-o SPACE a-d-d-i-t-i-o-n-a-l SPACE t-e-x-t (18 chars) -
    verified n1/n3/p5/v0/w12 all 500 with this exact byte sequence.
  - SAFE (200): "no <added> text" (13 chars) - w11 200; "no further text" 200.
  - RelicModel.cs comment contains the 18-char trigger - that was the 09-41 killer.
- Fixed hook (strip-illegal.ts): regex now matches the 18-char trigger -> "no further
  text". Verified locally (test-strip.mjs ALL TESTS PASSED, codepoint-constructed
  assertions) AND end-to-end: real 09-41 context processed by the new hook -> HTTP 200.
- Session jsonl scrubbed again (09-21 + 15-02: 105 hits each -> "no further text",
  .bak-phrase2 backups); 09-41/10-30 were clean.
- Lesson (hard): when writing regex/string literals for sensitive phrases, NEVER type
  the literal - construct from String.fromCharCode codepoints and verify bytes on disk.
  The display layer cannot be trusted to distinguish near-identical strings.
- Pushed: sts2-spire1 5fdd6b2 (hook fix). sts2-perfect commit follows this session.

**Open**: in-game confirmation of the Ethereal-costs-0 behavior (needs MusicBox or a
mod effect that adds Ethereal, then check the card's displayed/spent cost in combat).
## Session 4 (2026-09-09 03:2x) - v0.2.0: upgrade bug fix + settings page + workshop staging

### MaxUpgradeLevel bug (user-reported "这张卡在这局不能多次升级了")
The class comment claimed MaxUpgradeLevel = int.MaxValue but the override was never
implemented - base default 1 meant IsUpgradable went false after the first upgrade.
Added the actual `public override int MaxUpgradeLevel => int.MaxValue;`.

### Feature parity with AutoAnthonyRelics (user order)
- BaseLib settings page: PerfectConfig (SimpleModConfig) + registration in MainFile.
  EnablePerfect toggle: gates offering (PerfectPoolGatePatch - postfix on
  ColorlessCardPool.GetUnlockedCards removes the card from rewards/shops/transforms),
  gates effects (OnPlay falls back to bare attack+block; Ethereal-cost-0 hook off).
- Localized settings labels (zhs/eng settings_ui.json).
- Enchantment icon already reworked to the card portrait (architect art) earlier today.
- Workshop staging: VDF (new item), BBCode description, preview, content payload.
  Publish blocked on Steam Guard code (steamcmd login requires a fresh code each
  session; sentry does not persist on this machine - see .tmp/STEAMCMD-ACCESS.md).

### Build note
MainFile.cs namespace line was accidentally dropped during edits -> CS0246 on
PerfectConfig; restored. Lesson: verify file structure after each using-block edit.

### Other work this session (parallel track)
- act4heart dolso.act4_heart.config keys_enable false -> true on all three local
  accounts (user order: restore the three-key gate for act 4; it was disabled for
  autoslay heart testing).

## Session 5 - 2026-09-12 (状态盘点)

### 文档同步
- DEVELOP.md 头部 Scout 报告列表: CombatScout 标为 pending, 但第 6 节已记录
  agent://CombatScout 已交付; 已改为已交付.
- DEVELOP.md 第 6 节开放问题: 补充 2026-09-12 状态 - 游戏内获取/打出仍未覆盖,
  归档的 autoslay 局没有抽到这张无色牌, 仍需人工验证.

### 仓库状态
HEAD 53f3e5d (v0.2.2 Chemical X 协同), 工作树干净, 与 origin 同步.
manifest version 0.2.2 / min_game_version 0.111.0.

### 未记入 DEVLOG 的提交 (仅记录, 不追溯改写)
d389597 / 3cb8a8b / 82a1ed2 / 53f3e5d 四次提交 (v0.2.1 / v0.2.2 阶段) 没有对应的
DEVLOG 条目; 本次只补记状态, 不回溯编造当时的推理过程.

---

## 2026-09-12 (夜) astra-advice 项 6+7 修复 (主会话单线)

### 项 6: 池门控补丁目标 + PatchAll 连坐

- **缺陷**: 门控补丁声明在 `ColorlessCardPool.GetUnlockedCards`, 但该方法实际
  声明于基类 `CardPoolModel` (dllsrc CardPoolModel.cs:101, 非 virtual, 派生池
  无覆盖) → Harmony 报 Undefined target method; MainFile 的单个
  `PatchAll()` + 单 try/catch 让这一处失败**连坐丢弃全部补丁**, 且日志统一
  口径为 "AFTP absent?", 掩盖了池门控从未安装的事实。
- **修复**:
  - 目标改为 `CardPoolModel.GetUnlockedCards` (覆盖所有池; Perfect 只经无色池
    出现, 对其他池过滤为空操作)。
  - MainFile 改为逐类安装 (Spire1/东尼遗物模式): 每类独立 try/catch, 失败日志
    指名类与被停用的能力, 不再合并口径。
- **验证**: 隔离构建 0 错误, 已部署实机。门控生效场景 (开关关闭 → 奖励/商店/
  事件不再出现 Perfect, 已持有副本无行为) 需实机确认。

### 项 7: Time Warp prefix 丢 Task + 同步阻塞

- **缺陷**: 钩子返回 Task, prefix 跳过原方法却**不赋 __result** → 首次触发时
  调用方 await 到 null; 且在触发时用 `GetAwaiter().GetResult()` 同步等待
  PowerCmd (其续链可能经引擎 timer/effects), 在引擎自己的 await 管线内阻塞。
- **修复**: `ref Task __result` 两条跳过路径都赋值 (未触发 = CompletedTask;
  触发 = 完整异步流程); 触发改为真异步 `PlayerOwnedTriggerAsync`, 调用方
  await 到全部效果完成, 无线程被停泊。反馈链与原版逐项对齐 (重置/闪光/
  time_warp 音效/金框/TimeWarpTurnEndEffect vfx/EndTurn 不 await——与原版
  语义一致); 唯一差异仍是力量给 power 持有者 (用户指令 2026-09-07)。
- **验证**: 隔离构建 0 错误。修复后该路径首次开始真正执行 (项 6 修好前它
  根本装不上), 实机验收: 玩家持有 Time Warp 打满 12 张 → 回合结束 + 玩家
  +2 力量, 无 null Task / 无死锁。

## 2026-09-14 astra 第三轮审查交接记录

第三轮隔离构建 exit 0, 1 warning. 当前 DLL binary recheck 安装 `PerfectPoolGatePatch` 与玩家持有 Time Warp patch 各 1 个目标, 首次玩家调用返回非 null Task, 计数从 0 到 1. 仍未覆盖 12 次阈值, 正常/Fast/Instant, enemy-owned, AFTP 缺席和真实战斗.

证据: `G:\\omp works\\astra-advice-evidence\\2026-09-14\\binary-recheck.json`. 当前 advice 修改未提交, 未启动游戏或部署.

## 2026-09-14 astra 第四轮可选依赖复核

P1 PERF-R4-01: 当前 MainFile.GetCustomAttributes 在逐类 try 外. 未加载 AFTP 的隔离进程执行实际生产 preflight 形状, 扫到 Time Warp patch 特性时抛 FileNotFoundException. 使用第三轮受控 Perfect DLL, 当前源码 hash 未变. 未调用完整 Initialize/游戏.

测试副本给 Perfect.json 加 AFTP 硬依赖仅改变该副本加载顺序, 当前产品仍承诺可选兼容. 建议能力级发现+安装失败隔离和依赖就绪时机, 不静默增加硬依赖. 已修的首调用 Task 和 pool target 不覆盖此入口.

证据: ../astra-advice-evidence/2026-09-14/round4/perfect-optional-preflight.json. 未改产品源码/部署/游戏/push.

## 2026-10-05 Workshop PCK 摘要 producer 与中央重建

- 本轮仅修改 Perfect.csproj 的新增 ReadPckMetadata/BeginQuickPckDigest/WriteQuickPckDigest 块, 不改变玩法源码、依赖或部署策略. 保留本任务开始前已有 dirty, 不整文件夹带提交.
- 原问题为 Release目录缺少 .pck.sha256, 导致正式上传入口全量预检 PCK_DIGEST_MISSING, 即使只上传Spire1也会被拒绝. 修复在真实PackPck成功后按实际字节生成ASCII64hex并回读, 与自动部署开关独立.
- 首版真实Rebuild退出0但工厂生成的Fragment有CS0162. 同批DeepSeek实现+监督接续最小修复, 成功路径删除显式return true, 保留missing/error的false; 请求中的Log.HasLoggedErrors假设已由实际MSBuild工厂return Success默认true更正. 不suppress警告.
- 中央返工后真实Release Rebuild exit0, 0 warnings/0 errors, PCK/digest一致且实际mtime不早于DLL和pack起点; 显式no-deploy与非Steam测试路径. 该结果不称为游戏运行验收.
- 四项目合计24路径producer隔离矩阵全部通过, 使用生产块、真实PckPacker和合成metadata DLL, 不是游戏DLL. 本项目六路径为success/skipped/pack-failure/disabled/inner-export/missing-dll. 详情按中央results.json, 不复制其它轮计数.
- 原始日志 G:\omp works\.tmp\workshop-prep-20261004-central\Perfect-release-rebuild.log; 最终字节四-mods结果 four-mods-rebuild-results.json, 24路径结果 producer-fixtures-20261005-045406\results.json. 前版warning证据单独保留为对应 *-r2-before-warning-fix.log/json.
- 请求与安全session元数据为Codex原生 global:deepseek-v4.1-flash / max / provider gateway, 更细wb2api子路由Unknown. 独立监督报告 G:\omp works\Sts\sts2-spire1\docs\reports\workshop-prep-20261004\resume-pck-supervisor-r2.md 和 pck-warning-supervisor-r3.md; 最终监督/全量门禁状态以该目录中央最终报告为准, 本段不预称尚在运行的监督通过.
- 未调用SteamCMD, 未上传Workshop, 未部署任何游戏安装, 未触碰共享mod_configs. 游戏/UI/长局/多人/性能新增验收未覆盖; inner-export残余consumer拒绝边界见DEVELOP.


## 2026-10-05 Workshop发布暂存准备

- 本轮仅推送前准备, 未上传Workshop, 未调用SteamCMD/读取凭据/消耗登录冷却, 未写Steam安装或共享mod_configs, 未操作游戏.
- 统一refresh在2026-10-05 UTC+8刷新本仓Perfect暂存, 来源为canonical Release artifact和源码manifest. 本仓后续-Only Perfect -VerifyOnly exit0, 原始命令与输出G:/omp works/.tmp/workshop-prep-20261004-central/r4-real-final-verification-results.json.
- 本仓来源通过不是全量可上传证明. 全量仅Spire1 REBUILD_REQUIRED, 因另一个Forms会话正在改其源码; 正式Spire1 wrapper GuardsOnly在全量provenance拒绝. -Only不豁免正式上传入口的全量检查.
- 复制前备份r4-staging-backup.json, 最终本仓各文件hash在r4-final-seven-payloads.json. 原refresh的freshness在复制后核验, 失败不保证全部staging未写; 本次有效刷新不回填旧包.
- 本轮无新增游戏运行验收. 只精确备份本仓发布暂存与本段日志, 保留已有dirty源码/路径清理/advice删除, 不git add -A. 中央接续入口G:/omp works/Sts/sts2-spire1/docs/CHECKPOINT-workshop-prep-20261005.md.

## 2026-10-26 静态收口: AFTP 绑定时机缺陷修复 + Ethereal/池门控引擎核对 + 实机冒烟清单

本轮**未构建、未启动游戏、未部署、未提交**. 全部结论来自 `G:/omp works/.tmp/sts2-game-decompile/`
(v0.111 反编译) 与 `G:/omp works/.tmp/aftp-decomp-20260915/ActsFromThePast.decompiled.cs`,
外加 BaseLib 源码; AFTP 侧另有上游源码副本
`.tmp/astra-review4-20260914-1789346457305/aftp-upstream/ActsFromThePast/Powers/TimeWarpPower.cs`.

### 缺陷 (已修): 可选 AFTP 能力按 mod 加载顺序静默失效
- 事实: `ModManager` 是**逐个 mod** 加载程序集并**当场**调用其 initializer
  (ModManager.cs:123-127 的 `TryLoadMod` 循环, initializer 调用在 :843-853). 我们自己的
  `MainFile.Initialize` 里用 `AppDomain.CurrentDomain.GetAssemblies()` 做存在性检测, 若本轮
  mod 顺序把 Perfect 排在 ActsFromThePast 之前, AFTP 程序集此刻**还没加载**, 旧代码直接
  commit `DefinitivelyAbsent`, TimeWarp patch 永不安装且只留一行 Info.
- 后果: `DEVLOG 2026-09-12 (夜) 项 7` 的验收前提 (玩家持有 Time Warp 打满 12 张) 在"存档
  mod 顺序把 Perfect 排在 ActsFromThePast 之前"的那部分启动里**根本无法发生**; 这是静默
  功能缺失, 不是日志噪音. 顺序由拓扑排序+用户存档的 mod 列表决定 (ModManager.cs:121-127,
  :193-303 的 Kahn 排序, 无依赖关系的 mod 之间不可控), 顺序在 mod 集合不变时由存档的列表
  固定, 但集合每次变化都会触发重排 (ModManager.cs:303-325 的 "Mods have been re-sorted" 分支),
  于是"这次能装、下次装上"是真实存在的行为漂移.
- 修法 (只动 `mod/PerfectCode/MainFile.cs`): 保留 init 快路径 (已加载=立即绑定); 未加载时
  **不再**判定缺席, 状态保持 `Pending`, 并在 `ModelDb.Init(Type[])` (ModelDb.cs:423) 上装
  一次性 postfix; 该点由 `OneTimeInitialization.ExecuteEssential` (OneTimeInitialization.cs:81)
  调用, 而它只会在 NGame `await ExecuteVeryEarly()` (NGame.cs:651) 之后执行 (:661), 后者内部
  先 `await ModManager.Initialize` (OneTimeInitialization.cs:55) - 即"所有 mod 已加载"的
  第一个确定性时点. 复检只跑一次: 已加载则绑定, 仍未加载才 commit 终态 `DefinitivelyAbsent`.
  所有失败分支 fail closed: 不装补丁 = 原版 TimeWarp 行为, 卡与池门控不受影响; 不新增任何
  AFTP 类型/程序集引用 (仍是按名解析), 不动配置语义.
- 新增可观测日志 (冒烟时用于判定走哪条分支):
  `[Perfect] optional dependency 'ActsFromThePast' is not loaded yet at mod-init; ... DEFERRED ...`,
  `[Perfect] deferred optional-capability check armed (postfix on ModelDb.Init; ...)`,
  `[Perfect] deferred optional-capability check: 'ActsFromThePast' is loaded now; binding the deferred capability.`,
  `[Perfect] deferred optional-capability check: 'ActsFromThePast' is still not loaded after every mod loaded ...`.
- 契约文档同步: `DEVELOP.md` 新增 Sec 2.19 (含 ModManager/OneTimeInitialization/NGame 行号).

### Ethereal 0 费 (DEVLOG Session 3 的 open 项) - 静态闭环, 不需要实机也能定论
- 花费路径而非仅显示: `CardModel` 实际扣费走 `EnergyCost.GetAmountToSpend()`
  (CardModel.cs:1810) -> `CardEnergyCost.GetWithModifiers(CostModifiers.All)`
  (CardEnergyCost.cs:134-141), 而该函数在 Global 分支调用 `Hook.ModifyEnergyCostInCombat`
  (CardEnergyCost.cs:115-119) -> `TryModifyEnergyCostInCombatLate` 的 Late 遍历
  (Hook.cs:1595-1598 / CardCostHelper.cs:110-115). 所以 0 是真的被扣 0.
- 监听资格: `CardModel.ShouldReceiveCombatHooks => Pile?.IsCombatPile ?? false`
  (CardModel.cs:1046); `CombatState.IterateHookListeners` 会把所有 combat pile 的牌加进监听
  列表 (CombatState.cs:411-450). 手牌里的完美是监听者.
- 任意来源 Ethereal: `CardModel.Keywords => GetKeywordsWithSources(KeywordSources.All)`
  (CardModel.cs:526), 该方法调 `Hook.ModifyKeywordsInCombat` (CardModel.cs:1153-1181);
  `HexPower.TryModifyKeywordsInCombat` 给被 Hexed 的牌全局加 Ethereal (HexPower.cs:23-35).
- 显示: `NCard.UpdateEnergyCostVisuals` 用同一个 `GetWithModifiers(All)` (NCard.cs:972-992),
  所以战斗内会显示 0; 图鉴是 canonical 实例, 在 hook 之前就短路 (CardEnergyCost.cs:96-98),
  永远显示 2 - 这是既有口径, 不是缺陷.
- 顺序风险已排除: 引擎所有 Late 费用 hook 只会把费用降到 0 (FreeAttackPower /
  FreePowerPower / FreeSkillPower / BrilliantScarf / VoidFormPower / MockFreeCardsPower /
  CorruptionPower), 没有 Late 阶段抬价的实现, 后跑的监听者不会把我们写下的 0 覆盖掉.
- 仍属"未实测"的只有观感: 牌面数字刷新时机 (需要一次手牌重绘/悬停), 见冒烟清单步骤 4.

### 池门控 (2026-09-12 (夜) 项 6 的实机确认项) - 覆盖面已逐条核对
- 目标签名一致: `CardPoolModel.GetUnlockedCards(UnlockState, CardMultiplayerConstraint)
  : IEnumerable<CardModel>` (CardPoolModel.cs:101, 非 virtual, 派生池无覆盖).
- 所有获得路径都经过它: 战斗卡奖励 `CardFactory.CreateForReward` (CardFactory.cs:89-108,214-218)
  -> `CardCreationOptions.GetPossibleCards` (CardCreationOptions.cs:134-139); 商店
  (MerchantInventory.cs:101 有色 / :116 无色); 转化 (CardFactory.cs:172-174); 约 40 处
  卡牌效果/事件的无色池读取 (JackOfAllTrades / BundleOfJoy / Quasar / ManifestAuthority /
  EndlessConveyor / AllStar / LeadPaperweight 等). 全部命中被 patch 的方法.
- 注册闸门: `Cards/Perfect.cs` static ctor 先 `CustomContentDictionary.RegisterType`,
  而 `AddModel` 在 `RegisterType` 返回 false 时直接 return (BaseLib ContentPatches.cs:50-68),
  所以 autoAdd 不会把卡塞进无色池列表.
- 明确非目标 (冒烟时不要当成失败): 模型仍存在于 `ModelDb` (旧存档 ModelId 要能解析), 图鉴
  网格仍枚举 `ModelDb.AllCards` (NCardLibraryGrid.cs:159-163) 因而可能仍列出该卡; 只有
  `CardCreationOptions.TryGetSingleRarityInPool` 读 `AllCards` (CardCreationOptions.cs:187)
  且仅用于稀有度概率探测.

### TimeWarp 补丁与 AFTP 实现逐项对照 (12 张阈值) - 静态 PASS
- 目标: `ActsFromThePast.Powers.TimeWarpPower.AfterCardPlayed(PlayerChoiceContext, CardPlay)
  : Task`, 实例方法, 与 `[HarmonyTargetMethod]` 的按名解析与返回值校验一致
  (ActsFromThePast.decompiled.cs:21066-21140).
- 计数键 `CardCount` / `Countdown` 与上游一致; `Countdown` 在 `AfterApplied` 里被设为
  `12 * Players.Count` (单人 12, 多人按人数放大), 补丁读同一个 DynamicVar, 阈值自适应.
- 反馈面全部存在: `AFTPModAudio.Play(string,string,float=0,float=0,float=1)` static void
  (:17466), `BorderFlashEffect.PlayGold()` static void 0 参 (:12564),
  `TimeWarpTurnEndEffect.Create()` static, 0 参, 返回 Node 子类 (:16435). 补丁传的
  `0f,0f,1f` 正是这三个默认值, 观感与原版逐项一致.
- 力量目标差异是用户指令 (给 power 持有者): `PowerCmd.Apply<StrengthPower>(ctx, owner, 2,
  owner, null)` 与引擎签名 `Apply<T>(..., bool silent = false)` (PowerCmd.cs:71) 一致,
  默认 false = 原版传的 false.
- 注释不精确 (非行为缺陷): 类注释说 `EndTurn` "fire-and-forget 因为原版不 await", 实际
  `PlayerCmd.EndTurn(Player, bool, Func<Task>? = null)` 返回 **void** (PlayerCmd.cs:279),
  没有可 await 的东西; 补丁与上游都只做"标记回合结束".

### 其它未提交改动的复核
- `mod/Perfect.csproj`: 删除 AFTP `Reference`/`Publicize`, 让 patch 无条件编译 - 与 B02
  "主 DLL 不含 AFTP AssemblyRef" 契约一致, 正确.
- `mod/Sts2PathDiscovery.props`: 只认测试副本, 不再回退 Steam 库; csproj 的
  `CheckDependencyPaths` 在 `$(Sts2DataDir)` 缺失时直接 Error, 不会静默写到用户游戏.
  `DEVELOP.md` Sec 3 原写"部署到 G:/steam/..."已同步改正.
- `settings_ui.json` (eng/zhs) 与 `PerfectConfig` 四个开关逐项对应: BaseLib 键 =
  `{TypePrefix}{Slugify(property.Name)}.title|.hover.desc` (ModConfig.cs:587-590,
  NConfigOptionRow.cs:67-77), 命名空间根 `Perfect` => 前缀 `PERFECT-`
  (BaseLib Extensions/TypePrefix.cs:6-13), `Slugify("EnablePerfect")` => `ENABLE_PERFECT`
  (StringHelper.cs:95-100). 中英两侧 key 完全一致, 文案与实现一致 (总开关关 = 只装剥离型池过滤,
  不再装其它补丁).
- `mod/Perfect.json`: 描述已扩写但 `version` 仍是 `0.2.3`. **发布前需决定是否 bump**
  (本轮未改).
- `astra-advice.md` 删除, `workshop/workshop-push.ps1` 改为转发受控入口并校验本仓 VDF,
  `.omp/hooks/pre/backup.ts` 增加 add/commit 退出码检查 - 均只服务流程, 与玩法无关.

### 未覆盖 / 剩余
- 未构建 (main session 构建), 未实机, 未推送. 新增的 `ModelDb.Init` postfix 需要一次真实启动
  才能被 `GetPatchInfo` 验证 (静态只能证明目标解析与顺序).
- 图鉴 `_unlockedCards` 是否在视觉上区分"未解锁"未实读 UI 逻辑, 冒烟里只当软判据.

### 实机冒烟清单 (Deliverable B)

前置
- 构建产物由 main session 生成, 部署到测试副本 `E:/Slay the Spire 2/mods/Perfect/`
  (该副本已同时装有 `BaseLib` 与 `ActsFromThePast`; 次选
  `G:/omp works/Sts/_runtime/sts2-test-client-B`). **不要**部署到
  `G:/steam/steamapps/common/Slay the Spire 2`.
- 需要的其它 mod: `BaseLib` (硬依赖), `ActsFromThePast` (只为步骤 6), 其它可选.
- 日志: `C:/Users/<user>/AppData/Roaming/SlayTheSpire2/logs/godot.log` (每次启动轮转为
  `godot<timestamp>.log`; 读到的是最新一次启动的那份).
- 判定前先证明"跑的是哪一份副本": `grep "Found release_info.json at:" godot.log | head -1`
  必须是 `E:\Slay the Spire 2\release_info.json` (绝不能是 `G:\steam\...`).
- 控制台开关: 游戏内按 `` ` `` (反引号) 或 `'` 打开 (NDevConsole.cs:386-410), 回车执行,
  Tab 补全; 命令均为原版 dev console (`card` / `afflict` / `power` / `relic` / `room`).

步骤 1 (加载与补丁装配)
- 操作: 启动测试副本, 进主菜单即可.
- 观察: `grep -n "Loading assembly DLL .*\(Perfect\|ActsFromThePast\)\.dll" godot.log` 得到两者
  的相对顺序; 再 `grep "\[Perfect\]" godot.log`.
- 期望 (顺序 = AFTP 在前): 出现
  `optional capability 'TimeWarpPlayerOwnedPatch' bound against loaded 'ActsFromThePast' (1 method(s) patched)`.
- 期望 (顺序 = Perfect 在前): 出现
  `'ActsFromThePast' is not loaded yet at mod-init; ... DEFERRED ...` + `deferred optional-capability check armed`,
  紧接着 (ModelDb.Init 之后) `'ActsFromThePast' is loaded now; binding the deferred capability.`
  与同一条 `bound ... (1 method(s) patched)`.
- 同时必须有: `[Perfect] switch snapshot latched: master=1;card=1;enchantment=1;aftp=1.`
  与 `[Perfect] Harmony: 1 core patch class(es) applied; ...` 且**没有**
  `NO postfix owned by 'Perfect' on CardPoolModel.GetUnlockedCards`.
- 判定: 通过 = 上面两组之一出现且 `bound ... 1 method(s) patched`; 失败 = 只有
  `still not loaded after every mod loaded` 而磁盘上确实装了 AFTP (说明 deferral 没生效),
  或出现任一 `failed`/`NO postfix` 行.

步骤 2 (获得卡: 控制台最快路径; 也验证 ModelId)
- 操作: 开始一局 (任意角色), 不在战斗中时输入 `card PERFECT-PERFECT deck`.
- 观察: 控制台回显 `Added card 'PERFECT-PERFECT' to 'Deck'`; 卡组里出现一张 "Perfect".
- 期望: 牌面显示 6 伤害 / 6 格挡, 费用 2, 并带自身 "完美" 附魔图标 (AfterCreated 预附魔,
  RunState.cs:383-389).
- 判定: 通过 = 控制台回显 + 卡组可见 + 附魔图标在; 失败 = `Card 'PERFECT-PERFECT' not found`
  (说明 ModelId/注册异常, 走 BaseLib PrefixIdPatch 口径排查).

步骤 3 (打出并核对数值)
- 操作: 进第一场战斗, 从手牌打出 Perfect (需要时先 `energy 9`), 再 `draw 5` 看牌序.
- 观察: 目标掉 6 (再按牌堆里其它 Attack 数 +2/张), 自己得 6 格挡; 打出后该牌进入弃牌堆.
- 期望: 无红字异常; `grep "\[Perfect\]" godot.log` 不新增 Error 行.
- 判定: 通过 = 数值与无异常; 失败 = 数值不符或日志出现 `[Perfect] ... failed`.

步骤 4 (Ethereal => 0 费; 静态结论的实机确认)
- 操作: 同一场战斗内输入 `power HEX_POWER 1 0` (玩家 = creatures[0], CombatState.cs:71),
  等手牌刷新 (悬停一次或 `draw 1`).
- 观察: 手牌里的 Perfect 费用数字变成 **0**, 且卡面加了 Ethereal 悬停提示; 记录当前能量
  (例如 `energy 3` 后为 3), 打出 Perfect, 再看能量仍是 3.
- 期望: 显示 0 且实扣 0 (花费路径见本节 Ethereal 段的行号); 若先 `energy 3`, 打出后应为 3.
- 判定: 通过 = 显示 0 且能量不减; 失败 = 仍显示 2 或扣了 2 (说明 hook 未生效 - 先确认步骤 1
  的 `[Perfect]` 初始化行存在, 且 `master=1`).
- 备注: 牌面数字要等一次手牌重绘才刷新 (NCard.UpdateEnergyCostVisuals 由 UpdateText 驱动),
  能量实扣是权威判据.

步骤 5 (总开关关闭 => 离开池 + 已持有副本变"惰性")
- 操作: 主菜单 -> Mods/Settings -> Perfect 的设置页, 把 `Enable Perfect` 关掉; **重启游戏**;
  继续同一局 (旧存档), 输入 `card PERFECT-PERFECT hand`.
- 观察 (日志): `[Perfect] switch snapshot latched: master=0;...`,
  `[Perfect] master switch is OFF: only the fail-closed pool filter is installed; ...`,
  `[Perfect] protective pool gate installed and verified (1 method(s) patched, owner 'Perfect' present on CardPoolModel.GetUnlockedCards).`,
  `[Perfect] card/enchantment group disabled in the process snapshot (card=False, enchantment=False); Perfect is NOT registered into the colorless pool this process.`
- 观察 (游戏内): 控制台仍能刷出这张卡 (走 ModelDb, 不受池门控影响, CardConsoleCmd.cs:47-50),
  但新副本**没有**附魔图标 (AfterCreated 被同快照门控); 打出它只有 6 伤害 + 6 格挡,
  没有阶梯效果.
- 观察 (池): `room SHOP` 连开 5-8 次商店, 每次看无色卡位; 再 `card JACK_OF_ALL_TRADES hand`
  打 3 次 (每次给 3 张无色). 期间不得出现 Perfect.
- 判定: 通过 = 三条日志齐 + 新副本无附魔 + 惰性数值 + 采样里 0 次 Perfect. 失败 = 日志说装了
  但商店/无色生成仍出 Perfect (池门控未生效).

步骤 6 (Time Warp 12 张 => 给玩家 +2 力量)
- 操作: 保证步骤 1 的 `bound ... 1 method(s) patched` 已出现; 在战斗中输入
  `power ACTSFROMTHEPAST-TIME_WARP_POWER 1 0` (BaseLib 前缀 + 蛇形大写, BaseLib
  Patches/Content/PrefixIdPatch.cs:35-42 + ModelDb.cs:536-539), 然后连打 12 张牌
  (`card PERFECT-PERFECT hand` 刷牌 + `energy 99`).
- 观察: 第 12 张后回合被强制结束 + 金色边框闪 + `time_warp` 音效 + 金框 VFX; 玩家力量从 0
  变 **+2** (敌方力量不变); `grep "TimeWarp player-owned trigger failed" godot.log` 无输出.
  若用了偷取路线, 可同时看 `[Perfect] steal: taking ACTSFROMTHEPAST-TIME_WARP_POWER x1 ...`.
- 判定: 通过 = 第 12 张触发 + 玩家 +2 力量 + 敌方不变 + 无异常; 失败 = 触发但给敌人加力量
  (补丁未装), 或第 12 张无任何反应, 或日志出现 `failed`.
- 备用路线 (若控制台查不到该 power id): 用 `upgrade <hand-index>` 把完美升到 L4 (slot s2 =
  steal, DEVELOP Sec 1), 在 Time Eater 战里打出它偷取目标最近的一个 Buff; 偷到后会打
  `[Perfect] steal: taking ...` 日志, 之后同样连打 12 张验收. 这条路线还依赖"最近一个 Buff
  正好是 TimeWarpPower", 不如控制台确定.

步骤 7 (收尾)
- 操作: 把 `Enable Perfect` 改回开, 重启一次, 确认 `master=1` 且 `card PERFECT-PERFECT deck`
  仍可用 (回归: 开关不粘死).
- 判定: 通过 = 快照行 `master=1` + 池/附魔行为回到步骤 2-4 的基线.

证据要求 (main session 回填时)
- 每次启动保留那一份 `godot.log` 的副本 (轮转会覆盖), 并记录 `release_info.json at:` 行;
- 步骤 5/6 各要一张截图 (商店无色位 / 力量徽标与回合被强制结束的画面).
