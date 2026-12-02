using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
namespace AgyLauncher {
// Shared by the launcher tests and the upgrade executable. Never targets the desktop client.
public static class UpgradeGuard {
    [DllImport("shell32.dll",SetLastError=true)]static extern IntPtr CommandLineToArgvW([MarshalAs(UnmanagedType.LPWStr)]string command,out int count);
    [DllImport("kernel32.dll")]static extern IntPtr LocalFree(IntPtr memory);
    public static string Identity(string storeRoot){string seed=WindowsIdentity.GetCurrent().User.Value+"|"+Path.GetFullPath(storeRoot).ToUpperInvariant();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(seed))).Replace("-","").Substring(0,24);}
    public sealed class Lease:IDisposable {
        Mutex mutex;internal Lease(Mutex value){mutex=value;}
        public void Dispose(){if(mutex==null)return;var held=mutex;mutex=null;held.ReleaseMutex();held.Dispose();}
    }
    // Lease is synchronous and must be disposed by the acquiring thread.
    public static Lease Enter(string storeRoot){
        var mutex=new Mutex(false,@"Local\AgyAgent-"+Identity(storeRoot));bool held=false;
        try{try{held=mutex.WaitOne(0);}catch(AbandonedMutexException){held=true;}
            if(!held)throw new InvalidOperationException("连接后台仍在运行。请保存工作后，从托盘选择“退出连接后台”，再重试安装；仅关闭工作台窗口不会退出后台。");return new Lease(mutex);
        }catch{if(!held)mutex.Dispose();throw;}
    }
    public static bool IsPanelCommand(string command){
        if(String.IsNullOrWhiteSpace(command))return false;int count;var memory=CommandLineToArgvW(command,out count);if(memory==IntPtr.Zero)return false;
        try{var args=Enumerable.Range(1,Math.Max(0,count-1)).Select(i=>Marshal.PtrToStringUni(Marshal.ReadIntPtr(memory,i*IntPtr.Size))).ToList();return args.Contains("--show")&&!args.Contains("--agent")&&!args.Contains("--configure");}finally{LocalFree(memory);}
    }
    public static bool CanClean(string processName,int major,string command,bool hasWindow){return String.Equals(processName,"Antigravity启动器",StringComparison.OrdinalIgnoreCase)&&major==2&&!hasWindow&&IsPanelCommand(command);}
    public sealed class Candidate {public int Pid,Major;public string Name,Command;public bool HasWindow;public Action Stop;}
    public static void CleanConfirmedPanels(IEnumerable<Candidate> candidates,Action<string> say){
        var list=candidates.ToList();
        // Validate the whole list before touching any process. Unknown roles stop the upgrade.
        foreach(var item in list)if(!CanClean(item.Name,item.Major,item.Command,item.HasWindow))throw new InvalidOperationException("旧启动器尚未退出，或无法确认其职责（PID "+item.Pid+"）。请正常退出旧后台并收起工作台后重试；不会结束未知进程或 Antigravity 客户端。");
        foreach(var item in list){item.Stop();if(say!=null)say("已清理确认残留的旧工作台界面（PID "+item.Pid+"）；没有结束 Antigravity 客户端。");}
    }
    static bool Within(string file,string root){return Path.GetFullPath(file).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);}
    static string CommandLine(int pid){
        try{using(var searcher=new ManagementObjectSearcher("SELECT CommandLine FROM Win32_Process WHERE ProcessId="+pid)){searcher.Options.Timeout=TimeSpan.FromSeconds(2);using(var rows=searcher.Get())foreach(ManagementObject row in rows)using(row)return Convert.ToString(row["CommandLine"]);}}catch{}return null;
    }
    public static void CleanInstalledPanels(string sourceRoot,string destination,Action<string> say){
        var candidates=new List<Candidate>();var handles=new List<Process>();
        try{foreach(var process in Process.GetProcesses()){
            string name;try{name=process.ProcessName;}catch{process.Dispose();continue;}
            if(!String.Equals(name,"Antigravity启动器",StringComparison.OrdinalIgnoreCase)){process.Dispose();continue;}
            handles.Add(process);string file;
            try{if(process.HasExited)continue;file=process.MainModule.FileName;}catch{throw new InvalidOperationException("无法确认旧启动器的程序路径，未清理任何进程。请自行退出旧启动器后重试。");}
            if(!Within(file,sourceRoot)&&!Within(file,destination))continue;
            // Retain this process object so a recycled PID cannot identify a different process.
            if(process.Handle==IntPtr.Zero)throw new InvalidOperationException("无法保留旧工作台进程句柄，未清理进程。");
            var captured=process;candidates.Add(new Candidate{Pid=process.Id,Name=name,Major=FileVersionInfo.GetVersionInfo(file).FileMajorPart,Command=CommandLine(process.Id),HasWindow=process.MainWindowHandle!=IntPtr.Zero,
                Stop=()=>{try{if(captured.HasExited)return;captured.Refresh();if(captured.MainWindowHandle!=IntPtr.Zero)throw new InvalidOperationException("旧工作台已重新打开，停止清理。请关闭窗口后重试。");captured.Kill();if(!captured.WaitForExit(4000))throw new InvalidOperationException("旧工作台尚未完成退出，未激活新版。");}catch(InvalidOperationException){if(!captured.HasExited)throw;}}});
        }CleanConfirmedPanels(candidates,say);}finally{foreach(var process in handles)process.Dispose();}
    }
}
}
