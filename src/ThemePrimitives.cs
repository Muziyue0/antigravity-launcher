using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
public sealed class ModernScrollBar:Control {
    int value,maximum;bool drag;int lastY;
    public event EventHandler ValueChanged;
    public int ViewportSize;
    public int Maximum {get{return maximum;}set{maximum=Math.Max(0,value);Value=this.value;Invalidate();}}
    public int Value {get{return value;}set{int next=Math.Max(0,Math.Min(maximum,value));if(this.value==next)return;this.value=next;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
    public ModernScrollBar(){Width=14;DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.ScrollBar;TabStop=true;KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Down)Value++;if(b.KeyCode==Keys.Up)Value--;};}
    int Thumb {get{return Math.Max(32,ViewportSize>0?(Height-8)*ViewportSize/Math.Max(1,maximum+ViewportSize):Height/Math.Max(2,maximum/4+2));}}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(ModernTheme.Surface);if(maximum==0)return;float y=4+(Height-Thumb-8)*(value/(float)Math.Max(1,maximum));using(var p=ModernTheme.Round(new RectangleF(4,y,6,Thumb),3))using(var b=new SolidBrush(ModernTheme.Dark?Color.FromArgb(77,82,106):Color.FromArgb(192,198,216)))e.Graphics.FillPath(b,p);}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();drag=true;Capture=true;lastY=e.Y;Value=(int)((e.Y-Thumb/2f)/Math.Max(1,Height-Thumb)*maximum);}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(drag){Value+=(int)Math.Round((e.Y-lastY)*maximum/(double)Math.Max(1,Height-Thumb));lastY=e.Y;}}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);drag=false;Capture=false;}
}
}
