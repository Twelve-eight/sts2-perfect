## 第四轮复审 (2026-09-14): 可选依赖发现仍在异常边界外

### P1 PERF-R4-01: AFTP 缺席/后加载仍中断整个扫描

`REPRO_ISOLATED`. 当前产品源码未变, 继续绑定第三轮受控 Perfect build. 在未加载 AFTP 的独立 CLR 进程执行生产相同的 `GetTypes -> GetCustomAttributes(HarmonyPatch,false)` preflight, 扫过 PerfectPoolGatePatch 后, 可选 Time Warp patch 特性解析抛 `FileNotFoundException: ActsFromThePast`.

位置: `mod/PerfectCode/MainFile.cs:36-44`. 属性解析在每类 try 外, 因此第三轮 "逐类失败已隔离" 只覆盖 Patch, 没覆盖发现阶段. 本轮只运行 preflight, 没执行 Initialize/ScriptManagerBridge/游戏; 独立报告也记录测试副本曾靠添加 AFTP manifest 硬依赖改变加载顺序, 当前产品 manifest 仍仅依赖 BaseLib.

建议维持可选设计: 依赖就绪后解析对应目标, 发现和安装全程置于能力级失败边界, AFTP 缺席不影响基础卡/池门控. 不通过把可选包改成硬依赖隐藏问题, 除非用户明确改变产品契约. 验收 AFTP 缺席/先加载/后加载三种环境和基础卡可用性.

证据: [perfect-optional-preflight.json](../astra-advice-evidence/2026-09-14/round4/perfect-optional-preflight.json). 12-card threshold 和完整战斗仍未运行. 以下第三轮局部成功不等于入口所有阶段安全.

## 第三轮复审 (2026-09-14)

当前隔离构建 exit 0, 1 warning/0 error. 当前 DLL 回归夹具证明 `PerfectPoolGatePatch` 和玩家持有 Time Warp 目标各安装 1 个方法, 首次玩家调用返回非 null Task, 计数从 0 到 1; 证据 `../astra-advice-evidence/2026-09-14/binary-recheck.json`. 这关闭上一轮两个局部隔离缺陷, 不等于 12 次出牌阈值或真实战斗闭合.

仍未运行 12 次出牌, 正常/Fast/Instant, 敌方持有, AFTP 缺席和开关切换. 构建警告位于 `Time Warp-player Owned Patch.cs:87`, 也未在真实 CardPlay 上验证.

# Astra advice - Perfect

日期: 2026-09-12. 主会话单线评估. PT3 明确记载用户已实测且觉得效果良好; 尊重这条实际观察, 不把旧 DEVELOP 的 "从未打出" 当当前状态. 本轮问题集中在配置池门控/可选 Time Warp 补丁, 不等于说这张卡所有机制都坏了.

副本构建 exit 0, 1 nullable 警告, 0 错误. 使用当前构建 DLL, 当前引擎/AFTP DLL, 实际运行 Harmony ClassProcessor 和已安装 prefix 的目标函数. 未启动游戏.

## P1 PERF-1: 池门控补丁目标未定义, PatchAll 连带中止

位置: `PerfectCode/Patches/PerfectPoolGatePatch.cs:23`; `PerfectCode/MainFile.cs:27-39`.

GetUnlockedCards 实际声明在 CardPoolModel, 不是 ColorlessCardPool. 当前 Harmony 按特性解析该类得到 null target.

REPRO: 对当前 PerfectPoolGatePatch 调 CreateClassProcessor(type).Patch():

`Undefined target method for patch method ..PerfectPoolGatePatch::Postfix`.

Time Warp 补丁单独安装能成功, 所以这里不能归咎于 AFTP absent. 既有真实游戏日志 godot.log:538 同样是 Patching exception in method null, 而 AFTP 在 :466-472 已加载.

MainFile 注释说 per-type try/catch, 实际仍是一个 try 包 PatchAll; 一个类失败会跳过后续类. 当前类型顺序导致玩家可能根本没获得 Time Warp 修复, 但初始化末尾仍打印 initialized.

建议:

1. 定位实际 MethodInfo 到 CardPoolModel.GetUnlockedCards 的明确签名.
2. 明确门控范围: 仅 ColorlessCardPool 则加 __instance 守卫; 若要 Perfect 被外部池借用时也禁用, 明确为按卡 ID/类型过滤所有池. 不因继承自动扩大作用范围.
3. 逐类安装/失败隔离, 为每个能力报成功或停用. 成功日志必须来自真实挂载结果.
4. 不只修本条后立刻部署: PERF-2 是被本条掩盖的潜伏故障.

验收: 真实 Harmony patch info 非空且归属正确; Enabled=false 后正常奖励/商店/变形候选不包含 Perfect; 已持有卡仍可玩; AFTP 有/无各测; 一个可选补丁失效不阻止其他补丁.

## P1 PERF-2: 玩家持有 Time Warp 返回 null Task, 阈值还有同步等待风险

目标文件是 `PerfectCode/Patches/*PlayerOwnedPatch.cs`, 类名为 AFTP Time Warp 的玩家持有补丁. 由于本机工具输出会改写部分标识符, 按文件 glob/符号定位, 不照抄显示出的空格版文件名创建新文件.

位置: prefix :32-50, PlayerOwnedTrigger :53-72.

REPRO: 用真实构建 patch 手动挂到实际 AFTP.AfterCardPlayed, 构造 owner 是玩家, CardCount=0/Countdown=12 的最小模型. 第一次调用计数变成 1, 返回 null Task.

原因: prefix 返回 false 跳过原方法, 却没有 `ref Task __result` 赋值. 引擎 Hook.AfterCardPlayed 会 await 每个 model 的返回值. 因而下一步 await null 会失败. 此 probe 没有调用游戏/UI, 但直接覆盖了真实函数返回契约.

阈值支路另有 SOURCE 证据: `.GetAwaiter().GetResult()` 等待 PowerCmd.Apply<StrengthPower>. PowerCmd 在可见战斗力量上 await Cmd.CustomScaledWait; Cmd 使用 Godot SceneTreeTimer, 不是后台 Task.Delay. 把游戏执行线程阻塞住可能使等待无法完成. 注释 "没有 SynchronizationContext 所以安全" 不成立: 无论 continuation 去哪, timer 都需要场景主循环推进. 本轮没有实际冻结游戏, 不把静态链当实机死锁复现.

建议将全部 prefix 路径设为可等待 Task: 未触发用 CompletedTask; 触发返回完整 async 流程, 异步发 Strength/结束回合, 顺序遵从已经明确的产品规则. 所有 effect awaits 不得 fire-and-forget, 不用同步阻塞来避免 async.

验收: 第 1-11 次返回可等待结果且只计数; 第 12 次计数重置/发力量/结束回合完整等待; enemy-owned 完全保留原方法; 正常/Fast/Instant 模式均无卡死; 带其他 AfterPowerAmountChanged 钩子也不串线.

## P2 PERF-3: Enabled=false 的实际行为与 "inert" 注释不一致

位置: Perfect.cs:78-93,198-208,459-465.

关闭后 OnPlay 仍用带 deck scaling/RampBonus/ChemicalX 的 DamageVar/BlockVar, 而非注释所说 vanilla-numeric. 升级后的置于抽牌堆顶也没有 EnablePerfect 守卫. 永恒/初始牌标签/自身附魔是结构性质, 不能说关闭后所有效果惰性.

建议先定语义: 如果只是停止获得, 文档说明已持有卡保持完整行为, 不要半禁用; 如果要求已有卡只按固定数值可用, 每个覆盖入口一致实现. 别在一个 OnPlay if 中伪造总开关.

验收: 从已持有 +3/+6 卡切换关闭, 检查伤害/格挡/成长/抽牌堆去向/费用/获得池. 不用 "开关属性变 false" 证明用户行为改变.

## P2 PERF-4: 契约不能以无限升级掩盖边界

已有设计允许无限升级, MP 序列化 level 8-bit wrap 的偏差在旧文档已接受; 这是风险记录, 不是本轮擅自要求加 255 上限.

建议长期独立处理协议上的完整升级级别, 不以 UI 显示 +N 证明对端相同. 对循环效果计数使用公式或有界结构, 不为每次出牌无上限遍历/拼接历史描述. 修改之前先验证当前真实协议及用户对兼容性的取舍.

对杀死目标转移/借用击杀奖励, 当前代码是检查效果执行时 target.IsDead, 不是原攻击 DamageResult.WasTargetKilled. 两者在复活, 其他钩子击杀时不同. 是否改变先回到用户规则, 不随意把一般攻击卡的语义套上来.

## 保留正确的部分

- 每实例 CalculatedDamage/Block + RampBonus; 不得静态缓存 DynamicVar.
- Power clone 自动打出后, 引擎 Type==Power 的结果位置就是 None, 不需要凭猜测多写 remove.
- StealLatestBuff 用 ClonePreservingMutability 后, 引擎 PowerModel.AfterCloned 会清 owner. 不要误报为必然无法移动 owner, 也不要手动清更多字段破坏 power 状态.
- 先 steal 后 debuff 的顺序是已有用户规则, 不为了重构改回按等级自然执行.
- UI/基本玩法用户确认与可选补丁故障可以同时为真. 修复时精确限制说法.

## 接手顺序和交付

1. PERF-1 与 PERF-2 同批修, 用本轮 probe 场景证明挂载和 Task 返回.
2. 明确 PERF-3 的 Enabled 语义后迁移所有入口.
3. 真实 Perfect 持有 Time Warp 在正常速度下至少跨 12 次出牌, 多人自己/队友持有各测.
4. 更新 DEVELOP/DEVLOG 当前摘要, 保留用户实测事实, 不继续把已确定的 Harmony failure 放进 "噪声不再报告".

证据: `probe-results.json` 的 perfect-patch-targets/perfect-await-result; `historical-startup-evidence.txt`; `build-results.json`. 所有建议未在本轮部署或发布.

## 附录: 把挂载成功与钩子执行正确分成两道门

通用流程见 [总建议附录](../astra-advice.md). 本卡正常玩法已有用户正面观察, 不能因此推广成所有可选钩子已验证, 也不能因可选钩子有错否定那条观察.

1. 先确认实际 MethodInfo/declaring type/签名, 再确认 Harmony patch info, 最后调用目标. 三者缺一, 都可能出现 "实现写了但用户永远走不到".
2. 对返回 Task 的 prefix 逐返回路径检查. 未达到阈值时同样必须返回可等待结果; "没有要做的效果" 不等于可以返回 null. Postfix/包装器则必须把原 Task 的完成义务保留下来.
3. 对同步等待追到完成者. 即使没有 SynchronizationContext, SceneTreeTimer 仍需要场景树推进; 不能从线程池可以运行推导主循环可以被堵住.
4. 修入口失败后列出刚刚变得可达的函数. 本项目是先前池补丁安装失败可能挡住 Time Warp, 修好前门必须再测后门, 不能仅看到初始化不报错就发布.
5. 开关的名字不是语义. 从获得池, 费用, OnPlay, 结果牌堆, 关键词五个消费者分别检查, 让 "关闭" 的产品定义一致, 不靠一个 if 宣称全卡 inert.

最短复验: 真正按特性挂载全部补丁 -> player-owned 第一次出牌可 await -> 阈值前/阈值/重置后的下一次 -> 正常速度与 Instant 对照 -> enemy-owned 不变. 最后才恢复完整游戏场景, 记录哪条用户体验已被重新覆盖.
