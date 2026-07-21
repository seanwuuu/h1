# 配方字段说明（Operation FSM / M1）

> **范围**：`OperationFsm` 主链（含 2nd/3rd AutoDress；无 1stDress、无 Handler）。  
> **对照文件**：`Recipes/.../*.json` 的 `Parameters`；系统标定不在配方内。  
> **单位**：厚度/位点/Gap 默认 μm；转速与旧码一致。

---

## 一、不必填（FSM 不用 / 测厚不算它）

JSON 里可保留，**不要当成「测厚结果」或位点来源**。

| 字段 | 说明 |
|------|------|
| `OriginThick` | 名义初厚；真实初厚 = 测高1 的 **T0**（18 点 max） |
| `TapeThick` | 胶带厚；FSM 未读 |
| `NumberOfProduct` | 产品数量；FSM 未读 |
| `AngleOfProduct` | 产品角；转台角在系统标定，FSM 未读此项 |
| `MiniThickLimit` | FSM 未读（旧逻辑可能用） |
| `WorkMode` | FSM 未读 |
| `RapidMovePos` | FSM 未读；Rapid 用算出来的 RapidZ |
| `FirstWorkWear` | FSM **不算**配方 A1；`A1 = T0 − FinalThick − A2 − A3` |
| `FirstSafetyGap` | 1st Safety 用 `TouchZ−T0`，不用此 Gap（旧 Dress 回位等才用） |
| `AutoDress1stGrindUse` | FSM 不插 1stDress；建议 `false` |

---

## 二、建议填（测高校验）

| 字段 | 含义 |
|------|------|
| `OriginThickMinLimit` | 片厚合理下限；与 Max 成对配置后，探针采样按此窗校验 |
| `OriginThickMaxLimit` | 片厚合理上限；未配齐（≤0 或 Max≤Min）则只做「正数+绝对上限」弱校验 |

---

## 三、必须关心（FSM 会读）

### 3.1 厚度目标与去除预留

| 字段 | 含义 |
|------|------|
| `FinalThick` | **目标终厚**（工艺目标，不是实测）。参与 `A1` 与门禁 `ThirdZ ≤ TouchZ − FinalThick` |
| `SecondWorkWear` | 2nd 预留去除量 **A2** |
| `ThirdWorkWear` | 3rd 预留去除量 **A3** |

测高之后：

```
T0 = 测高1 实测
A1 = T0 − FinalThick − A2 − A3
SafetyZ / FirstZ / 预推 SecondZ、ThirdZ … 由算法与 Gap 算出
```

### 3.2 快移 / 接近

| 字段 | 含义 |
|------|------|
| `RapidMoveSpeed` | Wheel 快移 **μm/s**（直接下发）：1st Rapid、R2+→OMMPos、2nd/3rd Rapid、Dress Wheel→DressWheelPosition |
| `RapidSafetyGap` | Rapid 相对 Safety 的余量：`RapidZ = SafetyZ − 本值`（缺省代码按 **200**；JSON 可无此键） |
| `FirstSafetyGapSpeed` | **1st** Safety 慢速（必须 **>0**） |
| `SecondSafetyGap` | 2nd：`SafetyZ2 = SecondZ − 本值`（Gap 模型） |
| `SecondSafetyGapSpeed` | 2nd Safety 慢速（必须 **>0**） |
| `ThirdSafetyGap` | 3rd：`SafetyZ3 = ThirdZ − 本值` |
| `ThirdSafetyGapSpeed` | 3rd Safety 慢速（必须 **>0**） |

### 3.3 主轴 / 转台

| 字段 | 含义 |
|------|------|
| `FirstWheelSpeed` | Origin 主轴 RPM |
| `SecondWheelSpeed` | 2nd 改速主轴 RPM |
| `ThirdWheelSpeed` | 3rd 改速主轴 RPM |
| `FirstTableSpeed` | Origin 转台连续转；测高转台定位也用此速 |
| `SecondTableSpeed` | 2nd 改速转台 |
| `ThirdTableSpeed` | 3rd 改速转台 |

### 3.4 进给 / 光整 / 退刀

| 字段 | 含义 |
|------|------|
| `FirstFeedSpeed` | 1st 进给到 FirstZ |
| `SecondFeedSpeed` | 2nd 进给到 SecondZ |
| `ThirdFeedSpeed` | 3rd 进给到 ThirdZ |
| `FirstSparkOut` | 1st 光整时间（秒） |
| `SecondSparkOut` | 2nd 光整时间（秒） |
| `ThirdSparkOut` | 3rd 光整时间（秒） |
| `EscapeCutDis` | 退刀量：`EscapeZ = ThirdZ − 本值` |
| `EscapeCutSpeed` | Escape 退刀速度（必须 **>0**） |

### 3.5 AutoDress（2nd/3rd，开关为 false 时主链跳过）

| 字段 | 含义 |
|------|------|
| `AutoDress2ndGrindUse` | 2ndMeasure 后是否插入 `2ndDress`（false 则直进 2ndGrind） |
| `AutoDress3rdGrindUse` | 3rdMeasure 后是否插入 `3rdDress`（false 则直进 3rdGrind） |
| `AutoDressWheelSpeed` | Dress 准备段主轴 RPM |
| `AutoDressDressSpeed` | Dress 接近段 Dress 轴速度 |
| `AutoDressDressWear` | 修刀进给量 Wear（须 **> AutoDressSafetyGap**） |
| `AutoDressSafetyGap` | 接近余量：`approach = base − Gap`，`end = base − Gap + Wear` |
| `AutoDress2ndFeedSpeed` | Dress 慢速进给速度（2nd/3rd 共用） |
| `DressTouchPositionPersist` | 修刀触点持久化（μm）；**≤0** 用系统 `DressTouchPosition`；Dress 完成后写回 JSON |
| `SecondSparkOut` | 2ndDress SparkOut 秒数 |
| `ThirdSparkOut` | 3rdDress SparkOut 秒数 |

**Wear 与 Dress 衔接**：开 Dress 时 Measure 只更新 TouchZ/T2/T3/Wear*，**不写** SecondZ/ThirdZ；Dress_Complete 后 `TouchZ += (Wear−Gap)/2` 并重算 Grind 位点。

### 3.6 砂轮累计与磨削及格

| 字段 | 缺省 | 含义 |
|------|------|------|
| `WheelWearAccumulated` | 0 | 砂轮累计磨损（μm）；仅少磨 `delta>0` 写入；预分配 TouchZ 叠加 |
| `WheelWearMaxLimit` | 300 | 累计上限；≥ 弹窗换砂轮；≤0 下载时补 300 |
| `Wear2MaxLimit` | 10 | `Wear2 >` 则重磨 1st；**0=关闭**该段检查；`<0` Normalize 钳回 10 |
| `Wear3MaxLimit` | 10 | `Wear3 >` 则重磨 2nd；0=关闭 |
| `Wear4MaxLimit` | 10 | `Wear4 >` 则重磨 3rd；0=关闭 |
| `GrindRetryMax` | 1 | 每段允许重磨次数；**≤0=关闭全部及格检查** |

详见 `docs/开发约束_砂轮磨损记录.md`。

---

## 四、不在配方 JSON、但必须配

| 项 | 位置 | 含义 |
|----|------|------|
| `Z_AxisTableTouchPosition` | 系统软件配置 | 触台标定 **TouchZ** |
| `DressTouchPosition` | 系统软件配置 | 修刀触点基准（Persist≤0 时用） |
| `DressWheelPosition` | 系统软件配置 | Dress 准备段 Wheel 目标位 |
| `Wheel.OMMPos` | 轴参数 | R2+ 测高时 Wheel→OMMPos |
| 当前选用配方 | Recipe 服务 | Operation 读 `UsingRecipe.Parameters` |
| `UseOperationFsm` / 试跑开关 | 系统软件配置 | 含 `StopAfterEscape` 等 |

---

## 五、对常见样例（如 `t1.json`）的提醒

- `OriginThick=915`：FSM 当初厚不用，可忽略。
- `FinalThick`：会用，确认是否为产品目标终厚。
- 缺 `RapidSafetyGap`：代码默认 200。
- `AutoDress2nd/3rdGrindUse=true`：Measure 后会进 Dress；联调 grep `[Dress]`、`Persist=`。
- `DressTouchPositionPersist=0`：首次用系统 DressTouch；完成后写 end 触点。
- 空跑：建议降低 `First/Second/ThirdFeedSpeed`。

---

## 六、相关文档

- 主计划：`docs/Agent交接_PPS1000_FSM执行计划.md`
- 加工算法：`docs/减薄机主流程加工算法.md`
- 测高语义：`docs/Agent接手_20260711_1stMeasure探针测高.md`
- 砂轮磨损：`docs/开发约束_砂轮磨损记录.md`
