using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using Steamworks;
using static UnityEngine.Mathf;
namespace Clinic {
public partial class ClinicGame {
 const int Magic=0x57430503;
 sealed class Pawn {
  public int slot,ack,eventAck,gesture,poseID,steps,lands;
  public ulong id;public float seen;
  public MedicMotor sim;public MedicView visual;public Command cmd;
  public Sample old,next;public bool ready;public float arrival;
 }
 struct Sample{
  public Vector3 pos,vel;
  public float yaw,pitch,crouch,phase,lean,land;
  public int slot,steps,lands,poseID,gesture;
  public bool ground;
 }
 struct History{public int seq;public Vector3 pos;}
 readonly History[] history=new History[256];
 readonly Pawn[] people=new Pawn[4];
 readonly Dictionary<ulong,Vector3> seats=new Dictionary<ulong,Vector3>();
 int sequence,lastFrame,eventNum,localPose,localGesture;float sendAt;
 Command pending;Vector3 debt;
 int Bits(Command c)=>(c.jump?1:0)|(c.use?2:0)|(c.drop?4:0)|(c.gesture<<3);
 void DestroyPeer(int i){
  var p=people[i];if(p==null)return;
  if(p.sim!=null){
   if(owner==i){owner=-1;caseVelocity=Vector3.zero;serial++;}
   seats[p.id]=p.sim.Position;Destroy(p.sim.cc.gameObject);
  }
  Destroy(p.visual.body);people[i]=null;
  Debug.Log("CLINIC LEFT "+i);
 }
 void ClearPeers(){for(int i=0;i<4;i++)DestroyPeer(i);seats.Clear();}
 Pawn Connect(ulong id){
  int slot=Array.FindIndex(people,1,p=>p==null);if(slot<1)return null;
  var p=new Pawn{id=id,slot=slot,seen=Now,sim=new MedicMotor(new GameObject("Guest "+slot)),visual=new MedicView(actor,false)};
  var pos=seats.TryGetValue(id,out var point)?point:new Vector3(slot==2?-1.2f:1.2f,.02f,slot==3?-1.25f:0);
  p.sim.Warp(pos);people[slot]=p;Debug.Log("CLINIC JOINED "+slot+" restored="+seats.ContainsKey(id));return p;
 }
 static void Put(BinaryWriter w,Vector3 v){w.Write(v.x);w.Write(v.y);w.Write(v.z);}
 static Vector3 Get(BinaryReader b)=>new Vector3(b.ReadSingle(),b.ReadSingle(),b.ReadSingle());
 static float Number(BinaryReader b,float min,float max){
  float f=b.ReadSingle();if(!(f>=min&&f<=max))throw new InvalidDataException();return f;
 }
 void Accept(ulong id,byte[] data){
  if(data.Length<10||data.Length>1000)return;
  try{
   using var b=new BinaryReader(new MemoryStream(data,false));if(b.ReadInt32()!=Magic)return;
   int type=b.ReadByte(),seq=b.ReadInt32();if(seq<1)return;
   if(hosting&&type==1){
    var cmd=new Command{x=Number(b,-1,1),z=Number(b,-1,1),yaw=Number(b,-360,360),pitch=Number(b,-85,85),lean=Number(b,-1,1)};
    byte flags=b.ReadByte();cmd.sit=(flags&1)!=0;cmd.run=(flags&2)!=0;cmd.sprint=(flags&4)!=0;
    int stamp=b.ReadInt32(),bits=b.ReadByte();if(stamp<0||stamp>seq||(bits>>3)>5)return;
    var p=Array.Find(people,q=>q!=null&&q.id==id)??Connect(id);
    if(p!=null&&seq<=p.ack&&Now-p.seen>1&&seq<45){DestroyPeer(p.slot);p=Connect(id);}
    if(p==null||seq<=p.ack)return;
    p.seen=Now;p.ack=seq;
    if(stamp>p.eventAck){
     p.eventAck=stamp;p.cmd.jump|=(bits&1)!=0;p.cmd.use|=(bits&2)!=0;p.cmd.drop|=(bits&4)!=0;
     if((bits>>3)!=0){p.poseID++;p.gesture=bits>>3;p.visual.Emote(p.gesture);}
    }
    cmd.jump=p.cmd.jump;cmd.use=p.cmd.use;cmd.drop=p.cmd.drop;p.cmd=cmd;
   }else if(!hosting&&type==2&&seq>lastFrame){
    int me=b.ReadByte();if(me<1||me>3)return;
    int ack=b.ReadInt32(),eack=b.ReadInt32();if(ack<0||ack>sequence||eack<0||eack>ack)return;
    var obj=Get(b);int holder=b.ReadInt32();bool done=b.ReadBoolean();int code=b.ReadInt32();int mask=b.ReadByte();
    if(!(obj.sqrMagnitude<10000)||holder< -1||holder>3||(mask&(1<<me))==0)return;
    for(int i=0;i<4;i++){
     if((mask&(1<<i))==0){DestroyPeer(i);continue;}
     var a=new Sample{slot=i,pos=Get(b),vel=Get(b),yaw=Number(b,-360,360),pitch=Number(b,-85,85),crouch=Number(b,0,1),phase=Number(b,0,1e9f),lean=Number(b,-1,1),land=Number(b,0,1),ground=b.ReadBoolean(),steps=b.ReadInt32(),lands=b.ReadInt32(),poseID=b.ReadInt32(),gesture=b.ReadByte()};
     if(!(a.pos.sqrMagnitude<10000&&a.vel.sqrMagnitude<1000))return;
     if(i==me){
      DestroyPeer(i);
      if(self!=me||lastFrame==0||Now-last>3){motor.Warp(a.pos);debt=Vector3.zero;Debug.Log("CLINIC SYNC player "+me);}
      else{
       var old=history[ack%history.Length];
       if(old.seq==ack&&ack>0){
        debt=Vector3.ClampMagnitude(a.pos-old.pos,2);
        if(debt.magnitude>1.6f){motor.Warp(a.pos);debt=Vector3.zero;}
       }
      }
     }else{
      var p=people[i]??(people[i]=new Pawn{slot=i,visual=new MedicView(actor,false)});
      if(p.ready){
       if(a.steps!=p.next.steps||a.lands!=p.next.lands)fx.Step(a.pos,a.yaw,a.steps%2==0?1:-1,a.vel.magnitude,a.lands!=p.next.lands);
       if(a.poseID!=p.next.poseID){p.visual.Emote(a.gesture);Debug.Log("CLINIC EMOTE "+i+" "+a.gesture);}
      }
      p.old=p.ready?p.next:a;p.next=a;p.arrival=Now;p.ready=true;
     }
    }
    if(serial!=code)Debug.Log("CLINIC EVENT "+code+" owner="+holder+" done="+done);
    if(eack>=eventNum)pending=default;
    casePos=obj;serial=code;owner=holder;delivered=done;
    lastFrame=seq;last=Now;self=me;status="В смене • игрок "+(me+1);
   }
  }catch(IOException){}catch(InvalidDataException){}
 }
 void InputPacket(Command c){
  bool act=Bits(c)!=0;
  if(act){pending=c;eventNum=sequence+1;}
  if(Now<sendAt&&!act)return;
  sendAt=Now+.027f;sequence++;history[sequence%history.Length]=new History{seq=sequence,pos=motor.Position};
  using var m=new MemoryStream(48);using var w=new BinaryWriter(m);
  w.Write(Magic);w.Write((byte)1);w.Write(sequence);w.Write(c.x);w.Write(c.z);w.Write(c.yaw);w.Write(c.pitch);w.Write(c.lean);
  w.Write((byte)((c.sit?1:0)|(c.run?2:0)|(c.sprint?4:0)));w.Write(eventNum);w.Write((byte)Bits(pending));
  wire.Send(0,m.ToArray(),act);
 }
 void SnapshotPacket(){
  if(Now<sendAt)return;sendAt=Now+.033f;sequence++;
  int mask=1;for(int i=1;i<4;i++)if(people[i]!=null)mask|=1<<i;
  for(int j=1;j<4;j++){
   var to=people[j];if(to==null)continue;
   using var m=new MemoryStream(380);using var w=new BinaryWriter(m);
   w.Write(Magic);w.Write((byte)2);w.Write(sequence);w.Write((byte)j);w.Write(to.ack);w.Write(to.eventAck);
   Put(w,casePos);w.Write(owner);w.Write(delivered);w.Write(serial);w.Write((byte)mask);
   for(int i=0;i<4;i++){
    if((mask&(1<<i))==0)continue;
    var p=people[i];var sim=i==0?motor:p.sim;
    Put(w,sim.Position);Put(w,sim.velocity);w.Write(sim.yaw);w.Write(sim.pitch);w.Write(sim.crouch);w.Write(sim.phase);w.Write(sim.lean);w.Write(sim.land);w.Write(sim.ground);
    w.Write(sim.steps);w.Write(sim.landings);w.Write(i==0?localPose:p.poseID);w.Write((byte)(i==0?localGesture:p.gesture));
   }
   wire.Send(to.id,m.ToArray(),false);
  }
 }
 partial void Pump(ref Command c,float dt){
  if(steam)SteamClient.RunCallbacks();
  if(menu||overlay)c=new Command{yaw=motor.yaw,pitch=motor.pitch};
  if(wire==null)return;
  if(testing!="")TestDrive(ref c);
  if(!muted)wire.Read();
  if(hosting){
   for(int i=1;i<4;i++){
    var p=people[i];if(p==null)continue;
    if(Now-p.seen>3f){DestroyPeer(i);continue;}
    var cmd=p.cmd;if(Now-p.seen>.24f)cmd=new Command{yaw=cmd.yaw,pitch=cmd.pitch};
    var sim=p.sim;int ticks=Max(1,CeilToInt(dt*90));
    for(int k=0;k<ticks;k++){sim.Tick(cmd,dt/ticks);cmd.jump=false;}
    Interact(i,sim.Position,cmd);
    if(p.steps!=sim.steps||p.lands!=sim.landings)fx.Step(sim.Position,sim.yaw,sim.steps%2==0?1:-1,sim.velocity.magnitude,p.lands!=sim.landings);
    p.steps=sim.steps;p.lands=sim.landings;
    p.visual.Pose(sim.Position,sim.yaw,sim.velocity.magnitude,sim.crouch,sim.phase,dt);
    p.cmd.jump=p.cmd.use=p.cmd.drop=false;
   }
  }else{
   if(Now-last>3){status="Восстановление связи…";if(Now-last>15&&testing==""){Leave("Хост вышел • одиночная смена");return;}}
   if(self<0)c=default;
   var change=debt*(1-Exp(-dt*12));if(change.sqrMagnitude>.0000001f){motor.Correct(change);debt-=change;}
   for(int i=0;i<4;i++){
    var p=people[i];if(p==null)continue;
    float t=Clamp01((Now-p.arrival)/.041f);
    var s=p.next;var pos=Vector3.Lerp(p.old.pos,s.pos,t)+s.vel*Clamp(Now-p.arrival-.041f,0,.044f);
    p.visual.Pose(pos,LerpAngle(p.old.yaw,s.yaw,t),s.vel.magnitude,Lerp(p.old.crouch,s.crouch,t),Lerp(p.old.phase,s.phase,t),dt);
   }
  }
 }
 partial void Broadcast(Command c,float dt){
  if(wire==null||muted)return;
  if(hosting){if(c.gesture!=0){localPose++;localGesture=c.gesture;}SnapshotPacket();}
  else InputPacket(c);
 }
 void GuestBones(float dt){
  foreach(var p in people){
   if(p==null)continue;
   if(p.sim!=null)p.visual.Solve(p.sim.velocity,p.sim.ground,p.sim.lean,p.sim.pitch,p.sim.land,dt);
   else p.visual.Solve(p.next.vel,p.next.ground,p.next.lean,p.next.pitch,p.next.land,dt);
  }
 }
}
}
