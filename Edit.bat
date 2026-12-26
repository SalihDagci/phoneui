@echo off
chcp 65001 >nul
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%~dp0Edit.exe" (
  echo Ayarlar paneli hazirlaniyor...
  "%CSC%" /nologo /optimize /target:winexe /out:"%~dp0Edit.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0Edit.cs"
)

start "" "%~dp0Edit.exe"
