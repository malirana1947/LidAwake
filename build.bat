@echo off
setlocal

set "CSC="
for /d %%D in ("%WINDIR%\Microsoft.NET\Framework64\v4.0*") do (
    if exist "%%D\csc.exe" set "CSC=%%D\csc.exe"
)
if not defined CSC (
    for /d %%D in ("%WINDIR%\Microsoft.NET\Framework\v4.0*") do (
        if exist "%%D\csc.exe" set "CSC=%%D\csc.exe"
    )
)

if not defined CSC (
    echo Error: Could not locate .NET Framework 4.x csc.exe.
    exit /b 1
)

echo Compiling LidAwake.exe with "%CSC%"...
"%CSC%" /nologo /target:winexe /optimize+ /out:"%~dp0LidAwake.exe" ^
    /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
    "%~dp0Program.cs"

if %ERRORLEVEL% equ 0 (
    echo Build succeeded: %~dp0LidAwake.exe
) else (
    echo Build failed with exit code %ERRORLEVEL%.
    exit /b %ERRORLEVEL%
)
