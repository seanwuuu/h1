@echo off
setlocal enabledelayedexpansion

cd /d "%~dp0"

set "CONFIG=Release"
set "PLATFORM=Any CPU"
set "NOZIP="
set "SKIPBUILD="

:parse_args
if "%~1"=="" goto :end_parse
if /i "%~1"=="Debug" set "CONFIG=Debug" & shift & goto :parse_args
if /i "%~1"=="Release" set "CONFIG=Release" & shift & goto :parse_args
if /i "%~1"=="x86" set "PLATFORM=x86" & shift & goto :parse_args
if /i "%~1"=="x64" set "PLATFORM=x64" & shift & goto :parse_args
if /i "%~1"=="AnyCPU" set "PLATFORM=Any CPU" & shift & goto :parse_args
if /i "%~1"=="-nozip" set "NOZIP=-NoZip" & shift & goto :parse_args
if /i "%~1"=="-skipbuild" set "SKIPBUILD=-SkipBuild" & shift & goto :parse_args
if /i "%~1"=="-?" goto :help
if /i "%~1"=="-h" goto :help
if /i "%~1"=="--help" goto :help
echo Unknown argument: %~1
shift & goto :parse_args
:end_parse

cls
echo ============================================================
echo   Shell Build & Package Tool
echo ============================================================
echo   Configuration: %CONFIG%
echo   Platform:      %PLATFORM%
echo   Skip Build:    %SKIPBUILD%
echo   No Zip:        %NOZIP%
echo ============================================================
echo.

REM 传递带空格的平台参数时加双引号
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0package.ps1" -Configuration %CONFIG% -Platform "%PLATFORM%" %SKIPBUILD% %NOZIP%
set EXITCODE=%ERRORLEVEL%

echo.
if %EXITCODE% NEQ 0 (
    echo [失败] 打包未成功完成，退出码: %EXITCODE%
    echo 请检查上方错误信息。
) else (
    echo [成功] 打包已完成，输出在 dist 目录。
)

echo.
pause
exit /b %EXITCODE%

:help
echo.
echo Usage: build.bat [OPTIONS]
echo.
echo Options:
echo   Debug          Build in Debug configuration (default: Release)
echo   Release        Build in Release configuration
echo   x86            Build for 32-bit
echo   x64            Build for 64-bit
echo   AnyCPU         Build for Any CPU (default)
echo   -nozip         Skip creating zip file
echo   -skipbuild     Skip build, use existing output
echo   -? / -h / --help  Show this help
echo.
echo Examples:
echo   build.bat                         Build Release Any CPU with zip
echo   build.bat Debug                   Build Debug Any CPU with zip
echo   build.bat x64                     Build Release x64 with zip
echo   build.bat x86 -nozip              Build Release x86 without zip
echo.
pause
exit /b 0