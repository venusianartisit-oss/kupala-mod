// Kupala 1.0.2 launcher for Heroes III ERA (mod KupalaT10). PM, 01.12.2026.
// Build: mcs -target:winexe -win32icon:icon.ico -resource:banner_base.png -resource:about.jpg
//        -r:System.Windows.Forms.dll -r:System.Drawing.dll KupalaLauncher102.cs -out:Kupala.exe
// Lives in the game root (next to "h3era HD.exe"). Never edits WoG/ERA/HD files:
//  - "with / without Kupala" edits only Mods\list.txt (backup first, lower mod wins in ERA);
//  - language = Kupala_Language.ps1 (uk / ru / en / pl);
//  - screen settings = the original HD_Launcher.exe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("Kupala Launcher")]
[assembly: AssemblyProduct("Kupala for Heroes III ERA")]
[assembly: AssemblyVersion("1.0.4.0")]
[assembly: AssemblyFileVersion("1.0.4.0")]

static class G
{
    public static string Root = AppDomain.CurrentDomain.BaseDirectory;
    public const string Version = "1.0.4";
    public static readonly string[] KupalaMods = { "KupalaT10", "KupalaT10Pak", "KupalaT10WoGScripts", "KupalaLang" };
    public static string P(params string[] parts) { string r = Root; foreach (string s in parts) r = Path.Combine(r, s); return r; }
    public static string ListTxt { get { return P("Mods", "list.txt"); } }
    public static string StateDir { get { return P("Mods", "KupalaT10", "langsets", "_state"); } }
    public static string LauncherState { get { return P("Mods", "KupalaT10", "launcher_off.txt"); } }
    public static Encoding Ansi = Encoding.GetEncoding(1251);

    public static string GameExe()
    {
        foreach (string c in new[] { "h3era HD.exe", "h3era hd.exe", "h3era.exe" })
            if (File.Exists(P(c))) return c;
        return null;
    }
    public static bool GameRunning()
    {
        foreach (Process p in Process.GetProcesses())
        {
            string n = p.ProcessName.ToLowerInvariant();
            if (n == "h3era" || n == "h3era hd" || n == "hd_launcher" || n == "heroes3") return true;
        }
        return false;
    }
    public static List<string> ReadList()
    {
        var l = new List<string>();
        if (File.Exists(ListTxt)) foreach (string s in File.ReadAllLines(ListTxt, Ansi)) l.Add(s);
        return l;
    }
    public static bool KupalaOn()
    {
        foreach (string s in ReadList()) if (s.Trim().Equals("KupalaT10", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
    public static string Lang()
    {
        string f = Path.Combine(StateDir, "current.txt");
        try { if (File.Exists(f)) { string v = File.ReadAllText(f).Trim(); if (v.Length > 0) return v; } } catch { }
        return "uk";
    }
}

// Kupala off: remember the exact lines and their positions, then remove them. On: put them back where they were.
static class Switch
{
    public static void Off()
    {
        var list = G.ReadList();
        var keep = new List<string>(); var saved = new List<string>();
        for (int i = 0; i < list.Count; i++)
        {
            bool k = false;
            foreach (string m in G.KupalaMods) if (list[i].Trim().Equals(m, StringComparison.OrdinalIgnoreCase)) k = true;
            if (k) saved.Add(i + "\t" + list[i]); else keep.Add(list[i]);
        }
        if (saved.Count == 0) return;
        File.Copy(G.ListTxt, G.ListTxt + ".bak_kupala_launcher", true);
        File.WriteAllLines(G.LauncherState, saved.ToArray(), Encoding.UTF8);
        File.WriteAllLines(G.ListTxt, keep.ToArray(), G.Ansi);
    }
    public static void On()
    {
        if (!File.Exists(G.LauncherState)) return;
        var list = G.ReadList();
        foreach (string row in File.ReadAllLines(G.LauncherState, Encoding.UTF8))
        {
            int t = row.IndexOf('\t'); if (t < 1) continue;
            int pos = int.Parse(row.Substring(0, t)); string name = row.Substring(t + 1);
            if (list.Exists(x => x.Trim().Equals(name.Trim(), StringComparison.OrdinalIgnoreCase))) continue;
            list.Insert(Math.Min(pos, list.Count), name);
        }
        File.Copy(G.ListTxt, G.ListTxt + ".bak_kupala_launcher", true);
        File.WriteAllLines(G.ListTxt, list.ToArray(), G.Ansi);
        File.Delete(G.LauncherState);
    }
}

static class Banner
{
    public static Bitmap Make()
    {
        var bmp = new Bitmap(640, 130);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (var bg = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("banner_base.png"))) g.DrawImage(bg, 0, 0, 640, 130);
            FontFamily ff;
            try { ff = new FontFamily("Georgia"); } catch { ff = FontFamily.GenericSerif; }
            using (var path = new GraphicsPath())
            {
                path.AddString("КУПАЛА", ff, (int)FontStyle.Bold, 46f, new Point(16, 8), StringFormat.GenericDefault);
                using (var m = new Matrix()) { m.Translate(2, 3); using (var sp = (GraphicsPath)path.Clone()) { sp.Transform(m); using (var sb = new SolidBrush(Color.FromArgb(170, 18, 10, 4))) g.FillPath(sb, sp); } }
                using (var br = new LinearGradientBrush(new Rectangle(0, 12, 10, 50), Color.FromArgb(255, 238, 176), Color.FromArgb(206, 150, 54), 90f))
                    g.FillPath(br, path);
                using (var pen = new Pen(Color.FromArgb(74, 42, 14), 1.4f)) g.DrawPath(pen, path);
            }
            using (var f1 = new Font("Segoe UI", 10.5f))
            using (var w = new SolidBrush(Color.FromArgb(226, 222, 208)))
            using (var y = new SolidBrush(Color.FromArgb(234, 198, 122)))
            {
                using (var sh = new SolidBrush(Color.FromArgb(200, 10, 6, 2)))
                {
                    g.DrawString("Heroes III · ERA · HD", f1, sh, 21, 73);
                    g.DrawString("український народний замок · версія " + G.Version, f1, sh, 21, 94);
                }
                g.DrawString("Heroes III · ERA · HD", f1, w, 20, 72);
                g.DrawString("український народний замок · версія " + G.Version, f1, y, 20, 93);
            }
        }
        return bmp;
    }
}

class MainForm : Form
{
    Label state; RadioButton[] langs; TextBox log; ListView check; Button bWith, bWithout;
    static readonly string[] LangCode = { "uk", "en", "pl" };   // ru: next release (user 02.12 00:49)
    static readonly string[] LangName = { "Українська", "English", "Polski" };

    public MainForm(int tab)
    {
        Text = "Купала " + G.Version; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        ClientSize = new Size(660, 640); BackColor = Color.FromArgb(236, 233, 222); Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var frame = new Panel { Left = 10, Top = 10, Width = 640, Height = 130, BackColor = Color.FromArgb(60, 20, 14) };
        frame.Controls.Add(new PictureBox { Dock = DockStyle.Fill, Image = Banner.Make() }); Controls.Add(frame);

        state = new Label { Left = 10, Top = 160, Width = 250, Height = 22, ForeColor = Color.FromArgb(150, 30, 20), Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
        Controls.Add(state);
        bWithout = new Button { Text = "Грати без Купали", Left = 270, Top = 150, Width = 170, Height = 34, FlatStyle = FlatStyle.System };
        bWith = new Button { Text = "Грати з Купалою", Left = 450, Top = 150, Width = 200, Height = 34, Font = new Font("Segoe UI", 10f, FontStyle.Bold), FlatStyle = FlatStyle.System };
        bWith.Click += (s, e) => Play(true); bWithout.Click += (s, e) => Play(false);
        Controls.Add(bWithout); Controls.Add(bWith);

        var tabs = new TabControl { Left = 10, Top = 196, Width = 640, Height = 390 };
        tabs.TabPages.Add(GameTab()); tabs.TabPages.Add(ChangesTab()); tabs.TabPages.Add(CheckTab()); tabs.TabPages.Add(AboutTab());
        if (tab >= 0 && tab < tabs.TabCount) tabs.SelectedIndex = tab;
        Controls.Add(tabs);

        var foot = new Label { Left = 10, Top = 606, Width = 500, Height = 20, ForeColor = Color.FromArgb(110, 104, 92), Text = "Купала " + G.Version + " · гра: " + G.Root.TrimEnd('\\', '/') };
        var bExit = new Button { Text = "Вихід", Left = 530, Top = 598, Width = 120, Height = 30, FlatStyle = FlatStyle.System };
        bExit.Click += (s, e) => Close();
        Controls.Add(foot); Controls.Add(bExit);
        Refresh2();
    }

    TabPage GameTab()
    {
        var p = new TabPage("Гра") { BackColor = Color.FromArgb(246, 244, 236) };
        var gl = new GroupBox { Text = "Мова гри", Left = 12, Top = 10, Width = 290, Height = 150 };
        langs = new RadioButton[LangCode.Length];
        for (int i = 0; i < LangCode.Length; i++)
        {
            langs[i] = new RadioButton { Text = LangName[i], Left = 16, Top = 24 + i * 29, Width = 250, Tag = LangCode[i] };
            langs[i].CheckedChanged += LangChanged; gl.Controls.Add(langs[i]);
        }
        p.Controls.Add(gl);
        var note = new Label { Left = 14, Top = 168, Width = 290, Height = 64, ForeColor = Color.FromArgb(90, 84, 72),
            Text = "Мова змінюється для всієї гри. Після зміни мови починайте нову гру: тексти скриптів зберігаються всередині старих сейвів." };
        p.Controls.Add(note);
        var gs = new GroupBox { Text = "Екран", Left = 318, Top = 10, Width = 296, Height = 150 };
        var bHd = new Button { Text = "Налаштування екрана (HD)", Left = 16, Top = 28, Width = 262, Height = 32, FlatStyle = FlatStyle.System };
        bHd.Click += (s, e) => Run("HD_Launcher.exe", "");
        var hint = new Label { Left = 16, Top = 68, Width = 264, Height = 70, ForeColor = Color.FromArgb(90, 84, 72),
            Text = "Роздільна здатність, вікно або повний екран — у рідному лаунчері HD. Купала ці налаштування не змінює." };
        gs.Controls.Add(bHd); gs.Controls.Add(hint); p.Controls.Add(gs);
        var bDir = new Button { Text = "Відкрити папку гри", Left = 334, Top = 176, Width = 262, Height = 30, FlatStyle = FlatStyle.System };
        bDir.Click += (s, e) => Run("explorer.exe", "\"" + G.Root + "\"");
        p.Controls.Add(bDir);
        log = new TextBox { Left = 12, Top = 240, Width = 602, Height = 106, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 9f), BackColor = Color.White };
        p.Controls.Add(log);
        return p;
    }

    TabPage ChangesTab()
    {
        var p = new TabPage("Що змінено") { BackColor = Color.FromArgb(246, 244, 236) };
        string f = G.P("ЗМІНИ.txt"), text = "Файл ЗМІНИ.txt не знайдено.";
        try { if (File.Exists(f)) text = File.ReadAllText(f, Encoding.UTF8); } catch { }
        p.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = text.Replace("\r\n", "\n").Replace("\n", "\r\n"), BackColor = Color.White });
        return p;
    }

    TabPage CheckTab()
    {
        var p = new TabPage("Перевірка") { BackColor = Color.FromArgb(246, 244, 236) };
        var info = new Label { Left = 12, Top = 10, Width = 470, Height = 36, Text = "Чи всі файли Купали на місці і такі, як після встановлення (за списками MANIFEST_r3.txt, MANIFEST_1_0_2.txt, MANIFEST_1_0_3.txt і MANIFEST_1_0_4.txt)." };
        var b = new Button { Text = "Перевірити", Left = 492, Top = 10, Width = 122, Height = 30, FlatStyle = FlatStyle.System };
        check = new ListView { Left = 12, Top = 52, Width = 602, Height = 296, View = View.Details, FullRowSelect = true, GridLines = true };
        check.Columns.Add("Файл", 380); check.Columns.Add("Стан", 200);
        b.Click += (s, e) => Verify();
        p.Controls.Add(info); p.Controls.Add(b); p.Controls.Add(check);
        return p;
    }

    TabPage AboutTab()
    {
        var p = new TabPage("Про мод") { BackColor = Color.FromArgb(246, 244, 236) };
        try { var pic = new PictureBox { Left = 12, Top = 12, Width = 250, Height = 257, Image = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("about.jpg")) }; p.Controls.Add(pic); } catch { }
        p.Controls.Add(new Label { Left = 276, Top = 12, Width = 338, Height = 320, Text =
            "Купала — український народний замок для Heroes III ERA (HD).\r\n\r\n" +
            "Свої істоти, герої, будівлі, жилища на карті, Зміїні лігва і Зміїна скарбниця.\r\n\r\n" +
            "Мови: українська, English, polski.\r\n\r\n" +
            "Гра запускається тільки через h3era HD.exe. Старий KupalaLauncher.exe не використовуйте.\r\n\r\n" +
            "Версія " + G.Version + "." });
        return p;
    }

    void Refresh2()
    {
        bool on = G.KupalaOn(); string lang = G.Lang();
        state.Text = on ? "Зараз: гра з Купалою" : "Зараз: гра без Купали";
        for (int i = 0; i < LangCode.Length; i++) { langs[i].CheckedChanged -= LangChanged; langs[i].Checked = (LangCode[i] == lang); langs[i].CheckedChanged += LangChanged; }
    }

    void LangChanged(object s, EventArgs e)
    {
        var rb = (RadioButton)s; if (!rb.Checked) return;
        if (G.GameRunning()) { log.Text = "Спочатку закрийте гру."; Refresh2(); return; }
        string ps = G.P("Kupala_Language.ps1");
        if (!File.Exists(ps)) { log.Text = "Не знайдено Kupala_Language.ps1."; Refresh2(); return; }
        log.Text = "Змінюю мову на " + rb.Text + "…"; log.Refresh();
        var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + ps + "\" -Lang " + rb.Tag + " -GameDir \"" + G.Root.TrimEnd('\\', '/') + "\"")   // PS 5.1: $PSScriptRoot is empty in a param default (A1, 02.12)
        { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true, WorkingDirectory = G.Root };
        try
        {
            using (var pr = Process.Start(psi))
            {
                string o = pr.StandardOutput.ReadToEnd() + pr.StandardError.ReadToEnd(); pr.WaitForExit();
                log.Text = (pr.ExitCode == 0 ? "Готово: " + rb.Text : "Не вдалося (код " + pr.ExitCode + ")") + "\r\n" + o.Trim();
            }
        }
        catch (Exception ex) { log.Text = "PowerShell не запустився: " + ex.Message; }
        Refresh2();
    }

    void Play(bool kupala)
    {
        if (G.GameRunning()) { MessageBox.Show("Гра вже запущена. Закрийте її і спробуйте ще раз.", "Купала"); return; }
        string exe = G.GameExe();
        if (exe == null) { MessageBox.Show("Не знайдено h3era HD.exe. Покладіть лаунчер у папку гри.", "Купала"); return; }
        try { if (kupala) Switch.On(); else Switch.Off(); }
        catch (Exception ex) { MessageBox.Show("Не вдалося перемкнути: " + ex.Message, "Купала"); return; }
        Refresh2();
        Run(exe, "");
    }

    void Run(string file, string args)
    {
        string full = file.Contains("\\") || file == "explorer.exe" ? file : G.P(file);
        try { Process.Start(new ProcessStartInfo(full, args) { WorkingDirectory = G.Root, UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show("Не вдалося запустити " + file + ":\n" + ex.Message, "Купала"); }
    }

    void Verify()
    {
        check.Items.Clear(); int ok = 0, bad = 0;
        // expected SHA: MANIFEST_r3.txt ("path<TAB>size<TAB>sha"), then MANIFEST_1_0_2.txt ("sha  path  base=...") overrides
        var want = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string m1 = G.P("MANIFEST_r3.txt"), m2 = G.P("MANIFEST_1_0_2.txt");
        if (File.Exists(m1))
            foreach (string raw in File.ReadAllLines(m1, Encoding.UTF8))
            {
                string[] c = raw.Split('\t');
                if (c.Length == 3 && c[2].Length == 64) want[c[0].Replace('/', '\\')] = c[2];
            }
        foreach (string mm in new[] { m2, G.P("MANIFEST_1_0_3.txt"), G.P("MANIFEST_1_0_4.txt") })   // later lists override earlier ones, same format
            if (File.Exists(mm))
                foreach (string raw in File.ReadAllLines(mm, Encoding.UTF8))
                {
                    string[] c = raw.Split(new[] { "  " }, StringSplitOptions.RemoveEmptyEntries);
                    if (c.Length >= 2 && c[0].Length == 64) want[c[1].Trim().Replace('/', '\\')] = c[0];
                }
        if (want.Count == 0) { check.Items.Add(new ListViewItem(new[] { "MANIFEST_r3.txt / MANIFEST_1_0_2.txt", "немає списків" })); return; }
        bool other = G.Lang() != "uk";
        foreach (var kv in want)
        {
            if (kv.Key.StartsWith("MANIFEST_", StringComparison.OrdinalIgnoreCase)) continue;
            string f = G.P(kv.Key), st;
            int code;   // 0 OK, 1 moved by language switch, 2 missing, 3 changed (1.0.4: status by code, not by text)
            if (!File.Exists(f)) code = other ? 1 : 2;
            else using (var s = File.OpenRead(f)) code = BitConverter.ToString(SHA256.Create().ComputeHash(s)).Replace("-", "").Equals(kv.Value, StringComparison.OrdinalIgnoreCase) ? 0 : 3;
            st = code == 0 ? "OK" : code == 1 ? "перенесено перемикачем мови" : code == 2 ? "немає файлу" : "змінено";
            if (code <= 1) ok++; else { bad++; check.Items.Add(new ListViewItem(new[] { kv.Key, st })); }
        }
        check.Items.Insert(0, new ListViewItem(new[] { "Разом: " + ok + " у порядку", bad == 0 ? "все гаразд" : bad + " з відмінностями" }));
    }
}

static class Program
{
    [STAThread]
    static void Main(string[] a)
    {
        int tab = 0; string shot = null;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] == "--root" && i + 1 < a.Length) G.Root = a[++i];
            else if (a[i] == "--tab" && i + 1 < a.Length) tab = int.Parse(a[++i]);
            else if (a[i] == "--screenshot" && i + 1 < a.Length) shot = a[++i];
        }
        Application.EnableVisualStyles();
        var f = new MainForm(tab);
        if (shot != null)
        {
            f.Shown += (s, e) => { Application.DoEvents(); var bmp = new Bitmap(f.ClientSize.Width, f.ClientSize.Height); f.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(shot); f.Close(); };
        }
        Application.Run(f);
    }
}
