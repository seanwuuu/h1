---
name: git-commit-zh
description: >-
  本仓库 Git 提交规范：commit message 与提交总结必须使用中文。Use when creating git commits,
  writing commit messages, push 前总结, or when the user asks to commit/upload code.
---

# Git 提交规范（中文）

## 硬性要求

- **commit message 必须使用中文**（标题与正文均用中文，专有名词如 SQLite、FSM、Shell 可保留英文）
- **向用户汇报的提交总结必须使用中文**，不要用英文 commit summary
- 仅在用户明确要求时才 commit / push

## Commit Message 格式

```
<类型>: <简短中文标题（50 字内）>

<可选正文：说明为什么改、影响范围、同事需注意的操作>
```

### 类型前缀（推荐）

| 前缀 | 用途 |
|------|------|
| feat | 新功能 |
| fix | 缺陷修复 |
| refactor | 重构（无行为变化） |
| docs | 文档 / skill |
| chore | 构建、依赖、配置 |
| test | 测试 |

### 示例

**好：**
```
fix: 修复新克隆后 SQLite.Interop.dll 缺失导致无法启动

统一 x64 平台目标，构建时校验 interop 是否复制到 Shell 输出目录。
```

**差（禁止）：**
```
Add SQLite interop build verification for fresh clone
```

## 提交前检查

1. `git status` / `git diff` 确认范围
2. 不提交 `.env`、密钥等敏感文件
3. message 用中文写清 **为什么改**，而不只是列文件名
4. push 后向用户用中文简述本次提交内容

## 与本仓库其他 skill 的关系

- SQLite 克隆问题见 [sqlite-interop-clone-check](../sqlite-interop-clone-check/SKILL.md)
- C# 注释规范见 [code-comments-zh](../code-comments-zh/SKILL.md)
- 创建 PR 时 Summary 同样优先使用中文（除非用户指定英文）
