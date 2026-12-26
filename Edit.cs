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

[assembly: AssemblyTitle("PhoneUi Settings Manager")]
[assembly: AssemblyDescription("Configuration and service manager for PhoneUi")]
[assembly: AssemblyProduct("PhoneUi")]
[assembly: AssemblyCompany("PhoneUi")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace PhoneUiEdit
{
    public class EditForm : Form
    {
        readonly string appDir;
        readonly string configPath;
        readonly string pidPath;
        readonly string startupVbsPath;

        Label lblServiceStatus, lblLiveUrl, lblPinStatus;
        NumericUpDown numPort;
        ComboBox cmbIp;
        TextBox txtNewPin;
        CheckBox chkAutoStart;
        Button btnStart, btnStop, btnRestart, btnResetPin, btnFirewall, btnNetSettings, btnSave;

        static readonly Color BgDark = Color.FromArgb(11, 14, 20);
        static readonly Color CardDark = Color.FromArgb(22, 27, 38);
        static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        static readonly Color OkGreen = Color.FromArgb(16, 185, 129);
        static readonly Color DangerRed = Color.FromArgb(239, 68, 68);
        static readonly Color TextLight = Color.FromArgb(243, 244, 246);
        static readonly Color TextMuted = Color.FromArgb(156, 163, 175);

        string currentPin = "";

        public EditForm()
        {
            appDir = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            configPath = Path.Combine(appDir, "config.json");
            pidPath = Path.Combine(appDir, "phoneui.pid");
            startupVbsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Startup),
                "PhoneUi.vbs"
            );

            Text = "PhoneUi — Ayarlar & Servis Yönetimi";
            Size = new Size(510, 520);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgDark;
            ForeColor = TextLight;
            Font = new Font("Segoe UI", 9.5f);

            BuildUI();
            LoadAll();

            var t = new Timer { Interval = 2500 };
            t.Tick += (s, e) => RefreshServiceStatus();
            t.Start();
        }

        void BuildUI()
        {
            var header = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = CardDark, Padding = new Padding(18, 12, 18, 10) };
            var lblH = new Label
            {
                Text = "PhoneUi Ayarları",
                Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                ForeColor = TextLight,
                AutoSize = true,
                Location = new Point(18, 10)
            };
            var lblS = new Label
            {
                Text = "Servis durumu, otomatik başlatma, IP/Port ve PIN yönetimi",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = TextMuted,
                AutoSize = true,
                Location = new Point(18, 36)
            };
            header.Controls.AddRange(new Control[] { lblH, lblS });
            Controls.Add(header);

            // ---- Card 1: Service Status ----
            var grpSrv = MakeCard("SERVİS DURUMU", 16, 78, 462, 92);
            lblServiceStatus = new Label { Location = new Point(14, 28), Size = new Size(210, 22), Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            btnStart = MakeBtn("Başlat", 230, 24, 70, OkGreen, Color.Black);
            btnStop = MakeBtn("Durdur", 306, 24, 70, DangerRed, Color.White);
            btnRestart = MakeBtn("Yenile", 382, 24, 68, Color.FromArgb(45, 55, 72), TextLight);
            btnStart.Click += (s, e) => { StartService(); RefreshServiceStatus(); };
            btnStop.Click += (s, e) => { StopService(); RefreshServiceStatus(); };
            btnRestart.Click += (s, e) => { StopService(); StartService(); RefreshServiceStatus(); };

            lblLiveUrl = new Label
            {
                Location = new Point(14, 58),
                Size = new Size(434, 22),
                Font = new Font("Consolas", 9.5f, FontStyle.Bold),
                ForeColor = AccentBlue
            };
            grpSrv.Controls.AddRange(new Control[] { lblServiceStatus, btnStart, btnStop, btnRestart, lblLiveUrl });
            Controls.Add(grpSrv);

            // ---- Card 2: Network & Port ----
            var grpNet = MakeCard("AĞ & PORT AYARLARI", 16, 180, 462, 122);
            var lblIp = new Label { Text = "Yerel IP Adresi:", Location = new Point(14, 30), AutoSize = true, ForeColor = TextMuted };
            cmbIp = new ComboBox
            {
                Location = new Point(125, 27),
                Width = 200,
                BackColor = BgDark,
                ForeColor = TextLight,
                DropDownStyle = ComboBoxStyle.DropDown
            };
            cmbIp.TextChanged += (s, e) => UpdateLiveUrlPreview();

            btnNetSettings = MakeBtn("Ağ Ayarları", 334, 26, 114, Color.FromArgb(45, 55, 72), TextLight);
            btnNetSettings.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:network") { UseShellExecute = true }); } catch { }
            };

            var lblPort = new Label { Text = "Sunucu Portu:", Location = new Point(14, 64), AutoSize = true, ForeColor = TextMuted };
            numPort = new NumericUpDown
            {
                Location = new Point(125, 61),
                Width = 90,
                Minimum = 1024,
                Maximum = 65535,
                Value = 8765,
                BackColor = BgDark,
                ForeColor = TextLight
            };
            numPort.ValueChanged += (s, e) => UpdateLiveUrlPreview();

            btnFirewall = MakeBtn("Güvenlik Duvarı İzni Ekle", 230, 59, 218, Color.FromArgb(45, 55, 72), TextLight);
            btnFirewall.Click += (s, e) => AddFirewallRule((int)numPort.Value);

            var lblIpTip = new Label
            {
                Text = "IP adresiniz değişirse buradan güncel IP'yi seçebilir veya Ağ Ayarları'ndan sabitleyebilirsiniz.",
                Location = new Point(14, 94),
                Size = new Size(436, 20),
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextMuted
            };
            grpNet.Controls.AddRange(new Control[] { lblIp, cmbIp, btnNetSettings, lblPort, numPort, btnFirewall, lblIpTip });
            Controls.Add(grpNet);

            // ---- Card 3: Security & Startup ----
            var grpSec = MakeCard("GÜVENLİK & BAŞLANGIÇ", 16, 312, 462, 108);
            lblPinStatus = new Label { Location = new Point(14, 28), Size = new Size(200, 22), ForeColor = TextMuted };
            txtNewPin = new TextBox
            {
                Location = new Point(220, 25),
                Width = 100,
                MaxLength = 4,
                BackColor = BgDark,
                ForeColor = TextLight,
                Font = new Font("Consolas", 10f, FontStyle.Bold)
            };
            btnResetPin = MakeBtn("PIN Sıfırla", 330, 24, 118, Color.FromArgb(45, 55, 72), TextLight);
            btnResetPin.Click += (s, e) =>
            {
                txtNewPin.Text = "";
                currentPin = "";
                SaveConfig(true);
                lblPinStatus.Text = "PIN: Sıfırlandı (İlk girişte sorulur)";
                MessageBox.Show("PIN sıfırlandı. Telefondan bir sonraki girişte yeni 4 haneli PIN oluşturabilirsiniz.", "PhoneUi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            chkAutoStart = new CheckBox
            {
                Text = "Windows açılışında otomatik olarak başlat",
                Location = new Point(14, 66),
                Size = new Size(434, 26),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            grpSec.Controls.AddRange(new Control[] { lblPinStatus, txtNewPin, btnResetPin, chkAutoStart });
            Controls.Add(grpSec);

            // ---- Bottom Save & Close ----
            btnSave = MakeBtn("Kaydet ve Servisi Yeniden Başlat", 16, 430, 340, AccentBlue, Color.White);
            btnSave.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            btnSave.Click += (s, e) =>
            {
                if (!string.IsNullOrWhiteSpace(txtNewPin.Text) && !Regex.IsMatch(txtNewPin.Text.Trim(), "^\\d{4}$"))
                {
                    MessageBox.Show("PIN tam olarak 4 rakamdan oluşmalıdır (ör. 1234) veya boş bırakılmalıdır.", "Geçersiz PIN", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                SaveConfig(false);
                ApplyAutoStart(chkAutoStart.Checked);
                StopService();
                StartService();
                RefreshServiceStatus();
                MessageBox.Show("Ayarlar kaydedildi ve servis yeniden başlatıldı!", "PhoneUi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            var btnClose = MakeBtn("Kapat", 366, 430, 112, Color.FromArgb(35, 42, 56), TextLight);
            btnClose.Click += (s, e) => Close();

            Controls.AddRange(new Control[] { btnSave, btnClose });
        }

        Panel MakeCard(string title, int x, int y, int w, int h)
        {
            var p = new Panel { Location = new Point(x, y), Size = new Size(w, h), BackColor = CardDark };
            var lbl = new Label
            {
                Text = title,
                Location = new Point(14, 7),
                AutoSize = true,
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold),
                ForeColor = AccentBlue
            };
            p.Controls.Add(lbl);
            return p;
        }

        Button MakeBtn(string text, int x, int y, int w, Color bg, Color fg)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = fg,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        void LoadAll()
        {
            int port = 8765;
            string prefIp = "";
            if (File.Exists(configPath))
            {
                string txt = File.ReadAllText(configPath);
                var mp = Regex.Match(txt, "\"port\"\\s*:\\s*(\\d+)");
                if (mp.Success) port = Math.Max(1024, Math.Min(65535, int.Parse(mp.Groups[1].Value)));
                var mpin = Regex.Match(txt, "\"pin\"\\s*:\\s*\"([^\"]*)\"");
                if (mpin.Success) currentPin = mpin.Groups[1].Value;
                var mip = Regex.Match(txt, "\"preferredIp\"\\s*:\\s*\"([^\"]*)\"");
                if (mip.Success) prefIp = mip.Groups[1].Value;
            }
            numPort.Value = port;
            txtNewPin.Text = currentPin;
            lblPinStatus.Text = string.IsNullOrEmpty(currentPin) ? "PIN: Ayarlı değil (İlk giriş)" : "PIN: Kayıtlı (4 rakam)";

            cmbIp.Items.Clear();
            foreach (var ip in GetLocalIpv4List()) cmbIp.Items.Add(ip);
            if (!string.IsNullOrEmpty(prefIp))
            {
                if (!cmbIp.Items.Contains(prefIp)) cmbIp.Items.Add(prefIp);
                cmbIp.Text = prefIp;
            }
            else if (cmbIp.Items.Count > 0)
            {
                cmbIp.SelectedIndex = 0;
            }

            chkAutoStart.Checked = File.Exists(startupVbsPath);
            RefreshServiceStatus();
            UpdateLiveUrlPreview();
        }

        void UpdateLiveUrlPreview()
        {
            string ip = string.IsNullOrWhiteSpace(cmbIp.Text) ? "127.0.0.1" : cmbIp.Text.Trim();
            lblLiveUrl.Text = string.Format("Telefon Adresi: http://{0}:{1}", ip, (int)numPort.Value);
        }

        void SaveConfig(bool clearPin)
        {
            int port = (int)numPort.Value;
            string pinToSave = clearPin ? "" : txtNewPin.Text.Trim();
            currentPin = pinToSave;
            string prefIp = cmbIp.Text.Trim();
            string json = string.Format(
                "{{\r\n  \"port\": {0},\r\n  \"pin\": \"{1}\",\r\n  \"preferredIp\": \"{2}\"\r\n}}\r\n",
                port, pinToSave, prefIp
            );
            File.WriteAllText(configPath, json);
            lblPinStatus.Text = string.IsNullOrEmpty(currentPin) ? "PIN: Ayarlı değil (İlk giriş)" : "PIN: Kayıtlı (4 rakam)";
        }

        void ApplyAutoStart(bool enable)
        {
            if (enable)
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
        }

        void AddFirewallRule(int port)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = string.Format("/c netsh advfirewall firewall delete rule name=\"PhoneUi\" >nul 2>&1 & netsh advfirewall firewall add rule name=\"PhoneUi\" dir=in action=allow protocol=TCP localport={0}", port),
                    Verb = "runas",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                Process.Start(psi).WaitForExit(4000);
                MessageBox.Show(string.Format("Port {0} için Windows Güvenlik Duvarı izni eklendi.", port), "PhoneUi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch { }
        }

        bool IsServiceRunning()
        {
            try
            {
                if (!File.Exists(pidPath)) return false;
                int pid;
                if (!int.TryParse(File.ReadAllText(pidPath).Trim(), out pid)) return false;
                var p = Process.GetProcessById(pid);
                return !p.HasExited;
            }
            catch { return false; }
        }

        void RefreshServiceStatus()
        {
            bool running = IsServiceRunning();
            lblServiceStatus.Text = running ? "●  Çalışıyor (Aktif)" : "●  Durduruldu";
            lblServiceStatus.ForeColor = running ? OkGreen : DangerRed;
        }

        void StopService()
        {
            try
            {
                if (File.Exists(pidPath))
                {
                    int oldPid;
                    if (int.TryParse(File.ReadAllText(pidPath).Trim(), out oldPid))
                    {
                        try { Process.GetProcessById(oldPid).Kill(); } catch { }
                    }
                    try { File.Delete(pidPath); } catch { }
                }
                foreach (var hp in Process.GetProcessesByName("helper"))
                {
                    try { hp.Kill(); } catch { }
                }
            }
            catch { }
        }

        void StartService()
        {
            try
            {
                Process.Start(new ProcessStartInfo("wscript.exe", "\"" + Path.Combine(appDir, "PhoneUi_Sessiz.vbs") + "\"")
                {
                    WorkingDirectory = appDir,
                    UseShellExecute = false
                });
                System.Threading.Thread.Sleep(600);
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
            Application.Run(new EditForm());
        }
    }
}
