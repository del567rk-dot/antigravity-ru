using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace AntigravityRUSetup
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "--auto")
            {
                AutoPatch();
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }

        public static string FindAntigravityDir()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string p1 = Path.Combine(local, "Programs", "Antigravity");
            if (Directory.Exists(Path.Combine(p1, "resources"))) return p1;
            string p2 = Path.Combine(local, "Programs", "antigravity");
            if (Directory.Exists(Path.Combine(p2, "resources"))) return p2;
            return p1;
        }

        public static void AutoPatch()
        {
            try
            {
                string dir = FindAntigravityDir();
                string asar = Path.Combine(dir, "resources", "app.asar");
                if (!File.Exists(asar)) return;
                // Check if already patched by looking for our marker in app.asar
                byte[] data = File.ReadAllBytes(asar);
                string marker = "initUkrainianLocalization";
                if (Encoding.UTF8.GetString(data).Contains(marker)) return;

                // If not patched and Antigravity is not running, patch it
                if (Process.GetProcessesByName("Antigravity").Length > 0) return;
                InstallLocalization(dir);
            }
            catch { }
        }

        public static void InstallLocalization(string dir)
        {
            string resDir = Path.Combine(dir, "resources");
            string asar = Path.Combine(resDir, "app.asar");
            string bak = Path.Combine(resDir, "app.asar.bak");
            if (!File.Exists(bak) && File.Exists(asar))
            {
                File.Copy(asar, bak, true);
            }
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app_ru.asar"))
            {
                if (s == null) throw new Exception("Встроенный ресурс app_ru.asar не найден.");
                using (FileStream fs = new FileStream(asar, FileMode.Create, FileAccess.Write))
                {
                    s.CopyTo(fs);
                }
            }
        }
    }

    public class MainForm : Form
    {
        private TextBox txtPath;
        private Label lblStatus;
        private Button btnCloseProc;
        private Button btnInstall;
        private Button btnRestore;
        private Button btnLaunch;
        private CheckBox chkAutoUpdate;

        public MainForm()
        {
            Text = "Локализация Antigravity (Русская версия)";
            Size = new Size(560, 410);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 9.5f);

            Panel header = new Panel { Dock = DockStyle.Top, Height = 82, BackColor = Color.FromArgb(26, 115, 232) };
            Label title = new Label
            {
                Text = "Русификатор Google Antigravity",
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                Location = new Point(22, 16),
                AutoSize = true
            };
            Label subtitle = new Label
            {
                Text = "Установщик русского интерфейса • Версия 1.0.0",
                ForeColor = Color.FromArgb(220, 235, 255),
                Font = new Font("Segoe UI", 9.5f),
                Location = new Point(24, 48),
                AutoSize = true
            };
            header.Controls.Add(title);
            header.Controls.Add(subtitle);
            Controls.Add(header);

            GroupBox grpDir = new GroupBox
            {
                Text = "Папка установки Antigravity",
                Location = new Point(20, 96),
                Size = new Size(504, 62)
            };
            txtPath = new TextBox
            {
                Location = new Point(12, 24),
                Size = new Size(390, 24),
                Text = Program.FindAntigravityDir()
            };
            Button btnBrowse = new Button
            {
                Text = "Обзор...",
                Location = new Point(410, 23),
                Size = new Size(82, 26)
            };
            btnBrowse.Click += (s, e) =>
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    if (fbd.ShowDialog() == DialogResult.OK)
                    {
                        txtPath.Text = fbd.SelectedPath;
                        RefreshStatus();
                    }
                }
            };
            grpDir.Controls.Add(txtPath);
            grpDir.Controls.Add(btnBrowse);
            Controls.Add(grpDir);

            GroupBox grpStatus = new GroupBox
            {
                Text = "Состояние системы",
                Location = new Point(20, 168),
                Size = new Size(504, 90)
            };
            lblStatus = new Label
            {
                Location = new Point(12, 22),
                Size = new Size(360, 58),
                Text = ""
            };
            btnCloseProc = new Button
            {
                Text = "Закрыть процессы",
                Location = new Point(376, 26),
                Size = new Size(116, 32),
                BackColor = Color.FromArgb(255, 240, 240),
                ForeColor = Color.DarkRed
            };
            btnCloseProc.Click += (s, e) =>
            {
                foreach (var p in Process.GetProcessesByName("Antigravity"))
                    try { p.Kill(); p.WaitForExit(3000); } catch { }
                foreach (var p in Process.GetProcessesByName("language_server"))
                    try { p.Kill(); p.WaitForExit(2000); } catch { }
                RefreshStatus();
            };
            grpStatus.Controls.Add(lblStatus);
            grpStatus.Controls.Add(btnCloseProc);
            Controls.Add(grpStatus);

            chkAutoUpdate = new CheckBox
            {
                Text = "Автоматически восстанавливать перевод после обновлений Antigravity",
                Location = new Point(22, 268),
                Size = new Size(500, 24),
                Checked = true
            };
            Controls.Add(chkAutoUpdate);

            btnInstall = new Button
            {
                Text = "✓ Установить русификацию",
                Location = new Point(20, 306),
                Size = new Size(200, 38),
                BackColor = Color.FromArgb(26, 115, 232),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnInstall.Click += OnInstall;

            btnRestore = new Button
            {
                Text = "⟲ Восстановить оригинал",
                Location = new Point(230, 306),
                Size = new Size(170, 38)
            };
            btnRestore.Click += OnRestore;

            btnLaunch = new Button
            {
                Text = "▶ Запустить",
                Location = new Point(410, 306),
                Size = new Size(114, 38),
                BackColor = Color.FromArgb(30, 142, 62),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnLaunch.Click += (s, e) =>
            {
                string exe = Path.Combine(txtPath.Text, "Antigravity.exe");
                if (File.Exists(exe)) Process.Start(exe);
                Close();
            };

            Controls.Add(btnInstall);
            Controls.Add(btnRestore);
            Controls.Add(btnLaunch);

            RefreshStatus();
        }

        private void RefreshStatus()
        {
            string asar = Path.Combine(txtPath.Text, "resources", "app.asar");
            bool exists = File.Exists(asar);
            bool running = Process.GetProcessesByName("Antigravity").Length > 0;
            btnCloseProc.Visible = running;
            if (!exists)
            {
                lblStatus.Text = "✖ Antigravity не найден в указанной папке.";
                lblStatus.ForeColor = Color.DarkRed;
            }
            else if (running)
            {
                lblStatus.Text = "✔ Antigravity найден.\n⚠ Antigravity сейчас запущен. Закройте его перед установкой.";
                lblStatus.ForeColor = Color.DarkOrange;
            }
            else
            {
                lblStatus.Text = "✔ Antigravity найден и готов к установке.\nРезервная копия (app.asar.bak) будет создана автоматически.";
                lblStatus.ForeColor = Color.DarkGreen;
            }
        }

        private void OnInstall(object sender, EventArgs e)
        {
            try
            {
                Program.InstallLocalization(txtPath.Text);
                if (chkAutoUpdate.Checked)
                {
                    string exePath = Assembly.GetExecutingAssembly().Location;
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = "schtasks.exe",
                        Arguments = "/Create /TN \"Antigravity_RU_AutoPatch\" /TR \"\\\"" + exePath + "\\\" --auto\" /SC ONLOGON /F",
                        CreateNoWindow = true,
                        UseShellExecute = false
                    });
                }
                MessageBox.Show("Русская локализация успешно установлена!", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка установки: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnRestore(object sender, EventArgs e)
        {
            try
            {
                string resDir = Path.Combine(txtPath.Text, "resources");
                string asar = Path.Combine(resDir, "app.asar");
                string bak = Path.Combine(resDir, "app.asar.bak");
                if (!File.Exists(bak))
                {
                    MessageBox.Show("Резервная копия app.asar.bak не найдена.", "Информация", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                File.Copy(bak, asar, true);
                MessageBox.Show("Оригинальный английский интерфейс восстановлен!", "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
                RefreshStatus();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка восстановления: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
