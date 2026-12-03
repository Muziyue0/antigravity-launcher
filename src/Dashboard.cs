using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed class DashboardResult {public string Node,Category,Activity;public bool Verified;public int? Delay;public bool IsDelay;}
public sealed partial class MainForm {
    readonly DataGridView nodeGrid=new ModernGridView();readonly TextBox nodeSearch=new TextBox();readonly CheckBox historyOnly=new ModernToggle();
    readonly ModernSlider latencyChoice=new ModernSlider(),candidateChoice=new ModernSlider();
    readonly Button refreshNodes=new ModernButton(),delayAll=new ModernButton(),verifySelected=new ModernButton(),verifyAll=new ModernButton(),launchSelected=new ModernButton(),stopBatch=new ModernButton();
    readonly Label totalCard=new Label(),successCard=new Label(),batchCard=new Label();
    NodeHistory history;List<string> dashboardNodes=new List<string>();string dashboardSource="",launchNode,activeHistorySource="",legacyModel="";
    CancellationTokenSource dashboardStop;Task dashboardTask=Task.FromResult(0);bool dashboardBusy;
    readonly HashSet<string> checkedNodes=new HashSet<string>();
    readonly Dictionary<string,string> nodeActivity=new Dictionary<string,string>();
    static Color Ink {get{return ModernTheme.Ink;}}static Color Blue {get{return ModernTheme.Accent;}}static Color Canvas {get{return ModernTheme.Canvas;}}
    static void Decorate(Button b,bool primary){var themed=b as ModernButton;if(themed!=null)themed.Primary=primary;b.FlatStyle=FlatStyle.Flat;b.FlatAppearance.BorderSize=primary?0:1;b.FlatAppearance.BorderColor=Color.FromArgb(218,225,236);b.BackColor=primary?Blue:Color.White;b.ForeColor=primary?Color.White:Ink;b.Height=38;b.Margin=new Padding(0,4,8,4);b.Cursor=Cursors.Hand;}
    static FlowLayoutPanel Flow(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Padding=new Padding(0,4,0,0),AutoScroll=true,BackColor=Canvas,Margin=Padding.Empty};}
    static Label Caption(string text){return new Label{Text=text,AutoSize=true,Margin=new Padding(4,10,7,0),ForeColor=Ink};}
    Panel Card(string title,Label value){var p=new ModernSurface{Dock=DockStyle.Fill,BackColor=Color.White,Margin=new Padding(0,5,12,10),Padding=new Padding(20,13,16,10)};var label=new Label{Text=title,ForeColor=Color.FromArgb(105,119,141),Dock=DockStyle.Top,Height=23};value.Dock=DockStyle.Fill;value.Font=new Font(Font.FontFamily,18,FontStyle.Bold);value.ForeColor=Ink;value.AutoEllipsis=true;p.Controls.Add(value);p.Controls.Add(label);return p;}
    static string TimeLabel(string text){DateTime d;return DateTime.TryParse(text,out d)?d.ToLocalTime().ToString("MM-dd HH:mm"):"—";}
    static object DateValue(string text){DateTime d;return DateTime.TryParse(text,out d)?(object)d.ToLocalTime():null;}
    string ModelLabel {get{return String.IsNullOrWhiteSpace(model.Text)?"CLI 默认":model.Text.Trim();}}
    void DashboardNodes(List<string> nodes,string source){dashboardNodes=nodes;checkedNodes.RemoveWhere(n=>!nodes.Contains(n));dashboardSource=source;
        if(!preview&&nodes.Contains(state.LastCliNode)){try{history.ImportLegacy(source,state.LastCliNode,legacyModel,state.LastCliAt);}catch{Write("旧版历史未导入；不会影响新检测。");}}
        RefreshNodeGrid();}
    void RefreshNodeGrid(){if(!preview){gridDirty=true;return;}RenderNodeGrid();}
    void RenderNodeGrid(){
        if(history==null||nodeGrid.Columns.Count==0)return;
        var selected=new HashSet<string>(nodeGrid.SelectedRows.Cast<DataGridViewRow>().Select(r=>r.Tag as string));var sort=nodeGrid.SortedColumn;var direction=nodeGrid.SortOrder;int successes=0;string requestedModel=model.Text.Trim();
        var ordered=history.Order(dashboardSource,dashboardNodes,requestedModel);var visibleNames=ordered.Where(name=>{var r=history.Get(dashboardSource,name,requestedModel);return (!historyOnly.Checked||(r!=null&&!String.IsNullOrEmpty(r.SuccessAt)))&&name.IndexOf(nodeSearch.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;}).ToList();
        bool rebuild=nodeGrid.Rows.Count!=visibleNames.Count||!nodeGrid.Rows.Cast<DataGridViewRow>().Select(r=>r.Tag as string).OrderBy(n=>n).SequenceEqual(visibleNames.OrderBy(n=>n));
        if(rebuild)nodeGrid.Rows.Clear();var existing=nodeGrid.Rows.Cast<DataGridViewRow>().ToDictionary(r=>r.Tag as string);nodeGrid.SuspendLayout();
        foreach(string name in ordered){
            var r=history.Get(dashboardSource,name,requestedModel);var latency=history.Get(dashboardSource,name,"");bool success=r!=null&&!String.IsNullOrEmpty(r.SuccessAt);if(success)successes++;
            if(historyOnly.Checked&&!success)continue;if(name.IndexOf(nodeSearch.Text.Trim(),StringComparison.OrdinalIgnoreCase)<0)continue;
            string activity;string result=nodeActivity.TryGetValue(name,out activity)?activity:r==null||r.Category=="Untested"?"尚未验证":r.Category=="Legacy"?"旧版历史 · 待复验":r.Category=="Success"?"CLI 已验证":ResultLabel(r.Category);
            object[] values={checkedNodes.Contains(name),name,latency==null?null:(object)latency.LatencyMs,result,ModelLabel,r==null?null:DateValue(r.SuccessAt),r==null?null:DateValue(r.CheckedAt)};DataGridViewRow row;
            if(!existing.TryGetValue(name,out row)){int index=nodeGrid.Rows.Add(values);row=nodeGrid.Rows[index];row.Tag=name;}else for(int c=0;c<values.Length;c++)if(!Object.Equals(row.Cells[c].Value,values[c]))row.Cells[c].Value=values[c];
            if(latency!=null&&!String.IsNullOrEmpty(latency.LatencyAt)&&!latency.LatencyMs.HasValue)row.Cells["Delay"].Style.NullValue="失败 / 超时";
            row.Cells["SuccessAt"].ToolTipText="历史时间不代表当前可用。历史验证："+(r==null?"—":TimeLabel(r.DesktopAt));
            row.Cells["Result"].Style.ForeColor=r!=null&&r.Category=="Success"?Color.FromArgb(20,139,98):r==null?Color.FromArgb(125,139,158):Color.FromArgb(190,99,36);
            row.Cells["Delay"].ToolTipText=latency==null||String.IsNullOrEmpty(latency.LatencyAt)?"Google HTTPS 往返延迟（毫秒），不是模型请求延迟。":("最近测速："+TimeLabel(latency.LatencyAt)+"；未测速或失败不等于地区限制。");
        }
        if(sort!=null&&direction!=SortOrder.None)nodeGrid.Sort(sort,direction==SortOrder.Descending?System.ComponentModel.ListSortDirection.Descending:System.ComponentModel.ListSortDirection.Ascending);
        if(rebuild){nodeGrid.ClearSelection();foreach(DataGridViewRow row in nodeGrid.Rows)if(selected.Contains(row.Tag as string))row.Selected=true;}nodeGrid.ResumeLayout();
        totalCard.Text=dashboardNodes.Count+" 个";successCard.Text=successes+" 个";RefreshHistoryViews();UpdatePageState();
    }
    Settings SnapshotSettings(){var copy=Util.Json.Deserialize<Settings>(Util.Json.Serialize(settings));copy.Model=model.Text.Trim();WaitPolicy.Configure(copy);return copy;}
    void RememberNode(string source,string name,string requestedModel,string category,bool verified){
        if(String.IsNullOrEmpty(source)||String.IsNullOrEmpty(name))return;
        try{history.Result(source,name,requestedModel,category,verified);RefreshNodeGrid();}catch{Write("本地节点历史未能保存；不把记录失败当成节点失败。");}
    }
    List<string> SelectedNodeNames(){return checkedNodes.Count>0?checkedNodes.Where(dashboardNodes.Contains).ToList():nodeGrid.SelectedRows.Cast<DataGridViewRow>().Select(r=>r.Tag as string).Where(n=>n!=null).ToList();}
    async Task StartSelectedNode(){
        if(preview||dashboardBusy)return;if(busy){Write("客户端运行或检测中。请先保存并正常退出客户端；不会强杀或直接换节点。");return;}
        var selected=SelectedNodeNames();if(selected.Count!=1){Write("请只选择一个节点，双击或点“仅用所选启动”。");return;}
        launchNode=selected[0];await StartRun();
    }
    Task DashboardBegin(bool delay,bool verify,bool all){
        if(AgentRuntime.IsFrontend)return FrontendBatch(delay,verify,all);
        if(preview||dashboardBusy||recovering)return Task.FromResult(0);
        if(busy&&!desktop){Write("启动检测进行中，请等待或取消后再批量测试。");return Task.FromResult(0);}
        var selected=SelectedNodeNames();
        if(verify&&!all&&selected.Count==0){Write("请先选择需要验证的节点；Ctrl / Shift 可以多选。");return Task.FromResult(0);}
        dashboardBusy=true;dashboardStop=new CancellationTokenSource();DashboardButtons(false);dashboardTask=DashboardWork(delay,verify,all,selected,dashboardStop.Token);return dashboardTask;
    }
    void DashboardButtons(bool available){foreach(var b in new[]{refreshNodes,delayAll,verifySelected,verifyAll,launchSelected})b.Enabled=available&&!preview;launchSelected.Enabled=available&&!busy&&!preview;stopBatch.Enabled=dashboardBusy;parallelChoice.Enabled=available&&(!busy||desktop)&&!preview;latencyChoice.Enabled=available&&!preview;candidateChoice.Enabled=available&&(!busy||desktop)&&!preview;model.Enabled=available&&(!busy||desktop)&&!preview;}
    async Task DashboardWork(bool delay,bool verify,bool all,List<string> chosen,CancellationToken ct){
        ProxySession probe=null;int completed=0,passed=0;string fatal="";bool approved=false;
        Func<Task> work=async()=>{
            var snapshot=SnapshotSettings();int modelDegree=(int)parallelChoice.Value,delayDegree=(int)latencyChoice.Value;
            var discovered=await Task.Run(async()=>{var instance=await NodeProbe.Create(snapshot,ct);return instance;});probe=discovered;
            snapshot.ClashConfigPath=Path.Combine(probe.Dir,"config.yaml");string source=NodeHistory.SourceKey(snapshot.ClashConfigPath);
            var nodes=await probe.Nodes(ct);DashboardNodes(nodes,source);chosen=(all||delay||!verify)?nodes:chosen.Where(nodes.Contains).ToList();
            if(!delay&&!verify){Write("节点列表已刷新；当前配置 "+nodes.Count+" 个节点。未发送模型请求。");return;}
            if(verify){
                if(!AgentRuntime.IsHost&&ThemedDialog.Show(this,"将验证 "+chosen.Count+" 个节点，模型："+ModelLabel+"，并发 "+modelDegree+"。每个节点可能发送一次真实模型请求，会消耗额度；取消也可能有已发送请求。\n\n遇到登录、资格、额度或未知错误会停止剩余队列。成功只记录历史，不切换客户端。是否开始？","批量真实模型验证",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
                await Task.Run(()=>Util.VerifyCli());approved=true;
            }
            foreach(string name in chosen)nodeActivity[name]="排队中";RefreshNodeGrid();batchCard.Text="0 / "+chosen.Count;
            IProgress<DashboardResult> progress=new Progress<DashboardResult>(r=>{if(IsDisposed)return;if(r.Activity!=null)nodeActivity[r.Node]=r.Activity;else{nodeActivity.Remove(r.Node);completed++;batchCard.Text=completed+" / "+chosen.Count;}RefreshNodeGrid();});
            var metrics=new ProbeMetrics();
            await NodeBatch.Run(chosen,delay?delayDegree:modelDegree,async(name,stop)=>{
                progress.Report(new DashboardResult{Node=name,Activity=delay?"测速中":"模型验证中"});
                if(delay){int? ms=null;try{ms=await probe.Delay(name,5000,stop);}catch(OperationCanceledException){stop.ThrowIfCancellationRequested();}catch(System.Net.Http.HttpRequestException){}catch(InvalidOperationException){}
                    stop.ThrowIfCancellationRequested();history.Delay(source,name,ms);return new DashboardResult{Node=name,IsDelay=true,Delay=ms};}
                using(var outcome=await NodeProbe.Check(snapshot,name,null,metrics,stop)){
                    if(outcome.Category!="Canceled")history.Result(source,name,snapshot.Model,outcome.Category,outcome.Success);
                    return new DashboardResult{Node=name,Category=outcome.Category,Verified=outcome.Success};
                }
            },(name,result)=>{if(result.IsDelay?result.Delay.HasValue:result.Verified)Interlocked.Increment(ref passed);if(!result.IsDelay&&NodeBatch.StopFor(result.Category))Interlocked.CompareExchange(ref fatal,result.Category,"");progress.Report(result);},r=>!r.IsDelay&&NodeBatch.StopFor(r.Category),ct);
            Write(delay?"延迟测试完成："+passed+" / "+chosen.Count+" 通过；这不代表模型可用。":fatal!=""?Util.Explain(fatal):"模型批测完成："+passed+" / "+chosen.Count+" 通过，结果已保存；没有切换客户端。");
        };try{await work();}
        catch(OperationCanceledException){Write(approved?"批量验证已取消，已完成的结果已保留；已发送的模型请求仍可能消耗额度。":"批量操作已取消，已完成的延迟结果已保留。");}
        catch(InvalidOperationException e){Write(e.Message);}
        catch{Write("节点面板操作失败，未显示配置或原始响应。请检查代理内核、配置与本地权限。");}
        // C# 5: cleanup is after catch, not an awaited finally.
        if(probe!=null)await Task.Run(()=>probe.Dispose());nodeActivity.Clear();RefreshNodeGrid();dashboardBusy=false;DashboardButtons(true);dashboardStop.Dispose();dashboardStop=null;
        if(exitRequested&&!busy&&!IsDisposed)BeginInvoke(new Action(()=>Close()));
    }
    public Dictionary<string,bool> ExerciseDashboard(){
        var tests=new Dictionary<string,bool>();if(!preview)throw new InvalidOperationException();model.Text="";
        history.Delay("ui-demo","Demo Tokyo",42);history.Result("ui-demo","Demo Tokyo","","Success",true);history.Result("ui-demo","Demo Singapore","","Region",false);
        DashboardNodes(new List<string>{"Demo Tokyo","Demo Singapore"},"ui-demo");modernTabs.SelectPage(1);
        tests["nodeRowsVisible"]=nodeGrid.Rows.Count==2;tests["modelConcurrencyConfigurableToTwelve"]=parallelChoice.Maximum==12;tests["latencyConcurrencyConfigurableToThirtyTwo"]=latencyChoice.Maximum==32;
        tests["modelAndLatencySeparated"]=nodeGrid.Columns.Contains("Delay")&&nodeGrid.Columns.Contains("Result");tests["previewCannotSendModelRequests"]=!verifyAll.Enabled&&!delayAll.Enabled;
        nodeSearch.Text="Tokyo";tests["nodeSearchFiltersRows"]=nodeGrid.Rows.Count==1;nodeSearch.Text="";
        historyOnly.Checked=true;tests["failedNodesNotShownAsSuccessful"]=nodeGrid.Rows.Count==1;historyOnly.Checked=false;
        tests["dashboardHasFivePages"]=modernTabs.PageCount==5;modernTabs.SelectPage(3);tests["settingsPageNavigationWorks"]=!nodeGrid.Visible;modernTabs.SelectPage(1);tests["nodePageNavigationWorks"]=nodeGrid.Visible;
        tests["modernControlsReplaceNativeChrome"]=start is ModernButton&&parallelChoice is ModernSlider&&FormBorderStyle==FormBorderStyle.None;
        using(var number=new ModernNumber{Minimum=1,Maximum=12,Value=3}){
            number.Controls.OfType<TextBox>().Single().Text="8";tests["modernCounterAcceptsTyping"]=number.Value==8;
            number.Value=20;tests["modernCounterEnforcesMaximum"]=number.Value==12;number.Value=-1;tests["modernCounterEnforcesMinimum"]=number.Value==1;
        }
        tests["navigationIsOnLeft"]=modernTabs.SidebarWidth>=190;tests["concurrencyLivesInSettings"]=!parallelChoice.Visible;
        modernTabs.SelectPage(0);ApplyModernTheme(false);PreviewButtonStyles(this,true);
        using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"dashboard-preview.png"));}
        ToggleModernTheme();tests["darkModeEnabled"]=ModernTheme.Dark;tests["darkForegroundReadable"]=nodeGrid.DefaultCellStyle.ForeColor.GetBrightness()>.7;tests["darkBackgroundApplied"]=nodeGrid.BackgroundColor.GetBrightness()<.3;
        using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"dashboard-dark-preview.png"));}
        using(var dialog=new ThemedDialog("将验证所选节点，真实模型请求会消耗额度。\n\n可以取消本次操作，已有连接保持。","验证模型连接",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)){
            tests["confirmationUsesCustomFrame"]=dialog.FormBorderStyle==FormBorderStyle.None;DialogResult answer=DialogResult.None;
            dialog.Shown+=(a,b)=>dialog.BeginInvoke(new Action(()=>{using(var bitmap=new Bitmap(dialog.Width,dialog.Height)){dialog.DrawToBitmap(bitmap,dialog.ClientRectangle);bitmap.Save(Path.Combine(Util.ReportRoot,"dialog-dark-preview.png"));}answer=DialogResult.No;dialog.DialogResult=DialogResult.No;dialog.Close();}));
            tests["styledDialogPreservesCancel"]=dialog.ShowDialog(this)==DialogResult.No&&answer==DialogResult.No;
        }
        modernTabs.SelectPage(1);using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"nodes-dark-preview.png"));}
        modernTabs.SelectPage(3);using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"settings-dark-preview.png"));}
        tests["settingsControlsStayOnOwnPage"]=parallelChoice.Visible&&candidateChoice.Visible&&!nodeGrid.Visible&&!start.Visible;
        modernTabs.SelectPage(4);tests["logsHaveOwnPageAndScrollStyle"]=log.Visible&&log.ScrollBars==ScrollBars.None&&!start.Visible;
        modernTabs.SelectPage(2);tests["historyPageHasDedicatedTable"]=historyGrid.Visible&&!nodeGrid.Visible;
        ToggleModernTheme();tests["lightThemeRestored"]=!ModernTheme.Dark&&nodeGrid.BackgroundColor.GetBrightness()>.9;PreviewButtonStyles(this,false);
        modernTabs.SelectPage(1);Size=MinimumSize;PerformLayout();tests["usableAtMinimumSize"]=nodeGrid.Width>700&&nodeGrid.Height>180;
        return tests;
    }
}
}
