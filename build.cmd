@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%ROOT%modern\BuildControllerEngine.ps1" -OriginalEngine "%ROOT%app\RazerPadFan.exe" -OutputEngine "%ROOT%app\RazerPadFan.ControllerEngine.exe"
if errorlevel 1 exit /b 1
pushd "%ROOT%modern"
"%CSC%" /nologo /optimize+ /target:winexe /out:"%ROOT%app\RazerPad Control.exe" /resource:cpu.png /resource:gpu.png /resource:fan.png /resource:pad.png Finish.cs Thermal.cs LightLibrary.cs LightControls.cs LightPage.cs
set "RESULT=%ERRORLEVEL%"
popd
exit /b %RESULT%
