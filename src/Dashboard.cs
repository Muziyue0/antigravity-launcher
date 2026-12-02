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
    readonly DataGridView nodeGrid=new DataGridView();readonly TextBox nodeSearch=new TextBox();readonly CheckBox historyOnly=new ModernToggle();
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
    void SetupDashboard(){
        ModernTheme.Dark=state.DarkTheme;legacyModel=state.LastModel??"";history=new NodeHistory(Path.Combine(Util.Root,preview?"dashboard-ui-history.json":"node-history.json"));Controls.Clear();Size=new Size(1220,850);MinimumSize=new Size(1060,730);BackColor=Canvas;Font=new Font("Microsoft YaHei UI",9.5f);
        var root=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=6,Padding=new Padding(22,14,22,12),BackColor=Canvas};
        foreach(var style in new[]{new RowStyle(SizeType.Absolute,94),new RowStyle(SizeType.Absolute,104),new RowStyle(SizeType.Absolute,50),new RowStyle(SizeType.Percent,100),new RowStyle(SizeType.Absolute,52),new RowStyle(SizeType.Absolute,38)})root.RowStyles.Add(style);
        Controls.Add(root);
        var heading=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=2};heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));heading.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,190));heading.RowStyles.Add(new RowStyle(SizeType.Absolute,47));heading.RowStyles.Add(new RowStyle(SizeType.Absolute,36));
        var title=new Label{Text="网络工作台",Font=new Font(Font.FontFamily,21,FontStyle.Bold),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};heading.Controls.Add(title,0,0);
        var version=new Label{Text=preview?"界面演示 · 无真实检测":"v"+Bootstrap.Version+"  ·  Dashboard",ForeColor=Blue,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleRight};heading.Controls.Add(version,1,0);
        status.Dock=DockStyle.Fill;status.ForeColor=Color.FromArgb(100,115,138);status.AutoEllipsis=true;status.Margin=new Padding(2,2,6,2);heading.Controls.Add(status,0,1);heading.SetColumnSpan(status,2);root.Controls.Add(heading,0,0);
        var cards=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3};cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,27));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,27));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,46));cards.Controls.Add(Card("当前配置节点",totalCard),0,0);cards.Controls.Add(Card("当前模型 · 历史验证成功",successCard),1,0);cards.Controls.Add(Card("客户端正在使用",nodeInfo),2,0);root.Controls.Add(cards,0,1);totalCard.Text="尚未读取";successCard.Text="—";nodeInfo.Font=new Font(Font.FontFamily,11,FontStyle.Bold);
        var tools=Flow();refreshNodes.Text="刷新节点";refreshNodes.Width=102;delayAll.Text="全部测延迟";delayAll.Width=116;verifySelected.Text="验证所选模型";verifySelected.Width=130;verifyAll.Text="验证全部模型";verifyAll.Width=130;launchSelected.Text="仅用所选启动";launchSelected.Width=130;stopBatch.Text="停止批测";stopBatch.Width=100;stopBatch.Enabled=false;
        foreach(var b in new[]{refreshNodes,delayAll,verifySelected,verifyAll,launchSelected,stopBatch}){Decorate(b,false);tools.Controls.Add(b);}start.Text="自动检测并启动";start.Width=170;Decorate(start,true);tools.Controls.Add(start);root.Controls.Add(tools,0,2);
        modernTabs=new ModernTabs{Dock=DockStyle.Fill};var nodesTab=new ModernSurface{BackColor=Color.White};var settingsTab=new ModernSurface{BackColor=Color.White};var logsTab=new ModernSurface{BackColor=Color.White,Padding=new Padding(16)};modernTabs.AddPage("节点概览",nodesTab);modernTabs.AddPage("连接设置",settingsTab);modernTabs.AddPage("活动日志",logsTab);root.Controls.Add(modernTabs,0,3);EnableModernChrome();
        var nodesLayout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Padding=new Padding(10)};nodesLayout.RowStyles.Add(new RowStyle(SizeType.Absolute,48));nodesLayout.RowStyles.Add(new RowStyle(SizeType.Percent,100));nodesTab.Controls.Add(nodesLayout);
        var filters=Flow();filters.BackColor=Color.White;filters.Controls.Add(Caption("搜索"));nodeSearch.Width=190;nodeSearch.Margin=new Padding(0,6,12,0);var searchField=new ModernField(nodeSearch){Width=216,Height=36,Margin=new Padding(0,3,14,0)};filters.Controls.Add(searchField);historyOnly.Text="仅历史成功";historyOnly.AutoSize=true;historyOnly.Margin=new Padding(0,8,15,0);filters.Controls.Add(historyOnly);
        filters.Controls.Add(Caption("模型并发"));parallelChoice.Minimum=1;parallelChoice.Maximum=12;parallelChoice.Value=Math.Max(1,Math.Min(12,state.Parallelism));parallelChoice.Width=170;parallelChoice.Height=34;parallelChoice.Margin=new Padding(0,6,14,0);filters.Controls.Add(parallelChoice);
        filters.Controls.Add(Caption("测速并发"));latencyChoice.Minimum=1;latencyChoice.Maximum=32;latencyChoice.Value=Math.Max(1,Math.Min(32,state.LatencyParallelism));latencyChoice.Width=170;latencyChoice.Height=34;latencyChoice.Margin=new Padding(0,6,8,0);filters.Controls.Add(latencyChoice);nodesLayout.Controls.Add(filters,0,0);
        nodeGrid.Dock=DockStyle.Fill;nodeGrid.BackgroundColor=Color.White;nodeGrid.BorderStyle=BorderStyle.None;nodeGrid.RowHeadersVisible=false;nodeGrid.AllowUserToAddRows=false;nodeGrid.AllowUserToDeleteRows=false;nodeGrid.ReadOnly=true;nodeGrid.MultiSelect=true;nodeGrid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;nodeGrid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;nodeGrid.EnableHeadersVisualStyles=false;nodeGrid.ColumnHeadersHeight=44;nodeGrid.ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;nodeGrid.RowTemplate.Height=48;nodeGrid.CellBorderStyle=DataGridViewCellBorderStyle.None;nodeGrid.GridColor=Color.FromArgb(234,239,247);nodeGrid.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Canvas,ForeColor=Ink,Font=new Font(Font,FontStyle.Bold),Padding=new Padding(8,0,0,0)};nodeGrid.DefaultCellStyle=new DataGridViewCellStyle{ForeColor=Ink,SelectionBackColor=Color.FromArgb(237,235,255),SelectionForeColor=Ink,Padding=new Padding(8,0,0,0)};nodeGrid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(249,251,254);
        nodeGrid.Columns.Add(new DataGridViewCheckBoxColumn{Name="Pick",HeaderText="全选",Width=58,AutoSizeMode=DataGridViewAutoSizeColumnMode.None});
        nodeGrid.CellClick+=(a,b)=>{if(b.RowIndex>=0&&b.ColumnIndex==0){string name=nodeGrid.Rows[b.RowIndex].Tag as string;if(!checkedNodes.Add(name))checkedNodes.Remove(name);nodeGrid.Rows[b.RowIndex].Cells[0].Value=checkedNodes.Contains(name);}};
        nodeGrid.ColumnHeaderMouseClick+=(a,b)=>{if(b.ColumnIndex!=0)return;var visible=nodeGrid.Rows.Cast<DataGridViewRow>().ToList();bool clear=visible.All(r=>checkedNodes.Contains(r.Tag as string));foreach(var row in visible){string name=row.Tag as string;if(clear)checkedNodes.Remove(name);else checkedNodes.Add(name);row.Cells[0].Value=!clear;}};
        foreach(var c in new[]{new DataGridViewTextBoxColumn{Name="Node",HeaderText="节点",FillWeight=175},new DataGridViewTextBoxColumn{Name="Delay",HeaderText="Google 延迟",FillWeight=70,ValueType=typeof(int)},new DataGridViewTextBoxColumn{Name="Result",HeaderText="模型结果",FillWeight=110},new DataGridViewTextBoxColumn{Name="Model",HeaderText="验证模型",FillWeight=95},new DataGridViewTextBoxColumn{Name="SuccessAt",HeaderText="上次成功",FillWeight=105},new DataGridViewTextBoxColumn{Name="CheckedAt",HeaderText="最近检查",FillWeight=105}})nodeGrid.Columns.Add(c);
        nodeGrid.CellPainting+=PaintModernCell;nodeGrid.Columns["Delay"].DefaultCellStyle.NullValue="未测速";
        foreach(string column in new[]{"SuccessAt","CheckedAt"}){nodeGrid.Columns[column].ValueType=typeof(DateTime);nodeGrid.Columns[column].DefaultCellStyle.Format="MM-dd HH:mm";nodeGrid.Columns[column].DefaultCellStyle.NullValue="—";}
        nodesLayout.Controls.Add(nodeGrid,0,1);
        var options=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(18)};options.Controls.Add(Caption("CLI 模型标识（留空使用 CLI 默认；请与桌面模型一致）"));model.Width=750;model.Anchor=AnchorStyles.Top|AnchorStyles.Left;model.Margin=new Padding(0,8,0,16);options.Controls.Add(new ModernField(model){Width=750,Height=42,Margin=new Padding(0,8,0,16)});
        var candidates=Flow();candidates.Dock=DockStyle.None;candidates.Width=780;candidates.Height=52;candidates.Controls.Add(Caption("自动启动最多尝试"));candidateChoice.Minimum=1;candidateChoice.Maximum=500;candidateChoice.Value=Math.Max(1,Math.Min(500,state.LaunchLimit));candidateChoice.Width=260;candidateChoice.Height=36;candidates.Controls.Add(candidateChoice);candidates.Controls.Add(Caption("个节点；仅此节点启动不会尝试其他节点"));options.Controls.Add(candidates);
        var periodicRow=Flow();periodicRow.Dock=DockStyle.None;periodicRow.Width=780;periodicRow.Height=52;periodic.Width=340;periodic.Anchor=AnchorStyles.Top|AnchorStyles.Left;intervalChoice.Anchor=AnchorStyles.Top|AnchorStyles.Left;periodicRow.Controls.Add(periodic);periodicRow.Controls.Add(intervalChoice);options.Controls.Add(periodicRow);
        var account=Flow();account.Dock=DockStyle.None;account.Width=780;account.Height=58;login.Width=160;confirm.Width=220;Decorate(login,false);Decorate(confirm,false);account.Controls.Add(login);options.Controls.Add(account);
        AddPrismOption(options);AddSettingsActions(options);
        options.Controls.Add(new Label{Text="模型验证会消耗额度，并发越高，瞬时请求和内存使用越多。\n延迟正常、历史成功都不代表当前模型一定可用。\n此列表来自所选的生效配置；暂不解析 proxy-providers。",AutoSize=true,ForeColor=Color.FromArgb(105,119,141),Margin=new Padding(0,14,0,0)});settingsTab.Controls.Add(options);
        log.Dock=DockStyle.Fill;log.BorderStyle=BorderStyle.None;log.BackColor=Color.FromArgb(248,250,253);log.ForeColor=Ink;log.Font=new Font("Consolas",10);logsTab.Controls.Add(log);
        var footer=Flow();recoverLive.Width=285;resetRound.Margin=new Padding(14,10,10,0);resetRound.Anchor=AnchorStyles.Top|AnchorStyles.Left;cancel.Width=100;confirm.Width=200;Decorate(recoverLive,false);Decorate(cancel,false);footer.Controls.Add(recoverLive);footer.Controls.Add(cancel);footer.Controls.Add(resetRound);batchCard.AutoSize=true;batchCard.ForeColor=Blue;batchCard.Margin=new Padding(16,10,0,0);footer.Controls.Add(batchCard);root.Controls.Add(footer,0,4);
        var exit=new LinkLabel{Text="收起到托盘",AutoSize=true,LinkColor=Color.FromArgb(100,115,138),Margin=new Padding(0,4,0,0)};exit.LinkClicked+=(a,b)=>RequestExit();var bottom=Flow();bottom.AutoScroll=false;bottom.Controls.Add(exit);var hint=Caption("延迟 ≠ 模型可用  ·  历史成功仍需重新验证  ·  勾选节点 · 点击表头全选");hint.Margin=new Padding(14,4,0,0);bottom.Controls.Add(hint);root.Controls.Add(bottom,0,5);
        candidateChoice.ValueCommitted+=(a,b)=>{if(!preview){state.LaunchLimit=(int)candidateChoice.Value;SavePreferences();}};
        latencyChoice.ValueCommitted+=(a,b)=>{if(!preview){state.LatencyParallelism=(int)latencyChoice.Value;SavePreferences();}};
        nodeSearch.TextChanged+=(a,b)=>RefreshNodeGrid();historyOnly.CheckedChanged+=(a,b)=>RefreshNodeGrid();model.TextChanged+=(a,b)=>RefreshNodeGrid();
        parallelChoice.ValueCommitted+=(a,b)=>{if(!preview){state.Parallelism=(int)parallelChoice.Value;SavePreferences();}};
        refreshNodes.Click+=async(a,b)=>await DashboardBegin(false,false,false);delayAll.Click+=async(a,b)=>await DashboardBegin(true,false,false);verifySelected.Click+=async(a,b)=>await DashboardBegin(false,true,false);verifyAll.Click+=async(a,b)=>await DashboardBegin(false,true,true);stopBatch.Click+=(a,b)=>{if(dashboardStop!=null)dashboardStop.Cancel();};
        launchSelected.Click+=async(a,b)=>await StartSelectedNode();nodeGrid.CellDoubleClick+=async(a,b)=>{if(b.RowIndex>=0)await StartSelectedNode();};
        if(preview){foreach(var b in new[]{refreshNodes,delayAll,verifySelected,verifyAll,launchSelected})b.Enabled=false;}
        else if(!AgentRuntime.IsFrontend)Shown+=(a,b)=>BeginInvoke(new Action(async()=>{await Task.Delay(150);if(!busy&&!dashboardBusy)await DashboardBegin(false,false,false);}));
        ApplyModernTheme(state.DarkTheme);InitializeSmoothUi();if(AgentRuntime.IsFrontend)InitializeFrontend();
    }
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
        totalCard.Text=dashboardNodes.Count+" 个节点";successCard.Text=successes+" 个 · 当前模型";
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
                if(!AgentRuntime.IsHost&&MessageBox.Show(this,"将验证 "+chosen.Count+" 个节点，模型："+ModelLabel+"，并发 "+modelDegree+"。每个节点可能发送一次真实模型请求，会消耗额度；取消也可能有已发送请求。\n\n遇到登录、资格、额度或未知错误会停止剩余队列。成功只记录历史，不切换客户端。是否开始？","批量真实模型验证",MessageBoxButtons.YesNo,MessageBoxIcon.Warning)!=DialogResult.Yes)return;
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
        DashboardNodes(new List<string>{"Demo Tokyo","Demo Singapore"},"ui-demo");
        tests["nodeRowsVisible"]=nodeGrid.Rows.Count==2;tests["modelConcurrencyConfigurableToTwelve"]=parallelChoice.Maximum==12;tests["latencyConcurrencyConfigurableToThirtyTwo"]=latencyChoice.Maximum==32;
        tests["modelAndLatencySeparated"]=nodeGrid.Columns.Contains("Delay")&&nodeGrid.Columns.Contains("Result");tests["previewCannotSendModelRequests"]=!verifyAll.Enabled&&!delayAll.Enabled;
        nodeSearch.Text="Tokyo";tests["nodeSearchFiltersRows"]=nodeGrid.Rows.Count==1;nodeSearch.Text="";
        historyOnly.Checked=true;tests["failedNodesNotShownAsSuccessful"]=nodeGrid.Rows.Count==1;historyOnly.Checked=false;
        tests["dashboardHasThreePages"]=modernTabs.PageCount==3;modernTabs.SelectPage(1);tests["settingsPageNavigationWorks"]=!nodeGrid.Visible;modernTabs.SelectPage(0);tests["nodePageNavigationWorks"]=nodeGrid.Visible;
        tests["modernControlsReplaceNativeChrome"]=start is ModernButton&&parallelChoice is ModernSlider&&FormBorderStyle==FormBorderStyle.None;
        using(var number=new ModernNumber{Minimum=1,Maximum=12,Value=3}){
            number.Controls.OfType<TextBox>().Single().Text="8";tests["modernCounterAcceptsTyping"]=number.Value==8;
            number.Value=20;tests["modernCounterEnforcesMaximum"]=number.Value==12;number.Value=-1;tests["modernCounterEnforcesMinimum"]=number.Value==1;
        }
        ApplyModernTheme(false);PreviewButtonStyles(this,true);
        using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"dashboard-preview.png"));}
        ToggleModernTheme();tests["darkModeEnabled"]=ModernTheme.Dark;tests["darkForegroundReadable"]=nodeGrid.DefaultCellStyle.ForeColor.GetBrightness()>.7;tests["darkBackgroundApplied"]=nodeGrid.BackgroundColor.GetBrightness()<.3;
        using(var bitmap=new Bitmap(Width,Height)){DrawToBitmap(bitmap,new Rectangle(0,0,Width,Height));bitmap.Save(Path.Combine(Util.ReportRoot,"dashboard-dark-preview.png"));}
        ToggleModernTheme();tests["lightThemeRestored"]=!ModernTheme.Dark&&nodeGrid.BackgroundColor.GetBrightness()>.9;PreviewButtonStyles(this,false);
        Size=MinimumSize;PerformLayout();tests["usableAtMinimumSize"]=nodeGrid.Width>700&&nodeGrid.Height>180;
        return tests;
    }
}
}
