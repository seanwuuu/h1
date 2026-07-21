---
name: sqlite-interop-clone-check
description: >-
  Diagnose and prevent System.Data.SQLite SQLite.Interop.dll DllNotFoundException
  after git clone on this repo. Use when adding Database.Sqlite usage, DefaultUserSeeder,
  adversarial pre-push review, or when runtime fails with 无法加载 DLL "SQLite.Interop.dll".
---

# SQLite.Interop 新克隆构建检查

## 症状

- 运行时：`System.DllNotFoundException: 无法加载 DLL "SQLite.Interop.dll"`
- 常见堆栈：`DefaultUserSeeder.EnsureDefaultUser` → `context.Database.Initialize`
- **编译可通过**，F5 或运行 `Shell.exe` 才失败

## 根因

1. `SQLite.Interop.dll` 是 **原生 DLL**，由 NuGet 包 `System.Data.SQLite.Core` 的 MSBuild target `CopySQLiteInteropFiles` 在 **构建时** 复制到输出目录的 `x64\` / `x86\` 子文件夹。
2. `packages/` 在 `.gitignore` 中，clone 后必须先 **nuget restore**。
3. 若某项目未设 `PlatformTarget=x64`（与 Shell 不一致），或 restore 后只 Build 未 Rebuild，interop 可能未复制到 `Shell\bin\Debug\x64\`。

## 本仓库已有防护

| 文件 | 作用 |
|------|------|
| `Directory.Build.props` | 默认 `PlatformTarget=x64`、`Prefer32Bit=false`（csproj 可覆盖） |
| `Directory.Build.targets` | Shell 等 Exe 构建后检查 `$(OutDir)x64\SQLite.Interop.dll` 是否存在 |
| `Database.Sqlite.csproj` | 显式 `PlatformTarget=x64` |

## Agent 必做检查（改 Database / 上传前）

### 1. 新克隆或 CI 验证

```powershell
nuget restore Shell.sln
msbuild Shell.sln /t:Rebuild /p:Configuration=Debug /p:Platform="Any CPU" /v:m
Test-Path Shell\bin\Debug\x64\SQLite.Interop.dll
```

最后一行必须为 `True`。若为 `False`，**不要** 声称「clone 即可运行」。

### 2. 改 Database.Sqlite 或新增启动期 DB 访问时

- 确认引用 `System.Data.SQLite.Core` 的项目与 Shell **同为 x64**。
- 启动项目（Shell）必须能触发 `CopySQLiteInteropFiles`（经 Database.Sqlite 或 Shell 直接引用传递）。
- 若新增模块在 `OnInitialized` 里访问 SQLite，纳入上述 rebuild + 文件存在性检查。

### 3. 对抗性审查（pre-push）

除 `msbuild` 编译外，**必须**验证：

- [ ] `nuget restore Shell.sln` 在干净环境可执行
- [ ] Rebuild 后 `Shell\bin\Debug\x64\SQLite.Interop.dll` 存在
- [ ] 可选：实际启动 Shell，确认登录/初始化无 DllNotFoundException

**仅编译通过 ≠ 可交付 clone 体验。**

## 给同事的临时修复

```powershell
git pull
nuget restore Shell.sln
# Visual Studio: 右键 Shell → 重新生成
Test-Path Shell\bin\Debug\x64\SQLite.Interop.dll
```

## 常见误判

| 误判 | 事实 |
|------|------|
| 缺 VC++ 运行库 | 通常是 interop 未复制，不是 CRT |
| 应把 interop 提交进 git | NuGet 复制是标准做法；用构建校验代替提交二进制 |
| AnyCPU 即可 | Shell 为 x64，interop 必须在 `x64\` 子目录 |

## 相关路径

- `Database.Sqlite/DefaultUserSeeder.cs` — 首次启动建默认用户
- `Database.Sqlite/SqliteModule.cs` — 模块初始化调用 seeder
- `Shell/Shell.csproj` — 启动项目，`PlatformTarget=x64`

## 提交规范

修复或变更与本 issue 相关代码时，commit message 与提交总结须使用中文，见 [git-commit-zh](../git-commit-zh/SKILL.md)。
