using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;

namespace AraSync{
static class Tests{
 static int n;
 static void Check(bool test,string name){if(!test)throw new Exception(name);n++;Console.WriteLine("OK "+name);}
 static byte[] Report = {1,0,0,0,0,32,131,133,8,0,3,128,0,0,0,0};
 static void Key(Sync s,long t){s.Report(Report,t,t);s.Report(Report,t+192,t+192);}
 static void Test(){
    Sync s=new Sync();
    Key(s,0);Check(s.Tick(true,500)==null&&s.Presses==1,"No writes before alignment");
    s.Align(false,false,600);Key(s,700);Check(s.Tick(false,950)==null,"Wait for release");
    Check(s.Tick(false,1200)==true,"Mute");
    s.Tick(true,1750);Key(s,1900);Check(!s.Tick(true,2400).HasValue&&!s.Active,"Default keeps muted");
    s.Align(true,true,2600);Key(s,2900);Check(s.Tick(true,3400)==false&&s.Active,"Explicit automatic mode");
    s.Tick(false,4000);Key(s,4050);Check(s.Tick(false,4600)==true,"Automatic mute");
    Check(s.Tick(false,4650)==null&&!s.Active&&!s.AutoOpen,"External change pauses");
    s.Align(true,true,5000);s.Report(Report,5050,5050);Check(s.Tick(true,6010)==null&&!s.Active,"Missing release");
    s.Align(true,true,5720);Key(s,5800);s.Report(Report,6000,6000);Check(!s.Active,"Extra signal");
    s.Align(true,true,6500);s.Report(new byte[16],6600,6600);Check(!s.Active,"Unexpected packet");
    s.Align(true,true,6700);Key(s,6800);Check(s.Tick(true,10800)==null&&!s.Active,"Sleep timeout");
    s.Align(true,true,11000);s.Report(Report,11200,12000);Check(!s.Active,"Delayed event");
    s.Align(true,true,12000);Key(s,12050);s.Tick(true,12550);Key(s,12650);Check(!s.Active,"Rapid double press");
    s.Align(true,true,14000);s.Pause("disconnect");Key(s,14100);Check(!s.Tick(true,14600).HasValue,"No writes after disconnect");

    var app=new Application();
    var window=new PanelWindow();
    var view=window.View;
    Snapshot(window,"Offline");
    foreach(bool ledOn in new bool[]{true,false}){
       var mic=new Fake{Muted=!ledOn};
       var c=new Controller(mic);
       var fields=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
       typeof(PanelWindow).GetField("flow",fields).SetValue(window,c);
       Check(mic.Writes==0,"No changes when opening");
       Snapshot(window,"Preview");
       ((RadioButton)view.FindName(ledOn?"On":"Off")).IsChecked=true;
       Check(((Button)view.FindName("Test")).IsEnabled && mic.Writes==0,"Selection alone does not write");
       c.Start(ledOn,true,0);
       Snapshot(window,"Running");
       Check(c.State==Mode.Test&&mic.Muted==ledOn,"Align on start");
       Down(c,100);c.Tick(600);
       Check(mic.Muted!=ledOn&&c.Checking&&c.Count==0,"Write before confirmation");
       c.Tick(1060);Snapshot(window,"First");
       Check(c.Results[0]==!ledOn&&c.Count==1,"First state verified");
       Down(c,1300);c.Tick(1800);c.Tick(2250);
       Check(c.State==Mode.Done&&mic.Muted==ledOn&&c.Results[1]==ledOn&&mic.Writes==3,"Second state verified and stopped");
       Snapshot(window,"Done");
       c.Continue(2300);Check(c.State==Mode.Linked&&!c.AutoOpen,"Explicit opt-in required outside test");
       Snapshot(window,"Linked");
       c.Pause("stop");Down(c,2400);c.Tick(2900);
       Check(mic.Writes==3,"No writes after stopping");
    }
    foreach(string scenario in new[]{"timeout","incomplete","extra","external","readback","changeAfter","fail","manual"}){
       var f=new Fake{Muted=true};var c=new Controller(f);
       c.Start(true,scenario!="manual",0);
       if(scenario=="timeout")c.Tick(60001);
       else if(scenario=="incomplete"){c.Report(Report,100,100);c.Tick(1050);}
       else if(scenario=="extra"){Down(c,100);c.Report(Report,350,350);c.Tick(500);}
       else if(scenario=="external"){f.Muted=false;c.Tick(100);}
       else if(scenario=="manual"){Down(c,100);c.Tick(600);}
       else {
          f.Fail=scenario=="fail";Down(c,100);c.Tick(600);
          if(scenario=="readback"){f.Muted=true;c.Tick(1100);}
          if(scenario=="changeAfter"){c.Report(Report,700,700);c.Tick(1100);}
       }
       if(scenario=="extra"||scenario=="incomplete"){
           Check(c.Pending&&c.Muted&&f.Writes==0,scenario+" requires confirmation");continue;
       }
       Check(c.State==Mode.Ready&&!c.AutoOpen&&c.Count==0,scenario+" no false success");
    }
    var alt=(byte[])Report.Clone();alt[10]=0;
    var chip=new Fake{Muted=true};var xy=new Controller(chip);
    xy.Start(true,true,0);Down(xy,100);xy.Tick(600);xy.Tick(1100);
    xy.Report(alt,1250,1250);xy.Report(Report,1442,1442);xy.Tick(1750);xy.Tick(2210);
    Check(xy.State==Mode.Done&&!xy.Manual&&chip.Muted&&chip.Writes==2,"03/03 then 00/03 switches both ways");
    var p=new PairDetector();
    p.Feed(Report,0);Check(p.Feed(alt,192)==Result.Ambiguous,"Invalid release blocked");
    p.Feed(alt,0);Check(p.Feed(alt,192)==Result.Ambiguous,"Repeated zero blocked");
    // Real AKG Ara at 17:48:48.530, .754 and 17:48:52.594, .818.
    foreach(bool initial in new[]{true,false}){
       var replay=new Fake{Muted=initial};var run=new Controller(replay);
       run.Start(initial,true,0);
       int idx=0;
       var times=new[]{100,324,4164,4388};
       var inputs=new[]{Report,Report,alt,Report};
       for(int ms=0;ms<=5600;ms+=75){
         while(idx<4&&times[idx]<=ms){
           run.Report(inputs[idx],times[idx],ms);
           idx++;
         }
         run.Tick(ms);
         if(ms==1500)Check(replay.Muted!=initial&&run.Count==1,"Actual signal first press");
       }
       Check(idx==4&&run.State==Mode.Done&&!run.Manual&&run.Count==2&&replay.Muted==initial&&replay.Writes==2,"Actual timing and codes, automatic, start="+initial);
    }
    for(int k=0;k<16;k++){
       byte[] copy=(byte[])alt.Clone();copy[k]^=0x40;
       Check(p.Feed(copy,5000)==Result.Ambiguous,"Reject unknown byte "+k);
    }
    var hw=new Fake{Muted=true};var flow=new Controller(hw);
    flow.Start(true,true,0);
    flow.Report(new byte[16],200,200);flow.Tick(500);
    Check(flow.Pending&&hw.Writes==0,"Unknown report leaves Windows alone");
    flow.Confirm(1300);flow.Tick(1800);
    Check(!hw.Muted&&flow.Count==1&&flow.Manual,"Manual confirmation of first step");
    flow.Tick(2700);Down(flow,3100);flow.Tick(3600);flow.Tick(4100);
    Check(flow.Manual&&flow.State==Mode.Done&&hw.Muted,"Manual recovery labelled");
    foreach(bool muted in new[]{true,false}){
       var hardware=new Fake{Muted=muted};var live=new Controller(hardware);
       live.Follow(true,100);
       Check(live.Muted==muted && live.AutoOpen && live.State==Mode.Linked && hardware.Writes==0,"Auto attach, no startup change "+muted);
       Down(live,300);live.Tick(810);
       Check(live.Muted!=muted&&hardware.Writes==1,"Attached: first confirmed press");
       live.Report(alt,1420,1420);live.Report(Report,1660,1660);live.Tick(2000);
       Check(live.Muted==muted&&hardware.Writes==2,"Attached: second confirmed press");
       live.Report(Report,2400,2400);
       live.Tick(6700);
       Check(!live.AutoOpen&&live.State==Mode.Ready&&hardware.Writes==2,"Interrupted pair after sleep");
       live.Follow(true,7200);
       live.Tick(7300);
       Check(live.State==Mode.Linked && hardware.Writes==2,"Resumed, no pending toggle");
       hardware.Muted=!muted;live.Tick(7550);live.Follow(true,9200);
       Check(live.Muted==!muted&&hardware.Writes==2,"External setting respected");
       var replacement=new Controller(hardware);replacement.Follow(true,10000);Down(replacement,10200);replacement.Tick(10750);
       Check(replacement.Muted==muted&&hardware.Writes==3,"Reconnected AKG");
    }
    for(int k=0;k<3;k++){
       using(var icon=Indicator.Make(k))Check(icon.Width==32,"Tray icon "+k);
       using(var bmp=Indicator.Paint(k,64))bmp.Save("Tray"+k+".png",System.Drawing.Imaging.ImageFormat.Png);
    }
    view.Close();
 }
 sealed class Fake:IMicrophone {
    public bool Muted {get;set;}
    public int Writes;
    public bool Fail;
    public void Apply(bool desired,bool expected){
       if(Muted!=expected)throw new IOException();
       if(desired!=Muted){Writes++;if(!Fail)Muted=desired;}
    }
 }
 static void Down(Controller c,long t){c.Report(Report,t,t);c.Report(Report,t+192,t+192);}
 static void Snapshot(PanelWindow window,string name){
    var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance;
    typeof(PanelWindow).GetMethod("Render",flags).Invoke(window,null);
    var panel=(FrameworkElement)window.View.Content;
    panel.Measure(new Size(446,double.PositiveInfinity));
    panel.Arrange(new Rect(0,0,446,panel.DesiredSize.Height));
    panel.UpdateLayout();
    var bmp=new RenderTargetBitmap(446,(int)Math.Ceiling(panel.ActualHeight),96,96,PixelFormats.Pbgra32);
    bmp.Render(panel);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
    using(var output=File.Create(name+".png"))encoder.Save(output);
 }
 [STAThread] static int Main(){
  try{Test();return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
}
