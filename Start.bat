@echo off
chcp 65001 >nul
cd /d "%~dp0"

where node >nul 2>&1
if errorlevel 1 (
  echo [HATA] Node.js kurulu degil! Lutfen once Setup.bat dosyasini calistirin.
  pause
  exit /b 1
)

if not exist "%~dp0helper.exe" (
  set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
  if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
  echo helper.exe derleniyor...
  "%CSC%" /nologo /optimize /out:"%~dp0helper.exe" /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "%~dp0helper.cs"
)

if exist phoneui.pid (
  set /p OLDPID=<phoneui.pid
  taskkill /F /PID %OLDPID% >nul 2>&1
  del phoneui.pid >nul 2>&1
)
taskkill /F /IM helper.exe >nul 2>&1

wscript.exe "%~dp0PhoneUi_Sessiz.vbs"
timeout /t 1 /nobreak >nul

echo.
echo ============================================
echo   PhoneUi arka planda baslatildi!
echo ============================================
node -e "const fs=require('fs'),os=require('os'); let cfg={port:8765,pin:'',preferredIp:''}; try{cfg={...cfg,...JSON.parse(fs.readFileSync('config.json','utf8'))};}catch{} const nets=os.networkInterfaces(); const ips=[]; for(const n of Object.keys(nets)){ if(/vEthernet|WSL|Hyper-V|Virtual/i.test(n)) continue; for(const a of nets[n]){ if(a.family==='IPv4' && !a.internal) ips.push(a.address); } } if(cfg.preferredIp && !ips.includes(cfg.preferredIp)) ips.unshift(cfg.preferredIp); if(!ips.length) ips.push('127.0.0.1'); console.log('  Port : ' + cfg.port); ips.forEach(ip=>console.log('  URL  : http://' + ip + ':' + cfg.port)); console.log('  PIN  : ' + (cfg.pin ? 'Ayarli (4 rakam)' : 'Ilk giriste olusturulacak'));"
echo ============================================
echo.
pause
