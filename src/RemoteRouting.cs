using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AgyLauncher {
public static class RemoteRouting {
    // Confirmed by the local client's RemoteControl log. Never bypass *.googleapis.com.
    public const string Host="jetski-webchannel.googleapis.com";
    public const string LocalBypass="localhost,127.0.0.1,::1";
    public static void Apply(ProcessStartInfo start,bool originalNetwork){
        string bypass=LocalBypass+(originalNetwork?","+Host:"");
        start.EnvironmentVariables["NO_PROXY"]=bypass;start.EnvironmentVariables["no_proxy"]=bypass;
        if(originalNetwork)start.Arguments+=" "+Util.Quote("--proxy-bypass-list=localhost;127.0.0.1;[::1];"+Host);
    }
    public static void Checks(Dictionary<string,bool> tests){
        var settings=new Settings{AppPath=Process.GetCurrentProcess().MainModule.FileName};
        string proxy="http://127.0.0.1:18483";var start=PrismCompatibility.DesktopStart(settings,proxy,true,true);
        tests["remoteExactHostExcludedInBothEnvironments"]=start.EnvironmentVariables["NO_PROXY"]==LocalBypass+","+Host&&start.EnvironmentVariables["no_proxy"]==LocalBypass+","+Host;
        tests["remoteChromiumAndBackendAgree"]=start.Arguments.Contains("--proxy-bypass-list=localhost;127.0.0.1;[::1];"+Host)&&start.Arguments.Contains(PrismCompatibility.BridgeFlag);
        tests["remoteCompatibilityKeepsModelProxy"]=start.EnvironmentVariables["HTTPS_PROXY"]==proxy&&start.EnvironmentVariables["ALL_PROXY"]==proxy&&start.Arguments.Contains("--proxy-server="+proxy)&&!start.EnvironmentVariables["NO_PROXY"].Contains("cloudcode-pa.googleapis.com");
        tests["remoteNoBroadGoogleBypass"]=!start.Arguments.Contains("*.google")&&!start.EnvironmentVariables["NO_PROXY"].Contains("*");
        var ordinary=PrismCompatibility.DesktopStart(settings,proxy,false,false);
        tests["remoteRouteCanBeDisabled"]=ordinary.EnvironmentVariables["NO_PROXY"]==LocalBypass&&!ordinary.Arguments.Contains("proxy-bypass-list");
        tests["remotePreferenceDefaultsOnAndPersistsOff"]=new State().RemoteOriginalNetwork&&!Util.Json.Deserialize<State>(Util.Json.Serialize(new State{RemoteOriginalNetwork=false})).RemoteOriginalNetwork;
        tests["remoteExcludedFromModelReconnect"]=!RecoverySwitch.ModelConnection(Host,"Antigravity.exe");
        try{CheckHttpRoutes(tests).GetAwaiter().GetResult();}catch{tests["remoteSyntheticTransportRoutes"]=false;}
    }
    static async Task Serve(TcpListener listener,string body,int count){
        for(int i=0;i<count;i++)using(var peer=await listener.AcceptTcpClientAsync()){
            var stream=peer.GetStream();var request=new StringBuilder();var one=new byte[1];
            while(!request.ToString().EndsWith("\r\n\r\n")){if(await stream.ReadAsync(one,0,1)!=1||request.Length>8192)throw new IOException();request.Append((char)one[0]);}
            byte[] bytes=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\n\r\n"+body);await stream.WriteAsync(bytes,0,bytes.Length);
        }
    }
    static async Task<string> Curl(string host,int destination,int proxy,bool compatible){
        string url="http://"+host+":"+destination+"/";
        var start=new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"curl.exe"),"--silent --show-error --connect-timeout 2 --max-time 4 --resolve "+Util.Quote(host+":"+destination+":127.0.0.1")+" --url "+Util.Quote(url)) {UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
        Util.SetProxy(start,"http://127.0.0.1:"+proxy);Apply(start,compatible);
        // Apply() also generates Chromium flags, which do not belong to curl.
        start.Arguments=start.Arguments.Split(new[]{" \"--proxy-bypass-list="},StringSplitOptions.None)[0];
        using(var child=Process.Start(start)){var output=child.StandardOutput.ReadToEndAsync();var error=child.StandardError.ReadToEndAsync();await Task.Run(()=>{if(!child.WaitForExit(6000)){child.Kill();throw new TimeoutException();}});await error;if(child.ExitCode!=0)throw new IOException("Synthetic HTTP fixture failed");return await output;}
    }
    static async Task CheckHttpRoutes(Dictionary<string,bool> tests){
        var direct=new TcpListener(IPAddress.Loopback,0);var proxy=new TcpListener(IPAddress.Loopback,0);direct.Start();proxy.Start();Task directTask=null,proxyTask=null;
        try{
            int directPort=((IPEndPoint)direct.LocalEndpoint).Port,proxyPort=((IPEndPoint)proxy.LocalEndpoint).Port;
            directTask=Serve(direct,"REMOTE_ORIGINAL",1);proxyTask=Serve(proxy,"SELECTED_PROXY",3);
            tests["remoteHttpTransportUsesOriginalRoute"]=await Curl(Host,directPort,proxyPort,true)=="REMOTE_ORIGINAL";
            tests["modelHttpTransportStillUsesSelectedProxy"]=await Curl("cloudcode-pa.googleapis.com",directPort,proxyPort,true)=="SELECTED_PROXY";
            tests["remoteLookalikeDomainNotBypassed"]=await Curl(Host+".invalid",directPort,proxyPort,true)=="SELECTED_PROXY";
            tests["remoteDisabledTransportUsesSelectedProxy"]=await Curl(Host,directPort,proxyPort,false)=="SELECTED_PROXY";
            await directTask;await proxyTask;
        }finally{direct.Stop();proxy.Stop();foreach(var task in new[]{directTask,proxyTask})if(task!=null){var observer=task.ContinueWith(t=>{if(t.IsFaulted){var ignored=t.Exception;}},TaskScheduler.Default);}}
    }
}
public sealed partial class MainForm {
    readonly CheckBox remoteRouteOption=new ModernToggle();
    void AddRemoteRouteOption(FlowLayoutPanel options){
        remoteRouteOption.Text="Remote 隧道使用原网络 · 下次启动生效";remoteRouteOption.Width=610;remoteRouteOption.Height=36;remoteRouteOption.Checked=state.RemoteOriginalNetwork;options.Controls.Add(remoteRouteOption);
        options.Controls.Add(new Label{Text="仅远程隧道地址避开本程序独立代理，模型继续走选定节点。\n原网络仍受现有 TUN／路由器影响。CLI 成功不代表手机连接成功。",AutoSize=true,Margin=new Padding(0,4,0,0)});
        remoteRouteOption.CheckedChanged+=(a,b)=>{if(preview)return;state.RemoteOriginalNetwork=remoteRouteOption.Checked;SavePreferences();Write("Remote 路由偏好已保存，下次从启动器进入生效；当前客户端未改动。手机连接需要实际验证。");};
    }
}
}
