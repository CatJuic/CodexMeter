using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Use the same per-user shortcut as the original installation. No second Run entry.
sealed class LoginShortcut
{
    static readonly string FileName = Lang.Pick("Codex 用量监控.lnk", "Codex Meter.lnk");
    readonly string folder, exe;
    readonly bool systemFolder;
    public LoginShortcut() : this(Environment.GetFolderPath(Environment.SpecialFolder.Startup), System.Reflection.Assembly.GetExecutingAssembly().Location)
    {
        systemFolder = true;
    }

    internal LoginShortcut(string directory, string target)
    {
        folder = directory;
        exe = target;
    }

    string LinkPath
    {
        get
        {
            if (String.IsNullOrWhiteSpace(folder))
                throw new IOException(Lang.Pick("找不到 Windows 启动目录", "Windows Startup folder not found"));
            return Path.Combine(folder, FileName);
        }
    }

    bool Matches(string path, bool write)
    {
        object shell = null, shortcut = null;
        try
        {
            shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            shortcut = ((dynamic)shell).CreateShortcut(path);
            dynamic item = shortcut;
            if (write)
            {
                item.TargetPath = exe;
                item.Arguments = "--taskbar";
                item.WorkingDirectory = Path.GetDirectoryName(exe);
                item.IconLocation = exe + ",0";
                item.Description = Lang.Pick("登录时直接在任务栏显示周剩余额度和累计 Token", "Show weekly quota and total tokens in the taskbar at sign-in");
                item.WindowStyle = 1;
                item.Save();
            }

            return String.Equals((string)item.TargetPath, exe, StringComparison.OrdinalIgnoreCase) && String.Equals(((string)item.Arguments ?? "").Trim(), "--taskbar", StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            if (shortcut != null)
                Marshal.FinalReleaseComObject(shortcut);
            if (shell != null)
                Marshal.FinalReleaseComObject(shell);
        }
    }

    bool DisabledByWindows()
    {
        if (!systemFolder)
            return false;
        using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder"))
        {
            var state = key == null ? null : key.GetValue(FileName) as byte[];
            return state != null && state.Length > 0 && (state[0] == 3 || state[0] == 7);
        }
    }

    public bool Read(out string problem)
    {
        problem = null;
        try
        {
            if (!File.Exists(LinkPath))
                return false;
            if (!Matches(LinkPath, false))
            {
                problem = Lang.Pick("同名启动项冲突，未改动", "Shortcut name in use");
                return false;
            }

            if (DisabledByWindows())
            {
                problem = Lang.Pick("请在 Windows 启动应用中启用", "Enable in Startup Apps");
                return false;
            }

            return true;
        }
        catch
        {
            problem = Lang.Pick("启动项读取失败，请重试", "Cannot read shortcut");
            return false;
        }
    }

    public bool Set(bool enable, out string problem)
    {
        string issue;
        bool before = Read(out issue);
        problem = issue;
        if (issue != null || before == enable)
            return before;
        try
        {
            if (enable)
            {
                if (DisabledByWindows())
                {
                    problem = Lang.Pick("请在 Windows 启动应用中启用", "Enable in Startup Apps");
                    return false;
                }

                Directory.CreateDirectory(folder);
                string temp = Path.Combine(folder, "CodexMeter-" + Guid.NewGuid().ToString("N") + ".lnk");
                try
                {
                    if (!Matches(temp, true) || !Matches(temp, false))
                        throw new IOException();
                    File.Move(temp, LinkPath);
                }
                finally
                {
                    if (File.Exists(temp))
                        File.Delete(temp);
                }
            }
            else
            {
                if (!Matches(LinkPath, false))
                    throw new IOException();
                File.Delete(LinkPath);
            }
        }
        catch
        {
            problem = Lang.Pick("更新失败，请重试", "Could not save. Retry");
        }

        bool actual = Read(out issue);
        problem = issue ?? (actual == enable ? null : Lang.Pick("更新失败，请重试", "Could not save. Retry"));
        return actual;
    }
}
