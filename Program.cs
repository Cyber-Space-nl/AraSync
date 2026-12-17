using System;
using System.Diagnostics;
using System.IO;
using PathShape=System.Windows.Shapes.Path;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace AraSync {
static class Program {
 static readonly Stopwatch Clock=Stopwatch.StartNew();
 internal static long Now {get{return Clock.ElapsedMilliseconds;}}
 internal const string EventPrefix=@"Local\AraSync4-";
 static bool Check(string name){
   try{using(var h=EventWaitHandle.OpenExisting(EventPrefix+name))return h.WaitOne(0);}
   catch(WaitHandleCannotBeOpenedException){return false;}
 }
 [STAThread] static int Main(string[] args){
    bool tray=Array.IndexOf(args,"--tray")>=0;
    if(Array.IndexOf(args,"--status")>=0)return Check("Linked")?0:3;
    bool first;
    using(var mutex=new Mutex(true,@"Local\AraSync-0ECB-2057",out first)){
       if(!first){
          if(!tray){
             try{using(var h=EventWaitHandle.OpenExisting(EventPrefix+"Show"))h.Set();}
             catch(WaitHandleCannotBeOpenedException){MessageBox.Show("Sluit de oudere versie van Ara Sync.","Ara Sync");}
          }
          return 0;
       }
       try{
          var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
          var window=new PanelWindow();
          using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,EventPrefix+"Show")){
             var hook=ThreadPool.RegisterWaitForSingleObject(show,(o,t)=>app.Dispatcher.BeginInvoke(new Action(window.Show)),null,-1,false);
             try{
               app.SessionEnding+=(s,e)=>window.End();
               app.Exit+=(s,e)=>window.End();
               window.Run(tray);
               return app.Run();
             }finally{hook.Unregister(null);window.End();}
          }
       }finally{mutex.ReleaseMutex();}
    }
 }
}
sealed class PanelWindow {
 internal readonly Window View;
 T Part<T>(string name) where T:class {return (T)View.FindName(name);}
 readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(75)};
 readonly RadioButton on,off;
 readonly Button test,link,pause;
 readonly System.Media.SoundPlayer cue=MakeTone();
 static System.Media.SoundPlayer MakeTone(){
    var ms=new MemoryStream();var w=new BinaryWriter(ms);int n=6500;
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));w.Write(36+2*n);
    w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);
    w.Write((short)1);w.Write(44100);w.Write(88200);w.Write((short)2);w.Write((short)16);
    w.Write(System.Text.Encoding.ASCII.GetBytes("data"));w.Write(n*2);
    for(int j=0;j<n;j++)w.Write((short)(6200*Math.Sin(2*Math.PI*880*j/44100)*Math.Min(1.0,Math.Min(j,n-j)/500.0)));
    w.Flush();ms.Position=0;return new System.Media.SoundPlayer(ms);
 }
 long beepAt;
 void CheckCue(){
    if(beepAt==0||Program.Now<beepAt)return;
    beepAt=0;
    if(flow!=null&&flow.State==Mode.Test&&!flow.Busy&&!flow.Checking&&!flow.Pending)try{cue.Play();}catch(Exception){}
 }
 readonly CheckBox auto;
 readonly TextBlock connection,system,title,info,first,second;
 readonly StackPanel options;
 readonly Border results;
 readonly PathShape mic,slash;
 static readonly Brush Green=new SolidColorBrush(Color.FromRgb(143,231,198));
 static readonly Brush Red=new SolidColorBrush(Color.FromRgb(255,151,143));
 static readonly Brush Grey=new SolidColorBrush(Color.FromRgb(186,194,206));
 Device device;
 Controller flow;
 long retry,serial,nextCheck,lastReport=-10000;
 bool closing,asking,setting,follow=true,allow,sleeping;
 Indicator indicator;
 long recoverAt;
 void Watch(){
    if(flow==null)return;
    flow.Follow(allow,Program.Now);
    recoverAt=0;follow=true;
    Clear();
 }
 public void Run(bool hidden){
    allow=Preferences.AutoOpen;
    indicator=new Indicator(()=>Post(Show),()=>Post(()=>Application.Current.Shutdown()));
    SystemEvents.PowerModeChanged+=Power;SystemEvents.SessionSwitch+=Session;
    View.Closing+=(s,e)=>{if(!closing){e.Cancel=true;Hide();}};
    View.StateChanged+=(s,e)=>{if(View.WindowState==WindowState.Minimized)Hide();};
    timer.Start();Update();if(!hidden)Show();
 }
 void Hide(){
    View.Hide();
    if(flow!=null&&(flow.State==Mode.Done||flow.State==Mode.Ready)){
       try{Watch();Render();}catch(Exception){Disconnect("Opnieuw verbinden…");}
    }
 }
 public void Show(){
    if(closing)return;
    if(!View.IsVisible){View.Show();Render();}
    View.WindowState=WindowState.Normal;
    View.Activate();
 }
 public void End(){
    if(closing)return;
    closing=true;timer.Stop();cue.Dispose();
    SystemEvents.PowerModeChanged-=Power;SystemEvents.SessionSwitch-=Session;
    Disconnect("");if(indicator!=null){indicator.Dispose();indicator=null;}
 }
 string error="Wachten op de USB-verbinding…";
 public PanelWindow(){
    using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("AraSync.Main.xaml"))View=(Window)XamlReader.Load(stream);
    connection=Part<TextBlock>("Connection");system=Part<TextBlock>("SystemState");
    title=Part<TextBlock>("Title");info=Part<TextBlock>("Info");options=Part<StackPanel>("Calibration");
    first=Part<TextBlock>("First");second=Part<TextBlock>("Second");results=Part<Border>("Results");
    mic=Part<PathShape>("Mic");slash=Part<PathShape>("Slash");
    on=Part<RadioButton>("On");off=Part<RadioButton>("Off");
    test=Part<Button>("Test");link=Part<Button>("Link");pause=Part<Button>("Pause");auto=Part<CheckBox>("Auto");
    on.Checked+=(s,e)=>Render();off.Checked+=(s,e)=>Render();
    test.Click+=(s,e)=>{
       if(flow!=null&&flow.Pending){
          if(Program.Now-lastReport<700)return;
          try{flow.Confirm(Program.Now);Render();}catch(Exception){Disconnect("Instellen mislukt.");}
          return;
       }
       if(flow!=null&&flow.State==Mode.Done){Reset("Kies de stand van het lampje.");return;}
       Start(true);
    };
    link.Click+=(s,e)=>{
       if(flow!=null&&flow.State==Mode.Done){
          try{Watch();Render();}catch(Exception){Disconnect("Controleer de USB-verbinding.");}
          return;
       }
       Start(false);
    };
    pause.Click+=(s,e)=>{
       if(flow==null)return;
       follow=false;recoverAt=beepAt=0;
       Reset("Kies de stand van het lampje om opnieuw te koppelen.");
    };
    auto.Checked+=(s,e)=>ChangeAuto(true);
    auto.Unchecked+=(s,e)=>ChangeAuto(false);
    timer.Tick+=(s,e)=>Update();
    Render();
 }
 void ChangeAuto(bool value){
    if(setting||closing||flow==null)return;
    var current=flow;var start=serial;
    if(value&&(!Ask("Wil je dat de AKG-knop de microfoon ook na een herstart kan aanzetten? Een gemiste druk kan de lampstand en Windows laten verschillen.")||start!=serial||current!=flow||current.State!=Mode.Linked)){
       Render();return;
    }
    try{Preferences.AutoOpen=value;allow=value;flow.AllowOpen(value);}
    catch(Exception){MessageBox.Show("Opslaan van de instelling is mislukt.","Ara Sync");}
    Render();
 }
 bool Ask(string text){
    asking=true;
    try{return MessageBox.Show(View,text,"Ara Sync",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;}
    finally{asking=false;}
 }
 void Power(object sender,PowerModeChangedEventArgs e){
    if(e.Mode==PowerModes.StatusChange)return;
    Post(()=>{sleeping=e.Mode==PowerModes.Suspend;Disconnect("Pauze tijdens slaapstand.");});
 }
 void Session(object sender,SessionSwitchEventArgs e){
    if(e.Reason==SessionSwitchReason.SessionUnlock||e.Reason==SessionSwitchReason.ConsoleConnect)
       Post(()=>{sleeping=false;Disconnect("Opnieuw verbinden…");});
 }
 void Post(Action job){
    if(!View.Dispatcher.HasShutdownStarted)View.Dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(()=>{if(!closing)job();}));
 }
 void Clear(){on.IsChecked=false;off.IsChecked=false;}
 void Reset(string msg){
    if(flow!=null)flow.Pause(msg);
    Clear();Render();
 }
 void Disconnect(string message){
    var old=device;device=null;flow=null;retry=Program.Now+1500;
    Clear();serial++;error=message;recoverAt=beepAt=0;follow=true;
    if(old!=null)old.Dispose();
    if(!closing)Render();
 }
 void Open(){
    var d=new Device();device=d;
    flow=new Controller(d);lastReport=Program.Now;Watch();
    d.Listen((bytes,t)=>Post(()=>{
       if(device!=d)return;
       serial++;lastReport=Program.Now;
       if(flow.State==Mode.Done){flow.Follow(allow,t);recoverAt=0;follow=true;Clear();}
       flow.Report(bytes,t,lastReport);
       timer.Interval=TimeSpan.FromMilliseconds(60);
       if(flow.State==Mode.Ready)Clear();
       Render();
    }),()=>Post(()=>{if(device==d)Disconnect("AKG losgekoppeld.");}));
 }
 void Start(bool isTest){
    if(asking||device==null||flow.State!=Mode.Ready||flow.Busy||Program.Now-lastReport<700)return;
    if(on.IsChecked!=true&&off.IsChecked!=true)return;
    try{
       bool ledOn=on.IsChecked==true;
       var d=device;long start=serial;bool before=d.Muted;
       if(isTest){
           string initial=ledOn?"gedempt":"aangezet";
           if(!Ask("De AKG wordt nu in Windows "+initial+". Druk één keer per piep. Je wijzigt de demping voor alle apps en kunt hoorbaar zijn. Bij voortijdig stoppen blijft de laatste stand actief. Test starten?"))return;
       }else if(!ledOn&&before&&!Ask("Mag Windows de AKG-microfoon nu aanzetten voor alle apps?"))return;
       if(d!=device||start!=serial||before!=d.Muted){Reset("Status veranderd. Controleer het lampje.");return;}
       flow.Start(ledOn,isTest,Program.Now);
       follow=true;recoverAt=0;
       if(!isTest)flow.AllowOpen(allow);
       beepAt=isTest?Program.Now+1500:0;Clear();Render();
    }catch(Exception){Disconnect("Instellen mislukt. Controleer de Windows-invoer.");}
 }
 void Update(){
    long t=Program.Now;
    if(sleeping||closing||(device==null&&t<retry))return;
    try{
       if(device==null)Open();
       if(t>=nextCheck){
          if(Device.PathForAra()!=device.Path)throw new IOException();
          nextCheck=t+4000;
       }
       Mode previous=flow.State;int oldCount=flow.Count;
       flow.Tick(Program.Now);
       if(flow.State==Mode.Test&&oldCount==0&&flow.Count==1)beepAt=Program.Now+2200;
       if(flow.State==Mode.Ready&&follow&&!asking){
          if(!allow&&flow.Message!=null&&flow.Message.StartsWith("Windows blijft")){
             follow=false;
             if(indicator!=null)Show();
          }else if(recoverAt==0)recoverAt=t+1500;
          else if(t>=recoverAt&&!flow.Busy&&t-lastReport>1200)Watch();
       }
       if(flow.State==Mode.Done&&!View.IsVisible)Watch();
       timer.Interval=TimeSpan.FromMilliseconds(flow.Busy||flow.State==Mode.Test?60:400);
       CheckCue();
       if(previous!=flow.State&&flow.State==Mode.Ready)Clear();
       Render();
    }catch(Exception){Disconnect("Controleer of één AKG Ara is aangesloten en ingeschakeld.");}
 }
 static Visibility If(bool x){return x?Visibility.Visible:Visibility.Collapsed;}
 static void Row(TextBlock field,bool? value,bool checking){
    field.Text=value.HasValue?(value.Value?"✓  Gedempt":"✓  Niet gedempt"):(checking?"Controleren…":"Nog niet getest");
    field.Foreground=value.HasValue?Green:Grey;
 }
 void Render(){
    if(indicator!=null)indicator.Set(flow);
    if(!View.IsVisible&&indicator!=null)return;
    bool live=flow!=null;
    bool muted=live&&flow.Muted;
    bool ready=live&&flow.State==Mode.Ready;
    bool running=live&&flow.State==Mode.Test;
    bool done=live&&flow.State==Mode.Done;
    bool linked=live&&flow.State==Mode.Linked;
    connection.Text=!live?"Niet verbonden":running?"Test loopt":linked?"Knop gekoppeld":"USB verbonden";
    connection.Foreground=live?Green:Grey;
    system.Text=live?(muted?"Gedempt":"Niet gedempt"):"Onbekend";
    mic.Stroke=system.Foreground=!live?Grey:muted?Red:Green;
    slash.Visibility=If(muted);
    options.Visibility=If(ready);
    options.IsEnabled=ready&&!flow.Busy&&Program.Now-lastReport>=700;
    bool pending=running&&flow.Pending;
    test.Visibility=If(ready||done||pending);
    link.Visibility=If(ready||done);
    test.IsEnabled=link.IsEnabled=done||(pending&&Program.Now-lastReport>=700)||(options.IsEnabled&&(on.IsChecked==true||off.IsChecked==true));
    auto.Visibility=If(linked);pause.Visibility=If(linked||running);
    setting=true;auto.IsChecked=linked&&flow.AutoOpen;setting=false;
    auto.IsEnabled=linked&&!flow.Busy;
    results.Visibility=If(running||done);
    if(running||done){
       Row(first,flow.Results[0],flow.Checking&&flow.Count==0);
       Row(second,flow.Results[1],flow.Checking&&flow.Count==1);
    }
    test.Content=pending?(flow.NextMute?"Lampje brandt · Windows dempen":"Lampje uit · Microfoon aanzetten"):done?"Opnieuw testen":"Windows-test starten";
    link.Content=done?"Knop blijven gebruiken":"Knop koppelen zonder test";
    pause.Content=running?"Test stoppen":"Lampje opnieuw instellen of testen";
    if(!live){
       title.Text="Sluit je AKG Ara aan";info.Text=error;
    }else if(ready){
       title.Text="Brandt het mute-lampje op je AKG?";
       info.Text=flow.Message??"Druk tijdens de test bij elke piep één keer. Je wijzigt de demping in Windows voor alle apps.";
    }else if(pending){
       title.Text=flow.NextMute?"Brandt het lampje nu?":"Is het lampje nu uit?";
       info.Text=flow.Message+" Bevestig alleen als de lampstand klopt.";
    }else if(running){
       title.Text=flow.Checking?"Windows-status controleren…":flow.Count==0?"Druk één keer op de AKG-knop":"Druk nog één keer op de AKG-knop";
       info.Text=flow.Checking?"Wacht even met opnieuw drukken.":(muted?"De microfoon gaat aan in Windows.":"De microfoon wordt gedempt in Windows.");
    }else if(done){
       title.Text=flow.Manual?"Test afgerond met hulp":"Windows-test geslaagd";
       info.Text=flow.Manual?"Windows heeft beide standen bevestigd. Een knopdruk vroeg handmatige bevestiging.":"Beide standen zijn bevestigd. De knop blijft gekoppeld.";
    }else{
       title.Text="Gebruik de knop op je AKG";
       info.Text=flow.AutoOpen?"De knop zet de microfoon aan en uit in Windows.":"De knop dempt de microfoon. Aanzetten vraagt bevestiging.";
    }
    View.Title=running?"Ara Sync 4 · Test loopt":linked?"Ara Sync 4 · "+system.Text:"Ara Sync 4";
 }
}
}
