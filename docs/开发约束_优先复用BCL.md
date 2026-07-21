# 开发约束：优先复用 BCL 库

> **生效范围**：本仓库后续所有新功能、状态机相关改动、联调与对抗性审阅。  
> **目的**：避免在 Application 层重复实现 BCL 已有能力，减少与 `RunForever` / `IsPause` / `Reset` 等机制的竞态与回归。

---

## 一、原则

1. **新功能先查 BCL**：动手写业务逻辑前，先确认 `HRT.Bcl.*` 是否已有 API、属性或生命周期钩子。
2. **薄封装优先**：在 `OperationDeviceBase` 等设备层做语义化封装（如 `PauseAuto` / `ResumeAuto`），内部仍调用 BCL 原语。
3. **禁止重复造轮子**：不要在 ViewModel 或 FSM 步骤里自建「暂停 gate」「手写 Reset 清标志」等，若 BCL 已提供等价能力。

---

## 二、查阅顺序（建议）

| 顺序 | 路径 | 内容 |
|------|------|------|
| 1 | `docs/_bcl_fsm_api.txt` | 反射导出的完整 API（`IsPause`、`Reset`、`OnPause` 等） |
| 2 | `docs/状态机演示代码示例.txt` | `IsPause` + `RunForeverAsync` 最小示例 |
| 3 | `docs/BCL库/` | 对应 DLL（`HRT.Bcl.StateMachine.dll` 等） |
| 4 | 仓库内已有封装 | 如 `OperationDeviceBase.StartAuto` / `StopAuto` / `PauseAuto` |

---

## 三、Operation 状态机对照表（实践）

| 需求 | 用 BCL / 现有封装 | 不要用 |
|------|-------------------|--------|
| 暂停主链（保留当前步） | `Fsm.IsPause = true` / `StopAuto()` / `PauseAuto()` | 自定义轮询 gate、`Abort` 当暂停 |
| 从暂停点继续 | `Fsm.IsPause = false` / `ResumeAuto()` | `StartAuto()`（会 `Reset` 回首步） |
| 从头重新跑 | `StartAuto()`（内部 `Pause` → `Reset()` → 解除 `Pause`） | 手写 `InitializeState` + 清相位标志 |
| 中止收工（硬收） | `AbortOperationAsync`：`StopAuto` + Sync.Reset + 硬件硬收 | 仅 `IsPause` 当完整停止 |

### BCL 关键 API 摘要

- **`IsPause`**：暂停/继续主链 tick，**不**改变 `CurrentMainState` / `CurrentState`。
- **`Reset()`**：回到状态表首步，清内部状态；`OperationFsm` 覆写时还会清相位标志与 Sync。
- **`OnPause()` / `OnResume()`**：可覆写打联调日志，勿在 `Continue` 轮询路径刷 Info。
- **`RunForeverAsync()`**：应用启动时挂接一次，长期后台 tick；启停靠 `IsPause`，不靠重复 `RunForever`。

---

## 四、Agent / 开发自检清单

改状态机或 Operation 启停前自问：

1. 本次需求是「暂停」还是「中止」还是「重启」？→ 对照上表选 API，勿混用。
2. 是否已读 `docs/_bcl_fsm_api.txt` 中相关方法？→ **未读先读。**
3. 能否复用 `OperationDeviceBase` 已有方法？→ **优先封装扩展，不穿透改 BCL DLL。**
4. 暂停是否误调了 `Reset()` 或 `Abort`？→ **暂停不得 Reset Sync、不得硬收硬件。**

---

## 五、相关文档

- Operation 联调日志：`.cursor/rules/operation-logging.mdc`
- 不改底层硬件：`docs/开发约束_不改底层硬件.md`
- Cursor 规则：`.cursor/rules/prefer-bcl.mdc`（会话自动加载）
