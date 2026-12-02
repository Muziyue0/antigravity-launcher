using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace AgyLauncher {
// Dragging changes the preview value; persistence happens only at a committed gesture.
public sealed class ModernSlider:UserControl {
    readonly TextBox edit=new TextBox();decimal min=1,max=12,value=3;bool dragging;
    public event EventHandler ValueChanged,ValueCommitted;
    public decimal Minimum {get{return min;}set{min=value;Value=this.value;}}
    public decimal Maximum {get{return max;}set{max=value;Value=this.value;}}
    public decimal Value {get{return value;}set{var next=Math.Max(min,Math.Min(max,Decimal.Truncate(value)));bool changed=next!=this.value;this.value=next;edit.Text=next.ToString("0");Invalidate();if(changed&&ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
    public ModernSlider(){DoubleBuffered=true;Height=36;Width=170;Cursor=Cursors.Hand;TabStop=true;AccessibleRole=AccessibleRole.Slider;
        edit.BorderStyle=BorderStyle.None;edit.TextAlign=HorizontalAlignment.Center;edit.Width=38;edit.Text="3";Controls.Add(edit);
        edit.Leave+=(a,b)=>CommitText();edit.KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Enter){CommitText();b.SuppressKeyPress=true;}};
        Resize+=(a,b)=>edit.SetBounds(Width-42,Math.Max(3,(Height-edit.PreferredHeight)/2),38,edit.PreferredHeight);
        KeyDown+=(a,b)=>{if(b.KeyCode==Keys.Left||b.KeyCode==Keys.Right){Value+=b.KeyCode==Keys.Right?1:-1;b.Handled=true;}};
        KeyUp+=(a,b)=>{if(b.KeyCode==Keys.Left||b.KeyCode==Keys.Right)Commit();};
    }
    void CommitText(){decimal number;if(Decimal.TryParse(edit.Text,out number))Value=number;else Value=value;Commit();}
    public void Commit(){if(ValueCommitted!=null)ValueCommitted(this,EventArgs.Empty);}
    void Position(int x){Value=min+(max-min)*(decimal)Math.Max(0,Math.Min(1,(x-9.0)/Math.Max(1,Width-65)));}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left||e.X>Width-48)return;Focus();dragging=true;Capture=true;Position(e.X);}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(dragging)Position(e.X);}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(!dragging)return;dragging=false;Capture=false;Commit();}
    protected override void OnPaint(PaintEventArgs e){e.Graphics.Clear(Parent==null?ModernTheme.Surface:Parent.BackColor);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;int y=Height/2;float x=9+(float)((value-min)/Math.Max(1,max-min))*(Width-65);
        using(var p=new Pen(ModernTheme.Line,4)){p.StartCap=p.EndCap=LineCap.Round;e.Graphics.DrawLine(p,9,y,Math.Max(10,Width-56),y);}
        using(var p=new Pen(ModernTheme.Accent,4)){p.StartCap=p.EndCap=LineCap.Round;e.Graphics.DrawLine(p,9,y,Math.Max(9,x),y);}
        using(var b=new SolidBrush(Enabled?ModernTheme.Accent:ModernTheme.Muted))e.Graphics.FillEllipse(b,x-6,y-6,12,12);
        edit.BackColor=ModernTheme.Surface;edit.ForeColor=ModernTheme.Ink;if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(1,2,Width-48,Height-4));}
}
public sealed class ModernThemeButton:ModernButton {
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;float x=Width/2f,y=Height/2f;
        using(var p=new Pen(ModernTheme.Ink,1.7f)){
            if(ModernTheme.Dark){g.DrawEllipse(p,x-5,y-5,10,10);for(int i=0;i<8;i++){double a=i*Math.PI/4;g.DrawLine(p,x+(float)Math.Cos(a)*8,y+(float)Math.Sin(a)*8,x+(float)Math.Cos(a)*11,y+(float)Math.Sin(a)*11);}}
            else{using(var outer=new GraphicsPath())using(var inner=new GraphicsPath())using(var brush=new SolidBrush(ModernTheme.Ink)){outer.AddEllipse(x-8,y-8,16,16);inner.AddEllipse(x-2,y-11,16,16);using(var moon=new Region(outer)){moon.Exclude(inner);g.FillRegion(brush,moon);}}}
        }
    }
}
}
