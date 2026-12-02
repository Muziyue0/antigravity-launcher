using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed partial class MainForm {
    void AddSettingsActions(FlowLayoutPanel options){
        var row=new FlowLayoutPanel{Width=780,Height=50,WrapContents=false};
        var paths=new ModernButton{Text="重新配置程序路径",Width=180,Height=38,Enabled=!preview};
        var report=new ModernButton{Text="导出脱敏诊断",Width=160,Height=38,Left=190,Enabled=!preview};row.Controls.Add(paths);row.Controls.Add(report);options.Controls.Add(row);
        var logs=new ModernButton{Text="打开日志文件夹",Width=150,Height=38,Enabled=!preview};var folder=new ModernButton{Text="打开版本文件夹",Width=150,Height=38,Enabled=!preview};row.Controls.Add(logs);row.Controls.Add(folder);
        logs.Click+=(a,b)=>Process.Start("explorer.exe",Util.Quote(Util.LogsRoot));folder.Click+=(a,b)=>Process.Start("explorer.exe",Util.Quote(Util.AppRoot));
        paths.Click+=async(a,b)=>{if(busy||dashboardBusy){Write("请保存并正常退出客户端，等检测结束后再配置路径。");return;}try{if(Bootstrap.EnsureConfigured(true)){if(AgentRuntime.IsFrontend)await SendFrontend("reload");else{var saved=Util.LoadSettings();settings.AppPath=saved.AppPath;settings.CorePath=saved.CorePath;settings.ClashConfigPath=saved.ClashConfigPath;}Write("路径已保存，下次启动使用新配置。");}}catch{Write("路径配置未完成，未修改当前代理连接。");}};
        report.Click+=async(a,b)=>{using(var dialog=new SaveFileDialog{Filter="诊断报告|*.json",FileName="antigravity-diagnostic.json"})if(dialog.ShowDialog(this)==DialogResult.OK)try{var values=AgentRuntime.IsFrontend?(await AgentRuntime.Send(new AgentCommand{Kind="diagnostics"})).Diagnostic:Diagnostics.Snapshot();File.WriteAllText(dialog.FileName,Util.Json.Serialize(values));Write("已导出固定字段脱敏诊断，不包含节点、路径、账号或 Token。");}catch{Write("诊断报告未能保存。");}};
    }
}
}
