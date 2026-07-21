# Operation / FSM 联调日志规范

> **用途**：Agent 与开发改 Operation FSM / Sync / 启停时 **默认遵守**，无需用户每次提醒。  
> **总规则**：[`开发约束_联调排查靠Log.md`](开发约束_联调排查靠Log.md) + `.cursor/rules/debug-by-log-only.mdc`  
> **本域规则**：`.cursor/rules/operation-logging.mdc`（alwaysApply）

---

## 一、原则

1. **遵守全仓库总规则**：联调排查靠 log，禁止让人盯 MachineIO / 喷嘴 / 界面 / 听泵声（见总约束文档）。
2. **易错点与关键节点必须打 log**（发令、到位、门禁失败、超时、Abort、试跑出口）。
3. **禁止 Continue 轮询刷屏**：轴 Poll / 水检等待等未完成路径，**不要每 tick Info**。
   - **例外**：等待类允许 **≥5s** 间隔诊断快照（DI/阀 DO 等），不算刷屏。
4. **前缀统一**，便于 grep：
   - `[OperationFsm]` — 状态机工艺步
   - `[SyncMotion]` / `[SyncInverter]` / `[SyncVacuum]` 等 — Sync 层
   - `[OperationAbort]` — 停止/硬收
   - `[预分配]` — 测高1 预分配（已有约定）
5. **FailChain / Abort**：Error 消息必须含 **步骤名 + 关键数值**（目标位、速度、超时 ms、阀名、DI/DO 快照）。
6. **成功关键步**：一条 Info 即可（含目标/实际或耗时；水路等待成功须带快照）。

---

## 二、必须打 log 的场景（清单）

| 场景 | 级别 | 最少内容 |
|------|------|----------|
| FSM/CarChain 启动模式 | Info | LoadingOnly / StopAfter1stMeasure / StopAfterSafety / StopAfterEscape / 整链 |
| 子态发令（开阀、移轴、主轴、连续转） | Info | 名称 + 目标/转速/方向 |
| 发令失败 / 超时 / 门禁拒绝 | Error | 步骤名 + 原因 + 关键量 |
| 预分配成功/失败 | Info/Error | T0、TouchZ、RapidZ、SafetyZ；失败原因 |
| Rapid 速度 ×250 | Info | recipe 值与实际 setSpeed |
| StopAfter* / 试跑出口 | Info | 停链原因与下一动作（Goto UnLoading / 结束） |
| **Abort 全过程** | Info/Error | 入口 reason；StopAuto；急停；关阀；测高安全序（四探针缩回→OMM 等待位→关 OMMDoor）；Wheel/Dress 回等待；保真空说明；完成 |
| Abort 单步失败 | Error | 不中断后续尽力而为 |
| FSM 自然结束监视 | Info | 回 Idle 或因 Abort 跳过 |
| **水路等待（DI50）** | Info/Error | 见第三节 |
| **建真空（SyncVacuum）** | Info/Error | 见第六节 |

---

## 三、总清洗水 DI50（禁止人眼盯）

| 项 | 约定 |
|----|------|
| 点位 | `DI.GeneralCleaningWaterDetection` / DI50 / X32 |
| 软件极性 | `Value=false` → 软件解读=有水；`Value=true` → 软件解读=无水（约定，非现场真理） |
| 肉眼喷水 | **≠** DI50 有水；定性只看 log |

**必打节点**（`SkipWaterPath` 跳过时不打）：开始等水、≥5s 间隔、成功、超时 Fail。

**等有水前须已开三清洗阀**（不含吸盘浸润）：转台 / 面 / 主轴；主控另计（Origin 同开，2nd/3rd 测高结束已开回）。

**快照最少字段**（单行）：

```text
DI50 Value=… 软件解读=有水|无水 等待目标=有水|无水 判定=!Value|Value
MainControl DO=… Turntable DO=… Surface DO=… Spindle DO=…
```

| 步骤 | 等待目标 | 判定式 |
|------|----------|--------|
| Origin 等水流量 | 有水 | `!Value` |
| Measure 等水停 | 无水 | `Value` |
| Dress 回位关修刀阀后等水停 | 修刀支路无水 | `DressingToolCleaningFlowAlarm.Value`（非 DI50） |
| 2nd/3rd 恢复加工冷却等水 | 有水 | `!Value` |

Dress 回位**不关**整机主控（`MainControlValve_Sol` 保持开）；`恢复加工冷却` 仍用 DI50 判总清洗水。

**读 log 定性（不靠人眼）**：

- 超时且 `软件解读=无水`、转台/面/主轴 DO 多为 True → 传感器/支路问题（阀已开但 DI 未到）
- 超时且某清洗阀 DO=False → 阀未开（常见：恢复冷却漏开转台）
- 连续多条「开始等水」+ 超时 → `FsmReturnCode.Error` **可能未真正停 AutoTaskLoop**（重入；停链修复另案）

---

## 四、Abort / 停止（实现约定）

- UI「停止」与硬件停止按钮走 **同一** `AbortOperationAsync`。
- 顺序：**先 `StopAuto`**（停 AutoTaskLoop）→ 再硬收；禁止只急停不 StopAuto。
- **不破真空**（防掉片）；关水路/主控；**四探针缩回到位** → **OMM 回等待位** → **关 OMMDoor**（探针或 OMM 未到位则 **禁止关门**，打 `测高安全序门禁失败，跳过关门`）；Wheel/Dress → 等待位；内门不抬。
- **grep 验证**：`[OperationAbort]`；通过时须见 `四探针已缩回` → `OMM 已到等待位` → `关 OMMDoor`（时间序）。
- 启动 FSM 后 **禁止** 在同一 `ButtonCommand` 里 `while(IsRunning)` 死等（否则停止点不进去）。

---

## 五、Agent 改代码时的检查

改完 Operation 相关 diff 自问：

- [ ] 新发令/新门禁/新试跑出口有 Info 或 Error？
- [ ] Continue 路径有没有误加每 tick Info？（等待 ≥5s 快照除外）
- [ ] Fail/Abort 能否凭一行 log 定位步骤？
- [ ] 水路等待/超时能否只凭 log 区分「DI 无水」vs「阀未开」？
- [ ] 建真空超时能否只凭 log 区分「OUT 已运行 / 反馈仍停」vs「报警门禁」？

未打齐则补齐后再交。

---

## 六、建真空 SyncVacuum（禁止人眼盯泵）

| 项 | 约定 |
|----|------|
| 卡死阶段 | 多为 `WaitPumpRunning`：OUT 已运行、RunningStatus DI 仍停 |
| 极性 | 启停 OUT `false`=运行命令；RunningStatus DI `false`=运行反馈 |
| 表压 DI | `false`=有真空（与面板灯联动一致） |
| 必打节点 | 启泵前门禁、Pulse 后、每 5s 等待快照、**超时 Fail 全量快照 + raw 一行** |
| grep | `[SyncVacuum]`、`等待运行反馈`、`启动超时`、`建真空报警门禁`、`进入阶段` |

**读 log 定性（不靠人眼）**：

- 快照长期 `命令运行 反馈停` → DI 接线/极性/泵未真转
- `建真空报警门禁失败` + 过载/泵冷水/温异/漏水 raw → 对应报警 DI 不 OK
- 从未出现 `关闭压力表` / `步骤2` → 未过启泵门禁，卡在 WaitPumpRunning
- 出现 `步骤4=开真空主控阀` 后卡死 → 查表压 DI 与主控阀状态

**超时 Fail 单行最少字段**（`OperationSyncVacuum`）：

```text
真空泵N启动超时 elapsed=…ms OUT=… RunningDI=… 过载=… 泵冷水=… 温异=… 漏水=…
```
