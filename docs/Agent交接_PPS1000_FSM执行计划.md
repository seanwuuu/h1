# Agent 交接：Operation FSM 执行计划（主文档）

> **工作区**：`D:\GithubProject\20260708_branch`  
> **Git 分支**：`AGS1260_20260708`  
> **文档基准日**：2026-07-12  
> **用途**：新 Agent / 同事只读本文即可接手。日接手笔记与旧 Excel 源数据若冲突，**以本文为准**。

---

## 一、项目目标（一句话）

用 **主态+子态精简 FSM**（BCL `StringSeqEventStateMachine2D` + Sync tick `Continue/Next/Goto`）**全量替换** Operation 主流程的 `CarChain`；**7/18 M1 整链空跑**（含 4 轮×6 角度 OMM），**生产模式**，**不允许 CarChain 长期 fallback**。

---

## 二、里程碑（领导已定，勿改日期）

| 里程碑 | 截止日期 | 交付标准 |
|--------|----------|----------|
| **M1 空跑** | **2026-07-18** | FSM 整链空跑；4×6 OMM 全 FSM；无 AutoDress；步骤日志可追溯 |
| **M2 上下料** | **2026-07-23** | Handler Load/UnLoad 迁入 Loading/Unload 段；ConfigOperation 标定可用 |
| **M3 AutoDress** | **2026-07-28** | Dress 段 + Recipe 条件 Goto；全链试跑报告 |

**作息**：单休（周日 7/12、7/19）；7/11、7/18 周六上班。

---

## 三、当前架构（2026-07-11 精简后，唯一真相）

```
OperationViewModel
  └─ UseOperationFsm=true
       → OperationDevice.StartAuto / StartLoadingOnly / …
            → AutoTaskLoop 循环 Fsm.Run()
                 → OperationFsm（唯一流程脚本：主态.子态）
                      → Sync（Motion/Cylinder/Inverter/Vacuum/Probe）
```

| 组件 | 路径 |
|------|------|
| 唯一流程脚本 | `Application.Run/Operation/WorkFlow/OperationFsm.cs` |
| FSM 引擎 | BCL `StringSeqEventStateMachine2D`（`docs/BCL库`）；`OperationFsm` 继承之 |
| Device | `Operation/Device/OperationDevice.cs` + `OperationDeviceBase.cs` |
| Sync | `Operation/Sync/*` |
| 测高上下文 | `Operation/WorkFlow/OperationMeasureContext.cs` |

**已删除（勿再引用）**：`OperationMainFsm` / `LoadingFsm` / `MeasureFsm` / `ProcessFsm` / `UnloadFsm`；FutureCent stub；`DeviceFsmBase` 多脚本方案。

### 返回码

| 码 | 含义 |
|----|------|
| `Continue` | 停在当前主.子，等轴/IO |
| `Next` | 同主态下一子态；末子态则进下一主态 |
| `Fail` | **整链停机**（「结束」态主动退出 loop 也用 Fail） |
| `Goto(主,子)` | 跳转（试跑门禁、Unload 等） |

段/轮次**正常结束必须用 `Next`**，禁止用 `Fail` 表示「本段成功结束」。

### Feature Flag / 试跑

| 配置 | 含义 |
|------|------|
| `UseOperationFsm` | true=FSM；false=CarChain |
| `LoadingOnlyTrial` | Loading 完停链 |
| `StopAfter1stMeasure` | 1stMeasure 完停链 |
| `StopAfterSafety` | Safety 完关清洗阀后 Goto UnLoading |
| `StopAfterEscape` | Escape 完关清洗阀后 Goto UnLoading（不进 4thMeasure；验 Grind~Escape） |
| `IsHandwareDemoPlatForm` | 生产试跑应为 **false** |

旧名废弃：`UsePps1000OperationFsm`。

---

## 四、M1 主链顺序（无 Dress）

```
初始化 → 开始 → Loading
 → 1stMeasure → Origin → Rapid → Safety
 → 1stGrind → 1stSparkOut
 → 2ndMeasure
 → 2ndGrind → 2ndSparkOut
 → 3rdMeasure
 → 3rdGrind → 3rdSparkOut
 → Escape
 → 4thMeasure
 → UnLoading → 结束
```

**硬约束**：`1stSparkOut` 的下一主态是 **`2ndMeasure`**（不是直接 2ndGrind）；同理 `2ndSparkOut`→`3rdMeasure`，`Escape`→`4thMeasure`。

### SparkOut 译码须含（旧码内嵌，非独立顶层态）

计时 → **停转台** → **关转台清洗阀** → **TableZero** → 再 `Next` 进下一 Measure。

### Measure 单轮阀序（已对齐旧码，`558158a`）

```
轮次准备
 → 关主控阀 → 等水停（DI：false=有水，等 Value==true）
 → 开 OMM 门
 → （R2+）Wheel→OMMPos；OMMPos≤0 则目标 0（回零点）+ Warning
 → 开除尘阀 → OMM 开阀测量位
 → 6×(转台 / 探针下降采样 / 探针上升)
 → 数据处理（R1 预分配 RapidZ/SafetyZ/FirstZ）
 → 关除尘阀 → OMM 回等待位 → 开回主控阀 → 关 OMM 门
 → 轮次结束
```

R2/R3 关门后旧码 Dress 向 Wheel 回位（`BeforeOMM−100`）**本阶段不做**（M1 无 AutoDress）。

---

## 五、实现进度（2026-07-12）

### 已完成

| 模块 | 说明 |
|------|------|
| Sync 全套 | Motion / Cylinder / Inverter / Vacuum / Probe + 超时 Fail |
| Loading | 停主轴、转台回零、三轴等待位、建真空；`LoadingOnlyTrial` |
| Measure 单轮 | 转台真移动、探针稳定采样/重试、R1 预分配；**阀序已对齐**（关/开主控、等无水、除尘、R2+ OMMPos） |
| Origin / Rapid / Safety | 内门、水路、主轴、转台连续转、Wheel→RapidZ/SafetyZ；`StopAfterSafety`（Origin 顺序保持现状，不强制改回旧序） |
| **Grind / SparkOut / Escape** | 1st 进给；2nd/3rd **改速→Rapid→Safety→进给**（工艺增强，嵌子态）；SparkOut 计时/停转台/关阀/TableZero；Escape 退刀；R1 预推 SecondZ/ThirdZ/EscapeZ+Approach（Wear 闭环仍 7/16） |
| VM 双路径 | `UseOperationFsm` → Device 启停 |
| 约束文档 | `开发约束_不改底层硬件.md`、`开发约束_Operation联调日志.md` |

近期提交参考：`e0a4137`（FSM 精简）、`ea1ebc7`（Origin~Safety）、`558158a`（Measure 阀序）。

### 未完成（当前优先）

| 优先级 | 任务 | 落点 |
|--------|------|------|
| **P1 7/16** | 测高 2/3 后 Wear 修正（算法方案 A）重算 SecondZ/ThirdZ | `MeasureContext` + `Measure_ProcessData` |
| P3 | Unload `WaitSignal`（`DI.PanelVacuum1SuctionButton`） | `Unload_WaitSignal` |
| P3 | 7/17~18 `UseOperationFsm=true` 整链；逐步删 CarChain | VM / Config |
| M2/M3 | Handler；Dress | 7/20 后 |

**2nd/3rd Rapid/Safety**：相对旧 CarChain 的**工艺增强**（旧码 2nd 直进给、3rd 仅 `SecondZ−SecondSafetyGap` 快移）；验收以 FSM 日志顺序为准，不对拍旧直进给。

---

## 六、日排产（修正后）

| 日期 | 星期 | 软件侧 | 机台侧 |
|------|------|--------|--------|
| ~7/11 | — | P0 + Loading + FSM 精简 + 1stMeasure | Loading / 1stMeasure 联调（已做） |
| 7/12 | 日 | 休息 | — |
| **7/13** | 一 | Origin+Rapid+Safety（**代码已完成**） | 前半段联调（可续） |
| **7/14** | 二 | **1stGrind + 1stSparkOut（含停转台/关转台清洗阀/TableZero）**（代码已完成） | 单段 Grind 空跑；降 FeedSpeed |
| **7/15** | 三 | **2nd/3rd Grind+SparkOut + Escape**；预推位点；**2nd/3rd Rapid/Safety 工艺增强**（代码已完成） | 研磨段联调（经中间 Measure） |
| **7/16** | 四 | Measure：**不重写 24 态**；补 Wear2/3；4 轮机台验收 | 2nd/3rd/4th Measure |
| **7/17** | 五 | Unload WaitSignal；整链试跑准备 | 多轮 Measure + Unload |
| **7/18** | 六 | **M1 交付 support** | **整链 FSM 空跑 + 试跑记录** |
| 7/19 | 日 | 休息 | — |
| 7/20~23 | — | **M2** Handler | 上下料标定/验收 |
| 7/24~28 | — | **M3** Dress + Goto | 修刀全链 |

### 7/14~15 翻译源（VM）

| 段 | 源 | 完成后 Next 进入 |
|----|-----|------------------|
| 1stGrind | `WheelFirstGrindAsync` → `FirstZ` + `FirstFeedSpeed` | 1stSparkOut |
| 1stSparkOut | 计时 → 停转台 → 关转台清洗阀 → TableZero | **2ndMeasure** |
| 2ndGrind | ChangeSpeed + **RapidZ2→SafetyZ2** + `SecondZ`（Gap 模型；相对旧码工艺增强） | 2ndSparkOut |
| 2ndSparkOut | 同 SparkOut 模式 + TableZero | **3rdMeasure** |
| 3rdGrind | ChangeSpeed + **RapidZ3→SafetyZ3** + `ThirdZ`（**不译**旧 OMMBackToPos） | 3rdSparkOut |
| Escape | `ThirdZ − EscapeCutDis`（退刀，Z 减小） | **4thMeasure** |

算法规格：`docs/减薄机主流程加工算法.md`。测高语义：`docs/Agent接手_20260711_1stMeasure探针测高.md`。

---

## 七、执行约束

| 项 | 决定 |
|----|------|
| 工艺时机 | **对齐旧 `OperationViewModel` CarChain**（阀/停转/回零时机）；框架用 Sync+Continue |
| CarChain | 不允许长期 fallback；7/18 后应删除 |
| 运行模式 | 生产模式 `IsHandwareDemoPlatForm=false` |
| Handler | **M2**；M1 不含 |
| AutoDress | **M3**；M1 主链不插 Dress |
| FSM 内 await | **禁止**大面积 await；用 Sync + Continue |
| 底层硬件 | **禁止**改 `Hardware.ControlCard.LeiSai/**`（见约束文档） |
| BCL / 框架 | 全仓 **net481**；`OperationFsm` 继承 BCL `StringSeqEventStateMachine2D`；停链用 `FsmReturnCode.Error` |
| `.cursor/plans/` | 不要编辑历史 plan |

---

## 八、风险与降级

| 风险 | 降级 |
|------|------|
| 7/14 Grind 撞机/过载 | 降 FeedSpeed、加大 SafetyGap |
| 测高 2/3 Wear 未实现 | 7/15 先用配方预推 SecondZ/ThirdZ；7/16 再补闭环 |
| `OMMPos` 未标定（≤0） | Wheel 回零点并发 Warning；上机应尽快标定真实位 |
| 关水 DI 极性与「false=有水」相反 | 等水停会误超时；用 log 辨极性后再改条件 |
| 转台 6 角未标定 | Demo 先通链；标定后补真实角 |
| Unload DI03 | M1 可先骨架/Demo 跳过，7/17 补全 |

---

## 九、相关文档

| 文件 | 角色 |
|------|------|
| **本文** | **主计划 / 进度真相** |
| `Agent接手_20260711_FSM精简.md` | 精简架构说明（历史日笔记；进度以本文为准） |
| `Agent接手_20260711_1stMeasure探针测高.md` | TouchZ/CH3/预分配语义 |
| `减薄机主流程加工算法.md` | 位点与磨损公式 |
| `开发约束_不改底层硬件.md` | 雷赛底层禁改 |
| `开发约束_Operation联调日志.md` | 联调 log 规范 |
| `PPS1000_FSM_7_18空跑_Excel源数据.md` | 旧 Excel 源；**排期/进度以本文为准** |
| `Agent接手_20260710.md` / `Agent接手_20260711.md` | 历史日笔记；目录与「Measure 占位」等已过期 |

---

## 十、给新 Agent 的首条指令（可复制）

```
工作区：D:\GithubProject\20260708_branch，分支 AGS1260_20260708。
请阅读 docs/Agent交接_PPS1000_FSM执行计划.md（主文档）。

架构：单一 OperationFsm（BCL StringSeqEventStateMachine2D）+ Sync；改 Process 区，勿新建 ProcessFsm。
已完成：Loading、Measure（含阀序）、Origin~Safety、Grind/SparkOut/Escape（含 2nd/3rd Rapid/Safety 工艺增强）、R1 预推位点与链上门禁。
当前缺口：测高 2/3 Wear 闭环（7/16）；Unload WaitSignal；整链试跑。
7/16：Wear2/3 重算 SecondZ/ThirdZ（方案 A），不对拍旧 OMMWorkAmount。

约束：生产模式、Fail=整链停、段结束用 Next、FSM 内不大面积 await、不改雷赛底层、工艺对齐旧码（2nd/3rd Rapid/Safety 为已定增强）。
遵守 .cursor/skills/ 下 git-commit-zh 与 code-comments-zh。
```
