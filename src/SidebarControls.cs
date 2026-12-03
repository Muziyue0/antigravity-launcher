using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace AgyLauncher {
public static class DashboardIcons {
    public static void Draw(Graphics g,int kind,Rectangle r,Color color){g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=new Pen(color,1.7f)){float x=r.X,y=r.Y,w=r.Width;
        if(kind==0){for(int i=0;i<4;i++)g.DrawRectangle(p,x+(i%2)*12,y+(i/2)*12,8,8);}
        else if(kind==1){g.DrawLine(p,x+4,y+4,x+18,y+10);g.DrawLine(p,x+4,y+18,x+18,y+10);g.DrawEllipse(p,x,y,7,7);g.DrawEllipse(p,x,y+15,7,7);g.DrawEllipse(p,x+15,y+7,7,7);}
        else if(kind==2){g.DrawEllipse(p,x,y,21,21);g.DrawLine(p,x+10,y+4,x+10,y+11);g.DrawLine(p,x+10,y+11,x+16,y+14);}
        else if(kind==3){for(int i=0;i<3;i++){g.DrawLine(p,x,y+4+i*7,x+22,y+4+i*7);g.DrawEllipse(p,x+(i==1?13:4),y+1+i*7,6,6);}}
        else{for(int i=0;i<3;i++){g.DrawLine(p,x,y+4+i*7,x+3,y+4+i*7);g.DrawLine(p,x+7,y+4+i*7,x+22,y+4+i*7);}}
    }}
}
public sealed class SidebarButton:ModernButton {
    public int Symbol;
    protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(ModernTheme.Canvas);g.SmoothingMode=SmoothingMode.AntiAlias;
        if(Primary)using(var shape=ModernTheme.Round(new RectangleF(0,1,Width-2,Height-3),11))using(var b=new SolidBrush(ModernTheme.Dark?Color.FromArgb(42,39,74):Color.FromArgb(232,230,255)))g.FillPath(b,shape);
        var ink=Primary?ModernTheme.Accent:ModernTheme.Muted;DashboardIcons.Draw(g,Symbol,new Rectangle(16,(Height-22)/2,22,22),ink);
        TextRenderer.DrawText(g,Text,Font,new Rectangle(53,0,Width-58,Height),Primary?ModernTheme.Ink:ModernTheme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(3,3,Width-8,Height-8));
    }
}
public sealed class ModernTabs:Panel {
    readonly FlowLayoutPanel nav=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12,12,12,0)};
    readonly Panel rail=new Panel{Dock=DockStyle.Left,Width=208},content=new Panel{Dock=DockStyle.Fill,Padding=new Padding(24,16,24,12)};
    readonly List<Panel> pages=new List<Panel>();readonly List<SidebarButton> buttons=new List<SidebarButton>();
    public event EventHandler PageChanged;
    public int PageCount {get{return pages.Count;}}public int SelectedIndex {get;private set;}public int SidebarWidth {get{return rail.Width;}}
    public ModernTabs(){DoubleBuffered=true;var brand=new Panel{Dock=DockStyle.Top,Height=90,Padding=new Padding(25,18,12,0)};
        brand.Controls.Add(new Label{Text="连接与启动助手",Dock=DockStyle.Top,Height=24,ForeColor=ModernTheme.Muted});brand.Controls.Add(new Label{Text="AGY  /  LAUNCHER",Dock=DockStyle.Top,Height=30,Font=new Font("Segoe UI",11,FontStyle.Bold)});
        var foot=new Label{Text="v"+Bootstrap.Version+"\n独立代理 · 本机运行",Dock=DockStyle.Bottom,Height=64,Padding=new Padding(25,8,0,0),ForeColor=ModernTheme.Muted};
        rail.Controls.Add(nav);rail.Controls.Add(foot);rail.Controls.Add(brand);Controls.Add(content);Controls.Add(rail);}
    public void AddPage(string title,Panel page){int index=pages.Count;var button=new SidebarButton{Text=title,Symbol=index,Width=182,Height=49,Margin=new Padding(0,0,0,8)};button.Click+=(a,b)=>SelectPage(index);buttons.Add(button);nav.Controls.Add(button);page.Dock=DockStyle.Fill;pages.Add(page);content.Controls.Add(page);SelectPage(0);}
    public void SelectPage(int index){if(index<0||index>=pages.Count)throw new ArgumentOutOfRangeException();SelectedIndex=index;for(int i=0;i<pages.Count;i++){pages[i].Visible=i==index;buttons[i].Primary=i==index;buttons[i].Invalidate();}pages[index].BringToFront();if(PageChanged!=null)PageChanged(this,EventArgs.Empty);}
}
public sealed class ModernGridView:DataGridView {
    internal Action<int> WheelMoved;
    public ModernGridView(){DoubleBuffered=true;}
    protected override void OnMouseWheel(MouseEventArgs e){if(WheelMoved!=null)WheelMoved(-e.Delta/120*3);else base.OnMouseWheel(e);}
}
public sealed class ModernGridHost:Panel {
    readonly DataGridView grid;readonly ModernScrollBar bar=new ModernScrollBar{Dock=DockStyle.Right};bool syncing;
    public ModernGridHost(DataGridView value){grid=value;grid.ScrollBars=ScrollBars.None;grid.Dock=DockStyle.Fill;Controls.Add(grid);Controls.Add(bar);
        bar.ValueChanged+=(a,b)=>{if(!syncing&&grid.Rows.Count>0)try{grid.FirstDisplayedScrollingRowIndex=bar.Value;}catch{}};
        grid.RowsAdded+=(a,b)=>Sync();grid.RowsRemoved+=(a,b)=>Sync();grid.Scroll+=(a,b)=>Sync();grid.SizeChanged+=(a,b)=>Sync();VisibleChanged+=(a,b)=>Sync();var modern=grid as ModernGridView;if(modern!=null)modern.WheelMoved=delta=>bar.Value+=delta;}
    public void Sync(){if(syncing)return;syncing=true;try{bar.ViewportSize=Math.Max(1,grid.DisplayedRowCount(false));bar.Maximum=Math.Max(0,grid.Rows.Count-Math.Max(1,grid.DisplayedRowCount(false)));bar.Value=Math.Max(0,grid.FirstDisplayedScrollingRowIndex);}catch{}finally{syncing=false;}}
}
}
