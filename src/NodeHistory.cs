using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
namespace AgyLauncher {
public sealed class NodeRecord {
    public string Source,Node,Model,Category,CheckedAt,SuccessAt,DesktopAt,LatencyAt;
    public int Successes;public int? LatencyMs;public bool Legacy;
}
public sealed class NodeHistory {
    readonly object sync=new object(),disk=new object();readonly string path;List<NodeRecord> records;Dictionary<string,NodeRecord> index=new Dictionary<string,NodeRecord>();long revision,saved;int scheduled;
    public long Revision {get{lock(sync)return revision;}}
    public bool PersistenceHealthy=true;
    static string Key(string source,string node,string model){return (source??"")+"\n"+(node??"")+"\n"+(model??"");}
    static NodeRecord Copy(NodeRecord r){return new NodeRecord{Source=r.Source,Node=r.Node,Model=r.Model,Category=r.Category,CheckedAt=r.CheckedAt,SuccessAt=r.SuccessAt,DesktopAt=r.DesktopAt,LatencyAt=r.LatencyAt,Successes=r.Successes,LatencyMs=r.LatencyMs,Legacy=r.Legacy};}
    void Reindex(){index.Clear();foreach(var r in records)index[Key(r.Source,r.Node,r.Model)]=r;}
    public NodeHistory(string file){path=file;try{records=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<List<NodeRecord>>(File.ReadAllText(file))??new List<NodeRecord>();}catch{records=new List<NodeRecord>();}Reindex();}
    public static string SourceKey(string config){string nodes=Util.Blocks(File.ReadAllText(config)).Replace("\r\n","\n").Trim();using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(nodes))).Replace("-","");}
    NodeRecord Find(string source,string node,string model){NodeRecord r;string key=Key(source,node,model);if(!index.TryGetValue(key,out r)){r=new NodeRecord{Source=source,Node=node,Model=model??"",Category="Untested"};index[key]=r;records.Add(r);}return r;}
    void Save(){revision++;if(scheduled==0){scheduled=1;Task.Run(async()=>{while(true){await Task.Delay(180).ConfigureAwait(false);Flush();lock(sync){if(saved==revision){scheduled=0;return;}}}});}}
    public void Flush(){lock(disk){List<NodeRecord> snapshot;long target;lock(sync){target=revision;if(saved==target)return;snapshot=records.OrderByDescending(x=>x.SuccessAt??x.CheckedAt??x.LatencyAt).Take(5000).Select(Copy).ToList();}
        try{Util.PrivateDirectory(Path.GetDirectoryName(path));string temp=path+".tmp";File.WriteAllText(temp,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(snapshot),new UTF8Encoding(false));if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);lock(sync){saved=target;PersistenceHealthy=true;}}catch{lock(sync){saved=target;PersistenceHealthy=false;}}
        // New updates during a disk write must get their own flush, without holding the memory lock.

    }}
    public List<NodeRecord> Snapshot(){lock(sync)return records.OrderByDescending(x=>x.SuccessAt??x.CheckedAt??x.LatencyAt).Take(5000).Select(Copy).ToList();}
    public void ReplaceSnapshot(List<NodeRecord> rows){lock(sync){records=(rows??new List<NodeRecord>()).Select(Copy).ToList();Reindex();revision++;}}
    public NodeRecord Get(string source,string node,string model){lock(sync){NodeRecord r;return index.TryGetValue(Key(source,node,model),out r)?Copy(r):null;}}
    public void Result(string source,string node,string model,string category,bool verified){lock(sync){var r=Find(source,node,model);r.CheckedAt=DateTime.UtcNow.ToString("o");r.Category=category=="Success"&&!verified?"RoutingEvidenceMissing":category;if(category=="Success"&&verified){r.SuccessAt=r.CheckedAt;r.Successes++;r.Legacy=false;}Save();}}
    public void ImportLegacy(string source,string name,string model,string successAt){lock(sync){DateTime time;if(String.IsNullOrEmpty(name)||!DateTime.TryParse(successAt,out time)||index.ContainsKey(Key(source,name,model)))return;var r=Find(source,name,model);r.Legacy=true;r.Category="Legacy";r.SuccessAt=time.ToUniversalTime().ToString("o");Save();}}
    public void Delay(string source,string node,int? milliseconds){lock(sync){var r=Find(source,node,"");r.LatencyMs=milliseconds;r.LatencyAt=DateTime.UtcNow.ToString("o");Save();}}
    public void Desktop(string source,string node,string model){lock(sync){Find(source,node,model).DesktopAt=DateTime.UtcNow.ToString("o");Save();}}
    public List<string> Order(string source,IEnumerable<string> nodes,string model){lock(sync)return nodes.Distinct().OrderByDescending(n=>{NodeRecord r;return index.TryGetValue(Key(source,n,model),out r)?r.SuccessAt??"":"";},StringComparer.Ordinal).ToList();}
}
public static class NodeBatch {
    public static bool StopFor(string category){return category!="Success"&&category!="Region"&&category!="Network"&&category!="Timeout"&&category!="Canceled";}
    // Fixed number of workers. Never create a task (or a proxy instance) for every node at once.
    public static async Task Run<T>(IList<string> nodes,int degree,Func<string,CancellationToken,Task<T>> check,Action<string,T> completed,Func<T,bool> fatal,CancellationToken ct){
        if(degree<1||degree>32)throw new ArgumentOutOfRangeException("degree");int next=-1;
        using(var group=CancellationTokenSource.CreateLinkedTokenSource(ct)){
            var workers=Enumerable.Range(0,Math.Min(degree,nodes.Count)).Select(i=>Task.Run(async()=>{
                while(!group.IsCancellationRequested){int index=Interlocked.Increment(ref next);if(index>=nodes.Count)return;
                    try{var result=await check(nodes[index],group.Token).ConfigureAwait(false);if(group.IsCancellationRequested)return;completed(nodes[index],result);if(fatal!=null&&fatal(result)){group.Cancel();return;}}
                    catch(OperationCanceledException){if(!group.IsCancellationRequested)throw;return;}
                    catch{group.Cancel();throw;}
                }
            })).ToArray();await Task.WhenAll(workers);ct.ThrowIfCancellationRequested();
        }
    }
}
public sealed partial class ProxySession {
    public async Task<int> Delay(string node,int timeoutMilliseconds,CancellationToken ct){
        string path="/proxies/"+Uri.EscapeDataString(node)+"/delay?url="+Uri.EscapeDataString("https://www.google.com/generate_204")+"&timeout="+timeoutMilliseconds+"&expected=204";
        // A separate client allows longer delay probes without changing the shared controller timeout.
        using(var http=new System.Net.Http.HttpClient(new System.Net.Http.HttpClientHandler{UseProxy=false}){Timeout=TimeSpan.FromMilliseconds(timeoutMilliseconds+2000)}){
            http.DefaultRequestHeaders.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",Secret);
            using(var response=await http.GetAsync(Controller+path,ct)){response.EnsureSuccessStatusCode();
                var data=Util.Map(Util.Json.DeserializeObject(await response.Content.ReadAsStringAsync()));int delay;
                if(!Int32.TryParse(Util.Str(data,"delay"),out delay)||delay<0)throw new InvalidOperationException("测速响应无效。");return delay;
            }
        }
    }
}
}
