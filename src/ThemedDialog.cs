using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace AgyLauncher {
public sealed class ThemedDialog:Form {
    [DllImport("user32.dll")]static extern bool ReleaseCapture();[DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    public ThemedDialog(string message,string title,MessageBoxButtons buttons,MessageBoxIcon icon){
        Text=title;FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;BackColor=ModernTheme.Canvas;ForeColor=ModernTheme.Ink;Font=new Font("Microsoft YaHei UI",10);Padding=new Padding(1);Width=560;AutoScaleMode=AutoScaleMode.Dpi;
        int bodyHeight=Math.Max(94,TextRenderer.MeasureText(message,Font,new Size(480,1200),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl).Height+20);Height=Math.Min(650,bodyHeight+146);
        var head=new Panel{Dock=DockStyle.Top,Height=54,Padding=new Padding(24,8,12,4),BackColor=ModernTheme.Surface};
        var heading=new Label{Text=title,Font=new Font(Font,FontStyle.Bold),Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=ModernTheme.Ink};
        var close=new ModernButton{Text="×",Dock=DockStyle.Right,Width=36,AccessibleName="关闭弹窗"};close.Click+=(a,b)=>{DialogResult=buttons==MessageBoxButtons.OK?DialogResult.OK:buttons==MessageBoxButtons.YesNo?DialogResult.No:DialogResult.Cancel;Close();};head.Controls.Add(heading);head.Controls.Add(close);
        heading.MouseDown+=(a,b)=>{if(b.Button==MouseButtons.Left){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};
        var body=new Label{Text=message,Dock=DockStyle.Fill,Padding=new Padding(24,18,24,8),ForeColor=ModernTheme.Ink};
        var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=66,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(16,10,16,12),WrapContents=false,BackColor=ModernTheme.Surface};
        string[] labels;DialogResult[] results;
        if(buttons==MessageBoxButtons.YesNo){labels=new[]{"继续","取消"};results=new[]{DialogResult.Yes,DialogResult.No};}
        else if(buttons==MessageBoxButtons.OKCancel){labels=new[]{"确定","取消"};results=new[]{DialogResult.OK,DialogResult.Cancel};}
        else{labels=new[]{"知道了"};results=new[]{DialogResult.OK};}
        for(int i=0;i<labels.Length;i++){var result=results[i];var button=new ModernButton{Text=labels[i],Primary=i==0,Width=106,Height=38,Margin=new Padding(8,0,0,0),DialogResult=result};footer.Controls.Add(button);if(i==0)AcceptButton=button;if(i==labels.Length-1)CancelButton=button;}
        Controls.Add(body);Controls.Add(footer);Controls.Add(head);KeyPreview=true;Paint+=(a,b)=>{using(var p=new Pen(ModernTheme.Line))b.Graphics.DrawRectangle(p,0,0,Width-1,Height-1);};
    }
    public static DialogResult Show(IWin32Window owner,string text,string title,MessageBoxButtons buttons,MessageBoxIcon icon){using(var dialog=new ThemedDialog(text,title,buttons,icon)){if(owner!=null){var control=owner as Control;if(control!=null&&!control.Visible){dialog.StartPosition=FormStartPosition.CenterScreen;return dialog.ShowDialog();}return dialog.ShowDialog(owner);}dialog.StartPosition=FormStartPosition.CenterScreen;return dialog.ShowDialog();}}
    public static DialogResult Show(string text,string title){return Show(null,text,title,MessageBoxButtons.OK,MessageBoxIcon.Information);}
    public static DialogResult Show(string text,string title,MessageBoxButtons buttons,MessageBoxIcon icon){return Show(null,text,title,buttons,icon);}
}
public static class ThemedWindow {
    [DllImport("user32.dll")]static extern bool ReleaseCapture();[DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr window,int message,IntPtr w,IntPtr l);
    public static void Attach(Form form){
        var content=new Panel{Dock=DockStyle.Fill,BackColor=ModernTheme.Canvas};var items=new System.Collections.Generic.List<Control>();foreach(Control control in form.Controls)items.Add(control);form.Controls.Clear();foreach(var control in items)content.Controls.Add(control);
        form.FormBorderStyle=FormBorderStyle.None;form.Height+=48;form.MinimumSize=form.Size;var head=new Panel{Dock=DockStyle.Top,Height=48,Padding=new Padding(20,4,10,4),BackColor=ModernTheme.Surface};var title=new Label{Text=form.Text,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,ForeColor=ModernTheme.Ink};var close=new ModernButton{Text="×",Width=38,Dock=DockStyle.Right};close.Click+=(a,b)=>form.Close();head.Controls.Add(title);head.Controls.Add(close);title.MouseDown+=(a,b)=>{if(b.Button==MouseButtons.Left){ReleaseCapture();SendMessage(form.Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};form.Controls.Add(content);form.Controls.Add(head);form.BackColor=ModernTheme.Canvas;
        Apply(content);
    }
    static void Apply(Control control){control.BackColor=control is TextBox?ModernTheme.Surface:control.Parent==null?ModernTheme.Canvas:control.Parent.BackColor;control.ForeColor=ModernTheme.Ink;foreach(Control child in control.Controls)Apply(child);}
}
}
