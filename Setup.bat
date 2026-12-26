@echo off
chcp 65001 >nul
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo [HATA] .NET Framework 4.x bulunamadi.
  pause
  exit /b 1
)

if not exist "%~dp0helper.exe" (
  echo PhoneUi yardimci bilesenleri hazirlaniyor...
  "%CSC%" /nologo /optimize /out:"%~dp0helper.exe" /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0helper.cs"
)

if not exist "%~dp0Edit.exe" (
  "%CSC%" /nologo /optimize /target:winexe /out:"%~dp0Edit.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0Edit.cs"
)

if not exist "%~dp0Setup.exe" (
  "%CSC%" /nologo /optimize /target:winexe /out:"%~dp0Setup.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0Setup.cs"
)

start "" "%~dp0Setup.exe"
