@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "fx=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%fx%\csc.exe" (
  echo Missing x64 .NET Framework compiler.
  popd
  exit /b 1
)
if not exist build mkdir build
set "common=/nologo /optimize+ /codepage:65001 /platform:x64 /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll /r:System.Xaml.dll /r:Accessibility.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /lib:"%fx%\WPF" /r:PresentationCore.dll /r:PresentationFramework.dll /r:WindowsBase.dll /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /win32manifest:src\taskbar.manifest"
"%fx%\csc.exe" %common% /target:winexe /out:build\CodexMeter.exe /win32icon:src\meter.ico src\*.cs
if errorlevel 1 goto fail
if /i "%~1"=="test" (
  "%fx%\csc.exe" %common% /target:exe /main:Tests /out:build\Tests.exe src\*.cs tests\Tests.cs
  if errorlevel 1 goto fail
  build\Tests.exe
  if errorlevel 1 goto fail
)
popd
exit /b 0
:fail
popd
exit /b 1
