@echo off
rem Requires only the .NET Framework 4.x C# compiler that ships with Windows
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (echo csc.exe not found & exit /b 1)

"%CSC%" /nologo /target:winexe /out:ExplorerBG.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Program.cs
if errorlevel 1 exit /b 1

"%CSC%" /nologo /target:winexe /out:ExplorerBGSettings.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll /r:Microsoft.CSharp.dll Settings.cs
if errorlevel 1 exit /b 1

echo Build OK: ExplorerBG.exe, ExplorerBGSettings.exe
