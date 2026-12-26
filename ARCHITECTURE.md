# PhoneUi — Teknik Mimari Dokümantasyonu

Bu belge `PhoneUi` projesinin dosya yapısını, süreç mimarisini, haberleşme protokolünü ve yerel Windows entegrasyonlarını açıklar.

---

## Dosya Yapısı

| Dosya | Açıklama |
| :--- | :--- |
| [Setup.exe](Setup.exe) / [Setup.cs](Setup.cs) | 4 adımlı Windows Forms kurulum sihirbazı (Node.js kontrolü, Statik IP rehberi, Startup, Firewall, Kısayollar). |
| [Edit.exe](Edit.exe) / [Edit.cs](Edit.cs) | Windows Forms ayar ve servis yönetim paneli (Başlat/Durdur/Yenile, Startup, IP/Port, PIN sıfırlama). |
| [Start.bat](Start.bat) | Güncel yerel IP ve portu otomatik algılayıp servisi arka planda başlatan manuel başlatıcı. |
| [server.js](server.js) | Harici bağımlılıksız Node.js HTTP + RFC 6455 WebSocket sunucusu (`/ws` ve `/ws-screen`). |
| [helper.cs](helper.cs) / `helper.exe` | Win32/COM/NVML/PDH yerel yardımcı (3 kalıcı işçi modunda çalışır). |
| [public/index.html](public/index.html) | Tek dosyalı responsive PWA arayüzü (Kumanda, Touchpad, Klavye, Monitör). |
| [public/manifest.json](public/manifest.json) | PWA manifest yapılandırması. |
| [public/icon.svg](public/icon.svg) | Uygulama ve ana ekran ikonu. |
| [config.json](config.json) | Sunucu portu (`8765`), 4 haneli PIN ve opsiyonel `preferredIp` ayarı. |
| [PhoneUi_Sessiz.vbs](PhoneUi_Sessiz.vbs) | `node server.js` sürecini CMD penceresi açmadan başlatır. |

---

## Süreç ve İşçi (Worker) Mimarisi

Sunucu, yoğun ekran yakalama veya donanım taramalarının fare/klavye gecikmesini etkilememesi için `helper.exe` sürecini **3 izole kanal** üzerinden yönetir:

1. **`inputWorker` (Kalıcı JSON stdin/stdout):**
   * Ses, mikrofon, parlaklık, uygulama mikseri, çıkış aygıtı, fare ve klavye komutlarını `< 1 ms` tepki süresiyle işler.
2. **`streamWorker` (`helper.exe --stream`, Ham İkili stdout):**
   * 4-bayt little-endian uzunluk başlığı + ham JPEG baytları döndürür (Base64/JSON yükü yoktur).
   * `/ws-screen` WebSocket bağlantısı `TCP_NODELAY` ve **2 karelik akış kredisi (pipeline)** ile çalışır.
3. **`telemetryWorker` (İsteğe Bağlı / Lazy JSON Worker):**
   * Yalnızca `Monitör` sekmesi açıkken saniyede 1 kez (`1 Hz`) çağrılır.

---

## Yerel Windows API Entegrasyonları (`helper.cs`)

* **Ses & Çıkış Aygıtı:**
  * `IMMDeviceEnumerator`, `IAudioEndpointVolume`, `IAudioSessionManager2`, `ISimpleAudioVolume` (Windows Core Audio WASAPI).
  * `IPolicyConfig` (`SetDefaultEndpoint`) ile varsayılan oynatma aygıtını (`eConsole`, `eMultimedia`, `eCommunications`) anında değiştirir.
  * Uygulama ikonları `Icon.ExtractAssociatedIcon` ile çıkarılıp PNG Base64 olarak bellek içi `IconCache` sözlüğünde tutulur.
* **Ekran Parlaklığı:**
  * Dizüstü panelleri için WMI (`WmiMonitorBrightness` / `WmiMonitorBrightnessMethods`), harici monitörler için `dxva2.dll` (`DDC/CI`).
* **Yüksek Hızlı Ekran Yakalama:**
  * `SetProcessDPIAware()` + `CreateCompatibleDC` + `CreateDIBSection` + `StretchBlt` (`COLORONCOLOR`) ile doğrudan ekran DC'sinden hedef çözünürlüğe tek geçişte ölçekler ve `DrawIconEx` ile canlı fare imlecini kareye çizer.
* **Fare & Sanal Klavye:**
  * `SendInput` (`MOUSEEVENTF_MOVE`, `LEFTDOWN/UP`, `RIGHTDOWN/UP`, `WHEEL`, `KEYEVENTF_UNICODE` ve VK kombinasyonları).
  * `[STAThread]` üzerinde `Clipboard.SetText` + `Ctrl+V` ile telefondan gönderilen metni yapıştırır.
* **Donanım Telemetrisi:**
  * **CPU:** Node.js `os.cpus()` üzerinden çekirdek bazlı (`C1..CN`) zaman farkı hesaplaması.
  * **GPU:** `nvml.dll` (`nvmlDeviceGetUtilizationRates`, `MemoryInfo`, `Temperature`, `FanSpeed`, `PowerUsage`, `ClockInfo`).
  * **RAM:** Win32 `GlobalMemoryStatusEx`.
  * **Disk G/Ç:** `pdh.dll` (`\PhysicalDisk(_Total)\Disk Read Bytes/sec`, `Disk Write Bytes/sec`, `% Idle Time`) + `DriveInfo.GetDrives()`.
  * **Ağ:** `NetworkInterface.GetAllNetworkInterfaces()` IPv4 istatistikleri üzerinden anlık `downBps` / `upBps`.

---

## WebSocket Komutları (`/ws`)

* **Kimlik Doğrulama:** `set_pin` (ilk kurulumda `config.json` boşsa), `auth` (`pin` doğrulaması; başarılı olunca `streamToken` döner).
* **Kontrol:** `get_state`, `set_volume`, `toggle_mute`, `toggle_mic`, `set_brightness`, `set_app_volume`, `set_app_mute`, `set_audio_device`, `lock`, `sleep`, `open_url`.
* **Girdi:** `mouse_move`, `mouse_down`, `mouse_up`, `mouse_click`, `mouse_scroll`, `mouse_abs`, `osk_key`, `paste_text`, `type_text`, `key`.
* **Telemetri & Görev Yöneticisi:** `get_telemetry`, `kill_process` (kritik Windows sistem süreçleri korumalıdır).

---

## Derleme Komutu

[helper.cs](helper.cs) üzerinde değişiklik yapıldığında `helper.exe` dosyasını yeniden derlemek için:

```powershell
& "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize /out:"helper.exe" /r:System.Web.Extensions.dll /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll "helper.cs"
```
