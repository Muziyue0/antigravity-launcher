using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace AgyLauncher {
public static class UpgradeChecks {
    public static int Run(){var tests=new Dictionary<string,bool>();
        tests["legacyHiddenPanelEligible"]=UpgradeGuard.CanClean("Antigravity启动器",2,"\"C:\\Program Files\\Launcher.exe\" --show",false);
        tests["realDesktopNeverEligible"]=!UpgradeGuard.CanClean("Antigravity",2,"Antigravity.exe --show",false);
        tests["backgroundNeverEligible"]=!UpgradeGuard.CanClean("Antigravity启动器",2,"launcher.exe --agent --show",false);
        tests["visiblePanelProtected"]=!UpgradeGuard.CanClean("Antigravity启动器",2,"launcher.exe --show",true);
        tests["configurationWizardProtected"]=!UpgradeGuard.CanClean("Antigravity启动器",2,"launcher.exe --show --configure",false);
        tests["unknownCommandProtected"]=!UpgradeGuard.CanClean("Antigravity启动器",2,null,false);
        tests["legacyMonolithProtected"]=!UpgradeGuard.CanClean("Antigravity启动器",1,"launcher.exe --show",false);
        tests["quotedExecutableDoesNotImplyPanel"]=!UpgradeGuard.IsPanelCommand("\"C:\\folder --show\\launcher.exe\" --launch");
        int closed=0;var panel=new UpgradeGuard.Candidate{Pid=11,Name="Antigravity启动器",Major=2,Command="launcher.exe --show",Stop=()=>closed++};
        UpgradeGuard.CleanConfirmedPanels(new[]{panel},null);tests["confirmedPanelCleanupRunsOnce"]=closed==1;
        closed=0;bool refused=false;try{UpgradeGuard.CleanConfirmedPanels(new[]{panel,new UpgradeGuard.Candidate{Pid=12,Name="Antigravity",Major=2,Command="Antigravity.exe --show",Stop=()=>closed++}},null);}catch(InvalidOperationException){refused=true;}tests["mixedOrUnknownRolesCauseNoTermination"]=refused&&closed==0;
        tests["guardUsesSameBackgroundIdentity"]=UpgradeGuard.Identity(Util.StoreRoot)==AgentRuntime.Identity;
        using(var held=UpgradeGuard.Enter(Util.StoreRoot)){tests["upgradeLeaseAcquiredWhenBackgroundAbsent"]=held!=null;}
        File.WriteAllText(Path.Combine(Util.ReportRoot,"upgrade-test.json"),Util.Json.Serialize(tests));return tests.Values.All(x=>x)?0:1;
    }
}
}
