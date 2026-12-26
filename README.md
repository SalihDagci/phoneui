# PhoneUi

Telefonundan (iPhone / Android / Tablet / Tarayıcı) aynı Wi-Fi ağı üzerinden Windows bilgisayarını sıfıra yakın gecikmeyle yönetmeni sağlayan, harici bağımlılığı olmayan yerel web uygulaması (PWA) ve kontrol servisi.

---

## Özellikler

### 1. Kumanda
* **Ana Ses & Ekran Parlaklığı:** iOS Denetim Merkezi tarzı yatay kapsül kaydırıcılar (WMI + harici monitörler için DDC/CI desteği).
* **Hoparlör & Mikrofon:** Tek dokunuşla açma/kapama ve anlık durum göstergesi.
* **Ses Çıkış Aygıtı Seçici:** Windows'taki aktif ses çıkış aygıtları arasında anlık geçiş (`IPolicyConfig`).
* **Uygulama Mikseri:** Aktif ses çıkışı olan her uygulama için uygulama ikonu, iPhone tarzı dikey ses çubuğu, aç/kapat butonu ve **göz ikonu** ile pasife alıp listenin en altına gönderme (`localStorage` kalıcılığı).
* **Medya & Masaüstü Kısayolları:** Oynat/Duraklat, Önceki/Sonraki, `10 sn` ileri/geri (`J/L`), video sessiz (`M`), `Alt+Tab`, `Win+Tab`, `Win+D`, `Ctrl+C/V/Z`, Tam Ekran (`F`), Yenile (`F5`), `Alt+F4`.
* **Güç Menüsü:** Sol üstteki güç butonundan `Ekranı Kilitle` ve `Uyku Moduna Al`.

### 2. Touchpad & Canlı Ekran Paylaşımı
* **Canlı Ekran Yansıtma:** Çoklu monitör desteği (`Tümü`, `Ekran 1`, `Ekran 2`), aç/kapat (`Paylaşımı Kapat`), tam ekran (`Büyüt`) ve **2 parmak pinch-to-zoom (`1.0x – 6.0x`) + çift dokunma (`2.5x`) + gezinme**.
* **Ayrı Dokunmatik Alan (Touchpad):**
  * 1 parmak sürükle: İmleç hareketi (`1x / 2x / 3x` hız).
  * 1 parmak dokun: Sol tık · 2 kez hızlı dokun: Çift tık.
  * 2. dokunuşta basılı tutup sürükle: Sol tık basılı tutarak toplu seçim / pencere taşıma.
  * 2 parmak dikey sürükle: Kaydırma · 2 parmak dokun: Sağ tık.
  * **`Sol Tık (Basılı Tut)`** ve **`Sağ Tık`** butonları touchpad ile aynı anda (çoklu dokunma) çalışır.

### 3. Klavye
* **Windows Sanal Klavye (TR-Q):** `Esc`, `F1–F12`, `Ins`, `Home`, `PgUp`, `Del`, `End`, `PgDn`, `PrtSc`, tüm Türkçe karakterler (`ğ, ü, ş, i, ı, ö, ç`), yapışkan `Shift`, `Caps`, `Ctrl`, `⊞ Win`, `Alt`, `AltGr`, `⌫` ve yön tuşları.
* **PC Tarayıcısında Link Aç:** Girilen URL'yi doğrudan Windows varsayılan tarayıcısında açar.
* **Kopyalanan Metni PC'ye Yapıştır:** Telefondan kopyalanan metni Windows panosuna yazar ve otomatik `Ctrl+V` ile yapıştırır.

### 4. Monitör (Canlı Görev Yöneticisi)
* **İşlemci (CPU):** Toplam `%`, GHz hızı, işlem sayısı, çalışma süresi, 60 saniyelik canlı grafik ve tüm mantıksal çekirdeklerin (`C1–C12...`) anlık yük barları.
* **Grafik (GPU):** Doğrudan `nvml.dll` üzerinden GPU `%`, sıcaklık (`°C`), güç (`W`), fan (`%`), saat hızı (`MHz`), VRAM kullanımı ve 60 sn grafik.
* **Bellek (RAM):** Fiziksel kullanılan/boş GB, adanmış sanal bellek (`Commit`) ve 60 sn grafik.
* **İnternet & Disk:** Anlık indirme/yükleme hızları, toplam trafik, disk aktif süresi, okuma/yazma hızları (`PDH`) ve tüm sabit sürücülerin doluluk çubukları.
* **Canlı İşlemler:** `CPU %` / `RAM` sıralama, arama ve onaylı `Sonlandır` butonu.

---

## Kurulum ve Kullanım (Universal Paket)

Bu klasörü `.zip` yapıp başka bir Windows 10/11 bilgisayara gönderebilirsin. Hiç teknik bilgisi olmayan bir kullanıcı bile 3 dosya ile her şeyi yönetebilir:

1. **`Setup.bat` (İlk Kurulum Sihirbazı — Çift Tıkla):**
   * İlk çalıştırmada `Setup.exe`, `Edit.exe` ve `helper.exe` dosyalarını doğrudan kendi bilgisayarındaki Windows `.NET` derleyicisiyle kaynak koddan oluşturur (böylece GitHub/ZIP indirmelerinde imzasız `.exe` kaynaklı yanlış virüs uyarıları oluşmaz) ve kurulum sihirbazını açar.
   * **Adım 1:** Sistem kontrolü yapar; `Node.js` kurulu değilse tek tıkla (`winget`) otomatik kurulum başlatır ve bitince ekranı yeniler.
   * **Adım 2:** Bilgisayarın yerel IP'sini otomatik bulur, **Statik IP tanımlı mı?** diye sorar ve tanımlı değilse adım adım nasıl sabitleneceğini gösterir (tek tıkla Windows Ağ Ayarları'nı açar).
   * **Adım 3:** **Windows açılışında otomatik başlatma**, **Windows Güvenlik Duvarı (Firewall) izni**, **Masaüstü kısayolları** ve **Port** seçimini yapar.
   * **Adım 4:** Telefondan girilecek `http://<IP>:<PORT>` adresini gösterir, servisi başlatır ve tarayıcıda açar.
2. **`Start.bat` (Manuel Başlatma):**
   * Servis kapalıysa veya elle yeniden başlatmak istersen çalıştır; otomatik olarak güncel yerel IP adresini ve portu ekrana yazar.
3. **`Edit.bat` / `Edit.exe` (Ayarlar & Servis Yönetimi):**
   * Windows Forms arayüzüyle servisi **Başlat / Durdur / Yeniden Başlat**, **Windows otomatik başlatmayı aç/kapat**, **IP / Port değiştir**, **Güvenlik Duvarı izni ekle** ve **PIN değiştir/sıfırla** işlemlerini tek pencereden yapmanı sağlar.

### Telefondan İlk Bağlantı
* Tarayıcıdan `http://<PC-YEREL-IP>:8765` adresini aç.
* İlk açılışta iPhone kilit ekranı üzerinden **4 haneli yeni bir PIN** oluştur; PIN [config.json](config.json) dosyasına kaydedilir.
* iPhone Safari'de **Paylaş → Ana Ekrana Ekle** ile uygulama ikonu olarak ana ekrana ekleyebilirsin.

---

## Mimari Özet

```
iPhone / Tarayıcı (public/index.html)
   ├── HTTP GET /            -> Statik PWA arayüzü
   ├── WS /ws                -> PIN doğrulama, ses, klavye, fare, monitör telemetrisi
   └── WS /ws-screen         -> İkili (binary) JPEG ekran akışı
           │
           ▼
     Node.js (server.js)
       ├── inputWorker       -> helper.exe (ses, parlaklık, fare, klavye, aygıt seçimi)
       ├── telemetryWorker   -> helper.exe (GPU NVML, Disk PDH, RAM, Ağ, İşlemler)
       └── streamWorker      -> helper.exe --stream (DIBSection + StretchBlt JPEG akışı)
```

Teknik detaylar için [ARCHITECTURE.md](ARCHITECTURE.md) dosyasına bakabilirsin.

---

## Ekran Görüntüleri

| PIN Kilit Ekranı | Kumanda & Mikser | Touchpad & Canlı Ekran | Windows Sanal Klavye | Canlı Sistem Monitörü |
| :---: | :---: | :---: | :---: | :---: |
| <img src="docs/screenshots/lock.png" width="180" alt="PIN Kilit Ekranı"/> | <img src="docs/screenshots/kumanda.png" width="180" alt="Kumanda ve Mikser"/> | <img src="docs/screenshots/touchpad.png" width="180" alt="Touchpad ve Canlı Ekran"/> | <img src="docs/screenshots/klavye.png" width="180" alt="Windows Sanal Klavye"/> | <img src="docs/screenshots/monitor.png" width="180" alt="Canlı Sistem Monitörü"/> |

---

## Güvenlik & Şeffaflık

* **VirusTotal Tarama Sonucu:** [VirusTotal Raporunu Görüntüle](https://www.virustotal.com/gui/file/6dd1e1db99fb7874caaee1fb8c129945a1c9763dbf082320491354399658150a)
* **Sıfır Hazır `.exe`:** GitHub deposu ve ZIP paketi önceden derlenmiş hiçbir `.exe` içermez; tüm ikili dosyalar [Setup.bat](Setup.bat) çalıştırıldığında kendi bilgisayarınızdaki Windows `.NET` derleyicisiyle açık kaynak `.cs` dosyalarından üretilir.
* **Yerel Ağ & PIN Koruması:** Yalnızca yerel Wi-Fi ağınızda çalışır ve iPhone tarzı 4 haneli PIN doğrulaması olmadan hiçbir komut kabul etmez.
