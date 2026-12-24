using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
namespace Clinic {
[System.Serializable] public struct Command {
 public float x,z,yaw,pitch,lean;
 public bool sit,jump,run,sprint,use,drop;
 public int gesture;
 public static Command Read(float yaw,float pitch,float sensitivity,float padRate){
  var c=new Command{yaw=yaw,pitch=pitch};var k=Keyboard.current;var m=Mouse.current;var g=Gamepad.current;
  if(k!=null){
   c.x=(k.dKey.isPressed?1:0)-(k.aKey.isPressed?1:0);c.z=(k.wKey.isPressed?1:0)-(k.sKey.isPressed?1:0);
   c.lean=(k.eKey.isPressed?1:0)-(k.qKey.isPressed?1:0);
   c.run=k.leftShiftKey.isPressed;c.sprint=k.leftAltKey.isPressed;c.sit=k.leftCtrlKey.isPressed||k.cKey.isPressed;
   c.use=k.fKey.wasPressedThisFrame;c.drop=k.gKey.wasPressedThisFrame;c.jump=k.spaceKey.wasPressedThisFrame;
   for(int i=0;i<5;i++)if(k[(Key)((int)Key.Digit1+i)].wasPressedThisFrame)c.gesture=i+1;
  }
  Vector2 stick=new Vector2(c.x,c.z),look=m!=null?m.delta.ReadValue()*sensitivity:Vector2.zero;
  if(g!=null){
   var s=g.leftStick.ReadValue();if(s.sqrMagnitude>stick.sqrMagnitude)stick=s;
   var r=g.rightStick.ReadValue();look+=r*(.36f+.64f*r.magnitude)*Time.unscaledDeltaTime*padRate;
   c.run|=g.leftStickButton.isPressed||g.rightTrigger.isPressed;c.sprint|=g.rightTrigger.ReadValue()>.82f;
   c.sit|=g.buttonEast.isPressed;c.jump|=g.buttonSouth.wasPressedThisFrame;c.use|=g.buttonWest.wasPressedThisFrame;
   c.drop|=g.buttonNorth.wasPressedThisFrame;
   if(g.leftShoulder.isPressed||g.rightShoulder.isPressed)c.lean=(g.leftShoulder.isPressed?-1:0)+(g.rightShoulder.isPressed?1:0);
   if(g.dpad.up.wasPressedThisFrame)c.gesture=1;if(g.dpad.right.wasPressedThisFrame)c.gesture=2;
   if(g.dpad.down.wasPressedThisFrame)c.gesture=3;if(g.dpad.left.wasPressedThisFrame)c.gesture=4;
   if(g.rightStickButton.wasPressedThisFrame)c.gesture=5;
  }
  stick=Vector2.ClampMagnitude(stick,1);c.x=stick.x;c.z=stick.y;c.yaw=Repeat(yaw+look.x,360);c.pitch=Clamp(pitch-look.y,-84,83);
  return c;
 }
}
public sealed class MedicMotor {
 public const float Radius=.292f,Height=1.83f,Low=1.24f;
 public readonly CharacterController cc;
 public Vector3 velocity,delta;public float yaw,pitch,lean,crouch,air,phase,land;
 public bool ground;public int jumps,landings,steps;public float impact;
 float grace,queue,vy;bool launch;
 public MedicMotor(GameObject o){
  o.layer=8;cc=o.AddComponent<CharacterController>();cc.radius=Radius;cc.height=Height;cc.center=Vector3.up*(Height/2);
  cc.skinWidth=.026f;cc.stepOffset=.28f;cc.minMoveDistance=0;cc.slopeLimit=47;cc.enableOverlapRecovery=true;
 }
 public Vector3 Position=>cc.transform.position;
 public void Warp(Vector3 to){
  cc.enabled=false;cc.transform.position=to;cc.enabled=true;
  velocity=delta=Vector3.zero;ground=false;launch=false;vy=air=queue=grace=0;
 }
 public void Correct(Vector3 e){cc.Move(e);}
 public void Tick(Command c,float dt){
  var before=Position;var was=ground;impact=0;yaw=c.yaw;pitch=c.pitch;
  bool down=c.sit;
  if(!down&&crouch>.001f)down=Physics.CheckCapsule(before+Vector3.up*(Low-Radius),before+Vector3.up*(Height-Radius),Radius-.015f,1,QueryTriggerInteraction.Ignore);
  crouch=MoveTowards(crouch,down?1:0,dt*(down?6.4f:5.4f));cc.height=Lerp(Height,Low,crouch);cc.center=Vector3.up*(cc.height*.5f);
  var rot=Quaternion.Euler(0,yaw,0);
  float side=Clamp(c.lean,-1,1);
  if(Abs(side)>.02f&&Physics.SphereCast(before+Vector3.up*(cc.height-.18f),.11f,rot*Vector3.right*Sign(side),out var hit,.33f,1,QueryTriggerInteraction.Ignore))side*=Clamp01((hit.distance-.035f)/.33f);
  lean=Lerp(lean,side,1-Exp(-dt*15));
  float max=Lerp(c.sprint&&c.z>.15f?5.55f:c.run||c.sprint?3.65f:1.86f,1.12f,crouch);
  var dir=Vector3.ClampMagnitude(new Vector3(c.x,0,c.z),1);
  var aim=rot*dir*(max*(1-.22f*Abs(lean))*(1-.17f*Max(0,-dir.z)));
  float accel=ground?(dir.sqrMagnitude<.001f?29:Vector3.Dot(aim,velocity)<0?33:c.sprint?19:23):7.2f;
  velocity=Vector3.MoveTowards(velocity,aim,dt*accel);
  if(was)grace=.105f;else grace=Max(0,grace-dt);
  queue=c.jump?.135f:Max(0,queue-dt);
  if(queue>0&&grace>0&&crouch<.31f&&!down){
   vy=5.8f;grace=queue=0;launch=true;jumps++;
  }
  float g=vy<0?21.6f:18.4f;
  vy=was&&!launch?-2.5f:Max(-23,vy-dt*g);
  var flags=cc.Move((velocity+Vector3.up*vy)*dt);
  if((flags&CollisionFlags.Above)!=0)vy=Min(0,vy);
  ground=(flags&CollisionFlags.Below)!=0&&vy<=0;
  if(!ground&&was&&!launch&&vy<0&&Physics.SphereCast(Position+Vector3.up*.33f,.27f,Vector3.down,out var contact,.234f,1,QueryTriggerInteraction.Ignore)&&contact.normal.y>.69f)
    ground=(cc.Move(Vector3.down*Max(.01f,contact.distance-.046f))&CollisionFlags.Below)!=0;
  delta=Position-before;delta.y=0;
  if(ground){
   if(!was&&air>.065f){impact=Abs(vy);land=Clamp01(impact/8);landings++;}
   vy=0;air=0;launch=false;
   float prev=phase;
   phase+=delta.magnitude/Lerp(Lerp(1.13f,2.02f,InverseLerp(1.7f,5.55f,velocity.magnitude)),.76f,crouch);
   if(FloorToInt(phase*2)!=FloorToInt(prev*2))steps++;
  }else air+=dt;
  land*=Exp(-dt*11);
 }
}
}
