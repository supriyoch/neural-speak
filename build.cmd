@echo off
setlocal
set FW=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
set CSC=C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe
if not exist "%CSC%" set CSC=%FW%\csc.exe
"%CSC%" -nologo -langversion:latest -optimize+ -target:winexe -out:NeuralSpeak.exe ^
  -win32manifest:src\app.manifest -win32icon:app.ico ^
  -r:"%FW%\System.dll" -r:"%FW%\System.Core.dll" -r:"%FW%\System.Drawing.dll" ^
  -r:"%FW%\System.Windows.Forms.dll" -r:"%FW%\System.Web.Extensions.dll" ^
  -r:"%FW%\System.Management.dll" ^
  src\*.cs shared\*.cs
if errorlevel 1 (
  echo BUILD FAILED
  exit /b 1
)
echo Built NeuralSpeak.exe
