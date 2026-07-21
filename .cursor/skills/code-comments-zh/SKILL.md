---
name: code-comments-zh
description: >-
  本仓库 C# 精简注释规范：仅对本次 diff 触及的类、核心方法、关键字段/属性补中文 XML 文档注释。
  Use when adding or modifying C# code, or when the user asks for 注释/comments.
---

# 代码注释规范（精简版）

## 硬性要求

**新增或修改 C# 代码时**，对 **本次 diff 触及** 的成员补充 **中文 XML 文档注释**（`///`）：

| 必须注释 | 说明 |
|----------|------|
| 类 | `/// <summary>` 一句说明职责 |
| 核心 public 方法 | 发令、轮询、Begin/Poll 等对外接口 |
| 关键字段 / 属性 | FSM 阶段标志、失败原因、Busy/HasFailed 等 |
| 本次改动的 private 状态方法 | 如 FSM 内新增 StopSpindle、BuildVacuum |

## 不要求

- **未改动的遗留文件**（不要求一次性全库补注释）
- 每个参数的 `<param>`（参数名已清晰时可省略）
- private 辅助方法、枚举每项、配置映射表逐字段
- 名称已自解释的注入字段（如 `_controlCard`）
- MSBuild/XML 配置文件（文件头说明即可）

## 格式示例

```csharp
/// <summary>三路真空同步：建真空 / 破真空，FSM 内 tick 轮询完成。</summary>
public class OperationSyncVacuum { ... }

/// <summary>依次对三路通道启动建真空流程。</summary>
public bool BeginBuildAll() { ... }

/// <summary>BuildVacuum 状态：是否已启动建真空。</summary>
private bool _vacuumStarted;
```

- 注释说明 **业务含义**，不重复方法名
- 专有名词可保留英文（FSM、SQLite、DI 等）
- 发现乱码 summary 时一并修正为中文

## 与 git-commit-zh 的关系

含注释改动的提交，commit message 须中文，见 [git-commit-zh](../git-commit-zh/SKILL.md)。

## 相关 skill

- SQLite 克隆构建见 [sqlite-interop-clone-check](../sqlite-interop-clone-check/SKILL.md)
