using System;
using System.Linq;

namespace AraSync {
enum Result { None, Press, Ambiguous }
// Verified on this Ara: byte 10 is 03 or 00 at button-down, 03 at release.
// The two reports are not necessarily identical. Neither reports absolute mute.
sealed class PairDetector {
 static readonly byte[] Signature = {1,0,0,0,0,0x20,0x83,0x85,8,0,3,0x80,0,0,0,0};
 public string Reason {get;private set;}
 long first=-1,second=-1,last=-10000;
 public bool Busy { get {return first>=0;} }
 public void Reset(){first=second=-1;last=-10000;}
 Result Fail(string reason){Reason=reason;Reset();return Result.Ambiguous;}
 public Result Feed(byte[] b,long t){
    if(b==null||b.Length!=16)return Fail("Onbekend berichtformaat.");
    for(int j=0;j<16;j++){
       if(b[j]==Signature[j] || (j==10&&b[j]==0))continue;
       return Fail("Afwijkende knopcode op positie "+j+" ("+b[j].ToString("X2")+").");
    }
    if(t<last)return Fail("Volgorde van de knopberichten klopt niet.");
    if(second>=0)return Fail("Drie berichten vlak na elkaar.");
    if(first<0){
       if(t-last<750)return Fail("Te snel na elkaar gedrukt.");
       first=t;
    }else{
       if(b[10]!=3)return Fail("Onbekende code bij loslaten.");
       long interval=t-first;
       if(interval<32 || interval>900)return Fail("Afwijkende drukduur ("+interval+" ms).");
       second=t;
    }
    last=t;return Result.None;
 }
 public Result Tick(long t){
    if(first<0)return Result.None;
    if(t<last || t-last>1400)return Fail("Signaal te laat verwerkt.");
    if(second<0)return t-first>900 ? Fail("Tweede knopbericht ontbreekt.") : Result.None;
    if(t-second<260)return Result.None;
    first=second=-1;return Result.Press;
 }
}
sealed class Sync {
 public bool Active {get; private set;}
 public bool Expected {get; private set;}
 public bool AutoOpen {get; private set;}
 public bool Busy {get{return detector.Busy;}}
 public string Status {get;private set;}
 public int Presses {get;private set;}
 long lastCheck,armedAt;
 readonly PairDetector detector = new PairDetector();
 public void Pause(string text){
    detector.Reset();Active=false;AutoOpen=false;Status=text;
 }
 public void Align(bool ledOn,bool allowOpen,long now){
    detector.Reset();Active=true;Expected=ledOn;AutoOpen=allowOpen;armedAt=lastCheck=now;Status="Synchronisatie actief";
 }
 public void Report(byte[] report,long when,long now){
    if(when<armedAt||now-when>500||when>now){Pause("Vertraagd knopbericht ("+(now-when)+" ms).");return;}
    if(detector.Feed(report,when)==Result.Ambiguous)Pause(detector.Reason);
 }
 public void AllowOpen(bool allow){AutoOpen=Active&&allow;}
 public bool? Tick(bool muted,long now){
    if(Active && (now-lastCheck>1200 || now<lastCheck))Pause("Onderbroken. Controleer het lampje.");
    lastCheck=now;
    if(Active && muted!=Expected)Pause("De demping is buiten de app gewijzigd. Controleer het lampje.");
    Result r=detector.Tick(now);
    if(r==Result.Ambiguous)Pause(detector.Reason);
    if(r!=Result.Press)return null;
    Presses++;
    if(!Active)return null;
    if(Expected && !AutoOpen){
       Pause("Windows blijft gedempt. Kies de stand van het lampje en koppel opnieuw.");
       return null;
    }
    Expected=!Expected;
    return Expected;
 }
}

interface IMicrophone {
 bool Muted {get;}
 void Apply(bool desired, bool expected);
}
enum Mode { Ready, Test, Done, Linked }
sealed class Controller {
 readonly IMicrophone mic;
 readonly Sync sync=new Sync();
 public Controller(IMicrophone mic){this.mic=mic;Muted=mic.Muted;}
 public Mode State {get;private set;}
 public bool Muted {get;private set;}
 public bool AutoOpen {get{return sync.AutoOpen;}}
 public bool Busy {get{return sync.Busy;}}
 public string Message {get;private set;}
 public readonly bool?[] Results=new bool?[2];
 public int Count {get;private set;}
 public bool Checking {get{return verifyAt>0;}}
 long verifyAt,deadline;
 bool initial;
 public bool NextMute {get{return Count==0?!initial:initial;}}
 public bool Pending {get;private set;}
 public bool Manual {get;private set;}
 public void Pause(string reason){
    Pending=false;
    sync.Pause(reason);State=Mode.Ready;Message=reason;verifyAt=deadline=0;
 }
 public void Start(bool ledOn,bool test,long now){
    if(State!=Mode.Ready||sync.Busy||mic.Muted!=Muted)throw new InvalidOperationException();
    mic.Apply(ledOn,Muted);
    Muted=mic.Muted;
    if(Muted!=ledOn)throw new InvalidOperationException();
    Pending=Manual=false;Count=0;Results[0]=Results[1]=null;initial=ledOn;
    sync.Align(ledOn,test,now);
    State=test?Mode.Test:Mode.Linked;
    deadline=now+60000;Message=null;
 }
 // Reconnect and launch are read-only. Only a fresh, complete press may toggle the endpoint.
 public void Follow(bool allow,long now){
    Muted=mic.Muted;
    Pending=false;verifyAt=deadline=0;
    sync.Align(Muted,allow,now);State=Mode.Linked;
 }
 public void AllowOpen(bool yes){if(State==Mode.Linked)sync.AllowOpen(yes);}
 public void Continue(long now){
    if(State!=Mode.Done||mic.Muted!=Muted||Muted!=initial)return;
    sync.Align(initial,false,now);State=Mode.Linked;
 }
 void Uncertain(string reason){
    if(State!=Mode.Test){Pause(reason);return;}
    sync.Pause(reason);
    Message=reason;Pending=true;deadline=0;
 }
 public void Confirm(long now){
    if(State!=Mode.Test||!Pending||mic.Muted!=Muted)return;
    bool want=Count==0?!initial:initial;
    mic.Apply(want,Muted);
    Muted=mic.Muted;
    if(Muted!=want){Pause("Geen bevestiging van Windows.");return;}
    Pending=false;Manual=true;deadline=now+60000;verifyAt=now+450;
    sync.Align(want,true,now);
 }
 public void Report(byte[] b,long at,long now){
    if(Pending)return;
    if(State==Mode.Done||Checking){Pause("De knop is opnieuw ingedrukt. Controleer het lampje.");return;}
    sync.Report(b,at,now);
    if(State!=Mode.Ready&&!sync.Active)Uncertain(sync.Status);
 }
 public void Tick(long now){
    Muted=mic.Muted;
    if(State==Mode.Done){
       if(Muted!=initial)Pause("De demping is buiten de app gewijzigd.");
       return;
    }
    if(Pending){
       if(deadline==0)deadline=now+60000;
       if(now>=deadline)Pause("Test gestopt na 60 seconden.");
       return;
    }
    if(State==Mode.Test&&now>=deadline){ Pause("Test gestopt na 60 seconden zonder bevestiging.");return; }
    var desired=sync.Tick(Muted,now);
    if(State==Mode.Ready)return;
    if(!sync.Active){
       if(!Checking && sync.Status=="Tweede knopbericht ontbreekt.")Uncertain(sync.Status);
       else Pause(sync.Status);
       return;
    }
    if(desired.HasValue){
       if(!desired.Value&&!sync.AutoOpen)throw new InvalidOperationException();
       mic.Apply(desired.Value,Muted);
       Muted=mic.Muted;
       if(Muted!=desired.Value){Pause("Windows heeft de wijziging niet bevestigd.");return;}
       if(State==Mode.Test)verifyAt=now+450;
    }
    if(Checking && now>=verifyAt){
       verifyAt=0;
       if(Muted!=(Count==0?!initial:initial)){Pause("De teststand klopt niet meer.");return;}
       Results[Count++]=Muted;
       deadline=now+60000;
       if(Count==2){sync.Pause("");State=Mode.Done;}
    }
 }
}
}
