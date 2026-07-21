# Agent 接手：Wear2/Wear3 算法与实现（2026-07-13）

> **分支**：`AGS1260_20260708`  
> **用途**：新 Agent 只读本文即可实现 7/16 Wear 闭环，无需再翻对话。  
> **规格来源**：`docs/减薄机主流程加工算法.md` §4.5 / §4.7 / §5（**方案 A**）  
> **主计划**：`docs/Agent交接_PPS1000_FSM执行计划.md`（7/16 P1 任务）  
> **实现落点**：`Application.Run/Operation/WorkFlow/OperationFsm.cs` → `Measure_ProcessData`  
> **上下文**：`Application.Run/Operation/WorkFlow/OperationMeasureContext.cs`

---

## 一、一句话

**Wear2/3 = 用 OMM 实测厚度，把「计划去除量 − 实际变薄量」的偏差补到 TouchZ（触台 Z），再重算 SecondZ/ThirdZ 及 2nd/3rd Rapid/Safety/Escape。**

无独立砂轮磨损物理模型；**不补偿 TableThick（CH3）**。

---

## 二、前置：测高1 预分配（已实现）

| 步骤 | 公式 / 规则 |
|------|-------------|
| T0 | 6 角 × 3 片厚 = 18 点，**取 max** |
| T2/T3/T4 | 本轮有效片厚 **均值，四舍五入到整数** |
| TouchZ0 | Config `Z_AxisTableTouchPosition` 快照；**禁止**用 CH3 写回 |
| A1 | `T0 − FinalThick − A2 − A3` |
| A2/A3 | 配方 `SecondWorkWear` / `ThirdWorkWear` |
| SafetyZ | `TouchZ0 − T0`（1st **厚度面**） |
| RapidZ | `SafetyZ − RapidSafetyGap` |
| FirstZ | `SafetyZ + A1` |
| SecondZ_preview | `FirstZ + A2`（Wear 前仅 preview） |
| ThirdZ_preview | `SecondZ_preview + A3` |

现码：`ApplyPreallocationAfter1stMeasure`（`OperationFsm.cs`）。  
日志含：`Wear 留 7/16`、`SecondZ(preview)`。

---

## 三、Wear2（测高2 后，1st Grind 完成）

**触发**：`2ndMeasure` → `Measure_ProcessData`，`Round == 2`，**非空跑**（`SkipProbeForDryRun == false`）。

### 3.1 公式

```
实际 1st 去除 = T0 − T2
Wear2       = A1 − (T0 − T2)     // 计划去除 − 实际去除

TouchZ2     = TouchZ0 + Wear2    // ctx.TouchZ 更新（M1 从 TouchZ0 起算；若链上已有 TouchZ 则用当前值）

// M3 修刀（M1 跳过，DressToTooth = 0）：
TouchZ'     = TouchZ2 + DressToTooth    // DressToTooth = 修刀总进给 / 2

SecondZ     = TouchZ' − (T2 − A2)     // 等价 TouchZ' − T2 + A2
ThirdZ      = SecondZ + A3            // preview，测高3 后再精算
EscapeZ     = ThirdZ − EscapeCutDis

SafetyZ2    = SecondZ − SecondSafetyGap    // 2nd Gap 模型
RapidZ2     = SafetyZ2 − RapidSafetyGap
```

### 3.2 物理含义

| 情况 | Wear2 | TouchZ |
|------|-------|--------|
| 1st 少磨（T2 偏厚） | > 0 | 上移 → 下段进刀更深 |
| 1st 多磨（T2 偏薄） | < 0 | 下移 |

### 3.3 算例（文档 Excel）

```
T0=917, T2=707, A1=212
Wear2 = 212 − (917−707) = 2 μm
```

### 3.4 门禁（重算后必跑）

- `0 < RapidZ2 < SafetyZ2 < SecondZ`
- `FirstZ < SecondZ < ThirdZ ≤ TouchZ − FinalThick`
- Escape：`EscapeZ = ThirdZ − EscapeCutDis`，且 `EscapeZ < ThirdZ`

复用：`ValidateAllocationGates` 或同等逻辑。

---

## 四、Wear3（测高3 后，2nd Grind 完成）

**触发**：`3rdMeasure` → `Measure_ProcessData`，`Round == 3`，非空跑。

### 4.1 公式（推荐分步，避免修刀双计）

```
Wear3_measure = A2 − (T2 − T3)    // 仅厚度差，不含修刀

TouchZ_after  = TouchZ_before + Wear3_measure
// TouchZ_before = 测高2 Wear+修刀后的 TouchZ'

// M3 修刀（M1 跳过）：
TouchZ3       = TouchZ_after + DressToTooth    // 只加「本次」修刀分摊

ThirdZ        = TouchZ3 − FinalThick           // 精磨打到目标终厚
EscapeZ       = ThirdZ − EscapeCutDis

SafetyZ3      = ThirdZ − ThirdSafetyGap
RapidZ3       = SafetyZ3 − RapidSafetyGap
```

### 4.2 Excel 合一式（勿与分步修刀重复加 DressToTooth）

Excel：`Wear3 = A2 − (T2 − T3) + DressToTooth`（F14 已含 +15）。  
**代码若测高2 后已加过 DressToTooth，测高3 的 Wear 不要再无条件 +DressToTooth。**

推荐状态机：

```
测高(非1) → 厚度差更新 TouchZ → [修刀] TouchZ += DressToTooth → 下一段磨削
```

### 4.3 算例

```
T2=707, T3=623, A2=90, DressToTooth=15（仅 M3）
Wear3_measure = 90 − 84 = 6；加修刀后 TouchZ 再 +15（M1 无修刀则 Wear3=6）
```

---

## 五、测高4（终检，非 Wear2/3，供整链参考）

```
dT = T4 − FinalThick
TouchZ4 = TouchZ3 + dT    // 记账；不修刀、不再磨削
```

---

## 六、与旧 CarChain 对照

| 旧 `UpdateHeightBenchmarks` | 新方案 A |
|-----------------------------|----------|
| `OMMWorkAmount = 实测 − 基准厚度`，直接 **+= Wheel 位点** | 偏差先 **+= TouchZ**，再公式重算位点 |
| Round2：`SecondGrindWheelPos += SecondOMMWorkAmount` | `SecondZ = TouchZ − T2 + A2` |
| Round3：`ThirdGrindWheelPos += ThirdOMMWorkAmount` | `ThirdZ = TouchZ − FinalThick` |

文件：`Application.Run/ViewModels/OperationViewModel.cs` → `UpdateHeightBenchmarks`（CarChain，**不对拍**，以 FSM + 本文为准）。

---

## 七、实现清单（7/16）

### 7.1 改哪里

在 `Measure_ProcessData` 中，当 `Round == 2` / `3` 且 **非** `UseRecipeOriginThickAsT0` / **非** `SkipProbeForDryRun`：

1. `T2`/`T3` = `ctx.LastMeasureThick`（已在 R2+ 走均值逻辑）
2. 算 Wear2 / Wear3_measure，更新 `ctx.TouchZ`
3. 重算 `SecondZ`/`ThirdZ`/`EscapeZ`/`SafetyZ2/3`/`RapidZ2/3`
4. 跑门禁；失败 `FailChain` 含 Wear 与关键位点数值
5. 可选：更新 `StagePlans` 中 2nd/3rd 行（非必须，R1 预分配 UI 仍为 preview）

**M1 范围**：只做厚度差 Wear；**不修刀**（DressToTooth=0）。修刀 TouchZ 补偿留 **M3 AutoDress**。

### 7.2 建议新增 Context 字段（可选）

```csharp
public double T2 { get; set; }  // 或复用 LastMeasureThick + 按 Round 读
public double T3 { get; set; }
public double Wear2 { get; set; }
public double Wear3 { get; set; }
```

### 7.3 日志（遵守 `开发约束_Operation联调日志.md`）

```
[预分配] 或 [Wear] R2 Wear2=… TouchZ …→… SecondZ=… SafetyZ2=… RapidZ2=…
[Wear] R3 Wear3=… TouchZ …→… ThirdZ=… EscapeZ=…
```

Fail 文案含：步骤名、T0/T2/T3、Wear、SecondZ/ThirdZ。

### 7.4 空跑三件套

实现 Wear 后联调须：

| 常量 | 真跑前 |
|------|--------|
| `SkipProbeForDryRun` | **false** |
| `UseRecipeOriginThickAsT0` | **false** |
| `SkipVacuumDryRun` | 有片后 **false** |

见：`docs/Agent接手_20260713_Escape空跑联调.md`。

---

## 八、工序位置（M1 主链）

```
1stMeasure(预分配) → Origin~1stGrind~1stSparkOut
→ 2ndMeasure [Wear2] → 2ndGrind~2ndSparkOut
→ 3rdMeasure [Wear3] → 3rdGrind~3rdSparkOut → Escape
→ 4thMeasure → UnLoading
```

M1 **无** 测高2/3 后修刀；M3 在 Wear 与下一段 Grind 之间插入 Dress。

---

## 九、流程图

```mermaid
flowchart TD
    M1[测高1: T0=max18] --> PA[预分配 A1 FirstZ SecondZ_preview]
    PA --> G1[1st Grind → SparkOut]
    G1 --> M2[测高2: T2=均值]
    M2 --> W2["Wear2 = A1 − (T0−T2)<br/>TouchZ += Wear2"]
    W2 --> D2{修刀 M3?}
    D2 -->|是| D2a["TouchZ += DressToTooth/2"]
    D2 -->|M1 跳过| G2
    D2a --> G2
    G2["SecondZ = TouchZ − T2 + A2<br/>Rapid2/Safety2 → 2nd Grind"]
    G2 --> M3r[测高3: T3=均值]
    M3r --> W3["Wear3 = A2 − (T2−T3)<br/>TouchZ += Wear3"]
    W3 --> D3{修刀 M3?}
    D3 -->|是| D3a["TouchZ += DressToTooth/2"]
    D3 -->|M1 跳过| G3
    D3a --> G3
    G3["ThirdZ = TouchZ − FinalThick<br/>→ 3rd Grind → Escape"]
```

---

## 十、给新 Agent 的首条指令（可复制）

```
工作区：D:\20260710wws\AGS1260，分支 AGS1260_20260708。
请阅读 docs/Agent接手_Wear2Wear3算法与实现.md（本文）。

任务：在 OperationFsm.Measure_ProcessData 实现 Round2/3 的 Wear2/3（方案 A），
更新 ctx.TouchZ 并重算 SecondZ/ThirdZ/EscapeZ/RapidZ2/3/SafetyZ2/3，跑门禁，打 [Wear] log。
M1 不修刀（DressToTooth=0）。勿改 Hardware.ControlCard.LeiSai/**。
遵守 开发约束_Operation联调日志.md、code-comments-zh、git-commit-zh。
主计划进度见 docs/Agent交接_PPS1000_FSM执行计划.md。
```

---

## 十一、相关文档

| 文件 | 角色 |
|------|------|
| **本文** | Wear2/3 实现规格 + 落点 |
| `减薄机主流程加工算法.md` | 全链算法权威 |
| `Agent交接_PPS1000_FSM执行计划.md` | 里程碑与 7/16 排期 |
| `Agent接手_20260713_Escape空跑联调.md` | 空跑三件套与机台遗留 |
| `Agent接手_20260711_1stMeasure探针测高.md` | T0/TouchZ/CH3 语义 |
| `配方字段_OperationFSM说明.md` | A2/A3/Gap/Escape 配方字段 |
