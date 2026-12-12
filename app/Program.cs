// Deadlock Default Map: pick which parts of the Christmas theme to remove and install
// a VPK with only those parts into game\citadel\addons.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace DeadlockDefaultMap
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            // Command line (testing/automation):
            //   --apply a,b [--game X] | --remove [--game X] | --build out.vpk a,b
            var updated = args.Length > 0 && args[0] == "--updated";
            if (args.Length > 0 && !updated)
            {
                try
                {
                    if (args[0] == "--build")
                    {
                        Installer.Build(args[1], args[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
                        return 0;
                    }
                    var cfg = Config.Load();
                    for (var i = 0; i < args.Length; i++)
                    {
                        if (args[i] == "--game") cfg.Game = args[++i];
                        else if (args[i] == "--apply") cfg.Options = args[++i].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                    }
                    if (args.Contains("--remove")) Installer.Remove(cfg);
                    else Installer.Apply(cfg);
                    return 0;
                }
                catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainWindow(updated));
            return 0;
        }
    }

    internal static class T
    {
        public static readonly bool Pt = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt";
        public static string S(string en, string pt) => Pt ? pt : en;
    }

    internal sealed class Option
    {
        public string Id, Group, Text, Hint;
        public Option(string id, string group, string text, string hint) { Id = id; Group = group; Text = text; Hint = hint; }
    }

    internal static class Catalog
    {
        // Snow is a single choice: these ids are mutually exclusive ("" = keep the snow).
        public static readonly string[] SnowIds = { "", "ground_snow", "falling_snow", "no_snow" };
        public static string[] SnowLabels => new[]
        {
            T.S("Keep", "Manter"), T.S("Ground only", "Só do chão"), T.S("Falling only", "Só a que cai"), T.S("All snow", "Toda a neve"),
        };

        public static readonly Option[] Options =
        {
            new Option("sky", T.S("MAP", "MAPA"),
                T.S("Original sky", "Céu original"),
                T.S("Swaps the winter sky for the regular one.", "Troca o céu de inverno pelo de antes do Natal.")),
            new Option("decorations", T.S("MAP", "MAPA"),
                T.S("No decorations", "Sem enfeites"),
                T.S("Removes string lights, garlands and mistletoe. The tree and the frozen pool stay.", "Tira pisca-piscas, guirlandas e visco. A árvore e a piscina congelada ficam.")),
            new Option("crates", T.S("MAP", "MAPA"),
                T.S("Regular crates", "Caixas normais"),
                T.S("Breakable gift boxes use the regular crate look.", "As caixas de presente quebráveis voltam a ser caixas normais.")),
            new Option("music", T.S("SOUND", "SOM"),
                T.S("Original soundtrack", "Trilha sonora original"),
                T.S("Menu, hideout and match loading music from before the event.", "Músicas do menu, do hideout e da conexão de antes do evento.")),
            new Option("ambience", T.S("SOUND", "SOM"),
                T.S("Original lane ambience", "Som ambiente original"),
                T.S("Removes the winter wind from the lanes.", "Tira o vento de inverno das lanes.")),
        };
        public static readonly string[] Default = { "no_snow", "sky", "decorations", "music", "ambience" };
    }

    internal sealed class Config
    {
        public string Game = "";
        public string Vpk = "";
        public List<string> Options = Catalog.Default.ToList();

        private static string FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeadlockDefaultMap", "config.txt");

        public static Config Load()
        {
            var c = new Config();
            if (File.Exists(FilePath))
            {
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var i = line.IndexOf('=');
                    if (i < 0) continue;
                    var k = line.Substring(0, i); var v = line.Substring(i + 1);
                    if (k == "game") c.Game = v;
                    else if (k == "vpk") c.Vpk = v;
                    else if (k == "options") c.Options = v.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).ToList();
                }
            }
            if (string.IsNullOrEmpty(c.Game)) c.Game = Steam.FindGame();
            if (string.IsNullOrEmpty(c.Vpk) || !File.Exists(Path.Combine(c.Game, "addons", c.Vpk))) c.Vpk = Installer.FindInstalled(c.Game);
            return c;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[] { "game=" + Game, "vpk=" + Vpk, "options=" + string.Join(",", Options) });
        }
    }

    internal static class Steam
    {
        public static string FindGame()
        {
            var roots = new List<string>();
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
                    if (k?.GetValue("SteamPath") is string sp) roots.Add(sp.Replace('/', '\\'));
            }
            catch { }
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"));
            var libs = new List<string>();
            foreach (var r in roots)
            {
                var vdf = Path.Combine(r, "steamapps", "libraryfolders.vdf");
                if (!File.Exists(vdf)) continue;
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    libs.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            }
            foreach (var l in libs.Distinct())
            {
                var c = Path.Combine(l, "steamapps", "common", "Deadlock", "game", "citadel");
                if (File.Exists(Path.Combine(c, "gameinfo.gi"))) return c;
            }
            return "";
        }
    }

    internal static class Installer
    {
        public const string Marker = "deadlock_default_map.txt";
        public const string RepoUrl = "https://github.com/JonasHenriqueDev/deadlock-default-map";

        // Finds an already installed copy (e.g. from an older version with another config file).
        public static string FindInstalled(string game)
        {
            try
            {
                var addons = Path.Combine(game, "addons");
                if (Directory.Exists(addons))
                    foreach (var f in Directory.GetFiles(addons, "pak*_dir.vpk"))
                        if (Vpk.IsOurs(f)) return Path.GetFileName(f);
            }
            catch { }
            return "";
        }

        public static void Apply(Config cfg)
        {
            Check(cfg);
            var addons = Path.Combine(cfg.Game, "addons");
            Directory.CreateDirectory(addons);
            var files = ModuleFiles(cfg.Options);
            var name = VpkName(addons, cfg.Vpk);
            var target = Path.Combine(addons, name);
            if (files.Count > 0)
            {
                files[Marker] = Encoding.UTF8.GetBytes("Deadlock Default Map: " + string.Join(",", cfg.Options));
                Vpk.Write(files, target);
            }
            else
            {
                if (File.Exists(target)) File.Delete(target);
                name = "";
            }
            // Drop older copies of this mod (e.g. one another pack renumbered), so unticked options really go away.
            foreach (var f in Directory.GetFiles(addons, "pak*_dir.vpk"))
                if (!string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase) && Vpk.IsOurs(f)) File.Delete(f);
            UpdateGameInfo(cfg.Game, cfg.Options.Contains("no_snow"));
            cfg.Vpk = name;
            cfg.Save();
        }

        public static void Remove(Config cfg)
        {
            Check(cfg);
            var addons = Path.Combine(cfg.Game, "addons");
            if (Directory.Exists(addons))
                foreach (var f in Directory.GetFiles(addons, "pak*_dir.vpk"))
                    if (Vpk.IsOurs(f)) File.Delete(f);
            UpdateGameInfo(cfg.Game, false);
            cfg.Vpk = "";
            cfg.Save();
        }

        // Builds a standalone VPK (for manual installs).
        public static void Build(string output, IEnumerable<string> options)
        {
            var files = ModuleFiles(options);
            files[Marker] = Encoding.UTF8.GetBytes("Deadlock Default Map: " + string.Join(",", options));
            Vpk.Write(files, output);
        }

        private static void Check(Config cfg)
        {
            if (Process.GetProcessesByName("deadlock").Length > 0)
                throw new Exception(T.S("Close Deadlock first.", "Feche o Deadlock antes."));
            if (!File.Exists(Path.Combine(cfg.Game ?? "", "gameinfo.gi")))
                throw new Exception(T.S("Invalid game folder. Pick Deadlock\\game\\citadel.", "Pasta do jogo inválida. Escolha a pasta Deadlock\\game\\citadel."));
        }

        private static SortedDictionary<string, byte[]> ModuleFiles(IEnumerable<string> options)
        {
            var asm = Assembly.GetExecutingAssembly();
            var r = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
            // "All snow" also hides the snow materials, so the snow is gone even if the game
            // ignores the r_citadel_snow line (e.g. after an update).
            var list = options.ToList();
            if (list.Contains("no_snow")) list.AddRange(new[] { "ground_snow", "falling_snow" });
            foreach (var opt in list.Distinct())
            {
                var prefix = "mod/" + opt + "/";
                foreach (var res in asm.GetManifestResourceNames().Where(n => n.StartsWith(prefix, StringComparison.Ordinal)))
                {
                    using (var s = asm.GetManifestResourceStream(res))
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        r[res.Substring(prefix.Length).ToLowerInvariant()] = ms.ToArray();
                    }
                }
            }
            return r;
        }

        private static string VpkName(string addons, string current)
        {
            // Other packs (e.g. CompLock) renumber files, so the saved name may now be someone else's VPK.
            if (!string.IsNullOrEmpty(current) && File.Exists(Path.Combine(addons, current)) && Vpk.IsOurs(Path.Combine(addons, current))) return current;
            if (!string.IsNullOrEmpty(current) && !File.Exists(Path.Combine(addons, current))
                && !Directory.GetFiles(addons, "pak*_dir.vpk").Any(Vpk.IsOurs)) return current;
            foreach (var f in Directory.GetFiles(addons, "pak*_dir.vpk"))
                if (Vpk.IsOurs(f)) return Path.GetFileName(f);
            var max = 0;
            foreach (var f in Directory.GetFiles(addons, "pak*_dir.vpk"))
            {
                var m = Regex.Match(Path.GetFileName(f), @"^pak(\d+)_dir\.vpk$");
                if (m.Success) max = Math.Max(max, int.Parse(m.Groups[1].Value));
            }
            return $"pak{max + 1:D2}_dir.vpk";
        }

        private static void UpdateGameInfo(string game, bool noSnow)
        {
            var gi = Path.Combine(game, "gameinfo.gi");
            var t = File.ReadAllText(gi);
            var orig = t;
            if (!t.Contains("citadel/addons"))
            {
                var paths = "\t\t\tGame\t\t\t\tcitadel/addons\r\n\t\t\tMod\t\t\t\t\tcitadel\r\n\t\t\tWrite\t\t\t\tcitadel\r\n\t\t\tGame\t\t\t\tcitadel\r\n\t\t\tWrite\t\t\t\tcore\r\n\t\t\tMod\t\t\t\t\tcore\r\n\t\t\tGame\t\t\t\tcore\r\n";
                t = Regex.Replace(t, @"[ \t]*Game\t+citadel\r?\n[ \t]*Game\t+core\r?\n", paths.Replace("$", "$$"));
                if (!t.Contains("citadel/addons"))
                    throw new Exception(T.S("Could not find where to mount the addons folder in gameinfo.gi.", "Não achei onde ativar a pasta addons no gameinfo.gi."));
            }
            t = Regex.Replace(t, @"[ \t]*// (Mod sem Natal|Default Map)[^\r\n]*\r?\n", "");
            t = Regex.Replace(t, "[ \\t]*\"r_citadel_snow\"[^\\r\\n]*\\r?\\n", "");
            if (noSnow)
            {
                var re = new Regex(@"(ConVars\s*\r?\n\s*\{[^\r\n]*\r?\n)");
                t = re.Replace(t, m => m.Groups[1].Value + "\t\t// Default Map: turns off seasonal snow\r\n\t\t\"r_citadel_snow\" \"0\"\r\n", 1);
            }
            if (t != orig)
            {
                File.Copy(gi, gi + ".before-default-map-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"), true);
                File.WriteAllText(gi, t);
            }
        }
    }

    internal static class Vpk
    {
        // VPK v2 with the data inside the _dir.vpk itself, plus the MD5 section.
        public static void Write(SortedDictionary<string, byte[]> files, string output)
        {
            var tree = new SortedDictionary<string, SortedDictionary<string, SortedDictionary<string, byte[]>>>(StringComparer.Ordinal);
            foreach (var kv in files)
            {
                var i = kv.Key.LastIndexOf('/');
                var dir = i >= 0 ? kv.Key.Substring(0, i) : " ";
                var name = kv.Key.Substring(i + 1);
                var j = name.LastIndexOf('.');
                var ext = name.Substring(j + 1); var stem = name.Substring(0, j);
                if (!tree.TryGetValue(ext, out var byDir)) tree[ext] = byDir = new SortedDictionary<string, SortedDictionary<string, byte[]>>(StringComparer.Ordinal);
                if (!byDir.TryGetValue(dir, out var byName)) byDir[dir] = byName = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
                byName[stem] = kv.Value;
            }
            var treeMs = new MemoryStream(); var tw = new BinaryWriter(treeMs);
            var data = new MemoryStream();
            void Z(string s) { tw.Write(Encoding.UTF8.GetBytes(s)); tw.Write((byte)0); }
            foreach (var ext in tree)
            {
                Z(ext.Key);
                foreach (var dir in ext.Value)
                {
                    Z(dir.Key);
                    foreach (var f in dir.Value)
                    {
                        Z(f.Key);
                        tw.Write(Crc32(f.Value)); tw.Write((ushort)0); tw.Write((ushort)0x7FFF);
                        tw.Write((uint)data.Length); tw.Write((uint)f.Value.Length); tw.Write((ushort)0xFFFF);
                        data.Write(f.Value, 0, f.Value.Length);
                    }
                    tw.Write((byte)0);
                }
                tw.Write((byte)0);
            }
            tw.Write((byte)0); tw.Flush();
            var outMs = new MemoryStream(); var ow = new BinaryWriter(outMs);
            foreach (var v in new uint[] { 0x55AA1234, 2, (uint)treeMs.Length, (uint)data.Length, 0, 48, 0 }) ow.Write(v);
            ow.Write(treeMs.ToArray()); ow.Write(data.ToArray());
            using (var md5 = MD5.Create())
            {
                ow.Write(md5.ComputeHash(treeMs.ToArray()));
                ow.Write(md5.ComputeHash(new byte[0]));
                ow.Flush();
                ow.Write(md5.ComputeHash(outMs.ToArray()));
            }
            ow.Flush();
            File.WriteAllBytes(output, outMs.ToArray());
        }

        // Our VPK carries a marker file (also recognizes the earlier "sem Natal" builds).
        public static bool IsOurs(string file)
        {
            try
            {
                using (var fs = File.OpenRead(file))
                using (var br = new BinaryReader(fs))
                {
                    if (br.ReadUInt32() != 0x55AA1234) return false;
                    var version = br.ReadUInt32(); var size = br.ReadInt32();
                    if (version == 2) fs.Seek(28, SeekOrigin.Begin);
                    var text = Encoding.ASCII.GetString(br.ReadBytes(size));
                    return text.Contains("deadlock_default_map") || text.Contains("deadlock_sem_natal");
                }
            }
            catch { return false; }
        }

        private static uint Crc32(byte[] b)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var x in b)
            {
                crc ^= x;
                for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
            return ~crc;
        }
    }

    // Self-update from the latest GitHub release: the mod files live inside the exe,
    // so updating the exe also updates the mod.
    internal static class Updater
    {
        private const string Api = "https://api.github.com/repos/JonasHenriqueDev/deadlock-default-map/releases/latest";
        private const string Asset = "DeadlockDefaultMap.exe";

        public sealed class Release { public Version Version; public string Tag, Url, Sha256; }

        private static Version Norm(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        public static Version Current => Norm(Assembly.GetExecutingAssembly().GetName().Version);
        public static string CurrentText => Current.ToString(3);

        private static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient();
            wc.Headers[HttpRequestHeader.UserAgent] = "DeadlockDefaultMap/" + CurrentText;
            return wc;
        }

        // Returns the latest release if it is newer than this exe, otherwise null.
        public static Release Check()
        {
            string json;
            using (var wc = Client())
            {
                wc.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                json = wc.DownloadString(Api);
            }
            var d = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(json);
            var tag = d["tag_name"] as string ?? "";
            if (!Version.TryParse(tag.TrimStart('v', 'V'), out var v) || Norm(v) <= Current) return null;
            foreach (var a in (object[])d["assets"])
            {
                var ad = (Dictionary<string, object>)a;
                if ((ad["name"] as string) != Asset) continue;
                ad.TryGetValue("digest", out var digest);
                var sha = digest as string;
                return new Release
                {
                    Version = Norm(v), Tag = tag,
                    Url = (string)ad["browser_download_url"],
                    Sha256 = sha != null && sha.StartsWith("sha256:") ? sha.Substring(7).ToLowerInvariant() : null,
                };
            }
            return null;
        }

        // Downloads the new exe, swaps it in (a running exe can be renamed) and starts it.
        public static void Install(Release r)
        {
            var exe = Application.ExecutablePath;
            var tmp = exe + ".new";
            var old = exe + ".old";
            using (var wc = Client()) wc.DownloadFile(r.Url, tmp);
            if (r.Sha256 != null)
            {
                string got;
                using (var sha = SHA256.Create())
                using (var fs = File.OpenRead(tmp))
                    got = BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
                if (got != r.Sha256)
                {
                    File.Delete(tmp);
                    throw new Exception(T.S("The download is corrupted. Try again.", "O download veio corrompido. Tente de novo."));
                }
            }
            if (File.Exists(old)) File.Delete(old);
            File.Move(exe, old);
            try { File.Move(tmp, exe); }
            catch { File.Move(old, exe); throw; }
            Process.Start(exe, "--updated");
        }

        public static void Cleanup()
        {
            for (var i = 0; i < 20; i++)
            {
                try { var old = Application.ExecutablePath + ".old"; if (File.Exists(old)) File.Delete(old); return; }
                catch { System.Threading.Thread.Sleep(250); }
            }
        }
    }

    internal static class Theme
    {
        public static readonly Color Back = Color.FromArgb(13, 18, 26);
        public static readonly Color Card = Color.FromArgb(20, 28, 39);
        public static readonly Color Border = Color.FromArgb(38, 52, 68);
        public static readonly Color Text = Color.FromArgb(228, 236, 245);
        public static readonly Color Muted = Color.FromArgb(132, 150, 170);
        public static readonly Color Accent = Color.FromArgb(94, 200, 235);
        public static readonly Color Good = Color.FromArgb(110, 215, 160);
        public static readonly Color Bad = Color.FromArgb(235, 90, 80);

        public static GraphicsPath Round(Rectangle r, int radius)
        {
            var d = radius * 2; var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    // Rounded card with a thin border.
    internal sealed class Card : Panel
    {
        public Card() { DoubleBuffered = true; BackColor = Theme.Back; }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var b = new SolidBrush(Theme.Card))
            using (var pen = new Pen(Theme.Border))
            {
                e.Graphics.FillPath(b, p);
                e.Graphics.DrawPath(pen, p);
            }
        }
    }

    // Pill switch.
    internal sealed class Toggle : Control
    {
        private bool on;
        public event EventHandler Changed;
        public bool Checked { get => on; set { on = value; Invalidate(); } }
        public Toggle()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
            Size = new Size(42, 24); Cursor = Cursors.Hand; BackColor = Theme.Card;
        }
        protected override void OnClick(EventArgs e) { Checked = !Checked; Changed?.Invoke(this, e); base.OnClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var p = Theme.Round(new Rectangle(0, 0, Width - 1, Height - 1), (Height - 1) / 2))
            using (var b = new SolidBrush(on ? Theme.Accent : Color.FromArgb(50, 64, 80)))
                g.FillPath(b, p);
            var k = Height - 6;
            using (var b = new SolidBrush(Color.FromArgb(240, 240, 240)))
                g.FillEllipse(b, on ? Width - k - 4 : 3, 3, k, k);
        }
    }

    internal sealed class MainWindow : Form
    {
        private readonly Config cfg = Config.Load();
        private readonly Label folder = new Label();
        private readonly Dictionary<string, Toggle> toggles = new Dictionary<string, Toggle>();
        private readonly List<Button> snowButtons = new List<Button>();
        private string snow = "";
        private readonly Label status = new Label();
        private Updater.Release update;

        public MainWindow(bool updated = false)
        {
            Text = "Deadlock Default Map";
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Back; ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 832);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // Header: name, subtitle, game folder.
            var header = new Panel { Dock = DockStyle.Top, Height = 96, BackColor = Theme.Back };
            header.Controls.Add(new Label { Text = "Default Map", Font = new Font("Segoe UI", 17f, FontStyle.Bold), Left = 20, Top = 12, AutoSize = true });
            header.Controls.Add(new Label { Text = T.S("Deadlock · classic theme without snow", "Deadlock · tema clássico sem neve") + "  ·  v" + Updater.CurrentText, ForeColor = Theme.Muted, Left = 176, Top = 24, AutoSize = true });
            var repo = new LinkLabel { Text = "GitHub", Left = 576, Top = 24, AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent, LinkBehavior = LinkBehavior.HoverUnderline };
            repo.Click += (s, e) => { try { Process.Start(Installer.RepoUrl); } catch { } };
            header.Controls.Add(repo);
            header.Controls.Add(new Label { Text = T.S("GAME FOLDER", "PASTA DO JOGO"), Font = new Font("Segoe UI", 8f, FontStyle.Bold), ForeColor = Theme.Muted, Left = 22, Top = 62, AutoSize = true });
            folder.SetBounds(130, 60, 420, 20); folder.AutoEllipsis = true;
            folder.Text = string.IsNullOrEmpty(cfg.Game) ? T.S("(not found, click Change)", "(não encontrada, clique em Alterar)") : cfg.Game;
            header.Controls.Add(folder);
            var change = new LinkLabel { Text = T.S("Change", "Alterar"), Left = 568, Top = 60, AutoSize = true, LinkColor = Theme.Accent, ActiveLinkColor = Theme.Accent, LinkBehavior = LinkBehavior.HoverUnderline };
            change.Click += (s, e) =>
            {
                using (var d = new FolderBrowserDialog { Description = "Deadlock\\game\\citadel" })
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        var p = d.SelectedPath;
                        var sub = Path.Combine(p, "game", "citadel");
                        if (!File.Exists(Path.Combine(p, "gameinfo.gi")) && File.Exists(Path.Combine(sub, "gameinfo.gi"))) p = sub;
                        cfg.Game = p; folder.Text = p;
                    }
            };
            header.Controls.Add(change);
            header.Paint += (s, e) => { using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1); };

            // Footer: status, remove, apply.
            var footer = new Panel { Dock = DockStyle.Bottom, Height = 124, BackColor = Color.FromArgb(17, 24, 34) };
            footer.Paint += (s, e) => { using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, 0, footer.Width, 0); };
            status.SetBounds(20, 12, 600, 20); status.AutoEllipsis = true;
            SetStatus(string.IsNullOrEmpty(cfg.Vpk) ? T.S("Not installed.", "Não instalado.") : T.S("Installed as addons\\", "Instalado em addons\\") + cfg.Vpk + ".", Theme.Good);
            footer.Controls.Add(status);
            footer.Controls.Add(new Label { Text = T.S("Works with CompLock. After a game update, click Apply again.", "Compatível com o CompLock. Depois de atualizar o jogo, clique em Aplicar de novo."), ForeColor = Theme.Muted, Left = 20, Top = 38, AutoSize = true });
            var remove = new Button { Text = T.S("Remove mod", "Remover mod"), Left = 310, Top = 66, Width = 150, Height = 44, FlatStyle = FlatStyle.Flat, BackColor = Theme.Card, ForeColor = Theme.Text, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), Cursor = Cursors.Hand };
            remove.FlatAppearance.BorderColor = Theme.Bad;
            remove.FlatAppearance.BorderSize = 1;
            remove.Click += (s, e) => Run(() =>
            {
                if (MessageBox.Show(this, T.S("Remove the mod and bring back the Christmas map?", "Remover o mod e voltar o mapa de Natal?"),
                        "Deadlock Default Map", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                Installer.Remove(cfg);
                SetStatus(T.S("Mod removed. The addons folder stays mounted for other mods.", "Mod removido. A pasta addons continua ativa para outros mods."), Theme.Good);
            });
            footer.Controls.Add(remove);
            var apply = new Button { Text = T.S("Apply", "Aplicar"), Left = 470, Top = 66, Width = 150, Height = 44, FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Color.FromArgb(8, 22, 32), Font = new Font("Segoe UI", 11f, FontStyle.Bold), Cursor = Cursors.Hand };
            apply.FlatAppearance.BorderSize = 0;
            apply.Click += (s, e) => Run(() =>
            {
                if (update != null)
                {
                    SetStatus(T.S("Downloading ", "Baixando a ") + update.Tag + "...", Theme.Muted);
                    Refresh();
                    Updater.Install(update); // restarts the app, which reapplies the mod
                    Close();
                    return;
                }
                cfg.Options = new List<string>();
                if (snow != "") cfg.Options.Add(snow);
                cfg.Options.AddRange(Catalog.Options.Where(o => toggles[o.Id].Checked).Select(o => o.Id));
                Installer.Apply(cfg);
                SetStatus(string.IsNullOrEmpty(cfg.Vpk)
                    ? T.S("Done. Only gameinfo.gi was changed. Start Deadlock.", "Pronto. Só o gameinfo.gi foi ajustado. Abra o Deadlock.")
                    : T.S("Installed as addons\\", "Instalado em addons\\") + cfg.Vpk + T.S(". Start Deadlock.", ". Abra o Deadlock."), Theme.Good);
            });
            footer.Controls.Add(apply);

            // After a self-update: clean up and rebuild the mod with the new files.
            if (updated)
            {
                Updater.Cleanup();
                if (!string.IsNullOrEmpty(cfg.Vpk) || cfg.Options.Contains("no_snow"))
                {
                    try
                    {
                        Installer.Apply(cfg);
                        SetStatus(T.S("Updated to v", "Atualizado para a v") + Updater.CurrentText + T.S(". Mod reapplied.", ". Mod reaplicado."), Theme.Good);
                    }
                    catch (Exception ex)
                    {
                        SetStatus(T.S("Updated to v", "Atualizado para a v") + Updater.CurrentText + T.S(". Click Apply: ", ". Clique em Aplicar: ") + ex.Message, Theme.Bad);
                    }
                }
            }

            // Look for a newer release in the background; the main button becomes "Update".
            Shown += async (s, e) =>
            {
                var r = await Task.Run(() => { try { return Updater.Check(); } catch { return null; } });
                if (r == null || IsDisposed) return;
                update = r;
                apply.Text = T.S("Update", "Atualizar");
                SetStatus(T.S("New version ", "Nova versão ") + r.Tag + T.S(" available. Click Update.", " disponível. Clique em Atualizar."), Theme.Accent);
            };

            // Options list.
            var body = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Back };
            var y = 14;
            const int x = 20, w = 582;

            body.Controls.Add(Section(T.S("SNOW", "NEVE"), x, y)); y += 26;
            var snowCard = new Card { Left = x, Top = y, Width = w, Height = 104 };
            snowCard.Controls.Add(new Label { Text = T.S("Remove snow", "Tirar neve"), Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), BackColor = Theme.Card, Left = 16, Top = 12, AutoSize = true });
            snowCard.Controls.Add(new Label { Text = T.S("\"All snow\" turns off the whole snow system and is the lightest.", "\"Toda a neve\" desliga todo o sistema de neve e é o mais leve."), ForeColor = Theme.Muted, BackColor = Theme.Card, Left = 16, Top = 34, Width = w - 32, Height = 20, AutoEllipsis = true });
            snow = Catalog.SnowIds.LastOrDefault(id => id != "" && cfg.Options.Contains(id)) ?? "";
            var labels = Catalog.SnowLabels;
            for (var i = 0; i < Catalog.SnowIds.Length; i++)
            {
                var id = Catalog.SnowIds[i];
                var b = new Button { Text = labels[i], Left = 16 + i * 134, Top = 62, Width = 126, Height = 30, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(26, 36, 50), Cursor = Cursors.Hand, Tag = id };
                b.Click += (s, e) => { snow = id; PaintSnow(); };
                snowButtons.Add(b); snowCard.Controls.Add(b);
            }
            PaintSnow();
            body.Controls.Add(snowCard); y += snowCard.Height + 18;

            string group = null;
            foreach (var o in Catalog.Options)
            {
                if (o.Group != group) { group = o.Group; body.Controls.Add(Section(group, x, y)); y += 26; }
                var card = new Card { Left = x, Top = y, Width = w, Height = 66 };
                var t = new Toggle { Left = 16, Top = 21, Checked = cfg.Options.Contains(o.Id) };
                toggles[o.Id] = t;
                var title = new Label { Text = o.Text, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), BackColor = Theme.Card, Left = 72, Top = 11, AutoSize = true, Cursor = Cursors.Hand };
                var hint = new Label { Text = o.Hint, ForeColor = Theme.Muted, BackColor = Theme.Card, Left = 72, Top = 34, Width = w - 88, Height = 20, AutoEllipsis = true, Cursor = Cursors.Hand };
                EventHandler flip = (s, e) => t.Checked = !t.Checked;
                title.Click += flip; hint.Click += flip; card.Click += flip;
                card.Controls.AddRange(new Control[] { t, title, hint });
                body.Controls.Add(card); y += card.Height + 10;
            }
            body.Controls.Add(new Label { Left = 0, Top = y, Height = 8, Width = 1 }); // bottom margin when scrolling

            Controls.Add(body); Controls.Add(footer); Controls.Add(header);
            AcceptButton = apply;
        }

        private static Label Section(string text, int x, int y) =>
            new Label { Text = text, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = Theme.Muted, Left = x + 2, Top = y, AutoSize = true };

        private void PaintSnow()
        {
            foreach (var b in snowButtons)
            {
                var sel = (string)b.Tag == snow;
                b.FlatAppearance.BorderColor = sel ? Theme.Accent : Theme.Border;
                b.FlatAppearance.BorderSize = 1;
                b.ForeColor = sel ? Theme.Accent : Theme.Text;
                b.Font = new Font("Segoe UI", 9.5f, sel ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        private void SetStatus(string text, Color color) { status.Text = text; status.ForeColor = color; }

        private void Run(Action a)
        {
            try { Cursor = Cursors.WaitCursor; a(); }
            catch (Exception ex) { SetStatus(ex.Message, Theme.Bad); }
            finally { Cursor = Cursors.Default; }
        }
    }
}
