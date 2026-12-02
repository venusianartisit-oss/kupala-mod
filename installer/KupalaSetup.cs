// Kupala 1.0.2 setup (PM, 01.12.2026). One exe = this stub + payload zip + 16-byte footer.
// Build stub:  mcs -target:winexe -win32icon:icon.ico -resource:banner_base.png -resource:Kupala.exe
//              -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.IO.Compression.dll KupalaSetup102.cs -out:setup_stub.exe
// Glue on Windows:  powershell -File glue.ps1  (stub + payload_1_0_2.zip + footer "offset(int64) KUPALA02")
// Payload zip: files at game-relative paths + MANIFEST_SETUP.tsv (path, size, sha256, action add|replace, base).
// Rules: replace only when current SHA == base (or already == new); anything else is a conflict -> asks; backup first;
// only Mods\list.txt is edited (+ heroes3.ini / era.ini language when the user picks Ukrainian); nothing is deleted.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("Kupala 1.0.4 Setup")]
[assembly: AssemblyProduct("Kupala for Heroes III ERA")]
[assembly: AssemblyVersion("1.0.4.0")]
[assembly: AssemblyFileVersion("1.0.4.0")]

class Entry { public string Path, Sha, Action, Base; public long Size;
    // 1.0.4: base may list several accepted SHAs separated by "|" (e.g. 1.0.3b and 1.0.3c of the same file)
    public bool IsBase(string sha) { if (Base == null) return false; foreach (string b in Base.Split(new[] { '|' })) if (b.Length == 64 && b.Equals(sha, StringComparison.OrdinalIgnoreCase)) return true; return false; } }

class SubStream : Stream
{
    readonly Stream s; readonly long start, len; long pos;
    public SubStream(Stream s, long start, long len) { this.s = s; this.start = start; this.len = len; }
    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return true; } }
    public override bool CanWrite { get { return false; } }
    public override long Length { get { return len; } }
    public override long Position { get { return pos; } set { pos = value; } }
    public override void Flush() { }
    public override int Read(byte[] b, int o, int c)
    {
        if (pos >= len) return 0; if (c > len - pos) c = (int)(len - pos);
        s.Position = start + pos; int n = s.Read(b, o, c); pos += n; return n;
    }
    public override long Seek(long off, SeekOrigin or)
    {
        pos = or == SeekOrigin.Begin ? off : or == SeekOrigin.Current ? pos + off : len + off; return pos;
    }
    public override void SetLength(long v) { throw new NotSupportedException(); }
    public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
}

static class Core
{
    public static readonly Encoding Ansi = Encoding.GetEncoding(1251);
    public static readonly string[] OldMods = { "KupalaAme", "Third Upgrade Mod", "TumSleep", "KupalaSleep" };
    public static readonly string[] OurMods = { "KupalaT10", "KupalaT10Pak", "KupalaT10WoGScripts" };
    public static string Game, BackupDir, LogPath;
    public static bool LangWasReset;
    public static StringBuilder Log = new StringBuilder();
    public static Action<string> Say = s => { };

    public static void L(string s) { Log.AppendLine(DateTime.Now.ToString("HH:mm:ss") + "  " + s); Say(s); }
    public static string Sha(string f) { using (var st = File.OpenRead(f)) return Hex(SHA256.Create().ComputeHash(st)); }
    public static string Sha(Stream st) { return Hex(SHA256.Create().ComputeHash(st)); }
    static string Hex(byte[] h) { return BitConverter.ToString(h).Replace("-", ""); }
    public static bool LangActive()
    {
        string lt = G("Mods\\list.txt"); if (!File.Exists(lt)) return false;
        foreach (string t in File.ReadAllLines(lt)) if (t.Trim().Equals("KupalaLang", StringComparison.OrdinalIgnoreCase)) return true;
        return File.Exists(G("Mods\\KupalaT10\\langsets\\_state\\moved.txt"));   // B4: files still in the stash even if list.txt was edited by hand
    }
    public static int RunLang(string lng, string wd) { return RunLang(lng, wd, null); }
    public static int RunLang(string lng, string wd, ZipArchive z)
    {
        string ps = G("Kupala_Language.ps1");
        if (!File.Exists(ps) && z != null)   // 1.0.4: the game lost its switcher -> use the one from the payload, from %TEMP%, game untouched
        {
            var ze = z.GetEntry("Kupala_Language.ps1");
            if (ze != null) { ps = Path.Combine(Path.GetTempPath(), "Kupala_Language_" + Guid.NewGuid().ToString("N") + ".ps1"); using (var a = ze.Open()) using (var b = File.Create(ps)) a.CopyTo(b); L("Kupala_Language.ps1 немає в грі — беру з інсталятора: " + ps); }
        }
        if (!File.Exists(ps)) { L("Мова " + lng + ": немає Kupala_Language.ps1"); return -2; }
        L("Мова " + lng + ": запускаю Kupala_Language.ps1…");
        var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + ps + "\" -Lang " + lng + " -GameDir \"" + Game.TrimEnd('\\', '/') + "\"")
        { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, WorkingDirectory = wd };
        var buf = new StringBuilder();
        using (var p = new Process { StartInfo = psi })
        {
            p.OutputDataReceived += (o, e) => { if (e.Data != null) lock (buf) buf.AppendLine(e.Data); };
            p.ErrorDataReceived += (o, e) => { if (e.Data != null) lock (buf) buf.AppendLine(e.Data); };
            p.Start(); p.BeginOutputReadLine(); p.BeginErrorReadLine();
            if (!p.WaitForExit(10 * 60 * 1000)) { try { p.Kill(); } catch { } L(buf.ToString().Trim()); L("Мова: перевищено 10 хв, процес зупинено"); if (ps.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) try { File.Delete(ps); } catch { } return -1; }
            p.WaitForExit(); L(buf.ToString().Trim()); L("Мова: код " + p.ExitCode); int rc = p.ExitCode;
            if (ps.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)) try { File.Delete(ps); } catch { }
            return rc;
        }
    }
    public static string G(string rel) { return Path.Combine(Game, rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)); }

    public static ZipArchive OpenPayload(out long size)
    {
        string me = Assembly.GetExecutingAssembly().Location;
        var fs = new FileStream(me, FileMode.Open, FileAccess.Read, FileShare.Read);
        var foot = new byte[16]; fs.Seek(-16, SeekOrigin.End); fs.Read(foot, 0, 16);
        if (Encoding.ASCII.GetString(foot, 8, 8) != "KUPALA02") { fs.Dispose(); throw new Exception("У цьому файлі немає архіву Купали (setup_stub без payload)."); }
        long off = BitConverter.ToInt64(foot, 0); size = fs.Length - 16 - off;
        return new ZipArchive(new SubStream(fs, off, size), ZipArchiveMode.Read);
    }

    public static List<Entry> Manifest(ZipArchive z)
    {
        var e = z.GetEntry("MANIFEST_SETUP.tsv"); if (e == null) throw new Exception("В архіві немає MANIFEST_SETUP.tsv");
        var list = new List<Entry>();
        using (var r = new StreamReader(e.Open(), Encoding.UTF8))
        {
            string line; bool head = true;
            while ((line = r.ReadLine()) != null)
            {
                if (head) { head = false; if (line.StartsWith("path")) continue; }
                var c = line.Split('\t'); if (c.Length < 4) continue;
                list.Add(new Entry { Path = c[0].Replace('/', '\\'), Size = long.Parse(c[1]), Sha = c[2].ToUpperInvariant(), Action = c[3], Base = c.Length > 4 ? c[4].ToUpperInvariant() : "" });
            }
        }
        return list;
    }

    // dry run: what will happen with each file. Returns conflicts (file exists, SHA is neither new nor base).
    public static List<string> Plan(List<Entry> m, out int add, out int repl, out int same)
    {
        var conf = new List<string>(); add = repl = same = 0;
        foreach (var e in m)
        {
            string f = G(e.Path);
            if (!File.Exists(f)) { add++; continue; }
            string s = Sha(f);
            if (s == e.Sha) same++;
            else if (e.IsBase(s)) repl++;
            else conf.Add(e.Path);
        }
        return conf;
    }

    public static void Backup(string rel)
    {
        string src = G(rel); if (!File.Exists(src)) return;
        string dst = Path.Combine(BackupDir, rel.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar)); Directory.CreateDirectory(Path.GetDirectoryName(dst));
        if (!File.Exists(dst)) File.Copy(src, dst);
    }

    public static void Install(ZipArchive z, List<Entry> m, bool overwriteConflicts, string lang, bool oldLauncherOff, bool shortcut, Action<int> progress)
    {
        Directory.CreateDirectory(BackupDir);
        string stPath = G("Mods\\KupalaT10\\install_state.tsv");
        RecoverTmp(stPath);
        var prev = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var backs = new List<string>(); string prevLnk = null;
        if (File.Exists(stPath))
            foreach (string row in File.ReadAllLines(stPath, Encoding.UTF8))
            {
                var c = row.Split('\t');
                if (c[0] == "backup" && c.Length > 1) backs.Add(c[1]);
                else if (c[0] == "shortcut") prevLnk = row;
                else if (c.Length >= 4 && c[0] != "path") prev[c[0]] = row;
            }
        MergeJournal(stPath + ".journal", prev, backs);   // 1.0.4: an earlier run was cut off -> its rows still count
        if (!backs.Contains(BackupDir)) backs.Add(BackupDir);
        var state = new StringBuilder("path\tsha_after\twas\tbackup\n");
        Directory.CreateDirectory(Path.GetDirectoryName(stPath));
        var jr = new StreamWriter(stPath + ".journal", true, new UTF8Encoding(false)) { AutoFlush = true };   // write-ahead journal (x517 V1)
        jr.Write("backup\t" + BackupDir + "\n");
        try {
        int i = 0, add = 0, repl = 0, same = 0, skip = 0;
        foreach (var e in m)
        {
            i++; if (i % 25 == 0) progress(i * 100 / m.Count);
            string f = G(e.Path);
            string was = "new"; string keepBk = null;
            string pw; string[] pc = prev.TryGetValue(e.Path, out pw) ? pw.Split('\t') : null;
            bool ownEarlier = pc != null && pc.Length >= 4 && pc[2] != "same";   // 1.0.4: Kupala put this file here before
            if (!File.Exists(f) && ownEarlier) { was = pc[2]; keepBk = pc[3]; }   // E3: file gone, but the original backup still belongs to it
            if (File.Exists(f))
            {
                string s = Sha(f);
                if (s == e.Sha) { same++; string pr; state.Append(prev.TryGetValue(e.Path, out pr) ? pr + "\n" : e.Path + "\t" + e.Sha + "\tsame\t\n"); continue; }
                bool okBase = e.IsBase(s);
                if (!okBase && !overwriteConflicts) { skip++; L("ПРОПУЩЕНО (файл змінено не нами): " + e.Path); string pk; if (prev.TryGetValue(e.Path, out pk)) state.Append(pk + "\n"); continue; }   // 1.0.4: keep the earlier run's row so uninstall still knows the file
                if (!okBase) { Backup(e.Path); L("Вашу версію " + e.Path + " збережено в " + BackupDir); }   // E1: the player's own edit is overwritten only with a copy, as the window promised
                if (ownEarlier)
                {
                    was = pc[2]; keepBk = pc[3];   // keep how it first got here (new = delete on uninstall, base = the ORIGINAL backup)
                    if (keepBk.Length > 0 && !File.Exists(Path.Combine(keepBk, e.Path.Replace('\\', Path.DirectorySeparatorChar))))
                        L("УВАГА: немає першої резервної копії для " + e.Path + " (" + keepBk + "); при видаленні файл залишиться.");   // E2
                }
                else { if (okBase) Backup(e.Path); was = okBase ? "base" : "conflict:" + s; }
            }
            var ze = z.GetEntry(e.Path.Replace('\\', '/')) ?? z.GetEntry(e.Path);
            if (ze == null) throw new Exception("В архіві немає " + e.Path);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            string tmp = f + ".kupala_tmp";
            using (var src = ze.Open()) using (var dst = File.Create(tmp)) src.CopyTo(dst);
            if (Sha(tmp) != e.Sha) { File.Delete(tmp); throw new Exception("Пошкоджений файл в архіві: " + e.Path); }
            string row = e.Path + "\t" + e.Sha + "\t" + was + "\t" + (keepBk ?? (was == "new" ? "" : BackupDir));
            jr.Write(row + "\n");   // before the swap: a crash after this line leaves a row whose SHA does not match yet -> uninstall keeps the file
            if (File.Exists(f)) File.Delete(f);
            File.Move(tmp, f);
            if (was == "new" && keepBk == null) add++; else repl++;
            state.Append(row + "\n");
        }
        L(string.Format("Файли: додано {0}, замінено {1}, вже були {2}, пропущено {3}.", add, repl, same, skip));
        // E5: rows of files from earlier versions that are no longer in this manifest stay on record (uninstall still handles them)
        var inMan = new HashSet<string>(StringComparer.OrdinalIgnoreCase); foreach (var e in m) inMan.Add(e.Path);
        int kept = 0; foreach (var kv in prev) if (!inMan.Contains(kv.Key) && !kv.Key.Equals("Kupala.exe", StringComparison.OrdinalIgnoreCase)) { state.Append(kv.Value + "\n"); kept++; }
        if (kept > 0) L("Записи попередніх версій без змін: " + kept);

        // Kupala.exe (launcher) from the stub itself
        using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("Kupala.exe"))
        {
            string f = G("Kupala.exe"); string pr;
            bool had = File.Exists(f); if (had) Backup("Kupala.exe");
            using (var w = File.Create(f)) r.CopyTo(w);
            if (prev.TryGetValue("Kupala.exe", out pr)) { var c = pr.Split('\t'); state.Append("Kupala.exe\t" + Sha(f) + "\t" + c[2] + "\t" + c[3] + "\n"); }
            else state.Append("Kupala.exe\t" + Sha(f) + "\t" + (had ? "base" : "new") + "\t" + (had ? BackupDir : "") + "\n");
        }

        ListTxt();
        if (lang == "uk") Language();
        if (oldLauncherOff) OldLauncher();
        string lnkRow = shortcut ? Shortcut(prevLnk) : null;
        if (lnkRow == null) lnkRow = prevLnk;   // shortcut made by an earlier run stays on record

        var head = new StringBuilder(); foreach (string b in backs) head.Append("backup\t" + b + "\n");
        if (lnkRow != null) head.Append(lnkRow + "\n");
        string stTmp = stPath + ".tmp";
        File.WriteAllText(stTmp, head.ToString() + state.ToString() + "end\t1.0.4\n", Encoding.UTF8);   // N1: complete-file marker
        if (File.Exists(stPath)) File.Replace(stTmp, stPath, null); else File.Move(stTmp, stPath);   // R1: no moment without a state file
        jr.Dispose(); jr = null; File.Delete(stPath + ".journal");
        } finally { if (jr != null) jr.Dispose(); }
        progress(100);
    }

    static void RecoverTmp(string stPath)
    {
        string t = stPath + ".tmp";
        if (File.Exists(stPath) || !File.Exists(t)) return;
        var ls = File.ReadAllLines(t, Encoding.UTF8);
        if (ls.Length > 0 && ls[ls.Length - 1].StartsWith("end\t")) { File.Move(t, stPath); L("Відновлено install_state.tsv з .tmp (попередній запуск обірвався)."); }
        else L("install_state.tsv.tmp неповний — не використовую; береться журнал.");
    }

    // Rows of a journal left by a cut-off run: later rows win; backup dirs are added in order.
    static void MergeJournal(string jp, Dictionary<string, string> rows, List<string> backs)
    {
        if (!File.Exists(jp)) return;
        L("Знайдено журнал перерваного встановлення: " + jp);
        foreach (string row in File.ReadAllLines(jp, Encoding.UTF8))
        {
            var c = row.Split('\t');
            if (c[0] == "backup" && c.Length > 1) { if (!backs.Contains(c[1])) backs.Add(c[1]); }
            else if (c.Length >= 4) rows[c[0]] = row;   // journal holds only files that were actually written
        }
    }


    // Uninstall: only what Kupala put there and nobody changed since (SHA check); originals come back from the first backup.
    public static void Uninstall()
    {
        string stPath = G("Mods\\KupalaT10\\install_state.tsv"); string jp = stPath + ".journal"; RecoverTmp(stPath);
        if (!File.Exists(stPath) && !File.Exists(jp)) throw new Exception("Купалу встановлено не цим інсталятором (немає install_state.tsv).");
        var all = new List<string>(File.Exists(stPath) ? File.ReadAllLines(stPath, Encoding.UTF8) : new string[0]);
        var byPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var backs = new List<string>(); var other = new List<string>();
        foreach (string r in all) { var c = r.Split('\t'); if (c[0] == "backup" && c.Length > 1) { if (!backs.Contains(c[1])) backs.Add(c[1]); } else if (c.Length >= 4 && c[0] != "path") byPath[c[0]] = r; else other.Add(r); }
        MergeJournal(jp, byPath, backs);   // 1.0.4: a cut-off install is undone too
        var rows = new List<string>(); foreach (string b in backs) rows.Add("backup\t" + b); rows.AddRange(other); rows.AddRange(byPath.Values);
        // 1.0.4: en/pl/ru active -> bring uk back first, so stashed files return to their places and KupalaLang leaves list.txt
        if (LangActive())
        {
            L("Активна інша мова: спочатку повертаю українську…");
            int rc; long psz; ZipArchive pz = null; try { pz = OpenPayload(out psz); } catch { }
            try { rc = RunLang("uk", Game, pz); } finally { if (pz != null) pz.Dispose(); }
            if (rc != 0 || LangActive()) throw new Exception("Не вдалося повернути українську перед видаленням (код " + rc + "). Нічого не видалено.");
        }
        int del = 0, back = 0, keep = 0;
        foreach (string r in rows)
        {
            var c = r.Split('\t'); if (c.Length < 4 || c[0] == "path" || c[0] == "backup" || c[0] == "shortcut") continue;
            string f = G(c[0]); string was = c[2];
            if (was == "same") { keep++; continue; }
            if (!File.Exists(f)) continue;
            if (Sha(f) != c[1]) { keep++; L("Залишено (змінено після встановлення): " + c[0]); continue; }
            if (was == "new") { File.Delete(f); del++; continue; }
            string b = Path.Combine(c[3], c[0].Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar));
            if (c[3].Length > 0 && File.Exists(b)) { File.Copy(b, f, true); back++; } else { keep++; L("Немає резервної копії: " + c[0]); }
        }
        L(string.Format("Файли Купали: видалено {0}, повернуто з резерву {1}, залишено {2}.", del, back, keep));
        string keepDir = Game + "_kupala_uninstall_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        if (backs.Count > 0)
            foreach (string rel in new[] { "Mods\\list.txt", "heroes3.ini", "_HD3_Data\\Settings\\era.ini" })
            {
                string b = null; foreach (string bk in backs) { string cand = Path.Combine(bk, rel.Replace('\\', Path.DirectorySeparatorChar)); if (File.Exists(cand)) { b = cand; break; } }   // N2: per file
                if (b == null) continue;
                if (File.Exists(b))
                {
                    string cur = G(rel);   // 1.0.4: player's later edits are kept, not lost
                    if (File.Exists(cur) && Sha(cur) != Sha(b)) { string kp = Path.Combine(keepDir, rel); Directory.CreateDirectory(Path.GetDirectoryName(kp)); File.Copy(cur, kp, true); L("Поточний " + rel + " збережено в " + keepDir); }
                    File.Copy(b, cur, true); L("Повернуто як було: " + rel);
                }
            }
        if (File.Exists(G("KupalaLauncher_old.exe")) && !File.Exists(G("KupalaLauncher.exe"))) { File.Move(G("KupalaLauncher_old.exe"), G("KupalaLauncher.exe")); L("Старий KupalaLauncher.exe повернуто"); }
        // Desktop shortcut: only one this installer made (row "shortcut" in install_state) and nobody changed since.
        string lr = null; foreach (string r in rows) if (r.StartsWith("shortcut\t")) lr = r;
        if (lr == null) L("Ярлик на робочому столі не чіпаю: інсталятор його не створював.");
        else try
        {
            var c = lr.Split('\t'); string lnk = c[1], sha = c.Length > 2 ? c[2] : "", bl = c.Length > 3 ? c[3] : "";
            if (!File.Exists(lnk)) L("Ярлика вже немає: " + lnk);
            else if (Sha(lnk) != sha) L("Ярлик залишено (змінено після встановлення): " + lnk);
            else if (bl.Length > 0 && File.Exists(bl)) { File.Copy(bl, lnk, true); L("Ярлик «Купала» повернуто як був"); }
            else { File.Delete(lnk); L("Ярлик «Купала», створений інсталятором, прибрано"); }
        }
        catch (Exception ex) { L("Ярлик: " + ex.Message); }
        string un = stPath + ".uninstalled_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"); int k = 1;
        while (File.Exists(un + (k > 1 ? "_" + k : "")) || File.Exists(un + (k > 1 ? "_" + k : "") + ".journal")) k++;
        if (File.Exists(stPath)) File.Move(stPath, un + (k > 1 ? "_" + k : ""));
        if (File.Exists(jp)) File.Move(jp, un + (k > 1 ? "_" + k : "") + ".journal");
        L("Купалу видалено. Резервні копії лишаються: " + string.Join("; ", backs.ToArray()));
    }

    static void ListTxt()
    {
        string lt = G("Mods\\list.txt"); Backup("Mods\\list.txt");
        var lines = new List<string>(File.ReadAllLines(lt, Ansi));
        var outl = new List<string>(); bool lang = false;
        foreach (string s in lines)
        {
            string t = s.Trim(); if (t.Length == 0) continue;
            bool drop = false;
            foreach (string o in OldMods) if (t.Equals(o, StringComparison.OrdinalIgnoreCase)) { drop = true; L("list.txt: вимкнено старий мод " + t + " (папку не видалено)"); }
            foreach (string o in OurMods) if (t.Equals(o, StringComparison.OrdinalIgnoreCase)) drop = true;
            if (t.Equals("KupalaLang", StringComparison.OrdinalIgnoreCase)) { drop = true; lang = true; }
            if (!drop) outl.Add(t);
        }
        outl.Insert(0, "KupalaT10");            // in ERA the lower mod in list.txt wins
        outl.Add("KupalaT10Pak"); outl.Add("KupalaT10WoGScripts");
        if (lang) outl.Add("KupalaLang");
        File.WriteAllLines(lt, outl.ToArray(), Ansi);
        L("list.txt: " + string.Join(" | ", outl.ToArray()));
    }

    static void Language()
    {
        string h3 = G("heroes3.ini");
        if (File.Exists(h3))
        {
            Backup("heroes3.ini");
            var l = new List<string>(File.ReadAllLines(h3, Ansi)); int era = -1, lng = -1;
            for (int i = 0; i < l.Count; i++)
            {
                string t = l[i].Trim();
                if (t.StartsWith("[")) { if (era >= 0 && lng < 0) break; era = t.Equals("[Era]", StringComparison.OrdinalIgnoreCase) ? i : -1; }
                else if (era >= 0 && t.StartsWith("Language=", StringComparison.OrdinalIgnoreCase)) lng = i;
            }
            if (lng >= 0) l[lng] = "Language=ua";
            else if (era >= 0) l.Insert(era + 1, "Language=ua");
            else { l.Add("[Era]"); l.Add("Language=ua"); }
            File.WriteAllLines(h3, l.ToArray(), Ansi);
            L("heroes3.ini: [Era] Language=ua");
        }
        string ei = G("_HD3_Data\\Settings\\era.ini");
        if (File.Exists(ei))
        {
            Backup("_HD3_Data\\Settings\\era.ini");
            var l = new List<string>(File.ReadAllLines(ei, Ansi)); bool done = false;
            for (int i = 0; i < l.Count; i++)
                if (l[i].TrimStart().StartsWith("<Language>")) { l[i] = "<Language> = \"#ua.ini\""; done = true; }
            if (!done) l.Add("<Language> = \"#ua.ini\"");
            File.WriteAllLines(ei, l.ToArray(), Ansi);
            L("era.ini: <Language> = \"#ua.ini\"");
        }
    }

    static void OldLauncher()
    {
        string old = G("KupalaLauncher.exe");
        if (File.Exists(old))
        {
            string to = G("KupalaLauncher_old.exe"); if (File.Exists(to)) to = G("KupalaLauncher_old_" + DateTime.Now.ToString("yyyyMMddHHmm") + ".exe");
            File.Move(old, to); L("Старий лаунчер перейменовано: " + Path.GetFileName(to));
        }
    }

    // Returns the state row "shortcut<TAB>lnk<TAB>sha_after<TAB>backup_of_user_lnk" or null.
    static string Shortcut(string prevRow)
    {
        try
        {
            string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string lnk = Path.Combine(desk, "Купала.lnk"); string bl = "";
            if (prevRow != null) { var pc = prevRow.Split('\t'); if (pc.Length > 3) bl = pc[3]; }   // keep the user's original from the first run
            else if (File.Exists(lnk)) { bl = Path.Combine(BackupDir, "Desktop_Купала.lnk"); if (!File.Exists(bl)) File.Copy(lnk, bl); }
            Type t = Type.GetTypeFromProgID("WScript.Shell"); if (t == null) { L("Ярлик не створено: немає WScript.Shell"); return null; }
            dynamic sh = Activator.CreateInstance(t); dynamic s = sh.CreateShortcut(lnk);
            s.TargetPath = G("Kupala.exe"); s.WorkingDirectory = Game; s.IconLocation = G("Kupala.exe") + ",0"; s.Description = "Купала 1.0.4"; s.Save();
            L("Ярлик «Купала» на робочому столі → Kupala.exe");
            return "shortcut\t" + lnk + "\t" + Sha(lnk) + "\t" + bl;
        }
        catch (Exception ex) { L("Ярлик не створено: " + ex.Message); return null; }
    }
}

class SetupForm : Form
{
    TextBox dir, log; ProgressBar bar; Button go; RadioButton[] lang; CheckBox cOld, cLnk;
    static readonly string[] Codes = { "uk", "en", "pl" };   // ru: next release
    static readonly string[] Names = { "Українська", "English", "Polski" };

    public SetupForm()
    {
        Text = "Купала 1.0.4 — встановлення"; FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        ClientSize = new Size(660, 560); BackColor = Color.FromArgb(236, 233, 222); Font = new Font("Segoe UI", 9.5f);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        var pb = new PictureBox { Left = 10, Top = 10, Width = 640, Height = 130 };
        try { pb.Image = Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream("banner_base.png")); } catch { }
        Controls.Add(pb);
        Controls.Add(new Label { Left = 10, Top = 150, Width = 640, Height = 22, Text = "Папка гри (там, де h3era HD.exe):" });
        dir = new TextBox { Left = 10, Top = 174, Width = 520, Text = Guess() };
        var bDir = new Button { Text = "Обрати…", Left = 540, Top = 172, Width = 110, Height = 28, FlatStyle = FlatStyle.System };
        bDir.Click += (s, e) => { using (var d = new FolderBrowserDialog { SelectedPath = dir.Text }) if (d.ShowDialog() == DialogResult.OK) dir.Text = d.SelectedPath; };
        Controls.Add(dir); Controls.Add(bDir);
        var gl = new GroupBox { Text = "Мова гри", Left = 10, Top = 210, Width = 300, Height = 90 };
        lang = new RadioButton[Codes.Length];
        for (int i = 0; i < Codes.Length; i++) { lang[i] = new RadioButton { Text = Names[i], Left = 12 + (i % 2) * 140, Top = 24 + (i / 2) * 30, Width = 130, Checked = i == 0 }; gl.Controls.Add(lang[i]); }
        Controls.Add(gl);
        cOld = new CheckBox { Text = "Вимкнути старий KupalaLauncher.exe", Left = 330, Top = 222, Width = 320, Checked = true };
        cLnk = new CheckBox { Text = "Ярлик «Купала» на робочому столі", Left = 330, Top = 252, Width = 320, Checked = true };
        Controls.Add(cOld); Controls.Add(cLnk);
        bar = new ProgressBar { Left = 10, Top = 312, Width = 640, Height = 18 };
        log = new TextBox { Left = 10, Top = 338, Width = 640, Height = 170, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Font = new Font("Consolas", 8.5f), BackColor = Color.White };
        Controls.Add(bar); Controls.Add(log);
        go = new Button { Text = "Встановити", Left = 410, Top = 518, Width = 130, Height = 32, Font = new Font("Segoe UI", 10f, FontStyle.Bold), FlatStyle = FlatStyle.System };
        var bx = new Button { Text = "Вихід", Left = 550, Top = 518, Width = 100, Height = 32, FlatStyle = FlatStyle.System };
        var bUn = new Button { Text = "Видалити Купалу", Left = 10, Top = 518, Width = 150, Height = 32, FlatStyle = FlatStyle.System };
        bUn.Click += (s, e) => Uninst();
        go.Click += (s, e) => Run(); bx.Click += (s, e) => Close();
        Controls.Add(go); Controls.Add(bx); Controls.Add(bUn);
        Core.Say = s => { if (IsHandleCreated) BeginInvoke((Action)(() => { log.AppendText(s + "\r\n"); })); };
    }

    static string Guess()
    {
        string here = Path.GetDirectoryName(Application.ExecutablePath);
        foreach (string c in new[] { here, @"C:\Heroes of Might and Magic 3 ERA", @"C:\Games\Heroes of Might and Magic 3 ERA", @"D:\Heroes of Might and Magic 3 ERA" })
            if (File.Exists(Path.Combine(c, "h3era HD.exe"))) return c;
        return here;
    }

    void Uninst()
    {
        string g = dir.Text.Trim().TrimEnd('\\');
        foreach (Process p in Process.GetProcesses()) { string n = p.ProcessName.ToLowerInvariant(); if (n == "h3era" || n == "h3era hd" || n == "hd_launcher") { MessageBox.Show("Закрийте гру і HD_Launcher, потім натисніть «Видалити».", "Купала"); return; } }
        if (MessageBox.Show("Видалити Купалу з " + g + "?\nПовертаються файли з резервної копії, змінені вами файли не чіпаються.", "Купала", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Core.Game = g; Core.LogPath = Path.Combine(g, "Kupala_install_log.txt");
        try { Core.Uninstall(); } catch (Exception ex) { Core.L("ПОМИЛКА: " + ex.Message); }
        try { File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); } catch { }
    }

    void Run()
    {
        string g = dir.Text.Trim().TrimEnd('\\');
        if (!File.Exists(Path.Combine(g, "h3era HD.exe")) || !File.Exists(Path.Combine(g, "Mods\\list.txt")))
        { MessageBox.Show("У цій папці немає h3era HD.exe або Mods\\list.txt.", "Купала"); return; }
        foreach (Process p in Process.GetProcesses()) { string n = p.ProcessName.ToLowerInvariant(); if (n == "h3era" || n == "h3era hd" || n == "hd_launcher") { MessageBox.Show("Закрийте гру і HD_Launcher, потім натисніть «Встановити».", "Купала"); return; } }
        string lng = "uk"; for (int i = 0; i < Codes.Length; i++) if (lang[i].Checked) lng = Codes[i];
        Core.Game = g; Core.BackupDir = g + "_backup_kupala_" + DateTime.Now.ToString("yyyyMMdd_HHmm"); Core.LogPath = Path.Combine(g, "Kupala_install_log.txt");
        go.Enabled = false; bool old = cOld.Checked, lnk = cLnk.Checked;
        new Thread(() =>
        {
            try
            {
                long size; using (var z = Core.OpenPayload(out size))
                {
                    var m = Core.Manifest(z); long need = 0; foreach (var e in m) need += e.Size;
                    // 1.0.4: an update over an active en/pl/ru keeps uk files in the language stash; bring uk back first,
                    // otherwise the switcher would later restore OLD stashed files over the new ones.
                    if (Core.LangActive())
                    {
                        Core.L("Активна інша мова (KupalaLang у list.txt): спочатку повертаю українську…");
                        int rc = Core.RunLang("uk", g, z); Core.LangWasReset = rc == 0 && !Core.LangActive();
                        if (rc != 0 || Core.LangActive()) throw new Exception("Не вдалося повернути українську перед оновленням (код " + rc + "). Файли не змінено. Запустіть Kupala_Language.bat → 1, потім інсталятор ще раз.");
                    }
                    var drive = new DriveInfo(Path.GetPathRoot(g));
                    Core.L("Купала 1.0.4: " + m.Count + " файлів, " + (need >> 20) + " МБ; вільно на диску " + (drive.AvailableFreeSpace >> 20) + " МБ");
                    if (drive.AvailableFreeSpace < need + (200L << 20)) throw new Exception("Замало місця на диску.");
                    int a, r, sm; var conf = Core.Plan(m, out a, out r, out sm);
                    Core.L(string.Format("План: додати {0}, замінити {1}, вже є {2}, змінені не нами {3}.", a, r, sm, conf.Count));
                    bool over = false;
                    if (conf.Count > 0)
                    {
                        string msg = "Ці файли змінені не Купалою (" + conf.Count + "):\n" + string.Join("\n", conf.GetRange(0, Math.Min(12, conf.Count)).ToArray()) +
                                     (conf.Count > 12 ? "\n…" : "") + "\n\nПерша кнопка (Так / Yes / Да) — замінити (ваші версії підуть у резервну копію).\nДруга кнопка (Ні / No / Нет) — не чіпати їх.";
                        over = (DialogResult)Invoke((Func<DialogResult>)(() => MessageBox.Show(msg, "Купала", MessageBoxButtons.YesNo))) == DialogResult.Yes;
                    }
                    Core.L("Резервна копія: " + Core.BackupDir);
                    if (Core.LangWasReset) Core.L("Мову повернуто на українську; після оновлення буде ввімкнено вибрану.");
                    Core.Install(z, m, over, lng, old, lnk, pc => BeginInvoke((Action)(() => bar.Value = pc)));
                }
                if (lng != "uk" && Core.RunLang(lng, g) != 0) Core.L("УВАГА: мову " + lng + " не ввімкнено; гра працює українською. Змінити мову: Kupala.exe → «Гра» → «Мова гри» або Kupala_Language.bat.");
                Core.L("ГОТОВО. Запускайте гру ярликом «Купала» або Kupala.exe у папці гри.");
            }
            catch (Exception ex) { Core.L("ПОМИЛКА: " + ex.Message + "\r\nНічого не видалено; змінені файли — у " + Core.BackupDir + (Core.LangWasReset ? "\r\nГра зараз українською; іншу мову можна ввімкнути в Kupala.exe → «Гра» → «Мова гри»." : "")); }
            finally
            {
                try { File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); } catch { }
                BeginInvoke((Action)(() => { go.Enabled = true; go.Text = "Готово"; }));
            }
        }) { IsBackground = true }.Start();
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        // --silent <gameDir> [lang]  : no window, for agent tests
        if (a.Length >= 2 && a[0] == "--uninstall")
        {
            Core.Game = a[1].TrimEnd('\\', '/'); Core.LogPath = Path.Combine(Core.Game, "Kupala_install_log.txt"); Core.Say = Console.WriteLine;
            try { Core.Uninstall(); File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); return 0; }
            catch (Exception ex) { Console.WriteLine("ERROR " + ex); Core.L("ПОМИЛКА: " + ex.Message); try { File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); } catch { } return 1; }
        }
        if (a.Length >= 2 && a[0] == "--silent")
        {
            Core.Game = a[1].TrimEnd('\\', '/'); Core.BackupDir = Core.Game + "_backup_kupala_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            Core.LogPath = Path.Combine(Core.Game, "Kupala_install_log.txt"); Core.Say = Console.WriteLine;
            try
            {
                long size; using (var z = Core.OpenPayload(out size))
                {
                    var m = Core.Manifest(z);
                    if (Core.LangActive())   // 1.0.4: same as the window path — uk back before writing files
                    { int rc0 = Core.RunLang("uk", Core.Game, z); if (rc0 != 0 || Core.LangActive()) throw new Exception("Не вдалося повернути українську перед оновленням (код " + rc0 + "). Файли не змінено."); }
                    int x, y, w; var conf = Core.Plan(m, out x, out y, out w);
                    Core.L(string.Format("План: додати {0}, замінити {1}, вже є {2}, конфлікти {3}", x, y, w, conf.Count));
                    foreach (string c in conf) Core.L("  конфлікт: " + c);
                    string sl = a.Length > 2 ? a[2] : "uk";
                    Core.Install(z, m, false, sl, true, false, p => { });
                    if (sl != "uk" && Core.RunLang(sl, Core.Game) != 0) Core.L("УВАГА: мову " + sl + " не ввімкнено; гра працює українською.");
                }
                File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); return 0;
            }
            catch (Exception ex) { Console.WriteLine("ERROR " + ex); Core.L("ПОМИЛКА: " + ex.Message); try { File.AppendAllText(Core.LogPath, Core.Log.ToString(), Encoding.UTF8); } catch { } return 1; }
        }
        Application.EnableVisualStyles();
        Application.Run(new SetupForm());
        return 0;
    }
}
