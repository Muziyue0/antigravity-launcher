using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed class AgentCommand {
    public string Kind,Model,Revision;public List<string> Nodes;public int Parallelism,LatencyParallelism,LaunchLimit,Interval;
    public bool Dark,PrismDisabled,Periodic,RemoteOriginalNetwork;
}
public sealed class AgentView {
    public bool Ok=true,Changed,Busy,Desktop,Recovering,Batch;public string Revision,Status,Node,Source,Log,Model,BatchText;public Dictionary<string,object> Diagnostic;
    public List<string> Nodes;public List<NodeRecord> History;public Dictionary<string,string> Activities;public long HistoryRevision;
}
public static class AgentRuntime {
    public static bool IsHost,IsFrontend;static JavaScriptSerializer json {get{return new JavaScriptSerializer{MaxJsonLength=2*1024*1024};}}
    public static string Identity {get{string seed=WindowsIdentity.GetCurrent().User.Value+"|"+Path.GetFullPath(Util.StoreRoot).ToUpperInvariant();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(seed))).Replace("-","").Substring(0,24);}}
    public static string PipeName {get{return @"LOCAL\AgyConnection-v2-"+Identity;}}
    public static EventWaitHandle ShutdownSignal(){return new EventWaitHandle(false,EventResetMode.ManualReset,@"Local\AgyAgentStopped-"+Identity);}
    public static RegisteredWaitHandle WatchShutdown(MainForm form,WaitHandle signal){return ThreadPool.RegisterWaitForSingleObject(signal,(a,b)=>{try{if(!form.IsDisposed)form.BeginInvoke(new Action(()=>form.CloseAfterBackendExit()));}catch{}},null,Timeout.Infinite,true);}
    [DllImport("advapi32.dll",SetLastError=true)]static extern bool GetTokenInformation(IntPtr token,int kind,IntPtr buffer,int size,out int required);
    public static SecurityIdentifier ContainerSid(){int size;GetTokenInformation(WindowsIdentity.GetCurrent().Token,31,IntPtr.Zero,0,out size);if(size< IntPtr.Size)return null;var buffer=Marshal.AllocHGlobal(size);try{if(!GetTokenInformation(WindowsIdentity.GetCurrent().Token,31,buffer,size,out size))return null;var sid=Marshal.ReadIntPtr(buffer);return sid==IntPtr.Zero?null:new SecurityIdentifier(sid);}finally{Marshal.FreeHGlobal(buffer);}}
    public static PipeSecurity Security(){var security=new PipeSecurity();security.SetAccessRuleProtection(true,false);security.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),PipeAccessRights.FullControl,AccessControlType.Allow));var container=ContainerSid();if(container!=null)security.AddAccessRule(new PipeAccessRule(container,PipeAccessRights.ReadWrite|PipeAccessRights.CreateNewInstance|PipeAccessRights.Synchronize,AccessControlType.Allow));return security;}
    static async Task<byte[]> ReadExact(Stream stream,int count){byte[] bytes=new byte[count];int offset=0;while(offset<count){int n=await stream.ReadAsync(bytes,offset,count-offset).ConfigureAwait(false);if(n==0)throw new EndOfStreamException();offset+=n;}return bytes;}
    public static async Task<string> ReadFrame(Stream stream){int size=BitConverter.ToInt32(await ReadExact(stream,4).ConfigureAwait(false),0);if(size<1||size>2*1024*1024)throw new InvalidDataException();return Encoding.UTF8.GetString(await ReadExact(stream,size).ConfigureAwait(false));}
    public static async Task WriteFrame(Stream stream,string value){byte[] data=Encoding.UTF8.GetBytes(value),length=BitConverter.GetBytes(data.Length);if(data.Length>2*1024*1024)throw new InvalidDataException();await stream.WriteAsync(length,0,4).ConfigureAwait(false);await stream.WriteAsync(data,0,data.Length).ConfigureAwait(false);await stream.FlushAsync().ConfigureAwait(false);}
    static readonly SemaphoreSlim channel=new SemaphoreSlim(1,1);
    public static async Task<AgentView> Send(AgentCommand command,int timeout=3500){
        if(!await channel.WaitAsync(timeout).ConfigureAwait(false))throw new TimeoutException();
        try{return await SendCore(command,timeout).ConfigureAwait(false);}finally{channel.Release();}
    }
    static async Task<AgentView> Exchange(NamedPipeClientStream pipe,AgentCommand command){await WriteFrame(pipe,json.Serialize(command)).ConfigureAwait(false);var response=json.Deserialize<AgentView>(await ReadFrame(pipe).ConfigureAwait(false));pipe.WriteByte(6);return response;}
    static async Task<AgentView> SendCore(AgentCommand command,int timeout){
        var deadline=Stopwatch.StartNew();
        for(int attempt=0;attempt<100;attempt++){
        using(var pipe=new NamedPipeClientStream(".",PipeName,PipeDirection.InOut,PipeOptions.Asynchronous)){
            bool retry=false;try{await pipe.ConnectAsync(Math.Max(1,timeout-(int)deadline.ElapsedMilliseconds)).ConfigureAwait(false);}catch(IOException){retry=true;}
            // The previous server handle may be closing while its client releases the response.
            // Retry only connection establishment, before a command has been written.
            if(retry){if(deadline.ElapsedMilliseconds>=timeout)throw new TimeoutException();await Task.Delay(35).ConfigureAwait(false);continue;}
            var exchange=Exchange(pipe,command);
            if(await Task.WhenAny(exchange,Task.Delay(timeout)).ConfigureAwait(false)!=exchange)throw new TimeoutException();return await exchange.ConfigureAwait(false);
        }
        }throw new TimeoutException();
    }
    static ProcessStartInfo Child(string args){return new ProcessStartInfo(Application.ExecutablePath,args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Util.AppRoot};}
    public static void OpenDashboard(){try{using(var process=Process.Start(Child("--show"))){} }catch{}}
    static async Task EnsureStarted(){
        try{await Send(new AgentCommand{Kind="snapshot"},400);return;}catch{}
        using(var process=Process.Start(Child("--agent"))){}
        for(int i=0;i<32;i++){await Task.Delay(200);try{await Send(new AgentCommand{Kind="snapshot"},200);return;}catch{}}
        throw new TimeoutException("后台未能就绪。");
    }
    public static int RunEntry(string[] args){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
            if(!Bootstrap.EnsureConfigured(args.Contains("--configure")))return 2;
            EnsureStarted().GetAwaiter().GetResult();
            if(!args.Contains("--show")&&!args.Contains("--configure")){Send(new AgentCommand{Kind="start"}).GetAwaiter().GetResult();return 0;}
            bool created;using(var single=new Mutex(true,@"Local\AgyDashboard-"+Identity,out created)){
                string name=@"Local\AgyDashboardShow-"+Identity;
                if(!created){using(var signal=EventWaitHandle.OpenExisting(name))signal.Set();return 0;}
                IsFrontend=true;using(var signal=new EventWaitHandle(false,EventResetMode.AutoReset,name))using(var stopped=ShutdownSignal())using(var form=new MainForm()){
                    var handle=form.Handle;if(args.Contains("--configure"))form.Shown+=async(a,b)=>await form.SendFrontend("reload");var wait=ThreadPool.RegisterWaitForSingleObject(signal,(a,b)=>{try{form.BeginInvoke(new Action(()=>form.RestoreFromTray()));}catch{}},null,Timeout.Infinite,false);
                    var shutdownWait=WatchShutdown(form,stopped);
                    try{Application.Run(form);}finally{wait.Unregister(null);shutdownWait.Unregister(null);}
                }
            }return 0;
        }catch{ThemedDialog.Show("连接后台未能启动。请打开现有托盘面板查看状态，或保存工作后退出旧版再重试。未修改系统代理。","Antigravity 连接助手");return 1;}
    }
    public static int RunHost(){
        bool created;using(var single=new Mutex(true,@"Local\AgyAgent-"+Identity,out created)){
            if(!created)return 0;IsHost=true;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            using(var stopped=ShutdownSignal())using(var stop=new CancellationTokenSource())using(var form=new MainForm()){
                stopped.Reset();
                var handle=form.Handle;Task server=Task.Run(()=>Serve(form,stop.Token));
                if(Environment.GetEnvironmentVariable("AGY_AGENT_FIXTURE")=="1")server.ContinueWith(t=>File.WriteAllText(Path.Combine(Util.ReportRoot,"agent-server-error.json"),new JavaScriptSerializer().Serialize(new {type=t.Exception.GetBaseException().GetType().Name,trace=t.Exception.GetBaseException().StackTrace})),TaskContinuationOptions.OnlyOnFaulted);
                form.BeginInvoke(new Action(()=>form.AgentReady()));
                try{Application.Run(form);}finally{stopped.Set();stop.Cancel();try{server.Wait(1500);}catch{}}
            }return 0;
        }
    }
    static Task Serve(MainForm form,CancellationToken ct){return Task.WhenAll(Enumerable.Range(0,4).Select(i=>Task.Run(()=>ServeOne(form,ct))));}
    static async Task ServeOne(MainForm form,CancellationToken ct){
        while(!ct.IsCancellationRequested){
            using(var pipe=new NamedPipeServerStream(PipeName,PipeDirection.InOut,NamedPipeServerStream.MaxAllowedServerInstances,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,16384,16384,Security()))using(ct.Register(()=>{try{pipe.Dispose();}catch{}})){
                try{

                    await pipe.WaitForConnectionAsync(ct).ConfigureAwait(false);

                    var receive=ReadFrame(pipe);if(await Task.WhenAny(receive,Task.Delay(6000,ct)).ConfigureAwait(false)!=receive){pipe.Disconnect();continue;}
                    var cmd=json.Deserialize<AgentCommand>(await receive.ConfigureAwait(false));if(cmd==null){pipe.Disconnect();continue;}

                    var reply=new TaskCompletionSource<AgentView>();form.BeginInvoke(new Action(()=>{try{reply.SetResult(form.AgentDispatch(cmd));}catch{reply.SetResult(new AgentView{Ok=false,Status="后台操作未完成。"});}}));
                    var response=await reply.Task.ConfigureAwait(false);await WriteFrame(pipe,json.Serialize(response)).ConfigureAwait(false);
                    var ack=ReadExact(pipe,1);if(await Task.WhenAny(ack,Task.Delay(2000,ct)).ConfigureAwait(false)==ack){await ack.ConfigureAwait(false);}
                    var eof=pipe.ReadAsync(new byte[1],0,1);if(await Task.WhenAny(eof,Task.Delay(1000,ct)).ConfigureAwait(false)==eof){await eof.ConfigureAwait(false);}
                }catch(OperationCanceledException){return;}catch(Exception error){if(ct.IsCancellationRequested)return;if(Environment.GetEnvironmentVariable("AGY_AGENT_FIXTURE")=="1")try{File.WriteAllText(Path.Combine(Util.ReportRoot,"agent-exchange-error.json"),new JavaScriptSerializer().Serialize(new {type=error.GetType().Name,trace=error.StackTrace}));}catch{}}
                // Dispose the completed instance, including its broken/EOF state, before listening again.
            }
        }
    }
}
public sealed partial class MainForm {
    readonly System.Windows.Forms.Timer frontendTimer=new System.Windows.Forms.Timer{Interval=400};bool frontendPolling,preferencesDirty;string frontendRevision;long frontendHistory=-1;bool frontendFirst=true;
    readonly SemaphoreSlim frontendCommands=new SemaphoreSlim(1,1);
    public void AgentReady(){if(Environment.GetEnvironmentVariable("AGY_AGENT_FIXTURE")=="1")File.WriteAllText(Path.Combine(Util.ReportRoot,"agent-ready.json"),Util.Json.Serialize(new {pipe=AgentRuntime.PipeName}));Write("连接后台已就绪；双击 Antigravity 代理入口会静默验证后启动，托盘可打开工作台。真实模型检测会消耗少量额度。");}
    public AgentView AgentDispatch(AgentCommand command){
        if(command.Kind=="snapshot")return AgentSnapshot(command.Revision);
        if(command.Kind=="diagnostics")return new AgentView{Diagnostic=Diagnostics.Snapshot()};
        if(command.Kind=="fixture-exit"&&Environment.GetEnvironmentVariable("AGY_AGENT_FIXTURE")=="1"&&!busy&&!dashboardBusy){BeginInvoke(new Action(()=>RequestExit()));return new AgentView();}
        if(command.Kind=="preferences"){
            state.Parallelism=Math.Max(1,Math.Min(12,command.Parallelism));state.LatencyParallelism=Math.Max(1,Math.Min(32,command.LatencyParallelism));state.LaunchLimit=Math.Max(1,Math.Min(500,command.LaunchLimit));state.DarkTheme=command.Dark;state.PrismBridgeDisabled=command.PrismDisabled;state.RemoteOriginalNetwork=command.RemoteOriginalNetwork;remoteRouteOption.Checked=state.RemoteOriginalNetwork;
            state.LastModel=(command.Model??"").Length>200?"":command.Model??"";model.Text=state.LastModel;parallelChoice.Value=state.Parallelism;latencyChoice.Value=state.LatencyParallelism;candidateChoice.Value=state.LaunchLimit;
            periodic.Checked=command.Periodic;intervalChoice.SelectedIndex=Math.Max(0,Math.Min(2,command.Interval));Util.SaveState(state);
        }else if(command.Kind=="cancel"){
            if(dashboardStop!=null)dashboardStop.Cancel();if(recoveryStop!=null)recoveryStop.Cancel();else if(!desktop&&cts!=null)cts.Cancel();
        }else if(command.Kind=="start"){
            if(!busy&&!dashboardBusy){launchNode=command.Nodes==null?null:command.Nodes.FirstOrDefault();BeginInvoke(new Action(async()=>await StartRun()));}
            else if(desktop)Write("Antigravity 已由后台管理，未重复启动。可从托盘打开连接面板。");
        }else if(command.Kind=="recover"){BeginInvoke(new Action(async()=>await BeginRecovery(true)));}
        else if(command.Kind=="login"){BeginInvoke(new Action(async()=>await Login()));}
        else if(command.Kind=="reload"&&!busy&&!dashboardBusy){var saved=Util.LoadSettings();settings.AppPath=saved.AppPath;settings.CorePath=saved.CorePath;settings.ClashConfigPath=saved.ClashConfigPath;Write("已加载新路径配置。");}
        else if(command.Kind=="refresh"||command.Kind=="latency"||command.Kind=="models"||command.Kind=="models-all"){
            if(!dashboardBusy&&!recovering&&(!busy||desktop)){
                dashboardBusy=true;dashboardStop=new CancellationTokenSource();DashboardButtons(false);
                dashboardTask=DashboardWork(command.Kind=="latency",command.Kind.StartsWith("models"),command.Kind=="models-all",command.Nodes??new List<string>(),dashboardStop.Token);
            }
        }else if(command.Kind=="reset"&&!busy){state.RoundAttempted.Clear();state.RoundKey=null;Util.SaveState(state);Write("候选轮次已重置，成功记录保留。");}
        return new AgentView{Ok=true};
    }
    AgentView AgentSnapshot(string previous){
        string revision=logRevision+"|"+history.Revision+"|"+busy+"|"+desktop+"|"+recovering+"|"+dashboardBusy+"|"+dashboardNodes.Count+"|"+batchCard.Text+"|"+String.Join(";",nodeActivity.Select(x=>x.Key+":"+x.Value));
        if(previous==revision)return new AgentView{Revision=revision};
        return new AgentView{Changed=true,Revision=revision,Busy=busy,Desktop=desktop,Recovering=recovering,Batch=dashboardBusy,Status=status.Text,Node=nodeInfo.Text,Model=model.Text,Source=dashboardSource,Nodes=dashboardNodes.ToList(),History=history.Snapshot(),Activities=new Dictionary<string,string>(nodeActivity),HistoryRevision=history.Revision,Log=recentLog.ToString(),BatchText=batchCard.Text};
    }
    void InitializeFrontend(){
        tray.Visible=false;frontendTimer.Tick+=async(a,b)=>await PollFrontend();frontendTimer.Start();Shown+=async(a,b)=>await PollFrontend();
        cancel.Click+=async(a,b)=>await SendFrontend("cancel");stopBatch.Click+=async(a,b)=>await SendFrontend("cancel");
        model.Leave+=(a,b)=>QueuePreferences();periodic.CheckedChanged+=(a,b)=>QueuePreferences();intervalChoice.SelectedIndexChanged+=(a,b)=>QueuePreferences();
        FormClosed+=(a,b)=>{frontendTimer.Stop();frontendTimer.Dispose();};
    }
    void StopFrontend(){frontendTimer.Stop();}
    internal void CloseAfterBackendExit(){if(!AgentRuntime.IsFrontend||IsDisposed)return;exitRequested=true;Hide();StopFrontend();Close();}
    async Task PollFrontend(){
        if(frontendPolling||IsDisposed||(!Visible&&!preferencesDirty))return;frontendPolling=true;
        try{
            if(preferencesDirty){preferencesDirty=false;await SendFrontend("preferences");}if(!Visible)return;
            var view=await AgentRuntime.Send(new AgentCommand{Kind="snapshot",Revision=frontendRevision});if(IsDisposed||!view.Changed)return;frontendRevision=view.Revision;
            busy=view.Busy;desktop=view.Desktop;recovering=view.Recovering;dashboardBusy=view.Batch;status.Text=view.Status;nodeInfo.Text=view.Node;batchCard.Text=view.BatchText;
            if(frontendFirst){frontendFirst=false;if(!model.Focused)model.Text=view.Model??"";}
            if(view.Log!=null){pendingLog.Clear();bool following=logHost==null||logHost.Following;int line=logHost==null?0:logHost.FirstLine;log.Text=view.Log;if(following){log.SelectionStart=log.TextLength;log.ScrollToCaret();}else logHost.ScrollTo(line);}
            if(frontendHistory!=view.HistoryRevision||dashboardSource!=view.Source||!dashboardNodes.SequenceEqual(view.Nodes??new List<string>())){
                frontendHistory=view.HistoryRevision;history.ReplaceSnapshot(view.History);dashboardNodes=view.Nodes??new List<string>();dashboardSource=view.Source??"";gridDirty=true;
            }
            var activity=view.Activities??new Dictionary<string,string>();if(!nodeActivity.OrderBy(x=>x.Key).SequenceEqual(activity.OrderBy(x=>x.Key))){nodeActivity.Clear();foreach(var item in activity)nodeActivity[item.Key]=item.Value;gridDirty=true;}
            DashboardButtons(!dashboardBusy&&(!busy||desktop));start.Enabled=!busy&&!dashboardBusy;login.Enabled=!busy;cancel.Enabled=dashboardBusy||recovering||(busy&&!desktop);recoverLive.Enabled=desktop&&!recovering&&!dashboardBusy;
        }catch{if(!IsDisposed)status.Text="连接后台暂未响应，面板仍可关闭；未把连接异常视为节点不可用。";}finally{frontendPolling=false;}
    }
    void QueuePreferences(){if(!frontendFirst)preferencesDirty=true;}
    internal async Task SendFrontend(string kind,List<string> nodes=null){
        var cmd=new AgentCommand{Kind=kind,Nodes=nodes,Model=model.Text.Trim(),Parallelism=(int)parallelChoice.Value,LatencyParallelism=(int)latencyChoice.Value,LaunchLimit=(int)candidateChoice.Value,Dark=state.DarkTheme,PrismDisabled=state.PrismBridgeDisabled,RemoteOriginalNetwork=state.RemoteOriginalNetwork,Periodic=periodic.Checked,Interval=intervalChoice.SelectedIndex};
        await frontendCommands.WaitAsync();try{
            if(kind!="preferences")await AgentRuntime.Send(new AgentCommand{Kind="preferences",Model=cmd.Model,Parallelism=cmd.Parallelism,LatencyParallelism=cmd.LatencyParallelism,LaunchLimit=cmd.LaunchLimit,Dark=cmd.Dark,PrismDisabled=cmd.PrismDisabled,RemoteOriginalNetwork=cmd.RemoteOriginalNetwork,Periodic=cmd.Periodic,Interval=cmd.Interval});
            var result=await AgentRuntime.Send(cmd);if(!result.Ok&&!IsDisposed)status.Text=result.Status;frontendRevision=null;
        }catch{if(!IsDisposed)status.Text="未能通知连接后台，请稍后重试。";}finally{frontendCommands.Release();}
    }
    Task FrontendBatch(bool delay,bool verify,bool all){
        var selected=SelectedNodeNames();
        if(verify&&!all&&selected.Count==0){Write("请选择需要验证的节点；支持 Ctrl / Shift 多选。");return Task.FromResult(0);}
        if(verify&&ThemedDialog.Show(this,"将验证 "+(all?dashboardNodes.Count:selected.Count)+" 个节点，会消耗模型额度。并发 "+parallelChoice.Value+"，首个账号、登录或额度错误会停止队列。是否继续？","真实模型批测",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return Task.FromResult(0);
        return SendFrontend(delay?"latency":verify?all?"models-all":"models":"refresh",selected);
    }
}
}
