# Agent 接手：1stMeasure 探针测高联调（2026-07-11）

> **分支**：`AGS1260_20260708`  
> **对话记录**：`docs/agent-transcripts/*.jsonl`  
> **运行 log**：`docs/2026-07-11.log`（六角度测高；后续已纠正 TouchZ/台厚语义）

---

## 一、问题与结论

| 阶段 | 现象 | 根因 |
|------|------|------|
| 静置死循环 | 转台到位后刷屏「静置 500ms」，探针不伸 | `Measure_OpenValveSample` 每 tick 调 `ResetProbeSampleDelay()` 清零 `_probeTableSettleActive` |
| 片厚异常 | 429496xxx、负片厚 | PDO 溢出未归一化；未归零时 CH3 过大导致差分为负 |
| 六角度采样通过仍停链 | `H≈CH3 近零 → SafetyZ<0` | **误把 CH3（台厚/归零基准）当触台 Z**；正确应为 `SafetyZ = TouchZ − T0`，TouchZ 仅标定 |

**ConfigOMM 与测高共用同一 `ProbeService`**；界面「对」是因为人工等稳定后看四通道差分，且不做预分配门禁。

### 锁定语义（务必遵守）

| 符号 | 含义 | 来源 |
|------|------|------|
| CH0/1/2 | 片+台 | 探针 |
| **CH3** | **台厚 TableThick** | 探针；只归档/差分，**不进** Safety |
| 片厚 | CH0/1/2−CH3 | T0=max(18) |
| **TouchZ** | 齿面触台 Wheel 坐标 | **仅** `Z_AxisTableTouchPosition` |
| SafetyZ | 接触位 | **`TouchZ − T0`** |
| Wear2（文档方案 A） | `A1−(T0−T2)` | 补到 **TouchZ**，不补台厚；**运行时尚未实现** |

**禁止**任何 CH3 → 写回 `Z_AxisTableTouchPosition`。

---

## 二、代码改动要点

- `OperationMeasureContext`：`TableThick` / `TouchZ` / `TableThickSamples` 分字段（不再用 `H` 兼指）
- `OperationFsm.ApplyPreallocationAfter1stMeasure`：`TouchZ` 只读标定；`SafetyZ=TouchZ−T0`；门禁 `0 < RapidZ < SafetyZ < TouchZ`；**不写回**标定
- `AppendAngleSample`：CH3 仅台厚归档（近归零可不记）；差分仍用当前 CH3
- `ProbeSampleValidation`：去掉「绝对齿到台面」分支；台厚归档用 `MinTableThickArchiveUm`
- Demo：CH3=假台厚常量；TouchZ 不写入 CH3
- 预分配对话框：显示 `TableThick(CH3)`、`TouchZ(标定)`、`SafetyZ=TouchZ−T0`

---

## 三、验收 log 链（每角）

```
转台到位后静置 500ms
转台静置 500ms 完成
探针下降
伸出到位+0ms
稳定采样 … 有效=3/3
[预分配] TouchZ(标定)=… TableThick(CH3)=… SafetyZ(=TouchZ-T0)>0 … 未写回标定
```

归零后 CH3≈2.8 时仍应能预分配（只要标定 TouchZ>0 且门禁通过）。

---

## 四、同事注意

- 片厚：始终 `CH0/1/2 − CH3`。
- **TouchZ**：只用触台标定；勿把 CH3 均值当触台高，更勿写回 Config。
- CH3：台厚或归零差分基准；与 SafetyZ 无关。
- 磨损补偿字母见 `docs/减薄机主流程加工算法.md` §4.5+（方案 A）；本轮不实现测高2 Wear 运行时。
- 试跑后查 log 中 `[预分配]` 行是否含 `TouchZ(标定)=` 且无写回标定。
