# Agent 接手：Escape 空跑联调（2026-07-13）

> **分支**：`AGS1260_20260708`  
> **对话记录**：`docs/agent-transcripts/2e914680-05c9-49d5-b2ac-41b167575dbb.jsonl`  
> **运行 log**：`docs/2026-07-13.log`（当日全量 Shell 运行日志）  
> **代码提交**：`3a69513` feat: Escape 空跑联调、泵态诊断与预分配阶段计划展示

---

## 一、今日对话主题（按时间）

| 时段 | 主题 | 结论 |
|------|------|------|
| 08:57 | 1st SparkOut 后未进 2nd Measure，水阀/主轴未关 | 根因：R2+ 测高前未停主轴、未关加工清洗阀；已补 FSM 逻辑 |
| 09:05~09:24 | R2+ 是否重跑 Origin vs 仅恢复阀/主轴 | 采用「恢复加工环境」而非整段重跑 Origin |
| 09:42~09:48 | 预分配 UI：各阶段预估用时 + 红色进度箭头 | 已实现 `StagePlans` / `FsmStagePlanRowViewModel` |
| 09:48 | 三路真空是否同时开泵水阀 | 软件建真空流程说明（PulseStart 等） |
| 09:56~10:10 | 内门下降时真空泵自开关 | 倾向非 FSM 主动破/建真空；已加 `[SyncVacuum] 泵态` 边沿诊断 |
| 10:17 | 测高阶段泵自开关 | 测高阶段软件无真空泵命令；Fail 实为探针稳定采样超时 |
| 10:42~10:49 | 屏蔽真空 + 写死 T0=OriginThick 空跑到 Escape | Escape 空跑三件套（见下） |
| 10:53 | CS8370 编译报错 | switch 表达式改传统 switch（C# 7.3） |
| 11:19 | 2nd Safety 未进 2nd Grind | `SecondSafetyGapSpeed=0.5` + 120s 超时；改 2.0 后通过 |
| 11:38 | UnLoading 后是否升内门 | **不会**；FSM/Abort 均不强制抬内门 |
| 11:40 | log 是否跑通 | **11:23:58~11:36:29 Escape 试跑成功**（StopAfterEscape） |

---

## 二、代码改动要点（已推送）

### Escape 空跑三件套（`OperationFsm.cs`，**当前均为 `true`，真跑前须改回 `false`**）

| 常量 | 作用 |
|------|------|
| `SkipVacuumDryRun` | 跳过 `Loading.建真空` / `UnLoading.破真空` |
| `SkipProbeForDryRun` | 测高 6 角用 `CreateDemoAngleSample`，跳过真实探针校验 |
| `UseRecipeOriginThickAsT0` | R1 预分配 T0=配方 `OriginThick`；R2+ 跳过实测厚度门禁 |

### 其他 FSM

- R2+ 测高前：停主轴、关加工清洗阀
- 2nd/3rd Grind：`Process_RestoreGrindCoolant` 后再 Rapid/Safety/进给
- `CreateDemoAngleSample` 优先用配方 OriginThick / FinalThick 派生假片厚

### 真空泵态诊断（`OperationSyncVacuum.cs`）

- `CapturePumpStateSignature()`、`LogHardwareSnapshot()`、`TryLogPumpStateChange()`
- 挂在 `Origin_LowerInnerDoor` 四处；**未挂 1stMeasure**

### 预分配 UI

- `OperationMeasureContext.StagePlans`、`OperationFsmStageMapper`、`FsmStagePlanRowViewModel`
- 对话框展示各阶段 Wheel 位点、速度、预估用时与当前步红色箭头

---

## 三、log 关键轮次（`docs/2026-07-13.log`）

### 失败

| 时间 | 原因 |
|------|------|
| ~10:14 | `Measure 壹号负角度 稳定采样超时` |
| ~10:41 | `Loading 建真空失败: 真空泵1启动超时` |
| ~11:14 | `2ndGrind Safety Wheel 移动超时`（speed=0.5，差 40μm，120s 不够） |

### 成功（Escape 试跑）

- 模式：`StopAfterEscape`，跳过 4thMeasure
- 空跑：跳过建/破真空；T0=915（OriginThick）；TouchZ=86810.2
- 2nd Safety `SafetyGapSpeed=2.0` → 进给 86259 ✅
- 3rd Safety speed=1.0 → 进给 86260 ✅
- UnLoading → `Escape 试跑完成，主链终止` → Idle
- **内门仍在工作位，未抬升**

---

## 四、已知遗留 / 后续

1. **空跑开关仍为 `true`**：有片真跑前必须改回 `false`。
2. **Safety 超时**：`DefaultMoveTimeoutMs=120000` 对慢速 + 100μm 可能不够；可提配方速度或动态 timeout。
3. **UnLoading 不抬内门**：Auto 结束后需 Manual 或新增子步。
4. **测高阶段无泵态 log**：若再查测高期泵声，需在 `1stMeasure` 挂 `LogHardwareSnapshot`。
5. **未改** `Hardware.ControlCard.LeiSai/**`（遵守上层修复原则）。

---

## 五、给新 Agent 的首条指令（可复制）

```
工作区：D:\20260710wws\AGS1260，分支 AGS1260_20260708。
请阅读 docs/Agent接手_20260713_Escape空跑联调.md 与当日 log docs/2026-07-13.log。

空跑三件套当前为 true；真机有片前须改回 false。
2nd Safety 慢速时注意 120s 移动超时。
UnLoading 结束不会自动抬内门。
遵守 .cursor/rules/ 不改底层硬件、Operation 联调日志规范。
```

---

## 六、相关文档

| 文件 | 用途 |
|------|------|
| **本文** | 7/13 对话与 log 归档摘要 |
| `docs/agent-transcripts/2e914680-05c9-49d5-b2ac-41b167575dbb.jsonl` | 完整 Cursor 对话 JSONL |
| `docs/2026-07-13.log` | 当日 Shell 全量运行日志 |
| `docs/开发约束_Operation联调日志.md` | 联调 log 前缀与 Abort 规范 |
| `docs/Agent接手_20260711_1stMeasure探针测高.md` | TouchZ / CH3 / T0 语义（仍有效） |
