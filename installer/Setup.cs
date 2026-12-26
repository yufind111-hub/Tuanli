using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("团栗安装程序")]
[assembly: AssemblyProduct("团栗")]
[assembly: AssemblyVersion("6.5.6.0")]
[assembly: AssemblyFileVersion("6.5.6.0")]

namespace TuanliInstaller
{
    internal static class Setup
    {
        internal const string Version = "6.5.6";
        const string Registration = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Tuanli";
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string Owner = "Tuanli.DesktopPet.1";
        const string Resource = "Tuanli.exe";
        static readonly string Local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        internal static readonly string Folder = Path.Combine(Local, "Programs", "Tuanli");
        static readonly string App = Path.Combine(Folder, Resource);
        static readonly string Uninstaller = Path.Combine(Folder, "Uninstall.exe");
        static readonly string Self = Assembly.GetExecutingAssembly().Location;

        [STAThread]
        static int Main(string[] args)
        {
            bool silent = false, remove = Same(Self, Uninstaller), verify = false;
            foreach (string arg in args) {
                switch (arg.ToLowerInvariant()) {
                    case "/silent": silent = true; break;
                    case "/uninstall": remove = true; break;
                    case "/verify": verify = true; break;
                    default: return 2;
                }
            }
            try {
                if (verify) { Payload(); return 0; }
                if (String.IsNullOrEmpty(Local)) throw new IOException("找不到当前用户的本地应用目录。");
                bool acquired;
                using (var gate = new Mutex(true, @"Local\Tuanli.Setup.Singleton", out acquired)) {
                    if (!acquired) throw new IOException("另一个安装程序正在运行，请稍后再试。");
                    if (!silent) {
                        Application.EnableVisualStyles();
                        Application.SetCompatibleTextRenderingDefault(false);
                        using (var window = new Welcome(remove, File.Exists(App))) {
                            if (window.ShowDialog() != DialogResult.OK) return 0;
                        }
                    }
                    using (var guard = new Mutex(true, @"Local\Tuanli.DesktopPet.Singleton", out acquired)) {
                        if (!acquired) throw new IOException("团栗正在运行，请右键点击托盘里的猫咪图标，选择退出后再试。");
                        if (remove) Uninstall(); else Install();
                        guard.ReleaseMutex();
                    }
                    if (!silent && !remove)
                        Process.Start(new ProcessStartInfo(App) { WorkingDirectory = Folder, UseShellExecute = true });
                    if (!silent && remove)
                        MessageBox.Show("已卸载团栗。重新安装时可以继续使用之前的设置。", "团栗",
                            MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }
            } catch (Exception e) {
                if (!silent && !verify)
                    MessageBox.Show(e.Message, "团栗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else Console.Error.WriteLine(e.GetType().Name + " (0x" + e.HResult.ToString("X8") + ") " + e.Message);
                return 1;
            }
        }

        static byte[] Payload()
        {
            using (var src = Assembly.GetExecutingAssembly().GetManifestResourceStream(Resource))
            using (var buffer = new MemoryStream()) {
                if (src == null) throw new InvalidDataException("安装包缺少主程序。");
                src.CopyTo(buffer);
                byte[] image = buffer.ToArray();
                // Read assembly metadata only. Never execute the embedded application during verification.
                if (Assembly.ReflectionOnlyLoad(image).GetName().Name != "Tuanli")
                    throw new InvalidDataException("安装包内的主程序名称不匹配。");
                return image;
            }
        }

        static string Hash(byte[] data)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(data));
        }

        static bool Same(string a, string b)
        {
            return String.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }

        static string[] Links()
        {
            string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string start = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            if (String.IsNullOrEmpty(desktop) || String.IsNullOrEmpty(start))
                throw new IOException("找不到当前用户的桌面或开始菜单。");
            return new[] { Path.Combine(desktop, "团栗.lnk"), Path.Combine(start, "团栗.lnk") };
        }

        // A previous installation owns only its two original files and shortcuts pointing to them.
        static void ValidateOwner(RegistryKey key)
        {
            if (key != null && (!Same(key.GetValue("Owner") as string, Owner) ||
                !Same(key.GetValue("InstallLocation") as string, Folder)))
                throw new IOException("系统中已有其他同名应用，无法覆盖。");
            if (Directory.Exists(Folder) && (File.GetAttributes(Folder) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("安装目录不能是链接。");
            foreach (string file in new[] { App, Uninstaller }) {
                if (!File.Exists(file)) continue;
                if (key == null || (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0 ||
                    (key.GetValue(Path.GetFileName(file) + ".sha256") as string) != Hash(File.ReadAllBytes(file)))
                    throw new IOException("检测到同名文件或安装文件已被修改。请先备份并移走此文件。\n\n" + file);
            }
        }

        static void Install()
        {
            byte[] app = Payload(), setup = File.ReadAllBytes(Self);
            string[] links = Links();
            using (var key = Registry.CurrentUser.OpenSubKey(Registration)) ValidateOwner(key);
            foreach (string link in links)
                if (File.Exists(link) && !OwnedLink(link))
                    throw new IOException("已有同名快捷方式，请先将它改名。\n\n" + link);

            Directory.CreateDirectory(Folder);
            using (var update = new FileUpdate()) {
                update.Put(App, p => File.WriteAllBytes(p, app));
                update.Put(Uninstaller, p => File.WriteAllBytes(p, setup));
                foreach (string link in links) {
                    Directory.CreateDirectory(Path.GetDirectoryName(link));
                    update.Put(link, p => ShellLink.Write(p, App, Folder));
                }
                if (Hash(app) != Hash(File.ReadAllBytes(App)) || Hash(setup) != Hash(File.ReadAllBytes(Uninstaller)))
                    throw new IOException("安装文件校验失败。");
                Register(app, setup);
                update.Commit();
            }
        }

        static void Register(byte[] app, byte[] setup)
        {
            var values = new Dictionary<string, object> {
                { "Owner", Owner }, { "DisplayName", "团栗" }, { "DisplayVersion", Version },
                { "InstallLocation", Folder }, { "DisplayIcon", "\"" + App + "\",0" },
                { "UninstallString", "\"" + Uninstaller + "\" /uninstall" },
                { "QuietUninstallString", "\"" + Uninstaller + "\" /uninstall /silent" },
                { "NoModify", 1 }, { "NoRepair", 1 }, { "EstimatedSize", (app.Length + setup.Length + 1023) / 1024 },
                { "InstallDate", DateTime.Today.ToString("yyyyMMdd", CultureInfo.InvariantCulture) },
                { Path.GetFileName(App) + ".sha256", Hash(app) },
                { Path.GetFileName(Uninstaller) + ".sha256", Hash(setup) }
            };
            using (var key = Registry.CurrentUser.CreateSubKey(Registration)) {
                var previous = new Dictionary<string, object>();
                try {
                    foreach (var pair in values) {
                        previous[pair.Key] = key.GetValue(pair.Key);
                        key.SetValue(pair.Key, pair.Value);
                    }
                } catch {
                    foreach (var pair in previous) {
                        if (pair.Value == null) key.DeleteValue(pair.Key, false);
                        else key.SetValue(pair.Key, pair.Value);
                    }
                    if (key.ValueCount == 0) Registry.CurrentUser.DeleteSubKey(Registration, false);
                    throw;
                }
            }
        }

        static bool OwnedLink(string path)
        {
            if (!File.Exists(path) || (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0) return false;
            try { return Same(Environment.ExpandEnvironmentVariables(ShellLink.Target(path)), App); }
            catch (COMException) { return false; }
        }

        static void Uninstall()
        {
            using (var key = Registry.CurrentUser.OpenSubKey(Registration)) {
                if (key == null) return;
                ValidateOwner(key);
            }
            using (var run = Registry.CurrentUser.OpenSubKey(RunKey, true)) {
                string value = run == null ? null : run.GetValue("Tuanli") as string;
                if (value != null && (Same(value.Trim('"'), App) ||
                    value.StartsWith("\"" + App + "\" ", StringComparison.OrdinalIgnoreCase)))
                    run.DeleteValue("Tuanli", false);
            }
            foreach (string link in Links()) if (OwnedLink(link)) File.Delete(link);
            File.Delete(App);
            if (Same(Self, Uninstaller)) {
                // Windows can keep a running image locked until exit. Move it out of the
                // installation directory; no command interpreter, helper or elevated task.
                string temp = Path.Combine(Local, "Temp");
                Directory.CreateDirectory(temp);
                string retired = Path.Combine(temp, "Tuanli-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.Move(Uninstaller, retired);
                FileUpdate.Clean(retired);
            } else File.Delete(Uninstaller);
            Registry.CurrentUser.DeleteSubKey(Registration, false);
            try { Directory.Delete(Folder, false); }
            catch (IOException) { } // Never recursively remove a directory with user files.
            catch (UnauthorizedAccessException) { }
        }
    }

    // Use sibling temporary files and retain backups until all replacements have committed.
    sealed class FileUpdate : IDisposable
    {
        readonly Stack<Action> rollback = new Stack<Action>();
        readonly List<string> obsolete = new List<string>();

        public void Put(string path, Action<string> write)
        {
            string temp = Path.Combine(Path.GetDirectoryName(path), Guid.NewGuid().ToString("N") + Path.GetExtension(path));
            try {
                write(temp);
                if (File.Exists(path)) {
                    string backup = temp + ".bak";
                    // Back up by copying first. A failed Windows ReplaceFile with a
                    // backup argument can leave the original name unbound.
                    File.Copy(path, backup, false);
                    try {
                        File.Replace(temp, path, null);
                    } catch {
                        if (!File.Exists(path)) File.Copy(backup, path, false);
                        if (File.Exists(path) && SameBytes(path,backup)) Clean(backup);
                        throw;
                    }
                    rollback.Push(delegate {
                        if (File.Exists(path)) File.Replace(backup, path, null);
                        else File.Move(backup, path);
                    });
                    obsolete.Add(backup);
                } else {
                    File.Move(temp, path);
                    rollback.Push(delegate { File.Delete(path); });
                }
            } catch (UnauthorizedAccessException ex) {
                throw new IOException("无法更新文件 " + path + Environment.NewLine + ex.Message, ex);
            } finally { Clean(temp); }
        }

        static bool SameBytes(string a, string b) {
            using (var sha=SHA256.Create())
            using (var first=File.OpenRead(a))
            using (var second=File.OpenRead(b))
                return Convert.ToBase64String(sha.ComputeHash(first))==Convert.ToBase64String(sha.ComputeHash(second));
        }

        public static void Clean(string path)
        {
            try { File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Commit()
        {
            rollback.Clear();
            foreach (string path in obsolete) Clean(path);
        }

        public void Dispose()
        {
            foreach (Action restore in rollback) {
                try { restore(); }
                catch (IOException) { } // Preserve remaining backups on a failed rollback.
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    // Native Unicode shell links, independent of Windows Script Host availability.
    static class ShellLink
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")]
        class Link { }

        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder path, int size, IntPtr fileData, int flags);
            void GetIDList(out IntPtr p);
            void SetIDList(IntPtr p);
            void GetDescription(IntPtr text, int size);
            void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string description);
            void GetWorkingDirectory(IntPtr path, int size);
            void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string folder);
            void GetArguments(IntPtr text, int size);
            void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string args);
            void GetHotkey(out short key);
            void SetHotkey(short key);
            void GetShowCmd(out int show);
            void SetShowCmd(int show);
            void GetIconLocation(IntPtr path, int size, out int index);
            void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string file, int index);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string path, int reserved);
            void Resolve(IntPtr hwnd, int flags);
            void SetPath([MarshalAs(UnmanagedType.LPWStr)] string path);
        }

        public static void Write(string path, string target, string directory)
        {
            var link = (IShellLinkW)new Link();
            try {
                link.SetPath(target);
                link.SetWorkingDirectory(directory);
                link.SetIconLocation(target, 0);
                link.SetDescription("团栗 · 互动桌宠");
                ((IPersistFile)link).Save(path, true);
            } finally { Marshal.FinalReleaseComObject(link); }
        }

        public static string Target(string path)
        {
            var link = (IShellLinkW)new Link();
            try {
                ((IPersistFile)link).Load(path, 0);
                var text = new StringBuilder(32768);
                link.GetPath(text, text.Capacity, IntPtr.Zero, 4); // SLGP_RAWPATH
                return text.ToString();
            } finally { Marshal.FinalReleaseComObject(link); }
        }
    }

    internal sealed class Welcome : Form
    {
        static readonly Color Cream = Color.FromArgb(255, 250, 239);
        static readonly Color Ink = Color.FromArgb(80, 45, 43);
        static readonly Color Soft = Color.FromArgb(120, 86, 72);
        static readonly Color Teal = Color.FromArgb(54, 141, 133);
        static readonly Color Orange = Color.FromArgb(255, 160, 75);
        readonly float scale;
        readonly bool removing, updating;
        readonly Bitmap portrait;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern uint PrivateExtractIcons(string file, int index, int width, int height, out IntPtr icon, out uint id, uint count, uint flags);
        [DllImport("user32.dll")]
        static extern bool DestroyIcon(IntPtr icon);

        public Welcome(bool remove, bool update)
        {
            removing = remove;
            updating = update;
            Text = remove ? "卸载团栗" : "安装团栗";
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Cream;
            AutoScaleMode = AutoScaleMode.None;
            DoubleBuffered = true;
            using (Graphics g = CreateGraphics()) scale = g.DpiX / 96f;
            ClientSize = new Size(Px(480), Px(286));
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            IntPtr handle; uint id;
            if (PrivateExtractIcons(Application.ExecutablePath, 0, Px(112), Px(112), out handle, out id, 1, 0) == 1 && handle != IntPtr.Zero) {
                try { portrait = Icon.FromHandle(handle).ToBitmap(); }
                finally { DestroyIcon(handle); }
            } else portrait = Icon.ToBitmap();

            var accept = new ActionButton {
                Text = remove ? "确认卸载" : update ? "更新并启动" : "安装并启动",
                BackColor = Orange, ForeColor = Ink, DialogResult = DialogResult.OK,
                Bounds = new Rectangle(Px(286), Px(216), Px(164), Px(44))
            };
            var cancel = new ActionButton {
                Text = "取消", BackColor = Cream, ForeColor = Soft, DialogResult = DialogResult.Cancel,
                Bounds = new Rectangle(Px(176), Px(216), Px(96), Px(44))
            };
            AcceptButton = remove ? cancel : accept;
            CancelButton = cancel;
            Controls.Add(remove ? cancel : accept);
            Controls.Add(remove ? accept : cancel);
        }

        int Px(int value) { return (int)Math.Round(value * scale); }

        protected override void Dispose(bool disposing)
        {
            if (disposing && portrait != null) portrait.Dispose();
            base.Dispose(disposing);
        }

        static void DrawText(Graphics g, string text, Color color, float size, bool bold, RectangleF area)
        {
            using (var font = new Font("Microsoft YaHei UI", size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            using (var fmt = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisPath,
                LineAlignment = StringAlignment.Center }) {
                g.DrawString(text, font, brush, area, fmt);
            }
        }

        static void Star(Graphics g, Color c, int x, int y, int r)
        {
            using (var brush = new SolidBrush(c))
                g.FillPolygon(brush, new [] { new Point(x, y-r),new Point(x+2,y-2),new Point(x+r,y),
                    new Point(x+2,y+2),new Point(x,y+r),new Point(x-2,y+2),new Point(x-r,y),new Point(x-2,y-2) });
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.ScaleTransform(scale, scale);
            using (var halo = new SolidBrush(Color.FromArgb(255, 232, 195))) g.FillEllipse(halo, 31, 22, 100, 100);
            g.DrawImage(portrait, 36, 27, 90, 90);
            Star(g, Orange, 32, 36, 8);
            Star(g, Teal, 130, 104, 7);
            Star(g, Orange, 141, 95, 4);
            DrawText(g, "互动桌宠    /    v" + Setup.Version, Teal, 12, true, new RectangleF(157, 25, 310, 23));
            DrawText(g, removing ? "和团栗说再见？" : updating ? "更新团栗" : "领团栗回家", Ink, 28, true,
                new RectangleF(154, 45, 315, 48));
            DrawText(g, removing ? "将移除程序和快捷方式，保留你的设置。" :
                updating ? "保留你的伙伴、成长记录和偏好设置。" : "五位伙伴，和你一起过节。", Soft, 14, false,
                new RectangleF(157, 90, 306, 26));

            using (var rule = new Pen(Color.FromArgb(238, 220, 198)))
                g.DrawLine(rule, 30, 138, 450, 138);
            DrawText(g, removing ? "卸载位置" : "安装位置", Ink, 13, true, new RectangleF(29,149,410,23));
            DrawText(g, Setup.Folder, Soft, 13, false, new RectangleF(29,171,422,24));
        }

        sealed class ActionButton : Button
        {
            public ActionButton()
            {
                Cursor = Cursors.Hand;
                FlatStyle = FlatStyle.Flat;
                FlatAppearance.BorderSize = 0;
                UseVisualStyleBackColor = false;
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Cream);
                int d = Height / 2, w = Width - 2, h = Height - 2;
                bool over = ClientRectangle.Contains(PointToClient(Cursor.Position));
                using (var path = new GraphicsPath()) {
                    path.AddArc(1, 1, d, d, 180, 90); path.AddArc(w-d, 1, d, d, 270, 90);
                    path.AddArc(w-d, h-d, d, d, 0, 90); path.AddArc(1, h-d, d, d, 90, 90);
                    path.CloseFigure();
                    Color fill = over ? BackColor == Cream ? Color.FromArgb(255,237,210) : Color.FromArgb(255,181,100) : BackColor;
                    using (var brush = new SolidBrush(fill)) g.FillPath(brush, path);
                    if (Focused && ShowFocusCues) using (var line = new Pen(Ink, 2)) g.DrawPath(line, path);
                }
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var font = new Font("Microsoft YaHei UI", Height * 0.34f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var brush = new SolidBrush(ForeColor))
                using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(Text, font, brush, ClientRectangle, format);
            }
        }
    }
}

