#!/usr/bin/env bash
# Rebuild the Neural Speak app and the one-click installer.
# Payload: setup/payload/runtime.zip is the pre-packed portable Python runtime
# (python + dpdfnet + onnxruntime + soxr); rebuild it separately if the venv
# packages change. This script refreshes setup/payload/{app.exe,bridge.py} and
# compiles the asInvoker test installer and the requireAdministrator release.
set -euo pipefail
cd "$(dirname "$0")"
ROOT="$(cd .. && pwd -W)"
CSC="/c/Program Files (x86)/Microsoft Visual Studio/2022/BuildTools/MSBuild/Current/Bin/Roslyn/csc.exe"
FW="C:/Windows/Microsoft.NET/Framework64/v4.0.30319"

# 1. app
(cd "$ROOT" && "$CSC" -nologo -langversion:latest -optimize+ -target:winexe -out:NeuralSpeak.exe \
  -win32manifest:src/app.manifest -win32icon:app.ico \
  -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Drawing.dll" \
  -r:"$FW/System.Windows.Forms.dll" -r:"$FW/System.Web.Extensions.dll" -r:"$FW/System.Management.dll" \
  src/*.cs shared/*.cs)

# 2. payload
mkdir -p payload
cp "$ROOT/NeuralSpeak.exe" payload/app.exe
cp "$ROOT/bridge.py" payload/bridge.py

# 3. setup (test = asInvoker, final = requireAdministrator)
mkdir -p dist "$ROOT/dist"
COMMON=(-nologo -langversion:latest -optimize+ -target:winexe -win32icon:../app.ico
  -resource:payload/app.exe,app.exe -resource:payload/bridge.py,bridge.py -resource:payload/runtime.zip,runtime.zip
  -r:"$FW/System.dll" -r:"$FW/System.Core.dll" -r:"$FW/System.Drawing.dll" -r:"$FW/System.Windows.Forms.dll"
  -r:"$FW/System.Web.Extensions.dll" -r:"$FW/System.IO.Compression.dll" -r:"$FW/System.IO.Compression.FileSystem.dll"
  -r:"$FW/System.Management.dll"
  src/SetupProgram.cs src/SetupForm.cs src/SetupInstaller.cs src/SetupUi.cs
  ../shared/Theme.cs ../shared/FlatButton.cs ../shared/Models.cs ../shared/ModelStore.cs ../shared/Settings.cs)
"$CSC" "${COMMON[@]}" -out:dist/NeuralSpeakSetupTest.exe -win32manifest:src/app-test.manifest
"$CSC" "${COMMON[@]}" -out:"$ROOT/dist/NeuralSpeakSetup.exe" -win32manifest:src/app.manifest
echo "Built $ROOT/dist/NeuralSpeakSetup.exe"
