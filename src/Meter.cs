using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Globalization;
using System.Web.Script.Serialization;
using Path = System.IO.Path;
using Dict = System.Collections.Generic.Dictionary<string, object>;

class Db : IDisposable
{
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] p, out IntPtr db, int flags, IntPtr v);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_prepare16_v2(IntPtr db, [MarshalAs(UnmanagedType.LPWStr)] string sql, int size, out IntPtr stmt, IntPtr tail);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_step(IntPtr st);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern IntPtr sqlite3_column_text16(IntPtr st, int i);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_finalize(IntPtr st);
    [DllImport("winsqlite3", CallingConvention = CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
    IntPtr db;
    public Db(string file)
    {
        if (sqlite3_open_v2(Encoding.UTF8.GetBytes(file + "\0"), out db, 1, IntPtr.Zero) != 0)
        {
            Dispose();
            throw new Exception(Lang.Pick("无法读取会话库", "Cannot open session database"));
        }

        sqlite3_busy_timeout(db, 900);
    }

    public List<string[]> Query(string sql, int n)
    {
        var rows = new List<string[]>();
        IntPtr st;
        if (sqlite3_prepare16_v2(db, sql, -1, out st, IntPtr.Zero) != 0)
            throw new Exception(Lang.Pick("本地数据库结构变化", "Unexpected local database format"));
        try
        {
            int code;
            while ((code = sqlite3_step(st)) == 100)
            {
                var row = new string[n];
                for (int i = 0; i < n; i++)
                    row[i] = Marshal.PtrToStringUni(sqlite3_column_text16(st, i)) ?? "";
                rows.Add(row);
            }

            if (code != 101)
                throw new Exception(Lang.Pick("会话库正忙", "Session database busy"));
        }
        finally
        {
            sqlite3_finalize(st);
        }

        return rows;
    }

    public void Dispose()
    {
        if (db != IntPtr.Zero)
            sqlite3_close(db);
        db = IntPtr.Zero;
    }
}

class Row
{
    public string Id, Name, File;
    public long Total = -1, Today = -1, Input = -1, Cache = -1, Output = -1;
    public bool History, Snapshot;
}

// Only counters and thread IDs are persisted. Names and messages stay in Codex.
class Counter
{
    public long Total = -1, Input = -1, Cache = -1, Output = -1;
    public void Restore(Row row)
    {
        row.Total = Total;
        row.Input = Input;
        row.Cache = Cache;
        row.Output = Output;
    }

    public void Record(Row row)
    {
        Total = row.Total;
        Input = row.Input;
        Cache = row.Cache;
        Output = row.Output;
    }
}

class Limits
{
    public double Left;
    public string Label, Reset, Extra = "";
    public DateTime At, End;
}

class Data
{
    static string home = Environment.GetEnvironmentVariable("CODEX_HOME") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex");
    static Dictionary<string, long> baseMap = new Dictionary<string, long>();
    static string day = "";
    static JavaScriptSerializer json = new JavaScriptSerializer();
    static Dict Token(string s)
    {
        if (!s.StartsWith("{\"timestamp\"", StringComparison.Ordinal) || s.IndexOf("\"type\":\"token_count\"", StringComparison.Ordinal) < 0 || s.Length > 65536)
            return null;
        try
        {
            var e = json.Deserialize<Dict>(s);
            if ((string)e["type"] != "event_msg")
                return null;
            var p = (Dict)e["payload"];
            if ((string)p["type"] != "token_count")
                return null;
            return (Dict)((Dict)p["info"])["total_token_usage"];
        }
        catch
        {
            return null;
        }
    }

    // Seek to a complete JSONL event near a given offset. Read timestamp headers only.
    static long Split(FileStream f, string midnight)
    {
        long lo = 0, hi = f.Length;
        var b = new byte[65536];
        while (hi - lo > 131072)
        {
            long mid = lo + (hi - lo) / 2;
            f.Position = mid;
            long next = -1;
            string date = null;
            while (f.Position < f.Length)
            {
                int n = f.Read(b, 0, b.Length);
                if (n < 1)
                    break;
                int i = Array.IndexOf(b, (byte)10, 0, n);
                if (i < 0)
                    continue;
                next = f.Position - n + i + 1;
                f.Position = next;
                int count = f.Read(b, 0, 48);
                if (count > 37)
                {
                    var head = Encoding.ASCII.GetString(b, 0, count);
                    if (head.StartsWith("{\"timestamp\""))
                        date = head.Substring(14, 19);
                }

                break;
            }

            if (date == null || string.CompareOrdinal(date, midnight) >= 0)
                hi = mid;
            else
                lo = next;
        }

        return Math.Min(f.Length, hi + 256);
    }

    static Dict Previous(FileStream f, long end, string before)
    {
        string suffix = "";
        byte[] b = new byte[65536];
        while (end > 0)
        {
            int size = (int)Math.Min(b.Length, end);
            end -= size;
            f.Position = end;
            int n = f.Read(b, 0, size);
            string[] lines = (Encoding.UTF8.GetString(b, 0, n) + suffix).Split('\n');
            for (int j = lines.Length - 1; j >= (end == 0 ? 0 : 1); j--)
            {
                var line = lines[j];
                if (line.Length < 50 || line.Length > 65536)
                    continue;
                if (before != null && string.CompareOrdinal(line, 14, before, 0, 19) >= 0)
                    continue;
                var t = Token(line);
                if (t != null)
                    return t;
            }

            suffix = lines[0].Length > 65536 ? "" : lines[0];
        }

        return null;
    }

    static void Fill(Row r, string mid)
    {
        if (String.IsNullOrEmpty(r.File) || r.Total < 0)
            return;
        if (r.Total == 0)
        {
            r.Today = 0;
            return;
        }

        try
        {
            using (var fs = new FileStream(r.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                long baseline;
                if (!baseMap.TryGetValue(r.Id, out baseline))
                {
                    var header = new byte[48];
                    int n = fs.Read(header, 0, 48);
                    if (n == 48 && Encoding.ASCII.GetString(header).StartsWith("{\"timestamp\"") && String.CompareOrdinal(Encoding.ASCII.GetString(header, 14, 19), mid) >= 0)
                        baseline = 0;
                    else
                    {
                        var prev = Previous(fs, Split(fs, mid), mid);
                        baseline = prev == null ? 0 : Convert.ToInt64(prev["total_tokens"]);
                    }

                    baseMap[r.Id] = baseline;
                }

                r.Today = Math.Max(0, r.Total - baseline);
                var latest = Previous(fs, fs.Length, null);
                if (latest != null && Convert.ToInt64(latest["total_tokens"]) == r.Total)
                {
                    r.Input = Convert.ToInt64(latest["input_tokens"]);
                    r.Cache = Convert.ToInt64(latest["cached_input_tokens"]);
                    r.Output = Convert.ToInt64(latest["output_tokens"]);
                }
            }
        }
        catch
        {
        }
    }

    static Dictionary<string, Row> old = new Dictionary<string, Row>();
    static readonly string ledger = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "usage-history.json");
    static Dictionary<string, Counter> saved;
    static string written;
    static bool ValidId(string id)
    {
        Guid key;
        return Guid.TryParseExact(id, "D", out key);
    }

    static Dictionary<string, Counter> LoadLedger(string path)
    {
        var records = json.Deserialize<Dictionary<string, Counter>>(File.ReadAllText(path, Encoding.UTF8));
        if (records == null || records.Any(kv => !ValidId(kv.Key) || kv.Value == null || kv.Value.Total < -1))
            throw new InvalidDataException(Lang.Pick("用量记录格式异常", "Invalid usage history"));
        return new Dictionary<string, Counter>(records, StringComparer.OrdinalIgnoreCase);
    }

    static void OpenLedger()
    {
        if (saved != null)
            return;
        if (!File.Exists(ledger) && !File.Exists(ledger + ".bak"))
            saved = new Dictionary<string, Counter>(StringComparer.OrdinalIgnoreCase);
        else
        {
            try
            {
                saved = LoadLedger(ledger);
                written = json.Serialize(saved);
            }
            catch
            {
                saved = LoadLedger(ledger + ".bak");
            }
        }
    }

    static void SaveLedger()
    {
        string text = json.Serialize(saved);
        if (text == written)
            return;
        string temp = ledger + ".new";
        File.WriteAllText(temp, text, new UTF8Encoding(false));
        if (File.Exists(ledger))
            File.Replace(temp, ledger, ledger + ".bak");
        else
            File.Move(temp, ledger);
        written = text;
    }

    // The app keeps a migration list of earlier pins for each local home. It
    // supplements the current pin order but never determines current membership.
    static List<string> PriorPins(Db db)
    {
        var prior = new List<string>();
        foreach (var row in db.Query("SELECT value FROM settings WHERE key LIKE 'electron-owner-value:app-server-migrated-pinned-thread-ids-by-host:%'", 1))
        {
            try
            {
                var groups = json.Deserialize<Dictionary<string, List<string>>>(row[0]);
                foreach (var pair in groups)
                    if (String.Equals(pair.Key, "local:" + home.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) && pair.Value != null)
                        prior.AddRange(pair.Value.Where(ValidId));
            }
            catch (ArgumentException)
            {
            }
            catch (InvalidOperationException)
            {
            }
        }

        return prior;
    }

    public static List<Row> Read()
    {
        string mid = DateTime.Today.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
        if (day != mid)
        {
            day = mid;
            baseMap.Clear();
            old.Clear();
        }

        OpenLedger();
        List<string> ids, prior;
        using (var db = new Db(Path.Combine(home, ".codex-global-state.sqlite")))
        {
            var list = db.Query("SELECT value FROM settings WHERE key='pinned-thread-ids'", 1);
            ids = list.Count == 0 ? new List<string>() : json.Deserialize<List<string>>(list[0][0]).Where(ValidId).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            prior = PriorPins(db);
        }

        var pinned = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        ids = ids.Concat(saved.Keys).Concat(prior).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var rows = new List<Row>();
        if (ids.Count == 0)
            return rows;
        var path = Directory.GetFiles(home, "state_*.sqlite").OrderByDescending(x => File.GetLastWriteTime(x + "-wal")).ThenByDescending(x => x).First();
        var lookup = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
        using (var db = new Db(path))
        {
            var keys = ids.Select(x => "'" + x + "'");
            foreach (var fields in db.Query("SELECT id,coalesce(nullif(name,''),substr(title,1,30)),tokens_used,rollout_path FROM threads WHERE id IN (" + String.Join(",", keys) + ")", 4))
            {
                long total;
                if (!long.TryParse(fields[2], out total))
                    total = -1;
                var r = new Row
                {
                    Id = fields[0],
                    Name = fields[1],
                    Total = total,
                    File = fields[3].StartsWith(@"\\?\") ? fields[3].Substring(4) : fields[3]
                };
                lookup[r.Id] = r;
            }
        }

        foreach (string id in ids)
        {
            Row r, prev;
            old.TryGetValue(id, out prev);
            if (!lookup.TryGetValue(id, out r))
                r = new Row
                {
                    Id = id,
                    Name = prev == null ? Lang.Pick("本地快照 · ", "Snapshot · ") + id.Substring(0, 8) : prev.Name
                };
            Counter counter;
            if (!saved.TryGetValue(id, out counter))
                saved[id] = counter = new Counter();
            r.History = !pinned.Contains(id);
            // Freeze former pins. If pinned again, use their absolute counter, never add it twice.
            if (counter.Total >= 0 && (r.History || r.Total < counter.Total))
            {
                r.Snapshot = !r.History;
                counter.Restore(r);
            }
            else if (r.Total >= 0)
            {
                if (prev != null && prev.Total == r.Total && !prev.Snapshot && !prev.History && prev.Today >= 0 && prev.Input >= 0)
                {
                    r.Today = prev.Today;
                    r.Input = prev.Input;
                    r.Cache = prev.Cache;
                    r.Output = prev.Output;
                }
                else
                    Fill(r, mid);
                if (r.Total == counter.Total && r.Input < 0)
                    counter.Restore(r);
                counter.Record(r);
            }

            if (r.History)
                r.Today = -1;
            if (prev != null && prev.Total == r.Total && prev.Today == r.Today && prev.Name == r.Name && prev.History == r.History && prev.Snapshot == r.Snapshot && prev.Input == r.Input && prev.Cache == r.Cache && prev.Output == r.Output)
                r = prev;
            rows.Add(r);
            old[id] = r;
        }

        SaveLedger();
        return rows;
    }

    static DateTime Unix(object t)
    {
        return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(Convert.ToDouble(t)).ToLocalTime();
    }

    static string Period(Dict d)
    {
        int n = Convert.ToInt32(d["windowDurationMins"]);
        return n == 10080 ? Lang.Pick("周", "Weekly") : n == 1440 ? Lang.Pick("每日", "Daily") : n % 60 == 0 ? (n / 60) + Lang.Pick(" 小时", " h") : n + Lang.Pick(" 分钟", " min");
    }

    static double Rem(Dict d)
    {
        if (d["usedPercent"] == null)
            throw new Exception();
        return Math.Max(0, Math.Min(100, 100 - Convert.ToDouble(d["usedPercent"])));
    }

    static Limits Parse(string line)
    {
        var msg = new JavaScriptSerializer().Deserialize<Dict>(line);
        var result = (Dict)msg["result"];
        Dict l = null;
        if (result.ContainsKey("rateLimitsByLimitId") && result["rateLimitsByLimitId"] is Dict)
        {
            var map = (Dict)result["rateLimitsByLimitId"];
            if (map.ContainsKey("codex"))
                l = map["codex"] as Dict;
        }

        if (l == null)
            l = (Dict)result["rateLimits"];
        var a = l["primary"] as Dict;
        var b = l["secondary"] as Dict;
        if (a == null)
        {
            a = b;
            b = null;
        }

        if (a == null)
            throw new Exception();
        if (b != null && Convert.ToInt32(b["windowDurationMins"]) > Convert.ToInt32(a["windowDurationMins"]))
        {
            var tmp = a;
            a = b;
            b = tmp;
        }

        var q = new Limits
        {
            Left = Rem(a),
            At = DateTime.Now,
            Label = Period(a) + Lang.Pick("额度剩余", " quota left"),
            End = a["resetsAt"] == null ? DateTime.MaxValue : Unix(a["resetsAt"])
        };
        q.Reset = q.End == DateTime.MaxValue ? Lang.Pick("重置时间未知", "Reset time unknown") : q.End.ToString(Lang.Pick("M 月 d 日  HH:mm", "'Resets' MMM d, HH:mm"), CultureInfo.InvariantCulture) + Lang.Pick(" 重置", "");
        if (b != null)
            q.Extra = Period(b) + Lang.Pick("剩余 ", " · ") + Rem(b).ToString("0.#") + Lang.Pick("%", "% left");
        return q;
    }

    // Only launch the CLI bundled with the current user's registered desktop app.
    static string RuntimePath()
    {
        string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WindowsApps");
        using (var packages = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages"))
        {
            if (packages != null)
            {
                var candidates = new Dictionary<string, Version>();
                foreach (string name in packages.GetSubKeyNames())
                {
                    string[] parts = name.Split('_');
                    Version version;
                    if (parts.Length == 5 && parts[0] == "OpenAI.Codex" && parts[2] == "x64" && parts[3] == "" && parts[4] == "2p2nqsd0c76g0" && Version.TryParse(parts[1], out version) && parts[1] == version.ToString())
                        candidates[name] = version;
                }

                foreach (var item in candidates.OrderByDescending(p => p.Value))
                {
                    var path = Path.Combine(root, item.Key, @"app\resources\codex.exe");
                    if (File.Exists(path))
                        return path;
                }
            }
        }

        throw new FileNotFoundException(Lang.Pick("未找到 Codex 桌面应用的运行程序", "Codex desktop runtime not found"));
    }

    public static Limits Fetch()
    {
        string path = RuntimePath();
        var si = new ProcessStartInfo(path, "app-server --stdio")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = Path.GetDirectoryName(path)
        };
        using (var p = Process.Start(si))
        {
            p.ErrorDataReceived += (o, e) =>
            {
            };
            p.BeginErrorReadLine();
            using (var timeout = new System.Threading.Timer(_ =>
            {
                try
                {
                    if (!p.HasExited)
                        p.Kill();
                }
                catch
                {
                }
            }, null, 18000, Timeout.Infinite))
            {
                try
                {
                    p.StandardInput.WriteLine("{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"codex_meter\",\"version\":\"1.1.0\"}}}");
                    string line;
                    while ((line = p.StandardOutput.ReadLine()) != null)
                    {
                        if (!line.Contains("\"id\""))
                            continue;
                        Dict x = new JavaScriptSerializer().Deserialize<Dict>(line);
                        if (!x.ContainsKey("id"))
                            continue;
                        if (Convert.ToString(x["id"]) == "1")
                        {
                            p.StandardInput.WriteLine("{\"method\":\"initialized\"}");
                            p.StandardInput.WriteLine("{\"id\":2,\"method\":\"account/rateLimits/read\",\"params\":{}}");
                        }
                        else if (Convert.ToString(x["id"]) == "2")
                            return Parse(line);
                    }

                    throw new Exception();
                }
                finally
                {
                    try
                    {
                        p.StandardInput.Close();
                        if (!p.WaitForExit(1500))
                            p.Kill();
                    }
                    catch
                    {
                    }
                }
            }
        }
    }
}
