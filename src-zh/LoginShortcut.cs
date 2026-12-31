using System;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

// Per-user login settings.
sealed class LoginShortcut {
 const string FileName="Codex 用量监控.lnk";
 readonly string folder,exe;
 readonly bool systemFolder;
 public LoginShortcut():this(Environment.GetFolderPath(Environment.SpecialFolder.Startup),
     System.Reflection.Assembly.GetExecutingAssembly().Location){systemFolder=true;}
 internal LoginShortcut(string directory,string target){folder=directory;exe=target;}
 string LinkPath {get{
  if(String.IsNullOrWhiteSpace(folder))throw new IOException("找不到 Windows 启动目录");
  return Path.Combine(folder,FileName);
 }}
 bool Matches(string path,bool write){
  object shell=null,shortcut=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell",true));
   shortcut=((dynamic)shell).CreateShortcut(path);
   dynamic item=shortcut;
   if(write){
    item.TargetPath=exe;item.Arguments="--taskbar";
    item.WorkingDirectory=Path.GetDirectoryName(exe);item.IconLocation=exe+",0";
    item.Description="登录时直接在任务栏显示周剩余额度和累计 Token";
    item.WindowStyle=1;item.Save();
   }
   return String.Equals((string)item.TargetPath,exe,StringComparison.OrdinalIgnoreCase)
       &&String.Equals(((string)item.Arguments??"").Trim(),"--taskbar",StringComparison.OrdinalIgnoreCase);
  }finally{
   if(shortcut!=null)Marshal.FinalReleaseComObject(shortcut);
   if(shell!=null)Marshal.FinalReleaseComObject(shell);
  }
 }
 bool DisabledByWindows(){
  if(!systemFolder)return false;
  using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder")){
   var state=key==null?null:key.GetValue(FileName) as byte[];
   return state!=null&&state.Length>0&&(state[0]==3||state[0]==7);
  }
 }

    // Only an existing standard-user logon task for this exact installation
    // can be toggled here. Portable copies continue to use their own shortcut.
    bool? LoginTask(bool? requested)
    {
#if SHARE
        return null;
#else
        if (!systemFolder || File.Exists(LinkPath)) return null;
        object scheduler = null, root = null, task = null;
        try
        {
            var identity = System.Security.Principal.WindowsIdentity.GetCurrent();
            string sid, account;
            using (identity) { sid = identity.User.Value; account = identity.Name; }
            string name = "LocalWidgets.Logon.CodexMeter." + sid;
            scheduler = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", true));
            ((dynamic)scheduler).Connect();
            root = ((dynamic)scheduler).GetFolder(@"\");
            try { task = ((dynamic)root).GetTask(name); }
            catch (FileNotFoundException) { return null; }
            catch (COMException e) { if (e.ErrorCode == unchecked((int)0x80070002)) return null; throw; }
            dynamic registration = task;
            dynamic d = registration.Definition;
            if (d.Actions.Count != 1 || d.Triggers.Count != 1 || d.Principal.LogonType != 3 ||
                d.Principal.RunLevel != 0 || !TaskUser((string)d.Principal.UserId, sid, account)) throw new IOException();
            dynamic action = d.Actions[1], trigger = d.Triggers[1];
            if (action.Type != 0 || trigger.Type != 9 || !trigger.Enabled ||
                !TaskUser((string)trigger.UserId, sid, account) ||
                !String.Equals((string)action.Path, exe, StringComparison.OrdinalIgnoreCase) ||
                !String.Equals((string)action.WorkingDirectory, Path.GetDirectoryName(exe), StringComparison.OrdinalIgnoreCase) ||
                (string)action.Arguments != "--taskbar") throw new IOException();
            if (requested.HasValue && (bool)registration.Enabled != requested.Value)
                registration.Enabled = requested.Value;
            return (bool)registration.Enabled;
        }
        finally
        {
            if (task != null) Marshal.ReleaseComObject(task);
            if (root != null) Marshal.ReleaseComObject(root);
            if (scheduler != null) Marshal.ReleaseComObject(scheduler);
        }
#endif
    }
    static bool TaskUser(string value, string sid, string account)
    {
        if (String.Equals(value, sid, StringComparison.OrdinalIgnoreCase) ||
            String.Equals(value, account, StringComparison.OrdinalIgnoreCase)) return true;
        if (String.IsNullOrWhiteSpace(value)) return false;
        return new System.Security.Principal.NTAccount(value)
            .Translate(typeof(System.Security.Principal.SecurityIdentifier)).Value == sid;
    }

    public bool Read(out string problem){
  problem=null;
  try{
   bool? fast = LoginTask(null); if(fast.HasValue) return fast.Value;
   if(!File.Exists(LinkPath))return false;
   if(!Matches(LinkPath,false)){problem="同名启动项冲突，未改动";return false;}
   if(DisabledByWindows()){problem="请在 Windows 启动应用中启用";return false;}
   return true;
  }catch{problem="启动项读取失败，请重试";return false;}
 }
 public bool Set(bool enable,out string problem){
  string issue;
  bool before=Read(out issue);
  problem=issue;
  if(issue!=null||before==enable)return before;
  try{
   bool? fast = LoginTask(enable); if(fast.HasValue) return fast.Value;
   if(enable){
    if(DisabledByWindows()){problem="请在 Windows 启动应用中启用";return false;}
    Directory.CreateDirectory(folder);
    string temp=Path.Combine(folder,"CodexMeter-"+Guid.NewGuid().ToString("N")+".lnk");
    try{
     if(!Matches(temp,true)||!Matches(temp,false))throw new IOException();
     File.Move(temp,LinkPath);
    }finally{if(File.Exists(temp))File.Delete(temp);}
   }else{
    if(!Matches(LinkPath,false))throw new IOException();
    File.Delete(LinkPath);
   }
  }catch{problem="更新失败，请重试";}
  bool actual=Read(out issue);
  problem=issue??(actual==enable?null:"更新失败，请重试");
  return actual;
 }
}
