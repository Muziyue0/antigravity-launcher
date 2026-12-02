using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AgyLauncher {
public static class AgentChecks {
    public static int PersistentFrontendFixture(){AgentRuntime.IsFrontend=true;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var stopped=AgentRuntime.ShutdownSignal())using(var form=new MainForm()){var handle=form.Handle;var wait=AgentRuntime.WatchShutdown(form,stopped);form.Shown+=(a,b)=>form.HideToTray();try{Application.Run(form);}finally{wait.Unregister(null);}return 0;}}
    public static int FrontendFixture(){AgentRuntime.IsFrontend=true;Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);using(var form=new MainForm())using(var timer=new System.Windows.Forms.Timer{Interval=800}){timer.Tick+=(a,b)=>Application.Exit();timer.Start();Application.Run(form);}return 0;}
    public static async Task<int> Run(){
        Environment.SetEnvironmentVariable("AGY_AGENT_FIXTURE","1");var tests=new Dictionary<string,bool>();
        var budget=new RecoveryBudget();tests["recoveryBudgetRejectsOverLimit"]=budget.Reserve(7)&&!budget.Reserve(7)&&budget.Reserve(5)&&!budget.Reserve(1);
        var rules=AgentRuntime.Security().GetAccessRules(true,true,typeof(SecurityIdentifier)).Cast<PipeAccessRule>().ToList();
        var container=AgentRuntime.ContainerSid();tests["ipcRestrictedToCurrentUserAndSystem"]=rules.Count==(container==null?2:3)&&rules.All(r=>r.IdentityReference.Value==WindowsIdentity.GetCurrent().User.Value||r.IdentityReference.Value==new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null).Value||(container!=null&&r.IdentityReference.Value==container.Value));
        using(var stream=new MemoryStream()){await AgentRuntime.WriteFrame(stream,"中文 IPC");stream.Position=0;tests["unicodeFrameRoundTrip"]=await AgentRuntime.ReadFrame(stream)=="中文 IPC";}
        using(var stream=new MemoryStream(BitConverter.GetBytes(3*1024*1024))){bool rejected=false;try{await AgentRuntime.ReadFrame(stream);}catch(InvalidDataException){rejected=true;}tests["oversizedFramesRejected"]=rejected;}
        // Owned child uses the synthetic test profile; no startup/model command is sent.
        var psi=new ProcessStartInfo(Application.ExecutablePath,"--agent"){UseShellExecute=false,CreateNoWindow=true};psi.EnvironmentVariables["AGY_AGENT_FIXTURE"]="1";
        using(var job=new Job())using(var host=Process.Start(psi)){
            job.Add(host);AgentView first=null;string lastError="";
            for(int i=0;i<8;i++){try{first=await AgentRuntime.Send(new AgentCommand{Kind="snapshot"},1800);break;}catch(Exception e){lastError=e.GetType().Name+" "+e.StackTrace;}await Task.Delay(100);}
            if(first==null)File.WriteAllText(Path.Combine(Util.ReportRoot,"agent-client-error.json"),Util.Json.Serialize(new {type=lastError,hostExited=host.HasExited,pipe=AgentRuntime.PipeName}));
            tests["backgroundStartsWithoutDashboard"]=first!=null&&first.Changed&&!host.HasExited&&host.MainWindowHandle==IntPtr.Zero;
            if(first!=null){
                var unchanged=await AgentRuntime.Send(new AgentCommand{Kind="snapshot",Revision=first.Revision});tests["unchangedSnapshotsAvoidUiRebuild"]=!unchanged.Changed;
                var prefs=await AgentRuntime.Send(new AgentCommand{Kind="preferences",Parallelism=9,LatencyParallelism=24,LaunchLimit=20,Model="fixture-model",Interval=1});
                var updated=await AgentRuntime.Send(new AgentCommand{Kind="snapshot"});tests["preferencesReachIndependentBackend"]=prefs.Ok&&updated.Model=="fixture-model";
                bool repeated=true;for(int i=0;i<24;i++)repeated&=(await AgentRuntime.Send(new AgentCommand{Kind="snapshot"})).Ok;tests["repeatedPipeDisconnectsRemainUsable"]=repeated;
                var concurrent=await Task.WhenAll(Enumerable.Range(0,8).Select(i=>AgentRuntime.Send(new AgentCommand{Kind="snapshot"})));tests["concurrentPanelAndEntryRequestsComplete"]=concurrent.All(v=>v.Ok);
                using(var duplicate=Process.Start(psi)){await Task.Run(()=>duplicate.WaitForExit(3000));tests["duplicateBackgroundExits"]=duplicate.HasExited&&!host.HasExited;}
                using(var frontend=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--frontend-fixture"){UseShellExecute=false,CreateNoWindow=true})){await Task.Run(()=>frontend.WaitForExit(5000));tests["dashboardProcessCanCloseIndependently"]=frontend.HasExited&&!host.HasExited;}
                // A disposable frontend pipe disconnect must never terminate the owner of the proxy.
                using(var client=new NamedPipeClientStream(".",AgentRuntime.PipeName,PipeDirection.InOut,PipeOptions.Asynchronous)){await client.ConnectAsync(1000);}
                var after=await AgentRuntime.Send(new AgentCommand{Kind="snapshot"});tests["frontendDisconnectKeepsBackgroundAlive"]=after.Ok&&!host.HasExited;
                using(var hidden=Process.Start(new ProcessStartInfo(Application.ExecutablePath,"--persistent-frontend-fixture"){UseShellExecute=false,CreateNoWindow=true})){
                    job.Add(hidden);await Task.Delay(900);tests["hiddenDashboardRemainsWhileBackendAlive"]=!hidden.HasExited;
                    bool upgradeBlocked=false;try{using(var lease=UpgradeGuard.Enter(Util.StoreRoot)){} }catch(InvalidOperationException){upgradeBlocked=true;}tests["upgradeDoesNotStopActiveBackground"]=upgradeBlocked&&!host.HasExited&&!hidden.HasExited;
                    await AgentRuntime.Send(new AgentCommand{Kind="fixture-exit"});await Task.Run(()=>host.WaitForExit(10000));tests["idleBackgroundExitsNormally"]=host.HasExited;
                    await Task.Run(()=>hidden.WaitForExit(5000));tests["backgroundExitClosesHiddenDashboard"]=hidden.HasExited;
                }
            }
        }
        File.WriteAllText(Path.Combine(Util.ReportRoot,"agent-test.json"),Util.Json.Serialize(tests));return tests.Values.All(x=>x)?0:1;
    }
}
public static class SmoothChecks {
    public static int Run(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Dictionary<string,bool> result=null;
        using(var form=new MainForm(true)){form.Shown+=(a,b)=>form.BeginInvoke(new Action(()=>{try{result=form.ExerciseSmooth();}catch{result=new Dictionary<string,bool>{{"smoothUiCompleted",false}};}Application.Exit();}));Application.Run(form);}
        File.WriteAllText(Path.Combine(Util.ReportRoot,"ux-test.json"),Util.Json.Serialize(result));return result!=null&&result.Values.All(x=>x)?0:1;
    }
}
public sealed partial class MainForm {
    public Dictionary<string,bool> ExerciseSmooth(){
        var result=new Dictionary<string,bool>();int changed=0,committed=0;
        using(var slider=new ModernSlider{Minimum=1,Maximum=12,Value=3}){slider.ValueChanged+=(a,b)=>changed++;slider.ValueCommitted+=(a,b)=>committed++;for(int i=1;i<=12;i++)slider.Value=i;result["dragPreviewDoesNotPersistEveryStep"]=changed>=10&&committed==0;slider.Commit();result["gestureCommitsOnce"]=committed==1;slider.Value=50;result["sliderClampsToLimit"]=slider.Value==12;var editor=slider.Controls.OfType<TextBox>().Single();editor.Text="8";slider.GetType().GetMethod("CommitText",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(slider,null);result["sliderDirectEntryWorks"]=slider.Value==8;}
        result["themeUsesVectorIcon"]=themeSwitch is ModernThemeButton&&themeSwitch.Text=="";
        result["manualReplyConfirmationRemoved"]=!confirm.Visible&&confirm.Parent==null;
        var names=Enumerable.Range(0,1000).Select(x=>"Fixture node "+x).ToList();DashboardNodes(names,"load-fixture");var hwnd=Handle;var watch=Stopwatch.StartNew();Close();watch.Stop();
        result["closeDoesNotRecreateWindowHandle"]=Handle==hwnd;result["closeResponsiveWithThousandRows"]=watch.ElapsedMilliseconds<150&&!Visible&&!IsDisposed;
        RestoreFromTray();watch.Restart();HideToTray();watch.Stop();result["collapseResponsiveWithThousandRows"]=watch.ElapsedMilliseconds<150&&Handle==hwnd;RestoreFromTray();
        var historyPath=Path.Combine(Util.Root,"ux-history.json");var local=new NodeHistory(historyPath);local.Result("source","node","model","Success",true);local.Flush();result["cliSuccessPersistsWithoutDesktopConfirmation"]=new NodeHistory(historyPath).Get("source","node","model").Successes==1;
        var clone=local.Get("source","node","model");clone.Successes=900;result["historySnapshotsCannotMutateStorage"]=local.Get("source","node","model").Successes==1;
        return result;
    }
}
}
