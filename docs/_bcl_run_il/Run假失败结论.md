# BCL `Run()` 首步假失败结论（2026-07-14）

## 症状

`StartAuto` → `Reset` → `Fsm.Run()` 第 1 次即 `ok=False`，状态停在 `初始化.刷新参数`，**不进 `OnInit`**。

## 根因（已离线复现）

`HRT.Bcl.StateMachine.SeqEventStateMachine2D` 有独立属性 **`IsRunning`（默认 `false`）**。

| `Fsm.IsRunning` | `Run()` |
|-----------------|--------|
| `false` | 立刻 `false`，**不调** `stateProc` |
| `true` | 正常进入 `OnInit`，`ok=true` |

与 `ContainsKey` / `StateProc` / `IsDangling` / `IsEnabled` **无关**（绑定全绿仍可假失败）。

docs 与 `Shell\bin\Debug` 的 `HRT.Bcl.StateMachine.dll` SHA256 一致。

## 修复

- `StartAuto`：`Fsm.IsRunning = true`
- `StopAuto` / `Run` 返回 false：`Fsm.IsRunning = false`

`Reset` 后 `InitializeState("初始化","刷新参数")` + `IsEnabled=true` 保留为旁证加固，不是主因。
