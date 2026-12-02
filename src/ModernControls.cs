using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace AgyLauncher {
public static class ModernTheme {
    public static bool Dark;
    public static Color Accent {get{return Dark?Color.FromArgb(149,139,255):Color.FromArgb(91,86,232);}}
    public static Color Ink {get{return Dark?Color.FromArgb(232,235,247):Color.FromArgb(28,36,57);}}
    public static Color Muted {get{return Dark?Color.FromArgb(155,164,186):Color.FromArgb(104,115,140);}}
    public static Color Canvas {get{return Dark?Color.FromArgb(19,21,30):Color.FromArgb(246,247,251);}}
    public static Color Surface {get{return Dark?Color.FromArgb(29,32,45):Color.White;}}
    public static Color Line {get{return Dark?Color.FromArgb(49,54,74):Color.FromArgb(230,233,241);}}
    public static Color Disabled {get{return Dark?Color.FromArgb(33,36,49):Color.FromArgb(240,242,247);}}
    public static GraphicsPath Round(RectangleF r,float radius){float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));var p=new GraphicsPath();p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
}
public class ModernButton:Button {
    bool hover,pressed;public bool Primary,PreviewEnabledStyle;
    public ModernButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;UseVisualStyleBackColor=false;}
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=false;pressed=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){pressed=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){pressed=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;
        var r=new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3));
        bool enabled=Enabled||PreviewEnabledStyle;
        Color fill=!enabled?ModernTheme.Disabled:Primary?(pressed?Color.FromArgb(72,66,200):hover?Color.FromArgb(111,106,241):ModernTheme.Dark?Color.FromArgb(110,99,233):ModernTheme.Accent):(pressed?ModernTheme.Line:hover?ModernTheme.Disabled:ModernTheme.Surface);
        using(var path=ModernTheme.Round(r,10))using(var brush=new SolidBrush(fill)){g.FillPath(brush,path);if(!Primary||Focused)using(var pen=new Pen(Focused?ModernTheme.Accent:ModernTheme.Line,1))g.DrawPath(pen,path);}
        TextRenderer.DrawText(g,Text,Font,Rectangle.Round(r),!enabled?ModernTheme.Muted:Primary?Color.White:ModernTheme.Ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
    }
}
public sealed class ModernSurface:Panel {
    public int Radius=16;public ModernSurface(){DoubleBuffered=true;BackColor=ModernTheme.Surface;SetStyle(ControlStyles.ResizeRedraw,true);}
    protected override void OnResize(EventArgs e){base.OnResize(e);if(Width<2||Height<2)return;using(var path=ModernTheme.Round(new RectangleF(0,0,Width,Height),Radius)){var old=Region;Region=new Region(path);if(old!=null)old.Dispose();}}
    protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var path=ModernTheme.Round(new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),Radius))using(var brush=new SolidBrush(BackColor))using(var pen=new Pen(ModernTheme.Line)){e.Graphics.FillPath(brush,path);e.Graphics.DrawPath(pen,path);}}
}
public sealed class ModernField:UserControl {
    readonly TextBox editor;public ModernField(TextBox text){editor=text;DoubleBuffered=true;BackColor=ModernTheme.Surface;Padding=new Padding(12,9,12,7);Height=40;text.BorderStyle=BorderStyle.None;text.Dock=DockStyle.Fill;text.Margin=Padding.Empty;text.BackColor=ModernTheme.Surface;text.ForeColor=ModernTheme.Ink;Controls.Add(text);text.Enter+=(a,b)=>Invalidate();text.Leave+=(a,b)=>Invalidate();}
    protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=ModernTheme.Round(new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),10))using(var b=new SolidBrush(ModernTheme.Surface))using(var pen=new Pen(editor.Focused?ModernTheme.Accent:ModernTheme.Line)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}}
}
public sealed class ModernNumber:UserControl {
    readonly TextBox edit=new TextBox();readonly ModernButton minus=new ModernButton(),plus=new ModernButton();decimal minimum=0,maximum=100,current=0;bool writing;
    public event EventHandler ValueChanged;
    public decimal Minimum {get{return minimum;}set{minimum=value;if(maximum<minimum)maximum=minimum;Value=current;}}
    public decimal Maximum {get{return maximum;}set{maximum=value;if(minimum>maximum)minimum=maximum;Value=current;}}
    public decimal Value {get{return current;}set{decimal next=Math.Max(minimum,Math.Min(maximum,Decimal.Truncate(value)));bool changed=current!=next;current=next;writing=true;edit.Text=current.ToString("0");writing=false;if(changed&&ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
    public ModernNumber(){Height=36;Width=112;DoubleBuffered=true;BackColor=ModernTheme.Surface;AccessibleRole=AccessibleRole.SpinButton;TabStop=false;
        minus.Text="−";plus.Text="+";minus.TabStop=false;plus.TabStop=false;minus.Width=30;plus.Width=30;minus.Dock=DockStyle.Left;plus.Dock=DockStyle.Right;minus.Click+=(a,b)=>Value--;plus.Click+=(a,b)=>Value++;
        edit.BorderStyle=BorderStyle.None;edit.TextAlign=HorizontalAlignment.Center;edit.BackColor=ModernTheme.Surface;edit.ForeColor=ModernTheme.Ink;edit.Text="0";edit.TextChanged+=(a,b)=>{decimal v;if(!writing&&Decimal.TryParse(edit.Text,out v)&&v>=minimum&&v<=maximum)Value=v;};edit.Leave+=(a,b)=>Value=current;edit.KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Up){Value++;b.Handled=true;}if(b.KeyCode==Keys.Down){Value--;b.Handled=true;}};
        Controls.Add(edit);Controls.Add(minus);Controls.Add(plus);Resize+=(a,b)=>Arrange();FontChanged+=(a,b)=>Arrange();Arrange();}
    void Arrange(){edit.SetBounds(33,Math.Max(3,(Height-edit.PreferredHeight)/2),Math.Max(20,Width-66),edit.PreferredHeight);}
    protected override void OnPaintBackground(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=ModernTheme.Round(new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),10))using(var b=new SolidBrush(ModernTheme.Surface))using(var pen=new Pen(ModernTheme.Line)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}}
}
public sealed class ModernToggle:CheckBox {
    public ModernToggle(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);Cursor=Cursors.Hand;}
    public override Size GetPreferredSize(Size proposedSize){var text=TextRenderer.MeasureText(Text,Font);return new Size(text.Width+46,Math.Max(30,text.Height+8));}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;int y=(Height-18)/2;
        using(var p=ModernTheme.Round(new RectangleF(1,y,32,18),9))using(var b=new SolidBrush(Checked&&Enabled?ModernTheme.Accent:Color.FromArgb(218,223,235)))e.Graphics.FillPath(b,p);
        using(var b=new SolidBrush(Color.White))e.Graphics.FillEllipse(b,Checked?17:4,y+3,12,12);
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(42,0,Math.Max(0,Width-42),Height),Enabled?ModernTheme.Ink:ModernTheme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(40,2,Math.Max(1,Width-42),Math.Max(1,Height-4)));}
}
public sealed class ModernChoice:UserControl {
    public readonly List<object> Items=new List<object>();int selected=-1;public event EventHandler SelectedIndexChanged;
    public int SelectedIndex {get{return selected;}set{if(value<0||value>=Items.Count)throw new ArgumentOutOfRangeException();bool changed=selected!=value;selected=value;Invalidate();if(changed&&SelectedIndexChanged!=null)SelectedIndexChanged(this,EventArgs.Empty);}}
    public ComboBoxStyle DropDownStyle {get;set;}
    public ModernChoice(){DoubleBuffered=true;BackColor=ModernTheme.Surface;Cursor=Cursors.Hand;Height=36;AccessibleRole=AccessibleRole.ComboBox;SetStyle(ControlStyles.Selectable,true);TabStop=true;Click+=(a,b)=>Open();KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Space||b.KeyCode==Keys.Enter){Open();b.Handled=true;}};}
    void Open(){if(!Enabled)return;var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=ModernTheme.Surface,ForeColor=ModernTheme.Ink,Renderer=new ModernMenuRenderer()};for(int i=0;i<Items.Count;i++){int index=i;var item=menu.Items.Add(Convert.ToString(Items[i]));item.Click+=(a,b)=>SelectedIndex=index;}menu.Closed+=(a,b)=>menu.Dispose();menu.Show(this,0,Height);}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Canvas:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var p=ModernTheme.Round(new RectangleF(1,1,Math.Max(1,Width-3),Math.Max(1,Height-3)),10))using(var b=new SolidBrush(ModernTheme.Surface))using(var pen=new Pen(Focused?ModernTheme.Accent:ModernTheme.Line)){e.Graphics.FillPath(b,p);e.Graphics.DrawPath(pen,p);}
        TextRenderer.DrawText(e.Graphics,selected<0?"":Convert.ToString(Items[selected]),Font,new Rectangle(12,0,Math.Max(0,Width-36),Height),Enabled?ModernTheme.Ink:ModernTheme.Muted,TextFormatFlags.VerticalCenter);using(var pen=new Pen(ModernTheme.Muted,1.5f)){int x=Width-18,y=Height/2;e.Graphics.DrawLine(pen,x-4,y-2,x,y+2);e.Graphics.DrawLine(pen,x,y+2,x+4,y-2);}}
}
public sealed class ModernMenuRenderer:ToolStripProfessionalRenderer {
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e){e.Graphics.Clear(ModernTheme.Surface);}
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e){using(var b=new SolidBrush(ModernTheme.Surface))e.Graphics.FillRectangle(b,e.AffectedBounds);}
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){using(var b=new SolidBrush(e.Item.Selected?ModernTheme.Disabled:ModernTheme.Surface))e.Graphics.FillRectangle(b,new Rectangle(Point.Empty,e.Item.Size));}
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e){e.TextColor=e.Item.Enabled?ModernTheme.Ink:ModernTheme.Muted;base.OnRenderItemText(e);}
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e){using(var p=new Pen(ModernTheme.Line))e.Graphics.DrawLine(p,8,e.Item.Height/2,e.Item.Width-8,e.Item.Height/2);}
}
public sealed class ModernTabs:Panel {
    readonly FlowLayoutPanel nav=new FlowLayoutPanel{Dock=DockStyle.Top,Height=52,WrapContents=false,Padding=new Padding(2,3,0,0)};readonly Panel content=new Panel{Dock=DockStyle.Fill};readonly List<Panel> pages=new List<Panel>();readonly List<ModernButton> buttons=new List<ModernButton>();
    public int PageCount {get{return pages.Count;}}public int SelectedIndex {get;private set;}
    public ModernTabs(){DoubleBuffered=true;BackColor=ModernTheme.Canvas;nav.BackColor=ModernTheme.Canvas;Controls.Add(content);Controls.Add(nav);}
    public void AddPage(string title,Panel page){int index=pages.Count;var button=new ModernButton{Text=title,Width=140,Height=38,Margin=new Padding(0,0,10,0)};button.Click+=(a,b)=>SelectPage(index);buttons.Add(button);nav.Controls.Add(button);page.Dock=DockStyle.Fill;pages.Add(page);content.Controls.Add(page);SelectPage(0);}
    public void SelectPage(int index){if(index<0||index>=pages.Count)throw new ArgumentOutOfRangeException();SelectedIndex=index;for(int i=0;i<pages.Count;i++){pages[i].Visible=i==index;buttons[i].Primary=i==index;buttons[i].Invalidate();}pages[index].BringToFront();}
}
public static class ModernChrome {
    [DllImport("user32.dll")]static extern bool ReleaseCapture();[DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    public static void Attach(MainForm form){form.FormBorderStyle=FormBorderStyle.None;var bar=new Panel{Dock=DockStyle.Top,Height=38,BackColor=ModernTheme.Canvas,Padding=new Padding(22,0,10,0)};
        var brand=new Label{Text="A G Y   /   N E T W O R K",ForeColor=ModernTheme.Muted,Font=new Font("Segoe UI",8,FontStyle.Bold),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft};bar.Controls.Add(brand);
        Action toggle=()=>form.ToggleModernWindow();
        foreach(var spec in new[]{"−","□","×"}){string symbol=spec;var b=new ModernButton{Text=symbol,Width=38,Dock=DockStyle.Right,TabStop=false,AccessibleName=symbol=="×"?"收起到托盘":symbol=="□"?"最大化或还原":"最小化"};b.Click+=(a,e)=>{if(symbol=="×")form.Close();else if(symbol=="□")toggle();else form.HideToTray();};bar.Controls.Add(b);}
        form.themeSwitch=new ModernThemeButton{Width=42,Dock=DockStyle.Right,AccessibleName="切换亮色和暗色主题"};form.themeSwitch.Click+=(a,b)=>form.ToggleModernTheme();bar.Controls.Add(form.themeSwitch);bar.Controls.SetChildIndex(form.themeSwitch,1);
        MouseEventHandler drag=(a,b)=>{if(b.Button==MouseButtons.Left){ReleaseCapture();SendMessage(form.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};brand.MouseDown+=drag;bar.MouseDown+=drag;brand.DoubleClick+=(a,b)=>toggle();form.Controls.Add(bar);bar.SendToBack();}
}
public sealed partial class MainForm {
    ModernTabs modernTabs;bool modernChromeAttached;internal ModernButton themeSwitch;
    static void PreviewButtonStyles(Control c,bool value){var button=c as ModernButton;if(button!=null)button.PreviewEnabledStyle=value;foreach(Control child in c.Controls)PreviewButtonStyles(child,value);}
    internal void ToggleModernTheme(){ApplyModernTheme(!ModernTheme.Dark);if(!preview){state.DarkTheme=ModernTheme.Dark;try{SavePreferences();}catch{Write("主题已切换，但偏好无法保存。");}}}
    void ApplyModernTheme(bool dark){
        ModernTheme.Dark=dark;ApplyThemeTo(this);themeSwitch.Text="";themeSwitch.AccessibleName=dark?"切换到亮色主题":"切换到暗色主题";themeSwitch.Invalidate();
        nodeGrid.BackgroundColor=ModernTheme.Surface;nodeGrid.GridColor=ModernTheme.Line;nodeGrid.ColumnHeadersDefaultCellStyle.BackColor=ModernTheme.Canvas;nodeGrid.ColumnHeadersDefaultCellStyle.ForeColor=ModernTheme.Muted;
        var normal=new DataGridViewCellStyle(nodeGrid.DefaultCellStyle){BackColor=ModernTheme.Surface,ForeColor=ModernTheme.Ink,SelectionBackColor=dark?Color.FromArgb(54,49,85):Color.FromArgb(237,235,255),SelectionForeColor=ModernTheme.Ink};
        nodeGrid.DefaultCellStyle=normal;nodeGrid.RowsDefaultCellStyle=new DataGridViewCellStyle(normal);nodeGrid.AlternatingRowsDefaultCellStyle=new DataGridViewCellStyle(normal){BackColor=dark?Color.FromArgb(33,36,49):Color.FromArgb(250,251,254)};
        foreach(DataGridViewRow row in nodeGrid.Rows){row.DefaultCellStyle.ForeColor=ModernTheme.Ink;row.DefaultCellStyle.BackColor=row.Index%2==0?ModernTheme.Surface:nodeGrid.AlternatingRowsDefaultCellStyle.BackColor;}
        trayMenu.BackColor=ModernTheme.Surface;trayMenu.ForeColor=ModernTheme.Ink;trayMenu.Renderer=new ModernMenuRenderer();foreach(ToolStripItem item in trayMenu.Items)item.ForeColor=ModernTheme.Ink;Invalidate(true);
    }
    static void ApplyThemeTo(Control c){
        bool surface=c is ModernSurface||c is ModernField||c is ModernNumber||c is ModernSlider||c is ModernChoice||c is TextBox;
        if(c is Form||c is ModernTabs)c.BackColor=ModernTheme.Canvas;else c.BackColor=surface?ModernTheme.Surface:c.Parent==null?ModernTheme.Canvas:c.Parent.BackColor;
        c.ForeColor=c is Label&&c.Font.Size<11&&!c.Font.Bold?ModernTheme.Muted:ModernTheme.Ink;
        var link=c as LinkLabel;if(link!=null){link.LinkColor=ModernTheme.Accent;link.ActiveLinkColor=ModernTheme.Accent;}
        foreach(Control child in c.Controls)ApplyThemeTo(child);c.Invalidate();
    }
    internal void ToggleModernWindow(){MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
    void EnableModernChrome(){ModernChrome.Attach(this);modernChromeAttached=true;}
    protected override void WndProc(ref Message m){
        if(modernChromeAttached&&m.Msg==0x112&&((int)m.WParam&0xfff0)==0xf020){HideToTray();return;}
        base.WndProc(ref m);if(!modernChromeAttached||m.Msg!=0x84||WindowState!=FormWindowState.Normal)return;
        long value=m.LParam.ToInt64();var point=PointToClient(new Point((short)(value&0xffff),(short)((value>>16)&0xffff)));int edge=7;
        bool left=point.X<edge,right=point.X>=ClientSize.Width-edge,top=point.Y<edge,bottom=point.Y>=ClientSize.Height-edge;
        int hit=top?(left?13:right?14:12):bottom?(left?16:right?17:15):left?10:right?11:0;if(hit!=0)m.Result=(IntPtr)hit;
    }
    void PaintModernCell(object sender,DataGridViewCellPaintingEventArgs e){
        if(e.RowIndex<0||e.ColumnIndex!=nodeGrid.Columns["Result"].Index)return;
        e.PaintBackground(e.ClipBounds,true);string text=Convert.ToString(e.FormattedValue);bool good=text.Contains("已验证"),pending=text.Contains("中")||text.Contains("尚未");
        Color color=good?(ModernTheme.Dark?Color.FromArgb(125,222,184):Color.FromArgb(26,135,100)):pending?ModernTheme.Muted:ModernTheme.Dark?Color.FromArgb(246,198,132):Color.FromArgb(191,118,37),fill=good?(ModernTheme.Dark?Color.FromArgb(26,61,51):Color.FromArgb(231,247,239)):pending?ModernTheme.Disabled:ModernTheme.Dark?Color.FromArgb(65,46,30):Color.FromArgb(255,245,229);
        int width=Math.Min(e.CellBounds.Width-16,TextRenderer.MeasureText(text,e.CellStyle.Font).Width+20);var bounds=new RectangleF(e.CellBounds.X+8,e.CellBounds.Y+(e.CellBounds.Height-26)/2,width,26);
        e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var path=ModernTheme.Round(bounds,8))using(var brush=new SolidBrush(fill))e.Graphics.FillPath(brush,path);
        TextRenderer.DrawText(e.Graphics,text,e.CellStyle.Font,Rectangle.Round(bounds),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);e.Handled=true;
    }
}
}
