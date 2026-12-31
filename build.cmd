@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" (
  echo Missing x64 .NET Framework compiler.
  popd
  exit /b 1
)
set "output=build"
set "language="
if /i "%~1"=="en" (
  set "output=build\en"
  set "language=/define:ENGLISH"
)
if not exist "%output%" mkdir "%output%"
set "common=%language% /nologo /optimize+ /codepage:65001 /platform:x64 /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Xaml.dll /r:Accessibility.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /lib:"%fx%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /win32manifest:src\taskbar.manifest"
if /i not "%~1"=="en" set "common=%common:src\=src-zh\% /r:System.Numerics.dll /r:System.Numerics.Vectors.dll /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll /r:"%SystemRoot%\System32\WinMetadata\Windows.Foundation.winmd" /r:"%SystemRoot%\System32\WinMetadata\Windows.System.winmd" /r:"%SystemRoot%\System32\WinMetadata\Windows.UI.winmd" /r:"%SystemRoot%\System32\WinMetadata\Windows.Graphics.winmd""
if /i "%~1"=="en" (
  "%fx%\csc.exe" %common% /target:winexe /out:%output%\CodexMeter.exe /win32icon:src\meter.ico src\*.cs
) else (
  "%fx%\csc.exe" %common% /target:winexe /out:%output%\CodexMeter.exe /win32icon:src-zh\meter.ico src-zh\*.cs
)
if errorlevel 1 goto fail
if /i "%~1"=="test" goto tests
if /i "%~2"=="test" goto tests
popd
exit /b 0
:tests
if /i "%~1"=="en" (
  "%fx%\csc.exe" %common% /target:exe /main:Tests /out:%output%\Tests.exe src\*.cs tests\Tests.cs
  if errorlevel 1 goto fail
  %output%\Tests.exe
) else (
  "%fx%\csc.exe" %common% /target:exe /main:QuotaTests /out:%output%\Tests.exe /win32icon:src-zh\meter.ico src-zh\*.cs src-zh\tests\QuotaTests.cs
  if errorlevel 1 goto fail
  pushd "%output%" || goto fail
  Tests.exe
  if errorlevel 1 (
    popd
    goto fail
  )
  popd
)
if errorlevel 1 goto fail
popd
exit /b 0
:fail
popd
exit /b 1
