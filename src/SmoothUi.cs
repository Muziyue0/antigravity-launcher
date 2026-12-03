using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AgyLauncher {
public static class BufferedLog {
    static readonly System.Collections.Concurrent.ConcurrentQueue<Tuple<string,string>> queue=new System.Collections.Concurrent.ConcurrentQueue<Tuple<string,string>>();static int running;
    public static void Add(string file,string text){queue.Enqueue(Tuple.Create(file,text));if(Interlocked.CompareExchange(ref running,1,0)==0)Task.Run((Action)Drain);}
    static void Drain(){do{Tuple<string,string> row;while(queue.TryDequeue(out row))try{File.AppendAllText(row.Item1,row.Item2,new UTF8Encoding(false));}catch{}Interlocked.Exchange(ref running,0);}while(!queue.IsEmpty&&Interlocked.CompareExchange(ref running,1,0)==0);}
}
public sealed partial class MainForm {
    readonly System.Windows.Forms.Timer smoothTimer=new System.Windows.Forms.Timer{Interval=120};
    readonly StringBuilder pendingLog=new StringBuilder(),recentLog=new StringBuilder();bool gridDirty;long logRevision;
    void InitializeSmoothUi(){
        typeof(DataGridView).GetProperty("DoubleBuffered",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).SetValue(nodeGrid,true,null);
        smoothTimer.Tick+=(a,b)=>{if(AgentRuntime.IsHost){gridDirty=false;pendingLog.Clear();return;}if(!Visible)return;
            if(pendingLog.Length>0){log.AppendText(pendingLog.ToString());pendingLog.Clear();if(log.TextLength>131072)log.Text=log.Text.Substring(log.TextLength-65536);}
            if(gridDirty){gridDirty=false;RenderNodeGrid();}UpdatePageState();};smoothTimer.Start();FormClosed+=(a,b)=>{smoothTimer.Stop();smoothTimer.Dispose();};
    }
    void QueueLog(string s){string line=DateTime.Now.ToString("HH:mm:ss")+"  "+s+Environment.NewLine;status.Text=s;logRevision++;
        recentLog.Append(line);if(recentLog.Length>65536)recentLog.Remove(0,recentLog.Length-49152);
        if(!AgentRuntime.IsHost){pendingLog.Append(line);if(pendingLog.Length>65536)pendingLog.Remove(0,pendingLog.Length-49152);}
        if(!AgentRuntime.IsFrontend)BufferedLog.Add(logPath,line);
    }
    async Task CleanupAsync(){var owned=proxy;proxy=null;if(owned!=null)await Task.Run(()=>owned.Dispose());if(clientProcess!=null){clientProcess.Dispose();clientProcess=null;}desktop=false;observedMain=false;observedBackend=false;confirm.Enabled=false;nodeInfo.Text="客户端未运行";}
    void SavePreferences(){if(preview)return;if(AgentRuntime.IsFrontend){QueuePreferences();return;}Util.SaveState(state);}
    protected override void SetVisibleCore(bool value){base.SetVisibleCore(AgentRuntime.IsHost?false:value);}
}
public sealed class RecoveryBudget {
    readonly Queue<DateTime> calls=new Queue<DateTime>();readonly object sync=new object();
    public bool Reserve(int count){lock(sync){var now=DateTime.UtcNow;while(calls.Count>0&&(now-calls.Peek()).TotalHours>=1)calls.Dequeue();if(count<1||calls.Count+count>12)return false;for(int i=0;i<count;i++)calls.Enqueue(now);return true;}}
}
public sealed partial class MainForm {
    readonly RecoveryBudget autoBudget=new RecoveryBudget();readonly System.Windows.Forms.Timer networkGuard=new System.Windows.Forms.Timer{Interval=45000};bool transportRecovery,healthBusy,autoRecoveryStopped;int healthFailures;DateTime nextRecovery;
    void StartNetworkGuard(){autoRecoveryStopped=false;healthFailures=0;networkGuard.Tick-=NetworkTick;networkGuard.Tick+=NetworkTick;networkGuard.Start();}
    void StopNetworkGuard(){networkGuard.Stop();}
    async void NetworkTick(object sender,EventArgs e){
        if(healthBusy||recovering||dashboardBusy||!desktop||proxy==null||autoRecoveryStopped||cts==null||cts.IsCancellationRequested)return;healthBusy=true;
        try{
            bool ok=false;try{ok=(await proxy.Fetch("https://www.google.com/generate_204",8,cts.Token)).Status==204;}catch{}
            if(ok){healthFailures=0;return;}if(++healthFailures<2||DateTime.UtcNow<nextRecovery)return;
            nextRecovery=DateTime.UtcNow.AddMinutes(2);healthFailures=0;transportRecovery=true;
            Write("连续两次网络检查失败，后台验证备用。检查不调用模型；备用验证消耗额度，最多每小时预留 12 次模型请求。");
            await BeginRecovery(false);
        }catch{Write("后台网络检查暂未完成，保留当前连接。");}finally{transportRecovery=false;healthBusy=false;}
    }
}
}
