#Requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    
    [string]$Platform = 'Any CPU',
    
    [switch]$SkipBuild,
    [switch]$NoZip,
    [switch]$SkipValidation
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# ============================================================
# 颜色输出函数
# ============================================================
function Write-Step([string]$Message) {
    Write-Host "==> $Message" -ForegroundColor Cyan
}

function Write-Success([string]$Message) {
    Write-Host "  ✓ $Message" -ForegroundColor Green
}

function Write-Warning([string]$Message) {
    Write-Host "  ⚠ $Message" -ForegroundColor Yellow
}

function Write-Error([string]$Message) {
    Write-Host "  ✗ $Message" -ForegroundColor Red
}

# ============================================================
# 获取 MSBuild
# ============================================================
function Find-MsBuild {
    $candidates = @()
    
    # 1. 通过 vswhere 查找
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        $candidates += & $vswhere -latest -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe'
    }
    
    # 2. 在 Program Files 中搜索
    $knownRoots = @(${env:ProgramFiles}, ${env:ProgramFiles(x86)}) | Where-Object { $_ }
    foreach ($root in $knownRoots) {
        $candidates += Get-ChildItem -Path (Join-Path $root 'Microsoft Visual Studio') -Recurse -Filter 'MSBuild.exe' -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\MSBuild\\Current\\Bin\\MSBuild\.exe$' } |
            Select-Object -ExpandProperty FullName
    }
    
    # 3. 去重并验证存在
    $msbuild = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
    if (-not $msbuild) { throw 'MSBuild not found. Install Visual Studio with MSBuild component.' }
    return $msbuild
}

# ============================================================
# 读取 PE 文件架构
# ============================================================
function Get-PeMachineType([string]$Path) {
    if (-not (Test-Path $Path)) { return $null }
    try {
        $bytes = [System.IO.File]::ReadAllBytes($Path)
        $peOffset = [BitConverter]::ToInt32($bytes, 0x3C)
        return [BitConverter]::ToUInt16($bytes, $peOffset + 4)
    } catch {
        return $null
    }
}

function Get-ArchitectureName([uint16]$MachineType) {
    switch ($MachineType) {
        0x8664 { return 'x64' }
        0x014C { return 'x86' }
        0x0200 { return 'IA64' }
        0x01C0 { return 'ARM' }
        0xAA64 { return 'ARM64' }
        default { return "Unknown(0x$("{0:X4}" -f $MachineType))" }
    }
}

# ============================================================
# 验证打包输出
# ============================================================
function Test-PackageOutput([string]$OutputDir) {
    Write-Step 'Validating build output...'
    
    $errors = @()
    $warnings = @()
    
    # 1. 检查必需文件
    $requiredFiles = @(
        'Shell.exe',
        'sqlite.db',
        'LTDMC.dll',
        'Config\plc_variables.json',
        'NLog.config',
        'AlarmConfig.json'
    )
    
    foreach ($file in $requiredFiles) {
        $fullPath = Join-Path $OutputDir $file
        if (-not (Test-Path $fullPath)) {
            $errors += "Missing required file: $file"
        }
    }
    
    # 2. 检查模块 DLL
    $moduleDlls = Get-ChildItem -Path $OutputDir -Filter 'Application.*.dll' -File -ErrorAction SilentlyContinue
    if ($moduleDlls.Count -lt 10) {
        $warnings += "Module DLL count: $($moduleDlls.Count) (expected >= 10)"
    }
    
    # 3. 检查架构一致性
    if (-not $SkipValidation) {
        $shellPath = Join-Path $OutputDir 'Shell.exe'
        $ltdmcPath = Join-Path $OutputDir 'LTDMC.dll'
        
        if ((Test-Path $shellPath) -and (Test-Path $ltdmcPath)) {
            $shellMachine = Get-PeMachineType $shellPath
            $ltdmcMachine = Get-PeMachineType $ltdmcPath
            
            if (($shellMachine -ne $null) -and ($ltdmcMachine -ne $null)) {
                $shellArch = Get-ArchitectureName $shellMachine
                $ltdmcArch = Get-ArchitectureName $ltdmcMachine
                
                if ($shellMachine -ne $ltdmcMachine) {
                    $warnings += "Architecture mismatch: Shell.exe=$shellArch, LTDMC.dll=$ltdmcArch (both must be same)"
                } else {
                    Write-Success "Architecture: $shellArch"
                }
            }
        }
    }
    
    # 4. 检查是否有 .pdb 文件 (Debug 配置需要)
    if ($Configuration -eq 'Debug') {
        $pdbFiles = Get-ChildItem -Path $OutputDir -Filter '*.pdb' -File -ErrorAction SilentlyContinue
        if ($pdbFiles.Count -eq 0) {
            $warnings += "No .pdb files found in Debug build"
        }
    }
    
    # 5. 检查配置文件是否可读
    $configFiles = @('NLog.config', 'AlarmConfig.json')
    foreach ($file in $configFiles) {
        $fullPath = Join-Path $OutputDir $file
        if (Test-Path $fullPath) {
            try {
                $content = Get-Content $fullPath -Raw -ErrorAction Stop
                if ([string]::IsNullOrWhiteSpace($content)) {
                    $warnings += "Config file is empty: $file"
                }
            } catch {
                $warnings += "Cannot read config file: $file"
            }
        }
    }
    
    # 6. 输出结果
    if ($errors.Count -gt 0) {
        foreach ($err in $errors) { Write-Error $err }
        throw "Validation failed: $($errors.Count) error(s)"
    }
    
    foreach ($warn in $warnings) { Write-Warning $warn }
    
    if ($errors.Count -eq 0 -and $warnings.Count -eq 0) {
        Write-Success "All validations passed"
    } else {
        Write-Success "Validation passed with $($warnings.Count) warning(s)"
    }
}

# ============================================================
# 获取版本信息
# ============================================================
function Get-VersionInfo([string]$FilePath) {
    if (-not (Test-Path $FilePath)) { return $null }
    try {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($FilePath)
        return @{
            ProductVersion = $info.ProductVersion
            FileVersion = $info.FileVersion
            ProductName = $info.ProductName
            CompanyName = $info.CompanyName
        }
    } catch {
        return $null
    }
}

# ============================================================
# 生成构建信息文件
# ============================================================
function Write-BuildInfo([string]$OutputDir, [string]$Configuration) {
    $buildInfo = @{
        BuildDate = (Get-Date).ToString('yyyy-MM-dd HH:mm:ss')
        Configuration = $Configuration
        Platform = $Platform
        MachineName = $env:COMPUTERNAME
        UserName = $env:USERNAME
        GitCommit = if (Get-Command git -ErrorAction SilentlyContinue) {
            try { (git rev-parse --short HEAD) 2>$null } catch { 'unknown' }
        } else { 'git not available' }
        GitBranch = if (Get-Command git -ErrorAction SilentlyContinue) {
            try { (git rev-parse --abbrev-ref HEAD) 2>$null } catch { 'unknown' }
        } else { 'git not available' }
    }
    
    $shellPath = Join-Path $OutputDir 'Shell.exe'
    if (Test-Path $shellPath) {
        $ver = Get-VersionInfo $shellPath
        if ($ver) {
            $buildInfo['ProductVersion'] = $ver.ProductVersion
            $buildInfo['FileVersion'] = $ver.FileVersion
        }
    }
    
    $jsonPath = Join-Path $OutputDir 'build_info.json'
    $buildInfo | ConvertTo-Json -Depth 10 | Set-Content -Path $jsonPath -Encoding UTF8
    Write-Success "Build info written to: build_info.json"
}

# ============================================================
# 清理旧包（修复版）
# ============================================================
function Clean-OldPackages([string]$DistRoot, [int]$KeepCount = 5) {
    # 使用 @() 确保始终返回数组，即使没有匹配项
    $packages = @(Get-ChildItem -Path $DistRoot -Directory -Filter 'Shell_*' -ErrorAction SilentlyContinue | Sort-Object Name -Descending)
    if ($packages.Count -gt $KeepCount) {
        $toDelete = $packages | Select-Object -Skip $KeepCount
        foreach ($pkg in $toDelete) {
            Write-Step "Cleaning old package: $($pkg.Name)"
            Remove-Item -LiteralPath $pkg.FullName -Recurse -Force -ErrorAction SilentlyContinue
            $zipFile = "$($pkg.FullName).zip"
            if (Test-Path $zipFile) {
                Remove-Item -LiteralPath $zipFile -Force -ErrorAction SilentlyContinue
            }
        }
    }
}

# ============================================================
# 主程序
# ============================================================
try {
    $repoRoot = Split-Path -Parent $PSScriptRoot
    $slnPath = Join-Path $repoRoot 'Shell.sln'
    
    # ============================================================
    # 根据平台调整输出路径（支持 x64）
    # ============================================================
    if ($Platform -eq 'x64') {
        $buildOutputDir = Join-Path $repoRoot "Shell\bin\x64\$Configuration"
    } elseif ($Platform -eq 'x86') {
        $buildOutputDir = Join-Path $repoRoot "Shell\bin\x86\$Configuration"
    } else {
        # Any CPU 或其他平台
        $buildOutputDir = Join-Path $repoRoot "Shell\bin\$Configuration"
    }
    
    $distRoot = Join-Path $repoRoot 'dist'
    $timestamp = Get-Date -Format 'yyyyMMdd_HHmmss'
    $platformSuffix = if ($Platform -eq 'Any CPU') { 'AnyCPU' } else { $Platform }
    $packageName = "Shell_${Configuration}_${platformSuffix}_$timestamp"
    $packageDir = Join-Path $distRoot $packageName
    $zipPath = "$packageDir.zip"
    
    Write-Step "Environment"
    Write-Host "  Repo: $repoRoot"
    Write-Host "  Configuration: $Configuration"
    Write-Host "  Platform: $Platform"
    Write-Host "  Build Output: $buildOutputDir"
    Write-Host "  Timestamp: $timestamp"
    Write-Host ""
    
    if (-not (Test-Path $slnPath)) { 
        throw "Solution not found: $slnPath" 
    }
    
    if (-not $SkipBuild) {
        $msbuild = Find-MsBuild
        Write-Step "MSBuild: $msbuild"
        
        Write-Step 'Restoring NuGet packages...'
        & $msbuild $slnPath /t:Restore /p:Configuration=$Configuration /p:Platform="$Platform" /v:minimal | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'NuGet restore failed.' }
        
        Write-Step 'Building solution...'
        & $msbuild $slnPath /t:Build /p:Configuration=$Configuration /p:Platform="$Platform" /m /v:minimal | Out-Host
        if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
    } else {
        Write-Step 'Skipped build, using existing output.'
    }
    
    $shellExe = Join-Path $buildOutputDir 'Shell.exe'
    if (-not (Test-Path $shellExe)) {
        throw "Build output not found: $shellExe"
    }
    Write-Success "Build output found: $shellExe"
    
    Test-PackageOutput -OutputDir $buildOutputDir
    
    Write-BuildInfo -OutputDir $buildOutputDir -Configuration $Configuration
    
    Write-Step "Preparing package..."
    if (Test-Path $packageDir) { 
        Remove-Item -LiteralPath $packageDir -Recurse -Force 
    }
    New-Item -ItemType Directory -Path $packageDir -Force | Out-Null
    
    Write-Step "Copying to: $packageDir"
    
    $excludePatterns = @('*.pdb', '*.xml', '*.tmp', '*.user', '*.suo', '*.vspscc')
    
    Get-ChildItem -Path $buildOutputDir -File | ForEach-Object {
        $exclude = $false
        foreach ($pattern in $excludePatterns) {
            if ($_.Name -like $pattern) { $exclude = $true; break }
        }
        if (-not $exclude) {
            Copy-Item -Path $_.FullName -Destination $packageDir -Force
        }
    }
    
    Get-ChildItem -Path $buildOutputDir -Directory | ForEach-Object {
        Copy-Item -Path $_.FullName -Destination $packageDir -Recurse -Force
    }
    
    if (-not $NoZip) {
        if (Test-Path $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
        Write-Step "Creating zip: $zipPath"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [System.IO.Compression.ZipFile]::CreateFromDirectory($packageDir, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
        Write-Success "Zip created: $zipPath"
    }
    
    Clean-OldPackages -DistRoot $distRoot -KeepCount 5
    
    $fileCount = (Get-ChildItem -Path $packageDir -Recurse -File).Count
    $dirSize = [Math]::Round((Get-ChildItem -Path $packageDir -Recurse -File | Measure-Object -Property Length -Sum).Sum / 1MB, 2)
    
    Write-Host ''
    Write-Host ('=' * 60)
    Write-Success 'Package complete!'
    Write-Host ''
    Write-Host "  Folder: $packageDir"
    Write-Host "  Files: $fileCount"
    Write-Host "  Size: $dirSize MB"
    if (-not $NoZip) {
        $zipSizeMb = [Math]::Round((Get-Item $zipPath).Length / 1MB, 2)
        Write-Host "  Zip: $zipPath ($zipSizeMb MB)"
    }
    Write-Host "  Entry: $(Join-Path $packageDir 'Shell.exe')"
    Write-Host ''
    Write-Host ('=' * 60)

} catch {
    Write-Host ''
    Write-Error "Package failed: $($_.Exception.Message)"
    Write-Host ''
    Write-Host "Stack trace:" -ForegroundColor Yellow
    Write-Host $_.ScriptStackTrace -ForegroundColor Gray
    exit 1
}

exit 0