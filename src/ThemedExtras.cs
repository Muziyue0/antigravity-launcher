using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed class ModernLogTextBox:TextBox {
    internal Action<int> WheelMoved;
    protected override void OnMouseWheel(MouseEventArgs e){if(WheelMoved!=null)WheelMoved(-e.Delta/120*3);else base.OnMouseWheel(e);}
}
public sealed class ModernLogHost:Panel {
    [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int message,IntPtr w,IntPtr l);
    readonly TextBox box;readonly ModernScrollBar bar=new ModernScrollBar{Dock=DockStyle.Right};readonly Timer timer=new Timer{Interval=180};bool syncing;
    public int FirstLine {get{return box.IsHandleCreated?(int)SendMessage(box.Handle,0xCE,IntPtr.Zero,IntPtr.Zero):0;}}
    public bool Following {get{return bar.Maximum==0||bar.Value>=bar.Maximum-1;}}
    public ModernLogHost(TextBox value){box=value;box.ScrollBars=ScrollBars.None;box.Dock=DockStyle.Fill;Controls.Add(box);Controls.Add(bar);bar.ValueChanged+=(a,b)=>{if(!syncing)ScrollTo(bar.Value);};var modern=box as ModernLogTextBox;if(modern!=null)modern.WheelMoved=delta=>bar.Value+=delta;timer.Tick+=(a,b)=>{if(Visible)Sync();};timer.Start();}
    public void ScrollTo(int line){if(box.IsHandleCreated)SendMessage(box.Handle,0xB6,IntPtr.Zero,(IntPtr)(line-FirstLine));Sync();}
    public void Sync(){if(syncing||!box.IsHandleCreated)return;syncing=true;try{int lines=(int)SendMessage(box.Handle,0xBA,IntPtr.Zero,IntPtr.Zero);bar.Maximum=Math.Max(0,lines-Math.Max(1,box.ClientSize.Height/Math.Max(1,box.Font.Height)));bar.Value=FirstLine;}finally{syncing=false;}}
    protected override void Dispose(bool disposing){if(disposing){timer.Stop();timer.Dispose();}base.Dispose(disposing);}
}
public sealed class ThemedToolTip:ToolTip {
    public ThemedToolTip(){OwnerDraw=true;InitialDelay=600;Draw+=(a,b)=>{b.Graphics.Clear(ModernTheme.Surface);using(var p=new Pen(ModernTheme.Line))b.Graphics.DrawRectangle(p,0,0,b.Bounds.Width-1,b.Bounds.Height-1);TextRenderer.DrawText(b.Graphics,b.ToolTipText,SystemFonts.MessageBoxFont,new Rectangle(10,6,b.Bounds.Width-20,b.Bounds.Height-12),ModernTheme.Ink,TextFormatFlags.WordBreak);};Popup+=(a,b)=>{string text=GetToolTip(b.AssociatedControl);var size=TextRenderer.MeasureText(text,SystemFonts.MessageBoxFont,new Size(380,600),TextFormatFlags.WordBreak);b.ToolTipSize=new Size(size.Width+22,size.Height+14);};}
}
public sealed class ModernStackHost:Panel {
    readonly FlowLayoutPanel content;readonly ModernScrollBar bar=new ModernScrollBar{Dock=DockStyle.Right};bool syncing;
    public ModernStackHost(FlowLayoutPanel value){content=value;content.Dock=DockStyle.None;content.AutoScroll=false;content.WrapContents=false;Controls.Add(content);Controls.Add(bar);bar.ValueChanged+=(a,b)=>content.Top=-bar.Value;content.Layout+=(a,b)=>Sync();SizeChanged+=(a,b)=>Sync();content.ControlAdded+=(a,b)=>{Hook(b.Control);Sync();};MouseWheel+=(a,b)=>bar.Value-=b.Delta/120*60;}
    void Hook(Control control){control.MouseWheel+=(a,b)=>bar.Value-=b.Delta/120*60;control.Enter+=(a,b)=>{if(!IsHandleCreated||!control.IsHandleCreated)return;var point=PointToClient(control.PointToScreen(Point.Empty));if(point.Y<0)bar.Value+=point.Y-12;else if(point.Y+control.Height>ClientSize.Height)bar.Value+=point.Y+control.Height-ClientSize.Height+12;};foreach(Control child in control.Controls)Hook(child);}
    void Sync(){if(syncing)return;syncing=true;try{content.Width=Math.Max(1,ClientSize.Width-bar.Width);content.Height=Math.Max(ClientSize.Height,content.PreferredSize.Height);bar.ViewportSize=ClientSize.Height;bar.Maximum=Math.Max(0,content.Height-ClientSize.Height);content.Top=-bar.Value;}finally{syncing=false;}}
}
}
