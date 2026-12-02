// Kupala - one-file installer of the whole game (personal transfer to another PC).
// One program, four modes:
//   /build "<game dir>" "<out exe>" /stub <native stub.exe> [/exclude <list.txt>]
//        writes <out exe> = native NSIS stub (carries kgs.exe) + the game as a stored zip (absolute offsets)
//   /from "<big exe>"                                      - GUI installer, payload read from <big exe>
//        (the native stub extracts kgs.exe to a temp folder and runs it with /from; .NET itself cannot load a >2 GB exe)
//   /uninstall  (or the exe is remove_game.exe)            - removes the installed game
//   /selftest "<target>"                                   - install without UI (checks)
// The zip is appended after the stub with absolute offsets (like a self-extracting zip), so the exe can be
// bigger than 2 GB: Windows maps only the stub, the data is read from the file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class G {
    public const string META = "__kupala__/";
    public const string TITLE = "Герои 3 + Купала";
    public const string GKEY = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Heroes3KupalaGame";
    public static bool Win = Environment.OSVersion.Platform == PlatformID.Win32NT;
    public static string Self { get { return Assembly.GetExecutingAssembly().Location; } }
    public static string Payload;
    public const string REMOVER = "remove_game.exe";
    // Kupala 1.0.3: launcher Kupala.exe; older builds had KupalaLauncher.exe (renamed to _old by the 1.0.3 setup)
    public static string Launcher(string t) {
        foreach (var n in new[] { "Kupala.exe", "KupalaLauncher.exe", "KupalaLauncher_old.exe" }) { string f = System.IO.Path.Combine(t, n); if (System.IO.File.Exists(f)) return f; }
        return System.IO.Path.Combine(t, "Kupala.exe");
    }
    public static Encoding L1 = Encoding.GetEncoding(28591);
    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    public static StreamWriter Log;

    public static void Out(string s) {
        try { Console.WriteLine(s); } catch { }
        if (Log != null) { Log.WriteLine(DateTime.Now.ToString("HH:mm:ss ") + s); Log.Flush(); }
    }

    [STAThread]
    static int Main(string[] a) {
        if (Win) { try { SetProcessDPIAware(); } catch { } }
        string m = a.Length > 0 ? a[0].ToLowerInvariant() : "";
        try {
            if (m == "/build") {
                if (Win) { try { AttachConsole(-1); } catch { } }
                if (a.Length < 3) { Out("usage: /build <game dir> <out exe> /stub <stub.exe> [/exclude <list.txt>]"); return 2; }
                string ex = null, st = null;
                for (int i = 3; i + 1 < a.Length; i++) { string k = a[i].ToLowerInvariant(); if (k == "/exclude") ex = a[i + 1]; if (k == "/stub") st = a[i + 1]; }
                if (st == null) { Out("ERROR: /stub <Heroes3_stub.exe> is required"); return 2; }
                return Builder.Build(a[1], a[2], ex, st);
            }
            if (m == "/selftest") {
                if (a.Length < 2) { Console.WriteLine("usage: /selftest <target>"); return 2; }
                Payload = a.Length > 3 && a[2].ToLowerInvariant() == "/from" ? a[3] : Self;
                var ins = new Installer(a[1]);
                ins.Progress = delegate (string phase, double f) { };
                ins.Run();
                Console.WriteLine("selftest ok: " + ins.Files + " files, " + ins.Bytes + " bytes; fixed " + ins.Fixed.Count);
                return 0;
            }
            if (m == "/uninstall2") { return Uninst.Stage2(a[1], a.Length > 2 ? int.Parse(a[2]) : 0); }
            if (m == "/uninstall" || Path.GetFileName(Self).ToLowerInvariant() == REMOVER) return Uninst.Stage1();
            Payload = (m == "/from" && a.Length > 1) ? a[1] : Self;
            if (!Installer.HasPayload(Payload)) {
                MessageBox.Show("Нет данных игры: " + Payload + "\r\nЗапускайте Heroes3_Kupala_OneFile.exe целиком (он большой, ~2 ГБ).", TITLE);
                return 1;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            var wz = new Wizard();
            if (a.Length > 3 && a[2] == "/demo") wz.Demo(int.Parse(a[3]));
            Application.Run(wz);
            return 0;
        } catch (Exception e) {
            Out("ERROR: " + e.Message);
            if (m != "/build" && m != "/selftest") MessageBox.Show(e.Message, TITLE, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    public static string Hex(byte[] h) { var sb = new StringBuilder(h.Length * 2); foreach (var b in h) sb.Append(b.ToString("X2")); return sb.ToString(); }
    public static string Gb(long b) { return (b / 1073741824.0).ToString("0.00") + " ГБ"; }
}

// ---------------- build ----------------
static class Builder {
    static readonly string[] TextExt = { ".ini", ".cfg", ".txt", ".json", ".xml", ".cmd", ".bat" };

    public static int Build(string game, string outExe, string excludeList, string stubExe) {
        game = Path.GetFullPath(game).TrimEnd('\\', '/');
        outExe = Path.GetFullPath(outExe);
        if (!Directory.Exists(game)) throw new Exception("game folder not found: " + game);
        if (outExe.StartsWith(game + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new Exception("the output must be outside the game folder");
        if (!File.Exists(stubExe)) throw new Exception("stub not found: " + stubExe);
        Directory.CreateDirectory(Path.GetDirectoryName(outExe));
        G.Log = new StreamWriter(outExe + ".build_log.txt", false, new UTF8Encoding(true));
        G.Out("build: " + game + " -> " + outExe);
        var skip = new List<string>();
        if (excludeList != null) foreach (var l in File.ReadAllLines(excludeList)) { var t = l.Trim().Replace('/', '\\').TrimStart('\\'); if (t.Length > 0 && !t.StartsWith("#")) skip.Add(t); }
        if (skip.Count > 0) G.Out("excluded prefixes: " + skip.Count);

        var files = new List<string>(); var dirs = new List<string>();
        Walk(game, game, files, dirs, skip);
        files.Sort(StringComparer.Ordinal); dirs.Sort(StringComparer.Ordinal);
        long total = 0; foreach (var f in files) total += new FileInfo(Path.Combine(game, f)).Length;
        G.Out("files: " + files.Count + ", empty folders: " + dirs.Count + ", bytes: " + total);
        if (total > 3900L * 1024 * 1024) G.Out("WARNING: more than 3.9 GB - the exe would not fit on a FAT32 flash drive");

        byte[] stub = File.ReadAllBytes(stubExe);
        G.Out("stub: " + stubExe + ", " + stub.Length + " bytes");
        var man = new StringBuilder(); var abs = new StringBuilder();
        string[] olds = { game, game.Replace('\\', '/'), game.Replace("\\", "\\\\") };
        var buf = new byte[1 << 20];
        // dedup: identical files (same size >= 1 MB and same SHA-256) are stored once; the copies are only listed
        var bySize = new Dictionary<long, int>(); var sizes = new Dictionary<string, long>();
        foreach (var f in files) { long l = new FileInfo(Path.Combine(game, f)).Length; sizes[f] = l; int c; bySize.TryGetValue(l, out c); bySize[l] = c + 1; }
        var pre = new Dictionary<string, string>();
        foreach (var f in files) if (sizes[f] >= 1024 * 1024 && bySize[sizes[f]] > 1) pre[f] = HashFile(Path.Combine(game, f), buf);
        var firstBySha = new Dictionary<string, string>(); int dupN = 0; long dupB = 0;
        long done = 0; int lastPct = -1;
        using (var fs = new FileStream(outExe, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 1 << 16)) {
            fs.Write(stub, 0, stub.Length);
            using (var z = new ZipArchive(fs, ZipArchiveMode.Create, true, Encoding.UTF8)) {
                foreach (var d in dirs) z.CreateEntry(d.Replace('\\', '/') + "/");
                foreach (var rel in files) {
                    string p = Path.Combine(game, rel);
                    string ph;
                    if (pre.TryGetValue(rel, out ph)) {
                        string src0;
                        if (firstBySha.TryGetValue(ph, out src0)) {
                            man.Append(rel).Append('\t').Append(sizes[rel]).Append('\t').Append(ph).Append('\t').Append(src0).Append("\r\n");
                            dupN++; dupB += sizes[rel]; done += sizes[rel];
                            continue;
                        }
                        firstBySha[ph] = rel;
                    }
                    var e = z.CreateEntry(rel.Replace('\\', '/'), CompressionLevel.NoCompression);
                    var wt = File.GetLastWriteTime(p);
                    if (wt.Year < 1981) wt = new DateTime(1981, 1, 1); if (wt.Year > 2106) wt = new DateTime(2106, 1, 1);
                    e.LastWriteTime = wt;
                    long len = 0;
                    using (var sha = SHA256.Create())
                    using (var src = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16))
                    using (var dst = e.Open()) {
                        int n;
                        while ((n = src.Read(buf, 0, buf.Length)) > 0) {
                            sha.TransformBlock(buf, 0, n, null, 0); dst.Write(buf, 0, n); len += n; done += n;
                        }
                        sha.TransformFinalBlock(buf, 0, 0);
                        man.Append(rel).Append('\t').Append(len).Append('\t').Append(G.Hex(sha.Hash)).Append("\r\n");
                    }
                    if (len <= 2 * 1024 * 1024 && Array.IndexOf(TextExt, Path.GetExtension(rel).ToLowerInvariant()) >= 0) {
                        string t = G.L1.GetString(File.ReadAllBytes(p));
                        foreach (var o in olds) if (t.IndexOf(o, StringComparison.OrdinalIgnoreCase) >= 0) { abs.Append(rel).Append("\r\n"); break; }
                    }
                    int pct = total > 0 ? (int)(done * 100 / total) : 100;
                    if (pct / 5 != lastPct / 5) { lastPct = pct; G.Out("  " + pct + "%  " + done + " bytes"); }
                }
                Meta(z, "manifest.tsv", man.ToString());
                Meta(z, "abs_paths.txt", abs.ToString());
                Meta(z, "source_path.txt", game + "\r\n");
                Meta(z, "info.txt", "files\t" + files.Count + "\r\nbytes\t" + total + "\r\nbuilt\t" + DateTime.Now.ToString("yyyy-MM-dd HH:mm") + "\r\nsaves\t" + (Skipped("Games", skip) ? "0" : "1") + "\r\n");
                Meta(z, "stub_length.txt", stub.Length + "\r\n");
            }
        }
        long size = new FileInfo(outExe).Length;
        G.Out("duplicates stored once: " + dupN + " files, " + dupB + " bytes saved");
        G.Out("exe written: " + size + " bytes; computing SHA-256...");
        if (size >= 2147483648L) G.Out("NOTE: the exe is 2 GB or more - it works only through the native stub (Heroes3_stub.exe)");
        string h;
        using (var sha = SHA256.Create()) using (var s = File.OpenRead(outExe)) h = G.Hex(sha.ComputeHash(s));
        File.WriteAllText(outExe + ".sha256", h + "\r\n");
        G.Out("SHA-256 " + h);
        G.Out("files with the old game path: " + abs.ToString().Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Length);
        G.Out("checking the archive inside the exe...");
        int cnt = 0;
        using (var s = File.OpenRead(outExe)) using (var z = new ZipArchive(s, ZipArchiveMode.Read)) foreach (var e in z.Entries) if (!e.FullName.StartsWith(G.META) && !e.FullName.EndsWith("/")) cnt++;
        if (cnt + dupN != files.Count) throw new Exception("entries in the exe: " + cnt + " + duplicates " + dupN + ", files: " + files.Count);
        if (new FileInfo(outExe).Length >= 2147483648L) G.Out("WARNING: exe is 2 GiB or larger - Windows may refuse to start it; exclude more (see build_log) and rebuild");
        G.Out("BUILD OK: " + files.Count + " files (" + cnt + " stored + " + dupN + " duplicates), " + size + " bytes");
        G.Log.Close();
        return 0;
    }

    public static string HashFile(string p, byte[] buf) {
        using (var sha = SHA256.Create()) using (var s = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16)) {
            int n; while ((n = s.Read(buf, 0, buf.Length)) > 0) sha.TransformBlock(buf, 0, n, null, 0);
            sha.TransformFinalBlock(buf, 0, 0); return G.Hex(sha.Hash);
        }
    }

    static void Meta(ZipArchive z, string name, string text) {
        var e = z.CreateEntry(G.META + name, CompressionLevel.Optimal);
        using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(text);
    }

    static void Walk(string root, string dir, List<string> files, List<string> dirs, List<string> skip) {
        bool any = false;
        foreach (var f in Directory.GetFiles(dir)) {
            string rel = f.Substring(root.Length + 1).Replace('/', '\\');
            if (Skipped(rel, skip)) continue;
            files.Add(rel.Replace('\\', Path.DirectorySeparatorChar)); any = true;
        }
        foreach (var d in Directory.GetDirectories(dir)) {
            string rel = d.Substring(root.Length + 1).Replace('/', '\\');
            if (Skipped(rel, skip)) { dirs.Add(d.Substring(root.Length + 1)); any = true; G.Out("excluded folder (kept empty): " + rel); continue; }
            if ((new DirectoryInfo(d).Attributes & FileAttributes.ReparsePoint) != 0) { G.Out("skipped link: " + rel); continue; }
            Walk(root, d, files, dirs, skip); any = true;
        }
        if (!any && dir != root) dirs.Add(dir.Substring(root.Length + 1));
    }
    static bool Skipped(string rel, List<string> skip) {
        foreach (var s in skip) {
            if (s.Length > 1 && s[0] == '*' && s.IndexOf('*', 1) < 0) { if (rel.EndsWith(s.Substring(1), StringComparison.OrdinalIgnoreCase)) return true; continue; }   // "*suffix" (1.0.4)
            if (s.EndsWith("*")) { if (rel.StartsWith(s.Substring(0, s.Length - 1), StringComparison.OrdinalIgnoreCase)) return true; continue; }   // "prefix*" (1.0.3)
            if (rel.Equals(s, StringComparison.OrdinalIgnoreCase) || rel.StartsWith(s.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}

// ---------------- install ----------------
delegate void ProgressFn(string phase, double fraction);

class Installer {
    public string Target; public ProgressFn Progress; public volatile bool Cancel;
    public int Files; public long Bytes; public List<string> Fixed = new List<string>();
    public long StubLength; public string Version = "";

    public Installer(string target) { Target = Path.GetFullPath(target).TrimEnd('\\', '/'); }

    public static bool HasPayload(string exe) {
        try {
            using (var s = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) {
                if (s.Length < 1024) return false;
                s.Seek(-22, SeekOrigin.End); var b = new byte[4]; s.Read(b, 0, 4);
                if (!(b[0] == 0x50 && b[1] == 0x4B && b[2] == 5 && b[3] == 6)) return false;
                s.Seek(0, SeekOrigin.Begin);
                using (var z = new ZipArchive(s, ZipArchiveMode.Read)) return z.GetEntry(G.META + "manifest.tsv") != null;
            }
        } catch { return false; }
    }

    public static string ReadMeta(ZipArchive z, string name) {
        var e = z.GetEntry(G.META + name); if (e == null) throw new Exception("damaged installer: no " + name);
        using (var r = new StreamReader(e.Open(), Encoding.UTF8)) return r.ReadToEnd();
    }

    public static bool WithSaves = true;
    public static long PayloadBytes(out int files) {
        using (var s = new FileStream(G.Payload, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (var z = new ZipArchive(s, ZipArchiveMode.Read)) {
            long b = 0; files = 0;
            foreach (var l in ReadMeta(z, "info.txt").Split('\n')) {
                var p = l.Trim().Split('\t'); if (p.Length < 2) continue;
                if (p[0] == "bytes") b = long.Parse(p[1]); if (p[0] == "files") files = int.Parse(p[1]); if (p[0] == "saves") WithSaves = p[1] != "0";
            }
            return b;
        }
    }

    // returns null if the folder can be used, else the reason
    public static string CheckTarget(string t, long need) {
        if (string.IsNullOrWhiteSpace(t)) return "Укажите папку.";
        foreach (char c in t) if (c < 0x20 || c > 0x7E) return "В пути к папке должны быть только латинские буквы (без кириллицы) — так требует игра.";
        string full;
        try { full = Path.GetFullPath(t).TrimEnd('\\', '/'); } catch { return "Неправильный путь."; }
        if (!Path.IsPathRooted(t) || full.Length <= 3) return "Выберите отдельную папку, не корень диска.";
        if (Directory.Exists(full) && Directory.GetFileSystemEntries(full).Length > 0) return "Папка не пустая. Выберите новую или пустую папку.";
        if (File.Exists(full)) return "Это файл, а не папка.";
        try {
            var di = new DriveInfo(Path.GetPathRoot(full));
            if (di.AvailableFreeSpace < need + 300L * 1024 * 1024) return "Мало места на диске " + di.Name + ": нужно " + G.Gb(need + 300L * 1024 * 1024) + ", свободно " + G.Gb(di.AvailableFreeSpace) + ".";
        } catch { }
        return null;
    }

    public void Run() {
        string why = CheckTarget(Target, 0); if (why != null && !why.StartsWith("Мало места")) throw new Exception(why);
        Directory.CreateDirectory(Target);
        G.Log = null;
        var log = new StringBuilder();
        using (var s = new FileStream(G.Payload, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 16))
        using (var z = new ZipArchive(s, ZipArchiveMode.Read)) {
            var man = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var l in ReadMeta(z, "manifest.tsv").Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries)) {
                var p = l.Split('\t'); if (p.Length >= 3) man[p[0].Replace('/', '\\')] = p;
            }
            string oldGame = ReadMeta(z, "source_path.txt").Trim();
            StubLength = long.Parse(ReadMeta(z, "stub_length.txt").Trim());
            long total = 0; foreach (var p in man.Values) if (p.Length < 4) total += long.Parse(p[1]);
            var buf = new byte[1 << 20]; long done = 0;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string root = Target + Path.DirectorySeparatorChar;
            foreach (var e in z.Entries) {
                if (Cancel) throw new OperationCanceledException();
                if (e.FullName.StartsWith(G.META)) continue;
                string rel = e.FullName.Replace('/', '\\').TrimEnd('\\');
                string dest = Path.GetFullPath(Path.Combine(Target, rel.Replace('\\', Path.DirectorySeparatorChar)));
                if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("bad name in the archive: " + e.FullName);
                if (e.FullName.EndsWith("/")) { Directory.CreateDirectory(dest); continue; }
                string[] want;
                if (!man.TryGetValue(rel, out want)) throw new Exception("file not in the list: " + rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                long len = 0;
                using (var sha = SHA256.Create())
                using (var src = e.Open())
                using (var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16)) {
                    int n;
                    while ((n = src.Read(buf, 0, buf.Length)) > 0) {
                        if (Cancel) throw new OperationCanceledException();
                        sha.TransformBlock(buf, 0, n, null, 0); dst.Write(buf, 0, n); len += n; done += n;
                        if (Progress != null) Progress("Распаковка и проверка файлов: " + rel, total > 0 ? (double)done / total : 1);
                    }
                    sha.TransformFinalBlock(buf, 0, 0);
                    if (len != long.Parse(want[1]) || G.Hex(sha.Hash) != want[2].ToUpperInvariant())
                        throw new Exception("Файл повреждён: " + rel + "\r\nСкопируйте установщик ещё раз.");
                }
                try { File.SetLastWriteTime(dest, e.LastWriteTime.DateTime); } catch { }
                seen.Add(rel); Files++; Bytes += len;
            }
            // copies of identical files (stored once in the installer)
            foreach (var kv in man) {
                if (kv.Value.Length < 4 || seen.Contains(kv.Key)) continue;
                if (Cancel) throw new OperationCanceledException();
                string from = Path.Combine(Target, kv.Value[3].Replace('/', '\\').Replace('\\', Path.DirectorySeparatorChar));
                string to = Path.GetFullPath(Path.Combine(Target, kv.Key.Replace('\\', Path.DirectorySeparatorChar)));
                if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("bad name in the list: " + kv.Key);
                if (Progress != null) Progress("Копии одинаковых файлов: " + kv.Key, 1);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(from, to, true);
                if (new FileInfo(to).Length != long.Parse(kv.Value[1]) || Builder.HashFile(to, buf) != kv.Value[2].ToUpperInvariant())
                    throw new Exception("Файл повреждён: " + kv.Key + "\r\nСкопируйте установщик ещё раз.");
                try { File.SetLastWriteTime(to, File.GetLastWriteTime(from)); } catch { }
                seen.Add(kv.Key); Files++; Bytes += long.Parse(kv.Value[1]);
            }
            foreach (var k in man.Keys) if (!seen.Contains(k)) throw new Exception("В установщике нет файла: " + k);
            log.Append("files ").Append(Files).Append(", bytes ").Append(Bytes).Append(", all SHA-256 ok\r\n");

            if (Progress != null) Progress("Путь к игре в настройках…", 1);
            var pairs = new List<string[]>();
            pairs.Add(new[] { oldGame, Target });
            pairs.Add(new[] { oldGame.Replace("\\", "\\\\"), Target.Replace("\\", "\\\\") });
            pairs.Add(new[] { oldGame.Replace('\\', '/'), Target.Replace('\\', '/') });
            foreach (var l in ReadMeta(z, "abs_paths.txt").Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries)) {
                string f = Path.Combine(Target, l.Trim().Replace('\\', Path.DirectorySeparatorChar)); if (!File.Exists(f)) continue;
                string t = G.L1.GetString(File.ReadAllBytes(f)), t0 = t;
                foreach (var p in pairs) t = ReplaceIC(t, p[0], p[1]);
                if (t != t0) { File.WriteAllBytes(f, G.L1.GetBytes(t)); Fixed.Add(l.Trim()); log.Append("path fixed: ").Append(l.Trim()).Append("\r\n"); }
            }
        }
        if (G.Win) {
            if (Progress != null) Progress("Библиотеки Visual C++…", 1);
            string sys = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "SysWOW64");
            foreach (var dll in new[] { "msvcp140.dll", "vcruntime140.dll" }) {
                string src = Path.Combine(Target, @"Mods\Third Upgrade Mod\" + dll), dst = Path.Combine(Target, dll);
                if (!File.Exists(Path.Combine(sys, dll)) && File.Exists(src) && !File.Exists(dst)) { File.Copy(src, dst); log.Append("copied ").Append(dll).Append("\r\n"); }
            }
        }
        // uninstaller = this small program (kgs.exe) under a name without "setup/install" (no UAC)
        if (Progress != null) Progress("Программа удаления, ярлыки…", 1);
        File.Copy(G.Self, Path.Combine(Target, G.REMOVER), true);
        try { foreach (var l in File.ReadAllLines(Path.Combine(Target, "KupalaLauncher.ini"))) if (l.StartsWith("Version=")) Version = l.Substring(8).Trim(); } catch { }
        try { string ke = Path.Combine(Target, "Kupala.exe"); if (File.Exists(ke)) { var fv = FileVersionInfo.GetVersionInfo(ke).FileVersion; if (!string.IsNullOrEmpty(fv)) Version = fv.EndsWith(".0") ? fv.Substring(0, fv.Length - 2) : fv; } } catch { }
        if (G.Win) { Shell.Make(Target); Reg.Write(Target, Version); log.Append("shortcuts + Apps entries\r\n"); }
        File.WriteAllText(Path.Combine(Target, "kupala_install_log.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm") + " installed from " + G.Payload + "\r\n" + log, new UTF8Encoding(true));
    }

    static string ReplaceIC(string t, string a, string b) {
        if (a.Length == 0) return t;
        var sb = new StringBuilder(); int i = 0, j;
        while ((j = t.IndexOf(a, i, StringComparison.OrdinalIgnoreCase)) >= 0) { sb.Append(t, i, j - i).Append(b); i = j + a.Length; }
        return sb.Append(t, i, t.Length - i).ToString();
    }
}

// ---------------- shortcuts / registry ----------------
static class Shell {
    static string Kup = "Купала";
    public static string Desk { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }
    public static string Progs { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Kup); } }
    public static void Make(string t) {
        Directory.CreateDirectory(Progs);
        string la = G.Launcher(t);
        Link(Path.Combine(Desk, Kup + ".lnk"), la, t, la);
        Link(Path.Combine(Progs, Kup + ".lnk"), la, t, la);
        Link(Path.Combine(Progs, "Удалить всю игру.lnk"), Path.Combine(t, G.REMOVER), t, la);
        string hd = Path.Combine(t, "HD_Launcher.exe");
        if (File.Exists(hd)) Link(Path.Combine(Desk, "Heroes 3 HD.lnk"), hd, t, hd);
    }
    static void Link(string lnk, string target, string wd, string icon) {
        var ty = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(ty);
        object sc = ty.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
        var st = sc.GetType();
        st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { target });
        st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { wd });
        st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { icon + ",0" });
        st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
    }
    public static string Target(string lnk) {
        try {
            var ty = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(ty);
            object sc = ty.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            return sc.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, sc, null) as string;
        } catch { return null; }
    }
    // remove only shortcuts that point into the game folder t
    public static void Remove(string t) {
        var list = new List<string> { Path.Combine(Desk, Kup + ".lnk"), Path.Combine(Desk, "Heroes 3 HD.lnk"), Path.Combine(Progs, Kup + ".lnk"), Path.Combine(Progs, "Удалить всю игру.lnk"), Path.Combine(Progs, "Видалити Купалу.lnk") };
        foreach (var l in list) {
            if (!File.Exists(l)) continue;
            string p = Target(l);
            Uninst.Log("shortcut " + l + " -> " + (p ?? "(null)"));
            if (p != null && Uninst.Under(p, t)) { try { File.Delete(l); Uninst.Log("  deleted"); } catch (Exception e) { Uninst.Log("  delete failed: " + e.Message); } }
        }
        try { if (Directory.Exists(Progs) && Directory.GetFileSystemEntries(Progs).Length == 0) Directory.Delete(Progs); } catch { }
    }
}

static class Reg {
    public static string KupKey(string t) { return @"Software\Microsoft\Windows\CurrentVersion\Uninstall\KupalaAme_" + t.Replace('\\', '_').Replace(':', '_'); }
    public static void Write(string t, string ver) {
        string la = G.Launcher(t);
        using (var k = Registry.CurrentUser.CreateSubKey(G.GKEY)) {
            k.SetValue("DisplayName", G.TITLE + " (вся игра) — " + t);
            k.SetValue("DisplayVersion", ver); k.SetValue("Publisher", "Kupala mod"); k.SetValue("InstallLocation", t);
            k.SetValue("UninstallString", "\"" + Path.Combine(t, G.REMOVER) + "\"");
            k.SetValue("DisplayIcon", la); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            long kb = 0; try { foreach (var f in Directory.GetFiles(t, "*", SearchOption.AllDirectories)) kb += new FileInfo(f).Length / 1024; } catch { }
            k.SetValue("EstimatedSize", (int)Math.Min(kb, int.MaxValue), RegistryValueKind.DWord);
        }
        string un = Path.Combine(t, @"Mods\KupalaAme\uninstall_kupala.exe");
        if (File.Exists(un)) using (var k = Registry.CurrentUser.CreateSubKey(KupKey(t))) {
            k.SetValue("DisplayName", "Купала " + ver + " (только мод) — " + t);
            k.SetValue("DisplayVersion", ver); k.SetValue("Publisher", "Kupala mod"); k.SetValue("InstallLocation", t);
            k.SetValue("UninstallString", "\"" + un + "\""); k.SetValue("DisplayIcon", la);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }
    public static void Remove(string t) {
        const string U = @"Software\Microsoft\Windows\CurrentVersion\Uninstall";
        var del = new List<string>();
        try {
            using (var u = Registry.CurrentUser.OpenSubKey(U)) if (u != null) foreach (var n in u.GetSubKeyNames()) {
                if (!(n.StartsWith("KupalaAme_", StringComparison.OrdinalIgnoreCase) || n.Equals("Heroes3KupalaGame", StringComparison.OrdinalIgnoreCase))) continue;
                string loc = null;
                using (var k = u.OpenSubKey(n)) if (k != null) loc = k.GetValue("InstallLocation") as string;
                Uninst.Log("reg " + n + " InstallLocation=" + (loc ?? "(null)"));
                if (loc != null && Uninst.Same(loc, t)) del.Add(n);
            }
        } catch (Exception e) { Uninst.Log("reg scan failed: " + e.Message); }
        foreach (var n in del) {
            try { Registry.CurrentUser.DeleteSubKeyTree(U + "\\" + n, false); Uninst.Log("  reg deleted " + n); } catch (Exception e) { Uninst.Log("  reg delete failed " + n + ": " + e.Message); }
        }
    }
}

// ---------------- uninstall ----------------
static class Uninst {
    public static int Stage1() {
        string t = Path.GetDirectoryName(G.Self);
        if (!File.Exists(G.Launcher(t)) || !Directory.Exists(Path.Combine(t, "Mods")) || t.Length <= 3) {
            MessageBox.Show("Программа удаления должна лежать в папке игры.", G.TITLE); return 1;
        }
        if (MessageBox.Show("Удалить ВСЮ игру из папки\r\n" + t + "\r\nвместе с сохранениями?\r\n\r\nЕсли сохранения из папки Games нужны — сначала скопируйте их.",
            G.TITLE + " — удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return 0;
        foreach (var p in Process.GetProcesses()) {
            try { if (p.MainModule.FileName.StartsWith(t + "\\", StringComparison.OrdinalIgnoreCase) && p.Id != Process.GetCurrentProcess().Id) {
                MessageBox.Show("Сначала закройте игру и лаунчер (" + p.ProcessName + ").", G.TITLE); return 1; } } catch { }
        }
        string tmp = Path.Combine(Path.GetTempPath(), "kupala_uninstall_" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".exe");
        File.Copy(G.Self, tmp);
        Process.Start(new ProcessStartInfo(tmp, "/uninstall2 \"" + t + "\" " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
        return 0;
    }
    static string logPath = Path.Combine(Path.GetTempPath(), "kupala_remove_game_log.txt");
    public static void Log(string s) { try { File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + "\r\n", new UTF8Encoding(false)); } catch { } }
    public static string Norm(string p) { try { return Path.GetFullPath(p.Trim().Trim('"')).TrimEnd('\\', '/'); } catch { return p.Trim().Trim('"').TrimEnd('\\', '/'); } }
    public static bool Same(string a, string b) { return Norm(a).Equals(Norm(b), StringComparison.OrdinalIgnoreCase); }
    public static bool Under(string p, string dir) { return Norm(p).StartsWith(Norm(dir) + "\\", StringComparison.OrdinalIgnoreCase); }
    public static int Stage2(string t, int pid) {
        t = Norm(t);
        Log("stage2 t=[" + t + "] pid=" + pid + " self=" + G.Self);
        try { if (pid > 0) Process.GetProcessById(pid).WaitForExit(15000); } catch { }
        try { Shell.Remove(t); } catch (Exception e) { Log("shortcuts failed: " + e.Message); }
        try { Reg.Remove(t); } catch (Exception e) { Log("registry failed: " + e.Message); }
        Exception last = null;
        for (int i = 0; i < 10; i++) {
            try { if (Directory.Exists(t)) { ClearRO(t); Directory.Delete(t, true); } last = null; break; } catch (Exception e) { last = e; Thread.Sleep(1000); }
        }
        Log(last == null ? "folder deleted" : "folder delete failed: " + last.Message);
        if (last != null) MessageBox.Show("Не удалось удалить всё: " + last.Message + "\r\nОстатки можно удалить вручную: " + t, G.TITLE);
        else MessageBox.Show("Игра удалена.", G.TITLE);
        try { Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + G.Self + "\"") { CreateNoWindow = true, UseShellExecute = false }); } catch { }
        return 0;
    }
    static void ClearRO(string d) {
        foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) { try { File.SetAttributes(f, FileAttributes.Normal); } catch { } }
    }
}

// ---------------- GUI ----------------
class Wizard : Form {
    float k; int page; Panel side; Label head, text, phase; TextBox dir; Button browse, back, next, cancel; ProgressBar bar; CheckBox runIt;
    long need; int nfiles; Installer ins; Thread th; bool busy, ok;
    int S(int v) { return (int)(v * k); }

    public Wizard() {
        using (var g = CreateGraphics()) k = g.DpiX / 96f;
        Text = G.TITLE + " — установка";
        try { Icon = Icon.ExtractAssociatedIcon(G.Self); } catch { }
        try { Icon = Icon.ExtractAssociatedIcon(G.Payload); } catch { }
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
        Font = new Font("Segoe UI", 9f);
        ClientSize = new Size(S(640), S(400)); BackColor = Color.White;
        need = Installer.PayloadBytes(out nfiles);

        side = new Panel { Left = 0, Top = 0, Width = S(170), Height = S(350), BackColor = Color.FromArgb(0x1E, 0x24, 0x33) };
        side.Paint += PaintSide; Controls.Add(side);
        head = new Label { Left = S(190), Top = S(20), Width = S(430), Height = S(34), Font = new Font("Segoe UI", 14f, FontStyle.Bold), ForeColor = Color.FromArgb(0x7A, 0x22, 0x18) };
        text = new Label { Left = S(190), Top = S(62), Width = S(430), Height = S(128) };
        dir = new TextBox { Left = S(190), Top = S(200), Width = S(330), Text = @"C:\Games\Heroes3 Kupala" };
        browse = new Button { Left = S(528), Top = S(198), Width = S(92), Height = S(26), Text = "Обзор…" };
        phase = new Label { Left = S(190), Top = S(200), Width = S(430), Height = S(24), AutoEllipsis = true };
        bar = new ProgressBar { Left = S(190), Top = S(230), Width = S(430), Height = S(22), Maximum = 1000 };
        runIt = new CheckBox { Left = S(190), Top = S(250), Width = S(430), Height = S(24), Text = "Открыть лаунчер Купалы", Checked = true };
        var line = new Label { Left = 0, Top = S(350), Width = S(640), Height = 1, BackColor = Color.FromArgb(0xD0, 0xCC, 0xC0) };
        back = new Button { Left = S(340), Top = S(362), Width = S(90), Height = S(28), Text = "< Назад" };
        next = new Button { Left = S(436), Top = S(362), Width = S(90), Height = S(28), Text = "Далее >" };
        cancel = new Button { Left = S(540), Top = S(362), Width = S(90), Height = S(28), Text = "Отмена" };
        foreach (Control c in new Control[] { head, text, dir, browse, phase, bar, runIt, line, back, next, cancel }) Controls.Add(c);
        browse.Click += delegate {
            using (var f = new FolderBrowserDialog { Description = "Папка для игры (латиницей, пустая или новая)", ShowNewFolderButton = true }) {
                if (f.ShowDialog(this) == DialogResult.OK) dir.Text = Path.Combine(f.SelectedPath, "Heroes3 Kupala");
            }
        };
        back.Click += delegate { Show(page - 1); };
        next.Click += delegate { Next(); };
        cancel.Click += delegate { Close(); };
        FormClosing += OnClosing;
        AcceptButton = next;
        Show(0);
    }

    public void Demo(int p) {
        ins = new Installer(dir.Text);
        if (p == 2) { Show(2); phase.Text = @"Распаковка и проверка файлов: Mods\KupalaAme\Data\kupala.lod"; bar.Value = 430; }
        else if (p == 3) { ok = true; ins.Files = nfiles; Show(3); text.Text = "Игра установлена в\r\n" + ins.Target + "\r\n\r\n" + ins.Files + " файлов проверено, все совпадают.\r\nНа рабочем столе — ярлыки «Купала» и «Heroes 3 HD».\r\nУдаление — «Приложения» → «Герои 3 + Купала (вся игра)»."; }
        else Show(p);
    }

    void PaintSide(object s, PaintEventArgs e) {
        var g = e.Graphics; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        using (var f1 = new Font("Georgia", 20f, FontStyle.Bold)) using (var f2 = new Font("Segoe UI", 9f)) using (var br = new SolidBrush(Color.FromArgb(0xF0, 0xE6, 0xCC))) using (var b2 = new SolidBrush(Color.FromArgb(0xB8, 0xAE, 0x98))) {
            g.DrawString("Герои 3", f2, b2, S(18), S(24));
            g.DrawString("Купала", f1, br, S(14), S(42));
            g.DrawString(Installer.WithSaves ? "вся игра:\nERA, WoG, моды,\nTUM, Купала,\nсохранения" : "вся игра:\nERA, WoG, моды,\nTUM, Купала", f2, b2, S(18), S(96));
            string[] steps = { "Приветствие", "Папка", "Установка", "Готово" };
            for (int i = 0; i < steps.Length; i++)
                using (var f3 = new Font("Segoe UI", 9.5f, i == page ? FontStyle.Bold : FontStyle.Regular))
                    g.DrawString((i == page ? "▸ " : "   ") + steps[i], f3, i == page ? br : b2, S(16), S(200 + i * 26));
        }
    }

    void Show(int p) {
        page = p; side.Invalidate();
        dir.Visible = browse.Visible = p == 1; phase.Visible = bar.Visible = p == 2; runIt.Visible = p == 3;
        back.Visible = p == 1; back.Enabled = true; next.Enabled = true; cancel.Enabled = p != 3;
        if (p == 0) {
            head.Text = "Установка всей игры";
            text.Text = "Этот установщик поставит на компьютер всю игру целиком:\r\n" +
                (Installer.WithSaves ? "ERA 2.175, WoG, ваши моды, TUM, Купалу и сохранения.\r\n\r\n" : "ERA 2.175, WoG, ваши моды, TUM и Купалу (без сохранений).\r\n\r\n") +
                "Внутри: " + nfiles + " файлов, " + G.Gb(need) + ".\r\n" +
                "Каждый файл после распаковки сверяется (SHA-256).\r\n\r\n" +
                "Права администратора не нужны.";
            next.Text = "Далее >";
        } else if (p == 1) {
            head.Text = "Куда установить";
            text.Text = "Выберите новую или пустую папку.\r\nВ пути — только латинские буквы: игра не любит кириллицу.\r\n\r\nНужно места: " + G.Gb(need + 300L * 1024 * 1024) + ".";
            next.Text = "Установить";
        } else if (p == 2) {
            head.Text = "Установка…"; text.Text = "Распаковка и проверка занимают несколько минут.";
            back.Visible = false; next.Enabled = false; next.Text = "Далее >";
        } else {
            head.Text = ok ? "Готово" : "Не получилось";
            next.Text = "Готово"; back.Visible = false;
        }
    }

    void Next() {
        if (page == 0) { Show(1); return; }
        if (page == 1) {
            string why = Installer.CheckTarget(dir.Text.Trim(), need);
            if (why != null) { MessageBox.Show(this, why, G.TITLE, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
            Start(); return;
        }
        if (page == 3) {
            if (ok && runIt.Checked) RunLauncher(ins.Target);
            busy = false; Close();
        }
    }

    // start the launcher through Explorer (not as our child): R523 - a launcher started by the installer did not react to "Play"
    static void RunLauncher(string t) {
        string lnk = Path.Combine(Shell.Desk, "Купала.lnk");
        try {
            if (G.Win && File.Exists(lnk)) { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + lnk + "\"") { UseShellExecute = false }); return; }
        } catch { }
        try { Process.Start(new ProcessStartInfo(G.Launcher(t)) { WorkingDirectory = t }); } catch { }
    }

    void Start() {
        ins = new Installer(dir.Text.Trim()); Show(2); busy = true;
        bool existed = Directory.Exists(ins.Target);
        DateTime last = DateTime.MinValue;
        ins.Progress = delegate (string ph, double f) {
            if ((DateTime.Now - last).TotalMilliseconds < 100 && f < 1) return; last = DateTime.Now;
            BeginInvoke((MethodInvoker)delegate { phase.Text = ph; bar.Value = Math.Max(0, Math.Min(1000, (int)(f * 1000))); });
        };
        th = new Thread(delegate () {
            string err = null;
            try { ins.Run(); } catch (OperationCanceledException) { err = "Отменено."; } catch (Exception e) { err = e.Message; }
            if (err != null) {
                try { if (!existed && Directory.Exists(ins.Target)) Directory.Delete(ins.Target, true); else if (existed) foreach (var x in Directory.GetFileSystemEntries(ins.Target)) { if (Directory.Exists(x)) Directory.Delete(x, true); else File.Delete(x); } } catch { }
            }
            BeginInvoke((MethodInvoker)delegate {
                busy = false; ok = err == null; Show(3);
                if (ok) {
                    text.Text = "Игра установлена в\r\n" + ins.Target + "\r\n\r\n" + ins.Files + " файлов проверено, все совпадают.\r\n" +
                        "На рабочем столе — ярлыки «Купала» и «Heroes 3 HD».\r\nУдаление — «Приложения» → «Герои 3 + Купала (вся игра)».";
                } else {
                    text.Text = "Установка не удалась:\r\n" + err + "\r\n\r\nНичего не осталось: папка очищена.";
                    runIt.Visible = false;
                }
            });
        });
        th.IsBackground = true; th.Start();
    }

    void OnClosing(object s, FormClosingEventArgs e) {
        if (busy && page == 2) {
            if (MessageBox.Show(this, "Прервать установку? Уже распакованные файлы будут удалены.", G.TITLE, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes) ins.Cancel = true;
            e.Cancel = true;
        }
    }
}
