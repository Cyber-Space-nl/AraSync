using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using Forms=System.Windows.Forms;
using Microsoft.Win32;

namespace AraSync {
sealed class Indicator : IDisposable {
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr hIcon);
 static PointF P(float x,float y){return new PointF(x,y);}
 internal static Bitmap Paint(int mode,int size){
    var image=new Bitmap(size,size);
    using(var g=Graphics.FromImage(image)){
       g.SmoothingMode=SmoothingMode.AntiAlias;
       g.ScaleTransform(size/32f,size/32f);
       var ink=Color.FromArgb(22,28,37);
       var fill=mode==0?Color.FromArgb(162,171,184):mode==1?Color.FromArgb(251,66,79):
           mode==2?Color.FromArgb(45,232,140):Color.FromArgb(255,182,43);
       using(var outer=new SolidBrush(ink))
       using(var dot=new SolidBrush(fill))
       using(var curve=new GraphicsPath()){
          curve.AddArc(6,1,12,12,180,180);curve.AddArc(6,7,12,12,0,180);curve.CloseFigure();
          using(var edge=new Pen(ink,2.4f))g.DrawPath(edge,curve);
          g.FillPath(Brushes.White,curve);
          foreach(bool border in new[]{true,false}){
             using(var pen=new Pen(border?ink:Color.White,border?5.8f:3.0f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                g.DrawLine(pen,P(12,23),P(12,28));
                g.DrawLine(pen,P(7,28),P(17,28));
                g.DrawArc(pen,2,3,20,20,0,180);
             }
          }
          g.FillEllipse(outer,14,13,18,18);
          g.FillEllipse(dot,16,15,14,14);
          if(mode==1)using(var bar=new Pen(ink,2.5f))g.DrawLine(bar,19,22,27,22);
       }
    }
    return image;
 }
 internal static Icon Make(int mode){
    using(var image=Paint(mode,32)){
       IntPtr ptr=image.GetHicon();
       try{using(var icon=Icon.FromHandle(ptr))return (Icon)icon.Clone();}
       finally{DestroyIcon(ptr);}
    }
 }
 readonly Icon[] icons={Make(0),Make(1),Make(2),Make(3)};
 readonly Forms.NotifyIcon icon=new Forms.NotifyIcon();
 readonly Forms.ContextMenuStrip menu=new Forms.ContextMenuStrip();
 readonly Forms.ToolStripMenuItem status=new Forms.ToolStripMenuItem();
 readonly EventWaitHandle connected=new EventWaitHandle(false,EventResetMode.ManualReset,Program.EventPrefix+"Linked");
 int last=-1;
 string label="";
 public Indicator(Action show,Action exit){
    status.Enabled=false;menu.Items.Add(status);
    menu.Items.Add("Ara Sync openen",null,(s,e)=>show());
    menu.Items.Add(new Forms.ToolStripSeparator());
    menu.Items.Add("Afsluiten",null,(s,e)=>exit());
    icon.ContextMenuStrip=menu;
    icon.MouseClick+=(s,e)=>{if(e.Button==Forms.MouseButtons.Left)show();};
    Set(null);icon.Visible=true;
 }
 public void Set(Controller c){
    bool linked=c!=null&&c.State==Mode.Linked;
    bool paused=c!=null&&c.State==Mode.Ready;
    int mode=c==null?0:c.Muted?1:2;
    string text=c==null?"Geen verbinding":(c.Muted?"Gedempt":"Niet gedempt")+
       (linked?" · Actief":paused?" · Gepauzeerd":c.State==Mode.Test?" · Test":" · Test klaar");
    if(label==text && last==mode)return;
    if(last!=mode)icon.Icon=icons[mode];
    last=mode;label=text;
    icon.Text="AKG Ara · "+text;status.Text=icon.Text;
    if(linked)connected.Set();else connected.Reset();
 }
 public void Dispose(){
    connected.Reset();connected.Dispose();
    icon.Visible=false;icon.Dispose();menu.Dispose();
    foreach(Icon i in icons)i.Dispose();
 }
}
static class Preferences {
 const string Key=@"HKEY_CURRENT_USER\Software\AraSync";
 public static bool AutoOpen {
    get{try{return (int)Registry.GetValue(Key,"AutoOpen",0)==1;}catch{return false;}}
    set{Registry.SetValue(Key,"AutoOpen",value?1:0,RegistryValueKind.DWord);}
 }
}
}
