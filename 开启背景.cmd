@echo off
set "LNK=%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup\ExplorerBG.lnk"
powershell -NoProfile -Command "$s=(New-Object -ComObject WScript.Shell).CreateShortcut('%LNK%'); $s.TargetPath='%~dp0ExplorerBG.exe'; $s.WorkingDirectory='%~dp0'; $s.Save()"
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v ExplorerBG /t REG_SZ /d "\"%~dp0ExplorerBG.exe\"" /f >nul
start "" "%~dp0ExplorerBG.exe"
