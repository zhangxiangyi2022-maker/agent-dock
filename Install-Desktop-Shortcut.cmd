@echo off
setlocal
cd /d "%~dp0"
set "VBS=%~dp0AgentDock.vbs"
if not exist "%VBS%" (
  echo AgentDock.vbs not found in %~dp0
  pause
  exit /b 1
)
powershell -NoProfile -ExecutionPolicy Bypass -Command "$appDir = Join-Path $env:LOCALAPPDATA 'AgentDock'; New-Item -ItemType Directory -Force -Path $appDir | Out-Null; $srcIco = '%~dp0public\agentdock.ico'; $dstIco = Join-Path $appDir 'agentdock-liquid-v5.ico'; if (Test-Path $srcIco) { Copy-Item -Force $srcIco $dstIco }; $ws = New-Object -ComObject WScript.Shell; $lnkPath = [Environment]::GetFolderPath('Desktop') + '\AgentDock.lnk'; if (Test-Path $lnkPath) { Remove-Item -Force $lnkPath }; $lnk = $ws.CreateShortcut($lnkPath); $lnk.TargetPath = [IO.Path]::Combine([Environment]::GetFolderPath('System'), 'wscript.exe'); $lnk.WorkingDirectory = '%~dp0'; $lnk.Arguments = '\"%VBS%\" --dock'; $lnk.Description = 'AgentDock - Desktop AI Status Bar & Handoff Hub'; if (Test-Path $dstIco) { $lnk.IconLocation = \"$dstIco,0\" }; $lnk.Save(); Start-Process ie4uinit.exe -ArgumentList '-show' -WindowStyle Hidden -ErrorAction SilentlyContinue"
start "" wscript.exe "%VBS%" --dock
