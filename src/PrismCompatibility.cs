using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed class PrismInstallation {public bool Installed;public string Version="";}
public static class PrismCompatibility {
    public const string BridgeFlag="--remote-debugging-port=0";
    public static string DefaultDirectory {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".gemini","config","plugins","obsidian-prism");}}
    public static PrismInstallation Detect(string directory){
        var result=new PrismInstallation();
        try{
            string file=Path.Combine(directory,"plugin.json");if(!File.Exists(file)||new FileInfo(file).Length>16384)return result;
            var metadata=Util.Map(Util.Json.DeserializeObject(File.ReadAllText(file)));
            if(Util.Str(metadata,"name")!="obsidian-prism"||!File.Exists(Path.Combine(directory,"sidecars","daemon","main.mjs")))return result;
            result.Installed=true;string version=Util.Str(metadata,"version");if(Regex.IsMatch(version,"^[0-9][A-Za-z0-9.+-]{0,48}$"))result.Version=version;
        }catch{}return result;
    }
    public static bool Enabled(PrismInstallation plugin,bool disabled){return plugin!=null&&plugin.Installed&&!disabled;}
    public static ProcessStartInfo DesktopStart(Settings settings,string proxy,bool prismBridge,bool remoteOriginalNetwork=false){
        Uri endpoint;if(!Uri.TryCreate(proxy,UriKind.Absolute,out endpoint)||endpoint.Scheme!="http"||!endpoint.IsLoopback||endpoint.UserInfo!=""||endpoint.AbsolutePath!="/"||endpoint.Query!=""||endpoint.Fragment!="")throw new InvalidOperationException("客户端启动只接受独立的本机 HTTP 代理地址。");
        var psi=new ProcessStartInfo(settings.AppPath,"--proxy-server="+proxy+(prismBridge?" "+BridgeFlag:"")){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(settings.AppPath)};
        Util.SetProxy(psi,proxy);RemoteRouting.Apply(psi,remoteOriginalNetwork);psi.EnvironmentVariables.Remove("ELECTRON_RUN_AS_NODE");return psi;
    }
    public static int ChildFixture(string[] args){
        string proxy="http://127.0.0.1:18483";
        return args.Contains(BridgeFlag)&&args.Contains("--proxy-server="+proxy)
            &&Environment.GetEnvironmentVariable("HTTPS_PROXY")==proxy&&Environment.GetEnvironmentVariable("http_proxy")==proxy
            &&Environment.GetEnvironmentVariable("NO_PROXY")=="localhost,127.0.0.1,::1"
            &&String.IsNullOrEmpty(Environment.GetEnvironmentVariable("ELECTRON_RUN_AS_NODE"))?0:1;
    }
    public static int RunChecks(){
        var tests=new Dictionary<string,bool>();string directory=Path.Combine(Util.Root,"prism-test-fixture");Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory,"plugin.json"),"{\"name\":\"obsidian-prism\",\"version\":\"1.0.8\"}");
        tests["incompleteInstallDoesNotEnableBridge"]=!Detect(directory).Installed;Directory.CreateDirectory(Path.Combine(directory,"sidecars","daemon"));File.WriteAllText(Path.Combine(directory,"sidecars","daemon","main.mjs"),"// fixture, never executed");
        var plugin=Detect(directory);tests["installedMetadataDetected"]=plugin.Installed&&plugin.Version=="1.0.8";
        tests["installedPluginAutoEnabled"]=Enabled(plugin,false);tests["explicitDisableRespected"]=!Enabled(plugin,true);tests["absentPluginDoesNotOpenBridge"]=!Enabled(new PrismInstallation(),false);
        var settings=new Settings{AppPath=Process.GetCurrentProcess().MainModule.FileName};var start=DesktopStart(settings,"http://127.0.0.1:18483",true);
        tests["proxyAndBridgeArgumentsCombined"]=start.Arguments.Contains("--proxy-server=http://127.0.0.1:18483")&&start.Arguments.Contains(BridgeFlag);
        tests["noPublicDebugOrSecurityBypassFlags"]=!start.Arguments.Contains("0.0.0.0")&&!start.Arguments.Contains("remote-allow-origins")&&!start.Arguments.Contains("no-sandbox")&&!start.Arguments.Contains("ignore-certificate");
        tests["normalLaunchPreservedWithoutPlugin"]=!DesktopStart(settings,"http://127.0.0.1:18483",false).Arguments.Contains("remote-debugging");
        try{DesktopStart(settings,"http://proxy.example:80",true);tests["nonLocalProxyRejected"]=false;}catch(InvalidOperationException){tests["nonLocalProxyRejected"]=true;}
        tests["prismSidecarNotMistakenForDesktop"]=!Util.IsMainClient("Antigravity.exe C:/app/sidecar_sdk/register_loader.js C:/plugins/obsidian-prism/sidecars/daemon/main.mjs");
        tests["debugEnabledDesktopStillRecognized"]=Util.IsMainClient("Antigravity.exe --remote-debugging-port=0 --proxy-server=http://127.0.0.1:18483");
        tests["compatibilityPreferencePersists"]=Util.Json.Deserialize<State>(Util.Json.Serialize(new State{PrismBridgeDisabled=true})).PrismBridgeDisabled;
        start.Arguments+=" --prism-child-fixture";start.CreateNoWindow=true;
        using(var job=new Job())using(var child=Process.Start(start)){job.Add(child);tests["childReceivesBridgeAndProxyEnvironment"]=child.WaitForExit(5000)&&child.ExitCode==0;}
        RemoteRouting.Checks(tests);
        File.WriteAllText(Path.Combine(Util.ReportRoot,"prism-test.json"),Util.Json.Serialize(tests));return tests.Values.All(x=>x)?0:1;
    }
}
public sealed partial class MainForm {
    readonly CheckBox prismOption=new ModernToggle();
    void AddPrismOption(FlowLayoutPanel options){
        var detected=PrismCompatibility.Detect(PrismCompatibility.DefaultDirectory);
        prismOption.Text="Obsidian Prism 兼容 · 下次启动生效";prismOption.Checked=!state.PrismBridgeDisabled;prismOption.Width=550;prismOption.Height=36;options.Controls.Add(prismOption);
        options.Controls.Add(new Label{Text=(detected.Installed?"已检测到 Obsidian Prism "+detected.Version:"未检测到完整的 Obsidian Prism 安装")+"。\n安装且启用兼容时，客户端携带随机本机调试桥参数，供插件加载美化。\n不会读取桥令牌、启动或重装插件；效果仍取决于 Prism 自己的守护进程。",AutoSize=true,Margin=new Padding(0,4,0,16)});
        prismOption.CheckedChanged+=(a,b)=>{if(preview)return;state.PrismBridgeDisabled=!prismOption.Checked;try{SavePreferences();Write("Prism 兼容偏好已保存；请保存并正常退出客户端后从本启动器重新进入，当前进程不受影响。");}catch{Write("Prism 偏好仅在本次启动器中生效，未能保存；当前客户端不受影响。");}};
    }
}
}
