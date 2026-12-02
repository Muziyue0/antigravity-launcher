using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Windows.Forms;
namespace AgyLauncher {
public static class Diagnostics {
    static long requests,input,output,thinking;static readonly object sync=new object();static string category="None";
    static readonly HashSet<string> categories=new HashSet<string>{"Success","Region","Login","Quota","Eligibility","Model","Network","Timeout","Canceled","LocalPermission","RoutingEvidenceMissing","Unknown"};
    public static void Request(){Interlocked.Increment(ref requests);}
    public static void Category(string value){lock(sync)category=categories.Contains(value??"")?value:"Unknown";}
    static long Number(Dictionary<string,object> map,string key){object raw;long value;return map!=null&&map.TryGetValue(key,out raw)&&Int64.TryParse(Convert.ToString(raw),out value)&&value>=0&&value<=1000000000?value:0;}
    public static void Usage(string json){
        try{var obj=Util.Map(Util.Json.DeserializeObject(json));object raw;if(obj==null||!obj.TryGetValue("usage",out raw))return;var usage=Util.Map(raw);
            Interlocked.Add(ref input,Number(usage,"input_tokens"));Interlocked.Add(ref output,Number(usage,"output_tokens"));Interlocked.Add(ref thinking,Number(usage,"thinking_tokens"));
        }catch{}
    }
    public static Dictionary<string,object> Snapshot(){
        string last;lock(sync)last=category;
        return new Dictionary<string,object>{{"schema",1},{"launcherVersion",Bootstrap.Version},{"is64BitProcess",Environment.Is64BitProcess},{"lastCategory",last},{"modelRequestsStarted",Interlocked.Read(ref requests)},
            {"reportedInputTokens",Interlocked.Read(ref input)},{"reportedOutputTokens",Interlocked.Read(ref output)},{"reportedThinkingTokens",Interlocked.Read(ref thinking)},
            {"usageScope","current-launcher-process; CLI-reported values only; missing/failed/canceled requests may have unreported usage; not billing totals"}};
    }
}
}
