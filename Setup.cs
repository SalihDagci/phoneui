using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;

[assembly: AssemblyTitle("PhoneUi Setup Wizard")]
[assembly: AssemblyDescription("Interactive setup wizard for PhoneUi")]
[assembly: AssemblyProduct("PhoneUi")]
[assembly: AssemblyCompany("PhoneUi")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PhoneUiSetup
{
    public class SetupForm : Form
    {
        readonly string appDir;
        readonly string configPath;
        readonly string startupVbsPath;

        int step = 0;
        Panel[] pages;
        Label lblTitle, lblSub, lblStepBadge;
        Button btnBack, btnNext;

        // Step 0 controls
        Label lblNodeStatus, lblHelperStatus;
        Button btnInstallNode;

        // Step 1 controls
        RadioButton rbStaticYes, rbStaticNo;
        TextBox txtDetectedIps;
        Panel pnlStaticGuide;
        Button btnOpenNetSettings;

        // Step 2 controls
        CheckBox chkAutoStart, chkFirewall, chkDesktopShortcut;
        NumericUpDown numPort;

        // Step 3 controls
        Label lblFinalUrl;
        CheckBox chkStartNow;

        static readonly Color BgDark = Color.FromArgb(11, 14, 20);
        static readonly Color CardDark = Color.FromArgb(22, 27, 38);
        static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        static readonly Color OkGreen = Color.FromArgb(16, 185, 129);
        static readonly Color WarnAmber = Color.FromArgb(245, 158, 11);
        static readonly Color TextLight = Color.FromArgb(243, 244, 246);
        static readonly Color TextMuted = Color.FromArgb(156, 163, 175);

        public SetupForm()
        {
            appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            configPath = Path.Combine(appDir, "config.json");
            startupVbsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "PhoneUi.vbs"
            );

            Text = "PhoneUi Kurulum Sihirbazı";
            Size = new Size(560, 480);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextLight;
            Font = new Font("Segoe UI", 9.5f);

            BuildChrome();
            BuildPages();
            ShowStep(0);
        }

        void BuildChrome()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 78, BackColor = CardDark, Padding = new Padding(20, 14, 20, 10) };
            lblStepBadge = new Label
            {
                Text = "ADIM 1 / 4",
                ForeColor = AccentBlue,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 10)
            };
            lblTitle = new Label
            {
                Text = "PhoneUi Kurulumuna Hoş Geldiniz",
                ForeColor = TextLight,
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                AutoSize = true,
                Location = new Point(20, 27)
            };
            lblSub = new Label
            {
                Text = "Telefonunuzdan bilgisayarınızı kontrol etmek için hızlı kurulum",
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f),
                AutoSize = true,
                Location = new Point(20, 53)
            };
            header.Controls.AddRange(new Control[] { lblStepBadge, lblTitle, lblSub });
            Controls.Add(header);

            var footer = new Panel { Dock = DockStyle.Bottom, Height = 58, BackColor = CardDark, Padding = new Padding(16, 12, 16, 12) };
            btnBack = new Button
            {
                Text = "← Geri",
                Width = 95,
                Height = 34,
                Location = new Point(16, 12),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 42, 56),
                ForeColor = TextLight
            };
            btnBack.FlatAppearance.BorderColor = Color.FromArgb(55, 65, 81);
            btnBack.Click += (s, e) => ShowStep(step - 1);

            btnNext = new Button
            {
                Text = "İleri →",
                Width = 135,
                Height = 34,
                Location = new Point(395, 12),
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnNext.FlatAppearance.BorderSize = 0;
            btnNext.Click += OnNextClick;

            footer.Controls.AddRange(new Control[] { btnBack, btnNext });
            Controls.Add(footer);
        }

        void BuildPages()
        {
            pages = new Panel[4];
            for (int i = 0; i < 4; i++)
            {
                pages[i] = new Panel
                {
                    Location = new Point(0, 78),
                    Size = new Size(544, 305),
                    Padding = new Padding(22, 16, 22, 12),
                    Visible = false
                };
                Controls.Add(pages[i]);
            }

            // ---- STEP 0: System Check ----
            var p0 = pages[0];
            var lblIntro = new Label
            {
                Text = "Bu sihirbaz PhoneUi'yi bilgisayarınıza kurar ve telefonunuzdan (iPhone / Android) tek dokunuşla bağlanmanız için gerekli ayarları yapar.",
                Location = new Point(22, 14),
                Size = new Size(498, 42),
                ForeColor = TextMuted
            };
            lblNodeStatus = new Label
            {
                Location = new Point(22, 72),
                Size = new Size(498, 28),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            btnInstallNode = new Button
            {
                Text = "Node.js'i Otomatik Kur (Yükle)",
                Location = new Point(22, 106),
                Size = new Size(240, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = WarnAmber,
                ForeColor = Color.Black,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Visible = false
            };
            btnInstallNode.FlatAppearance.BorderSize = 0;
            btnInstallNode.Click += (s, e) =>
            {
                try
                {
                    btnInstallNode.Enabled = false;
                    btnInstallNode.Text = "Kuruluyor, CMD'yi bekleyin...";
                    var proc = new Process
                    {
                        StartInfo = new ProcessStartInfo(
                            "cmd.exe",
                            "/c title PhoneUi - Node.js Kurulumu & echo Node.js indiriliyor ve kuruluyor, lutfen bekleyin... & winget install -e --id OpenJS.NodeJS.LTS --accept-package-agreements --accept-source-agreements"
                        )
                        { UseShellExecute = true },
                        EnableRaisingEvents = true
                    };
                    proc.Exited += (s2, e2) =>
                    {
                        BeginInvoke((Action)(() =>
                        {
                            btnInstallNode.Enabled = true;
                            btnInstallNode.Text = "Node.js'i Otomatik Kur (Yükle)";
                            CheckPrerequisites();
                        }));
                    };
                    proc.Start();
                }
                catch
                {
                    btnInstallNode.Enabled = true;
                    btnInstallNode.Text = "Node.js'i Otomatik Kur (Yükle)";
                    Process.Start(new ProcessStartInfo("https://nodejs.org/") { UseShellExecute = true });
                }
            };

            lblHelperStatus = new Label
            {
                Location = new Point(22, 152),
                Size = new Size(498, 28),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            var lblNote0 = new Label
            {
                Text = "İpucu: Kurulum sonrasında ayarları istediğiniz zaman değiştirmek için klasördeki Edit.exe'yi, manuel başlatmak için Start.bat'ı kullanabilirsiniz.",
                Location = new Point(22, 200),
                Size = new Size(498, 45),
                ForeColor = TextMuted
            };
            p0.Controls.AddRange(new Control[] { lblIntro, lblNodeStatus, btnInstallNode, lblHelperStatus, lblNote0 });

            // ---- STEP 1: Static IP Check & Guide ----
            var p1 = pages[1];
            var lblIpHead = new Label
            {
                Text = "Kullanılacak Yerel IP Adresi (Otomatik algılandı, isterseniz düzenleyin):",
                Location = new Point(22, 10),
                AutoSize = true,
                ForeColor = TextMuted
            };
            txtDetectedIps = new TextBox
            {
                Location = new Point(22, 32),
                Size = new Size(498, 26),
                ReadOnly = false,
                BackColor = CardDark,
                ForeColor = OkGreen,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 10.5f, FontStyle.Bold),
                Text = GetLocalIpv4List()[0]
            };
            var lblQ = new Label
            {
                Text = "Bilgisayarınızda Statik (Sabit) Yerel IP tanımlı mı?",
                Location = new Point(22, 68),
                AutoSize = true,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            rbStaticYes = new RadioButton
            {
                Text = "Evet, statik IP tanımlı (IP adresim değişmez)",
                Location = new Point(24, 94),
                AutoSize = true,
                Checked = true
            };
            rbStaticNo = new RadioButton
            {
                Text = "Hayır / Bilmiyorum (Nasıl sabitleneceğini göster)",
                Location = new Point(24, 118),
                AutoSize = true
            };
            rbStaticYes.CheckedChanged += (s, e) => pnlStaticGuide.Visible = rbStaticNo.Checked;
            rbStaticNo.CheckedChanged += (s, e) => pnlStaticGuide.Visible = rbStaticNo.Checked;

            pnlStaticGuide = new Panel
            {
                Location = new Point(22, 146),
                Size = new Size(498, 145),
                BackColor = CardDark,
                Visible = false,
                Padding = new Padding(10)
            };
            var lblGuide = new Label
            {
                Text =
                    "Neden Statik IP? Modem yeniden başlarsa PC'nin IP'si değişebilir.\n" +
                    "1. En Kolay Yol: Modem arayüzünden (192.168.1.1) DHCP Rezervasyonu ile bu PC'ye sabit IP atayın.\n" +
                    "2. Windows'tan: Ayarlar → Ağ ve İnternet → Ethernet/Wi-Fi → IP ataması 'Düzenle' → 'El ile' seçip IPv4'ü açın.",
                Location = new Point(10, 8),
                Size = new Size(478, 92),
                ForeColor = TextLight,
                Font = new Font("Segoe UI", 8.8f)
            };
            btnOpenNetSettings = new Button
            {
                Text = "Windows Ağ Ayarlarını Aç",
                Location = new Point(10, 105),
                Size = new Size(195, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = AccentBlue,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnOpenNetSettings.FlatAppearance.BorderSize = 0;
            btnOpenNetSettings.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:network") { UseShellExecute = true }); } catch { }
            };
            pnlStaticGuide.Controls.AddRange(new Control[] { lblGuide, btnOpenNetSettings });
            p1.Controls.AddRange(new Control[] { lblIpHead, txtDetectedIps, lblQ, rbStaticYes, rbStaticNo, pnlStaticGuide });

            // ---- STEP 2: Options (Auto-start, Firewall, Port, Shortcut) ----
            var p2 = pages[2];
            chkAutoStart = new CheckBox
            {
                Text = "Windows açıldığında PhoneUi otomatik olarak başlasın (Önerilen)",
                Location = new Point(22, 18),
                Size = new Size(498, 26),
                Checked = true,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold)
            };
            chkFirewall = new CheckBox
            {
                Text = "Windows Güvenlik Duvarı'nda (Firewall) bağlantı izni ver (Önerilen)",
                Location = new Point(22, 54),
                Size = new Size(498, 26),
                Checked = true
            };
            chkDesktopShortcut = new CheckBox
            {
                Text = "Masaüstüne 'PhoneUi Başlat' ve 'PhoneUi Ayarlar' kısayolu ekle",
                Location = new Point(22, 88),
                Size = new Size(498, 26),
                Checked = true
            };
            var lblPort = new Label
            {
                Text = "Bağlantı Portu:",
                Location = new Point(22, 134),
                AutoSize = true
            };
            numPort = new NumericUpDown
            {
                Location = new Point(135, 131),
                Width = 90,
                Minimum = 1024,
                Maximum = 65535,
                Value = ReadPortFromConfig(),
                BackColor = CardDark,
                ForeColor = TextLight
            };
            var lblNote2 = new Label
            {
                Text = "Not: Otomatik başlatma penceresiz ve sessiz çalışır. İstediğiniz zaman Edit.exe içinden tek tıkla kapatıp açabilirsiniz.",
                Location = new Point(22, 180),
                Size = new Size(498, 45),
                ForeColor = TextMuted
            };
            p2.Controls.AddRange(new Control[] { chkAutoStart, chkFirewall, chkDesktopShortcut, lblPort, numPort, lblNote2 });

            // ---- STEP 3: Finish ----
            var p3 = pages[3];
            var lblDone = new Label
            {
                Text = "Kurulum tamamlandı! Telefonunuz aynı Wi-Fi ağındayken aşağıdaki adresi Safari veya Chrome'da açın:",
                Location = new Point(22, 16),
                Size = new Size(498, 40),
                ForeColor = TextMuted
            };
            lblFinalUrl = new Label
            {
                Location = new Point(22, 66),
                Size = new Size(498, 44),
                BackColor = CardDark,
                ForeColor = OkGreen,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 14f, FontStyle.Bold)
            };
            var btnCopyUrl = new Button
            {
                Text = "Adresi Kopyala",
                Location = new Point(22, 120),
                Size = new Size(140, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(35, 42, 56),
                ForeColor = TextLight
            };
            btnCopyUrl.Click += (s, e) =>
            {
                Clipboard.SetText(lblFinalUrl.Text);
                MessageBox.Show("Adres kopyalandı: " + lblFinalUrl.Text, "PhoneUi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };
            var lblPinHint = new Label
            {
                Text = "İlk girişte telefon ekranında 4 haneli yeni PIN oluşturmanız istenecektir.\niPhone Safari'de 'Paylaş → Ana Ekrana Ekle' ile uygulama ikonu yapabilirsiniz.",
                Location = new Point(22, 168),
                Size = new Size(498, 42),
                ForeColor = TextLight
            };
            chkStartNow = new CheckBox
            {
                Text = "Kurulum bitince PhoneUi servisini şimdi başlat",
                Location = new Point(22, 224),
                Size = new Size(498, 26),
                Checked = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            p3.Controls.AddRange(new Control[] { lblDone, lblFinalUrl, btnCopyUrl, lblPinHint, chkStartNow });
        }

        void ShowStep(int idx)
        {
            if (idx < 0 || idx > 3) return;
            step = idx;
            for (int i = 0; i < 4; i++) pages[i].Visible = (i == step);

            lblStepBadge.Text = string.Format("ADIM {0} / 4", step + 1);
            btnBack.Visible = (step > 0 && step < 3);

            if (step == 0)
            {
                lblTitle.Text = "PhoneUi Kurulumuna Hoş Geldiniz";
                lblSub.Text = "Sistem gereksinimleri kontrol ediliyor";
                btnNext.Text = "İleri →";
                CheckPrerequisites();
            }
            else if (step == 1)
            {
                lblTitle.Text = "Statik Yerel IP Kontrolü";
                lblSub.Text = "Telefonun PC'yi her zaman aynı adreste bulabilmesi için";
                btnNext.Text = "İleri →";
                btnNext.Enabled = true;
                if (string.IsNullOrWhiteSpace(txtDetectedIps.Text))
                    txtDetectedIps.Text = GetLocalIpv4List()[0];
            }
            else if (step == 2)
            {
                lblTitle.Text = "Başlangıç ve Güvenlik Ayarları";
                lblSub.Text = "Otomatik başlatma ve bağlantı tercihleri";
                btnNext.Text = "Kurulumu Tamamla";
                btnNext.Enabled = true;
            }
            else if (step == 3)
            {
                lblTitle.Text = "Kurulum Hazır!";
                lblSub.Text = "Artık telefonunuzdan bilgisayarınızı yönetebilirsiniz";
                btnNext.Text = "Bitir ve Tarayıcıda Aç";
                btnNext.Enabled = true;
                string ip = string.IsNullOrWhiteSpace(txtDetectedIps.Text) ? GetLocalIpv4List()[0] : txtDetectedIps.Text.Trim();
                lblFinalUrl.Text = string.Format("http://{0}:{1}", ip, (int)numPort.Value);
            }
        }

        void OnNextClick(object sender, EventArgs e)
        {
            if (step == 0)
            {
                if (!IsNodeAvailable())
                {
                    MessageBox.Show("Devam etmek için Node.js kurulu olmalıdır. Yukarıdaki 'Node.js'i Otomatik Kur' butonunu kullanabilirsiniz.", "Eksik Bileşen", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                ShowStep(1);
            }
            else if (step == 1)
            {
                ShowStep(2);
            }
            else if (step == 2)
            {
                ApplyInstallation();
                ShowStep(3);
            }
            else if (step == 3)
            {
                if (chkStartNow.Checked)
                {
                    StartServiceSilent();
                    System.Threading.Thread.Sleep(700);
                }
                try
                {
                    if (!string.IsNullOrWhiteSpace(lblFinalUrl.Text))
                        Process.Start(new ProcessStartInfo(lblFinalUrl.Text) { UseShellExecute = true });
                }
                catch { }
                Close();
            }
        }

        void CheckPrerequisites()
        {
            bool hasNode = IsNodeAvailable();
            lblNodeStatus.Text = hasNode ? "✓  Node.js kurulu ve hazır" : "✗  Node.js bulunamadı (Gerekli)";
            lblNodeStatus.ForeColor = hasNode ? OkGreen : WarnAmber;
            btnInstallNode.Visible = !hasNode;

            bool hasHelper = File.Exists(Path.Combine(appDir, "helper.exe")) && File.Exists(Path.Combine(appDir, "server.js"));
            lblHelperStatus.Text = hasHelper ? "✓  PhoneUi çekirdek dosyaları hazır" : "✗  server.js veya helper.exe eksik!";
            lblHelperStatus.ForeColor = hasHelper ? OkGreen : Color.IndianRed;

            if (step == 0) btnNext.Enabled = hasNode && hasHelper;
        }

        bool IsNodeAvailable()
        {
            string stdNode = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", "node.exe");
            if (File.Exists(stdNode))
            {
                string curPath = Environment.GetEnvironmentVariable("PATH") ?? "";
                string nodeDir = Path.GetDirectoryName(stdNode);
                if (!curPath.ToLowerInvariant().Contains(nodeDir.ToLowerInvariant()))
                    Environment.SetEnvironmentVariable("PATH", nodeDir + ";" + curPath);
                return true;
            }
            try
            {
                var p = Process.Start(new ProcessStartInfo("node", "--version")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true
                });
                p.WaitForExit(2000);
                return p.ExitCode == 0;
            }
            catch { return false; }
        }

        int ReadPortFromConfig()
        {
            try
            {
                if (File.Exists(configPath))
                {
                    string txt = File.ReadAllText(configPath);
                    var m = Regex.Match(txt, "\"port\"\\s*:\\s*(\\d+)");
                    if (m.Success) return Math.Max(1024, Math.Min(65535, int.Parse(m.Groups[1].Value)));
                }
            }
            catch { }
            return 8765;
        }

        void SavePortToConfig(int port)
        {
            string pin = "";
            string prefIp = txtDetectedIps != null ? txtDetectedIps.Text.Trim() : "";
            try
            {
                if (File.Exists(configPath))
                {
                    string txt = File.ReadAllText(configPath);
                    var m = Regex.Match(txt, "\"pin\"\\s*:\\s*\"([^\"]*)\"");
                    if (m.Success) pin = m.Groups[1].Value;
                }
            }
            catch { }
            File.WriteAllText(configPath, string.Format("{{\r\n  \"port\": {0},\r\n  \"pin\": \"{1}\",\r\n  \"preferredIp\": \"{2}\"\r\n}}\r\n", port, pin, prefIp));
        }

        void ApplyInstallation()
        {
            int port = (int)numPort.Value;
            SavePortToConfig(port);

            if (chkAutoStart.Checked)
            {
                string vbs = string.Format(
                    "Set shell = CreateObject(\"WScript.Shell\")\r\nshell.CurrentDirectory = \"{0}\"\r\nshell.Run \"wscript.exe \"\"{0}\\PhoneUi_Sessiz.vbs\"\"\", 0, False\r\n",
                    appDir
                );
                File.WriteAllText(startupVbsPath, vbs);
            }
            else if (File.Exists(startupVbsPath))
            {
                try { File.Delete(startupVbsPath); } catch { }
            }

            if (chkFirewall.Checked)
            {
                try
                {
                    var psi = new ProcessStartInfo("netsh", string.Format("advfirewall firewall delete rule name=\"PhoneUi\" & netsh advfirewall firewall add rule name=\"PhoneUi\" dir=in action=allow protocol=TCP localport={0}", port))
                    {
                        FileName = "cmd.exe",
                        Arguments = string.Format("/c netsh advfirewall firewall delete rule name=\"PhoneUi\" >nul 2>&1 & netsh advfirewall firewall add rule name=\"PhoneUi\" dir=in action=allow protocol=TCP localport={0}", port),
                        Verb = "runas",
                        UseShellExecute = true,
                        WindowStyle = ProcessWindowStyle.Hidden
                    };
                    Process.Start(psi).WaitForExit(4000);
                }
                catch { }
            }

            if (chkDesktopShortcut.Checked)
            {
                try
                {
                    string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                    CreateShortcut(Path.Combine(desk, "PhoneUi Başlat.lnk"), Path.Combine(appDir, "Start.bat"), appDir);
                    CreateShortcut(Path.Combine(desk, "PhoneUi Ayarlar.lnk"), Path.Combine(appDir, "Edit.exe"), appDir);
                }
                catch { }
            }
        }

        void CreateShortcut(string lnkPath, string targetPath, string workDir)
        {
            string script = Path.Combine(Path.GetTempPath(), "mklnk_" + Guid.NewGuid().ToString("N") + ".vbs");
            string content = string.Format(
                "Set sh = CreateObject(\"WScript.Shell\")\r\nSet sc = sh.CreateShortcut(\"{0}\")\r\nsc.TargetPath = \"{1}\"\r\nsc.WorkingDirectory = \"{2}\"\r\nsc.Save\r\n",
                lnkPath, targetPath, workDir
            );
            File.WriteAllText(script, content);
            var p = Process.Start(new ProcessStartInfo("wscript.exe", "\"" + script + "\"") { CreateNoWindow = true, UseShellExecute = false });
            p.WaitForExit(3000);
            try { File.Delete(script); } catch { }
        }

        void StartServiceSilent()
        {
            try
            {
                string pidFile = Path.Combine(appDir, "phoneui.pid");
                if (File.Exists(pidFile))
                {
                    int oldPid;
                    if (int.TryParse(File.ReadAllText(pidFile).Trim(), out oldPid))
                    {
                        try { Process.GetProcessById(oldPid).Kill(); } catch { }
                    }
                    try { File.Delete(pidFile); } catch { }
                }
                foreach (var hp in Process.GetProcessesByName("helper"))
                {
                    try { hp.Kill(); } catch { }
                }
                Process.Start(new ProcessStartInfo("wscript.exe", "\"" + Path.Combine(appDir, "PhoneUi_Sessiz.vbs") + "\"")
                {
                    WorkingDirectory = appDir,
                    UseShellExecute = false
                });
            }
            catch { }
        }

        static List<string> GetLocalIpv4List()
        {
            var res = new List<string>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback || nic.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    string nm = (nic.Name + " " + nic.Description).ToLowerInvariant();
                    if (nm.Contains("vethernet") || nm.Contains("wsl") || nm.Contains("hyper-v") || nm.Contains("virtual")) continue;
                    foreach (var ua in nic.GetIPProperties().UnicastAddresses)
                    {
                        if (ua.Address.AddressFamily == AddressFamily.InterNetwork)
                            res.Add(ua.Address.ToString());
                    }
                }
            }
            catch { }
            if (res.Count == 0) res.Add("127.0.0.1");
            return res;
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }
}
