# 开发约束：联调排查靠 Log（全仓库总规则）

> **用途**：所有 Agent 与开发在联调、排 bug、现场问题时 **默认遵守**。  
> **Cursor 规则**：`.cursor/rules/debug-by-log-only.mdc`（`alwaysApply: true`）

---

## 一、原则

排查闭环：

```text
Agent 主动加 log → 用户复现一次 → 用户反馈 log → Agent 读 log 定性 → Agent 改代码
```

1. **禁止把用户当传感器**：不让用户盯 MachineIO、喷嘴、界面、听泵声、对照代码找断点。
2. **Agent 缺什么就打什么 log**；信息不足时先补 log，再请用户复现。
3. **定性必须有 log 依据**；禁止仅凭「可能」下结论。
4. **用户最小操作**：启动/复现 + 提供 log 文件或片段（含时间戳）。

---

## 二、Agent 回复模板（给用户）

每次请用户复现或汇报结论时，回复应包含：

| 项 | 内容 |
|----|------|
| 问题定性 | 一句话（待 log 确认 / 已确认） |
| log 依据 | 引用时间戳或关键字行 |
| 已加 log 点 | 前缀、阶段、Fail 含哪些 raw 值 |
| grep 命令 | PowerShell `Select-String` 或关键字列表 |

示例 grep：

```powershell
Select-String -Path "Shell\bin\Debug\logs\2026-07-14.log" -Pattern "\[SyncVacuum\]|Loading 建真空"
```

---

## 三、Log 格式最低要求

| 要求 | 说明 |
|------|------|
| 统一前缀 | 如 `[OperationFsm]`、`[SyncVacuum]`、`[SyncMotion]` |
| raw 值 | `Value=true/false`、目标位、耗时 ms，单行可 grep |
| 软件解读 | 注明极性约定（如 DI false=有水） |
| Fail/超时 | 步骤名 + 关键量 + 必要时全量快照一行 |
| 刷屏 | Continue 每 tick 禁止 Info；等待 ≥5s 间隔快照合法 |

日志文件：`Shell/bin/Debug/logs/${shortdate}.log`（NLog 配置见 `Shell/NLog.config`）。

---

## 四、与底层约束的关系

遵守 [`开发约束_不改底层硬件.md`](开发约束_不改底层硬件.md)：

- **禁止**在 `Hardware.ControlCard.LeiSai/**` 打 log 或改判定
- **允许**在 `Application.Run/Operation/Sync/**`、`OperationViewModel` 等上层只读 `IOEntity` 打点

---

## 五、子规范索引

| 域 | 规则 | 文档 |
|----|------|------|
| Operation / FSM | `.cursor/rules/operation-logging.mdc` | [`开发约束_Operation联调日志.md`](开发约束_Operation联调日志.md) |
| 不改底层 | `.cursor/rules/no-low-level-hardware.mdc` | [`开发约束_不改底层硬件.md`](开发约束_不改底层硬件.md) |

---

## 六、Agent 改代码自检

- [ ] 新发令/新门禁/新等待有 Info 或 Error？
- [ ] Continue 路径有没有误加每 tick Info？
- [ ] Fail/超时能否凭一行 log 定位步骤与 raw 值？
- [ ] 给用户的回复是否含 grep 关键字，且未要求盯现场？

未打齐则补齐后再交。
