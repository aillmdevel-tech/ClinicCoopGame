using System.IO;
using System.Linq;
using UnityEngine;
namespace Clinic {
public partial class ClinicGame{
 bool relay,carried;
 bool muted;float startAt,since=-1;int testStage;bool shot,got,held,again;float completed=-1;int maxGuests;
 void TestStart(){relay=Arg("handoff")=="yes";startAt=Now;Debug.Log("CLINIC TEST "+testing);}
 void TestDrive(ref Command c){
  c=default;
  float t=Now-startAt;
  int count=people.Count(p=>p!=null);
  maxGuests=Mathf.Max(count,maxGuests);
  if(self>=0&&since<0)since=Now;
  float s=Now-since;
  if(self>=0&&testing=="1"){
   if(s<1.4f){c.z=motor.Position.z<1.65f?1:0;c.x=motor.Position.x>.66f?-.58f:0;}
   if(s>1.4f&&testStage==0){c.use=true;c.gesture=2;testStage++;}
   if(owner==self){held=true;
    if(s>2.2f&&s<4&&testStage==1){c.drop=true;testStage++;}
    if(testStage>=3){
     c.z=motor.Position.z<15.9f?1:0;c.run=true;
     if(motor.Position.z>=6.45f&&testStage==3){c.jump=true;testStage++;}
     if(motor.Position.z>15.64f&&testStage==4){c.use=true;testStage++;}
    }
   }
   if(!relay&&testStage==2&&s>3){
    c.z=casePos.z-motor.Position.z>.84f?1:0;
    if(s>4.1f&&Vector3.Distance(casePos,motor.Position)<2){c.use=true;testStage++;}
   }
  }
  if(self>=0&&testing=="3"){
   if(testStage==0&&serial>=2&&owner<0){
    var diff=casePos-motor.Position;
    c.z=diff.z>.85f?1:0;
    c.x=Mathf.Clamp(diff.x*2,-1,1);
    if(diff.magnitude<1.3f&&diff.y<.5f){c.use=true;testStage++;}
   }
   if(owner==self){
    held=true;
    c.z=motor.Position.z<15.9f?1:0;c.run=true;
    if(motor.Position.z>=6.45f&&testStage==1){c.jump=true;testStage++;}
    if(s>8.5f&&motor.Position.z>15.64f&&testStage==2){c.use=true;testStage++;}
   }
  }
  if(owner==self&&self>=0&&!carried&&serial==3&&motor.Position.z>9.6f){carried=true;Snapshot("carry");}
  if(self>=0&&testing=="2"){
   if(s<.9f)c.z=1;
   if(s>.7f&&testStage==0){c.jump=true;c.gesture=1;testStage++;}
   muted=relay?s>3.25f&&s<7.15f:s>1.8f&&s<5.7f;
   if(s>(relay?7.8f:6.5f)&&Now-last<.5f)again=true;
  }
  if(hosting){
   if(maxGuests>0&&testStage==0){c.gesture=3;testStage++;}
   if(count==(relay?3:2)&&testStage==1)testStage++;
   if(count==(relay?2:1)&&testStage==2)testStage++;
   if(count==(relay?3:2)&&testStage==3){again=true;testStage++;}
  }
  if(!shot&&count>=1&&s>(hosting?3:.75f)){shot=true;Snapshot("peers");}
  got|=owner>=0;
  if(delivered&&completed<0){completed=Now;Snapshot("complete");}
  if(t>38||(completed>=0&&Now-completed>(hosting?3f:1.1f)&&(!hosting&&testing!="2"||again))){
   bool ok=delivered&&serial>=4&&maxGuests==(relay?3:2)&&(testing=="1"||testing=="3"?held:again);
   string result=$"CLINIC TEST {(ok?"PASS":"FAIL")} {testing} events={serial} maxGuests={maxGuests} restore={again} stage={testStage} case={casePos} pos={motor.Position} jumps={motor.jumps} t={t}";
   Debug.Log(result);File.WriteAllText(Path.Combine(report,"result.txt"),result);Application.Quit(ok?0:6);
  }
 }
}
}
