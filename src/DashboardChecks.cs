using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AgyLauncher {
public static class DashboardChecks {
    public static async Task<int> Run(){
        var tests=new Dictionary<string,bool>();string path=Path.Combine(Util.Root,"dashboard-test-history.json");var history=new NodeHistory(path);
        tests["themePreferenceSurvivesSerialization"]=Util.Json.Deserialize<State>(Util.Json.Serialize(new State{DarkTheme=true})).DarkTheme;
        history.Delay("source","latency-only",15);tests["latencyIsNotModelSuccess"]=String.IsNullOrEmpty(history.Get("source","latency-only","").SuccessAt);
        history.Result("source","verified","model-a","Success",true);tests["verifiedSuccessPersisted"]=history.Get("source","verified","model-a").Successes==1;
        history.Result("source","unverified","model-a","Success",false);tests["unverifiedReplyRejected"]=String.IsNullOrEmpty(history.Get("source","unverified","model-a").SuccessAt);
        tests["modelHistorySeparated"]=history.Get("source","verified","model-b")==null;tests["nodeDefinitionScopeSeparated"]=history.Get("changed-source","verified","model-a")==null;
        history.Result("source","verified","model-a","Region",false);tests["failureDoesNotErasePastSuccess"]=history.Get("source","verified","model-a").Successes==1&&history.Get("source","verified","model-a").Category=="Region";
        tests["priorSuccessOrderedFirst"]=history.Order("source",new[]{"new","verified"},"model-a")[0]=="verified";
        history.Flush();tests["historyReloaded"]=new NodeHistory(path).Get("source","verified","model-a").Successes==1;
        string config=Path.Combine(Util.Root,"history-scope-fixture.yaml"),definition="proxies:\n  - name: fixture\n    type: http\n    server: 127.0.0.1\n    port: 9\nproxy-groups: []\n";
        File.WriteAllText(config,"mixed-port: 1\n"+definition);string first=NodeHistory.SourceKey(config);File.WriteAllText(config,"mixed-port: 2\n"+definition);
        tests["systemProxyChangesDoNotInvalidateHistory"]=first==NodeHistory.SourceKey(config);File.WriteAllText(config,definition.Replace("port: 9","port: 10"));tests["changedNodeDefinitionsInvalidateHistory"]=first!=NodeHistory.SourceKey(config);
        history.ImportLegacy("source","old-node","model-a",DateTime.UtcNow.AddDays(-1).ToString("o"));tests["legacyHistoryMarkedUnverified"]=history.Get("source","old-node","model-a").Legacy&&history.Get("source","old-node","model-a").Successes==0;
        history.Result("source","old-node","model-a","Success",true);tests["freshVerificationReplacesLegacyMarker"]=!history.Get("source","old-node","model-a").Legacy;
        int active=0,peak=0,count=0;object sync=new object();
        await NodeBatch.Run(Enumerable.Range(0,22).Select(x=>"node-"+x).ToList(),8,async(name,ct)=>{
            int current=Interlocked.Increment(ref active);lock(sync)peak=Math.Max(peak,current);
            try{await Task.Delay(20,ct);return "Success";}finally{Interlocked.Decrement(ref active);}
        },(n,r)=>Interlocked.Increment(ref count),NodeBatch.StopFor,CancellationToken.None);
        tests["customConcurrencyAboveThreeWorks"]=peak==8;tests["concurrencyBounded"]=peak<=8&&active==0;tests["entireQueueDrained"]=count==22;
        count=0;await NodeBatch.Run(new[]{"first","second","third"},1,(n,ct)=>Task.FromResult("Quota"),(n,r)=>count++,NodeBatch.StopFor,CancellationToken.None);
        tests["quotaStopsRemainingQueue"]=count==1;tests["accountFailuresAreFatal"]=NodeBatch.StopFor("Login")&&NodeBatch.StopFor("Eligibility")&&NodeBatch.StopFor("Model");tests["nodeFailuresContinueQueue"]=!NodeBatch.StopFor("Region")&&!NodeBatch.StopFor("Network")&&!NodeBatch.StopFor("Timeout");
        using(var stop=new CancellationTokenSource(20)){bool canceled=false;try{await NodeBatch.Run(new[]{"slow"},1,async(n,ct)=>{await Task.Delay(1000,ct);return "Success";},(n,r)=>{},null,stop.Token);}catch(OperationCanceledException){canceled=true;}tests["userCancelDrainsWorkers"]=canceled;}
        int released=0;var race=await NodeRace.Run(Enumerable.Range(0,14).Select(x=>"race-"+x).ToArray(),12,async(n,ct)=>{await Task.Delay(5,ct);return new NodeOutcome{Node=n,Category="Success",Verified=true,ReleaseHook=()=>Interlocked.Increment(ref released)};},null,CancellationToken.None);race.Winner.Dispose();await race.Cleanup;
        tests["startupSupportsTwelveWayRace"]=race.Winner!=null&&released>=1;
        File.WriteAllText(Path.Combine(Util.ReportRoot,"dashboard-test.json"),Util.Json.Serialize(tests));return tests.Values.All(x=>x)?0:1;
    }
    public static async Task<int> Integration(){
        var tests=new Dictionary<string,bool>();
        using(var core=await NodeProbe.Create(Util.LoadSettings(),CancellationToken.None)){
            var nodes=await core.Nodes(CancellationToken.None);string before=await core.Selected(CancellationToken.None);int checkedCount=0;
            await NodeBatch.Run(nodes,8,async(name,ct)=>{try{return (int?)await core.Delay(name,500,ct);}catch(System.Net.Http.HttpRequestException){return (int?)null;}},(n,r)=>Interlocked.Increment(ref checkedCount),null,CancellationToken.None);
            tests["delayTestsDoNotChangeSelector"]=before==await core.Selected(CancellationToken.None);tests["allSyntheticNodesChecked"]=checkedCount==nodes.Count;
            using(var canceled=new CancellationTokenSource()){canceled.Cancel();bool stopped=false;try{await core.Delay(nodes[0],500,canceled.Token);}catch(OperationCanceledException){stopped=true;}tests["delayApiSupportsCancel"]=stopped;}
        }
        File.WriteAllText(Path.Combine(Util.ReportRoot,"dashboard-integration-test.json"),Util.Json.Serialize(tests));return tests.Values.All(x=>x)?0:1;
    }
    public static int Ui(){
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Dictionary<string,bool> result=null;
        using(var form=new MainForm(true)){
            form.Shown+=(a,b)=>form.BeginInvoke(new Action(()=>{try{result=form.ExerciseDashboard();}catch{result=new Dictionary<string,bool>{{"dashboardUiCompleted",false}};}Application.Exit();}));Application.Run(form);
        }
        File.WriteAllText(Path.Combine(Util.ReportRoot,"dashboard-ui-test.json"),Util.Json.Serialize(result));return result!=null&&result.Values.All(x=>x)?0:1;
    }
    public static async Task<int> Network(){
        int passed=0,failed=0,total=0;bool unchanged=false;
        using(var core=await NodeProbe.Create(Util.LoadSettings(),CancellationToken.None)){
            var nodes=await core.Nodes(CancellationToken.None);total=nodes.Count;string before=await core.Selected(CancellationToken.None);
            await NodeBatch.Run(nodes,16,async(name,ct)=>{try{await core.Delay(name,5000,ct);return true;}catch(System.Net.Http.HttpRequestException){return false;}catch(OperationCanceledException){ct.ThrowIfCancellationRequested();return false;}},(name,result)=>{if(result)Interlocked.Increment(ref passed);else Interlocked.Increment(ref failed);},null,CancellationToken.None);
            unchanged=before==await core.Selected(CancellationToken.None);
        }
        File.WriteAllText(Path.Combine(Util.ReportRoot,"dashboard-network-report.json"),Util.Json.Serialize(new {nodes=total,googleDelayPassed=passed,googleDelayFailed=failed,selectorUnchanged=unchanged,modelRequests=0,modelVerified=false}));return total>0&&unchanged?0:1;
    }
}
}
