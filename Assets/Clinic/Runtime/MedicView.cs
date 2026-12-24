using UnityEngine;
using System.Linq;
using static UnityEngine.Mathf;
namespace Clinic {
public sealed class MedicView {
 public readonly GameObject body;public readonly Animator anim;
 public static readonly string[] Gestures={"","Wave","Like","Okay","Middle","Slap"};
 readonly Transform[,] fingers=new Transform[4,3];
 readonly Transform upper,fore,palm,mid,index,little;
 readonly Transform pelvis,spine;readonly Leg[] legs;
 bool fp;float gestureTime,blend,weight,clock,previousPhase;int gesture;
 public float show=>SmoothStep(0,1,Min(gestureTime*3,(duration-gestureTime)*3));
 public int signal=>gesture;
 float duration;
 public float sink;public float slip; public int planted;
 public MedicView(GameObject prefab,bool first){
  body=Object.Instantiate(prefab);anim=body.GetComponent<Animator>();anim.cullingMode=AnimatorCullingMode.AlwaysAnimate;
  var all=body.GetComponentsInChildren<Transform>();Transform Find(string key)=>all.First(t=>t.name==key&&!t.GetComponent<Renderer>());
  upper=Find("UpperArm.L");fore=Find("Forearm.L");palm=Find("Hand.L");
  for(int i=0;i<4;i++)for(int j=0;j<3;j++)fingers[i,j]=Find($"Digit{i}_{j}.L");
  mid=fingers[1,0];index=fingers[0,0];little=fingers[3,0];
  pelvis=Find("Pelvis");spine=Find("Chest");
  legs=new[]{new Leg(Find("Thigh.R"),Find("Shin.R"),Find("Foot.R"),1),new Leg(Find("Thigh.L"),Find("Shin.L"),Find("Foot.L"),-1)};
  Mode(first);anim.Play(state,0,0);anim.Update(0);
 }
 string state=>fp?"FP_Travel":"Travel";
 public void Mode(bool first){fp=first;body.GetComponent<WardRetroMotion>().SetFirstPerson(fp);anim.Play(state,0,Repeat(previousPhase,1));gestureTime=0;}
 public void Emote(int id){
  if(id<1||id>=Gestures.Length)return;
  gesture=id;duration=gestureTime=id==5?1.78f:id==1||id==3?2.68f:2.42f;
  anim.speed=1;anim.CrossFadeInFixedTime((fp?"FP_":"")+Gestures[id],.14f);
 }
 public void Pose(Vector3 at,float yaw,float speed,float crouch,float phase,float dt){
  body.transform.SetPositionAndRotation(at,Quaternion.Euler(0,yaw,0));
  blend=Lerp(blend,speed,1-Exp(-14*dt));weight=Lerp(weight,crouch,1-Exp(-18*dt));
  anim.SetFloat("Velocity",blend);anim.SetFloat("Lowered",weight);
  if(gestureTime>0){
   gestureTime-=dt;
   if(gestureTime<=0)anim.CrossFadeInFixedTime(state,.16f,0,Repeat(phase,1)*anim.GetCurrentAnimatorStateInfo(0).length);
  }else{
   var info=anim.GetCurrentAnimatorStateInfo(0);
   float rate=dt>0?Clamp((phase-previousPhase)/dt,0,3):0;
   anim.speed=Lerp(1,Clamp(rate*info.length,.42f,2.25f),InverseLerp(.07f,.8f,blend));
  }
  previousPhase=phase;
 }
 public void Solve(Vector3 vel,bool ground,float lean,float pitch,float landing,float dt){
  spine.rotation=Quaternion.AngleAxis(-lean*12,body.transform.forward)*Quaternion.AngleAxis(Clamp(pitch*.38f,-24,26),body.transform.right)*spine.rotation;
  if(!ground)clock=Min(.14f,clock+dt);else clock=Max(0,clock-dt*1.6f);
  pelvis.position-=Vector3.up*(.055f*landing+clock*.31f+weight*(.30f-.18f*InverseLerp(.05f,1,blend)));
  if(fp){pelvis.position+=body.transform.right*(lean*.23f)+Vector3.up*(.065f-.12f*weight);return;}
  foreach(var leg in legs)leg.Target(this,vel,ground);
  float low=Max(legs[0].Drop(),legs[1].Drop());
  sink=Max(low,MoveTowards(sink,low,dt*.82f));
  pelvis.position-=Vector3.up*sink;
  foreach(var leg in legs)leg.SolveLeg(this);
 }
 // Position the grip relative to the rendered avatar (including network interpolation).
 public void Hold(Transform box){
  var root=body.transform;
  var target=root.TransformPoint(new Vector3(-.23f,(fp?1.434f:1.205f)-(fp?.54f:.45f)*weight,.43f));
  var to=target-upper.position;
  float a=(fore.position-upper.position).magnitude,b=(palm.position-fore.position).magnitude;
  float d=Clamp(to.magnitude,Abs(a-b)+.001f,a+b-.001f);
  var axis=to.normalized;
  float x=(a*a-b*b+d*d)/(2*d);
  var elbow=upper.position+x*axis+Vector3.ProjectOnPlane(-root.right*.75f-Vector3.up,axis).normalized*Sqrt(Max(0,a*a-x*x));
  upper.rotation=Quaternion.FromToRotation(fore.position-upper.position,elbow-upper.position)*upper.rotation;
  fore.rotation=Quaternion.FromToRotation(palm.position-fore.position,upper.position+axis*d-fore.position)*fore.rotation;
  var across=index.position-little.position;
  var ahead=(mid.position+fingers[2,0].position)*.5f-palm.position;
  var hand=Quaternion.LookRotation(ahead,Vector3.Cross(ahead,across));
  palm.rotation=Quaternion.LookRotation(root.forward-Vector3.up*.25f,Vector3.up)*Quaternion.Inverse(hand)*palm.rotation;
  for(int i=0;i<4;i++){
   var baseJoint=fingers[i,0];var first=fingers[i,1];var tip=fingers[i,2];
   var curl=Quaternion.AngleAxis(74+i*2,root.right)*root.forward;
   baseJoint.rotation=Quaternion.FromToRotation(first.position-baseJoint.position,curl)*baseJoint.rotation;
   first.rotation=Quaternion.FromToRotation(tip.position-first.position,-root.forward-root.up*.21f)*first.rotation;
   tip.rotation=Quaternion.AngleAxis(28,root.right)*tip.rotation;
  }
  box.SetPositionAndRotation((mid.position+fingers[2,0].position)*.5f-root.up*.286f-root.forward*.016f,root.rotation);
 }
 sealed class Leg {
  readonly Transform hip,knee,foot;readonly int side;
  Vector3 anchor,normal,prev;bool held;float lift;
  public Leg(Transform t,Transform k,Transform f,int s){hip=t;knee=k;foot=f;side=s;}
  Vector3 target;bool pin,keep; public void Target(MedicView v,Vector3 vel,bool ground){
   var root=v.body.transform;float phase=Repeat(v.previousPhase+(side<0?.5f:0)+.2f,1);
   float speed=vel.magnitude;float run=InverseLerp(1.6f,5f,speed);
   float duty=Lerp(.56f,.32f,run);
   var rest=root.position+root.right*(side*Lerp(.165f,.11f,InverseLerp(0,1,speed)))+root.forward*.01f;
   float travel=Lerp(Lerp(1.13f,2.02f,run),.76f,v.weight)*duty*.5f;
   var goal=rest+vel.normalized*Min(travel,.295f)*InverseLerp(.04f,.8f,speed);
   if(Physics.Raycast(goal+Vector3.up*.49f,Vector3.down,out var hit,.92f,1,QueryTriggerInteraction.Ignore)){
    goal=hit.point+hit.normal*.119f;normal=hit.normal;
   }else {goal.y+=.119f;normal=Vector3.up;}
   pin=ground&&(phase<duty||speed<.065f);
   keep=pin&&held&&(anchor-rest).sqrMagnitude<.245f;
   if(!keep&&pin)anchor=goal;
   if(anchor==Vector3.zero)anchor=goal;
   target=pin?anchor:Vector3.Lerp(held?anchor:foot.position,goal,SmoothStep(0,1,InverseLerp(duty,1,phase)));
   if(!pin&&ground){
    float p=InverseLerp(duty,1,phase);target=Vector3.Lerp(anchor,goal,SmoothStep(0,1,p))+Vector3.up*(Sin(PI*p)*(.10f+run*.09f));
   }
   if(!ground){anchor=foot.position;target=foot.position+root.forward*(side*.067f)+Vector3.up*(v.clock*(side>0?.98f:.31f));}
  }
  public float Drop(){
   if(!pin)return 0;
   var d=hip.position-target;
   float l=Vector3.Distance(hip.position,knee.position)+Vector3.Distance(knee.position,foot.position)-.003f;
   return Clamp(d.y-Sqrt(Max(.01f,l*l-d.x*d.x-d.z*d.z)),0,.16f);
  }
  public void SolveLeg(MedicView v){
   var root=v.body.transform;
   var from=hip.position;
   Vector3 d=target-from;float a=(knee.position-from).magnitude,b=(foot.position-knee.position).magnitude;
   float l=Clamp(d.magnitude,Abs(a-b)+.001f,a+b-.0002f);
   d.Normalize();float x=(a*a-b*b+l*l)/(2*l);
   var pole=Vector3.ProjectOnPlane(root.forward+root.right*(side*.14f),d).normalized;
   var mid=from+d*x+pole*Sqrt(Max(0,a*a-x*x));
   var rot=foot.rotation;
   hip.rotation=Quaternion.FromToRotation(knee.position-from,mid-from)*hip.rotation;
   knee.rotation=Quaternion.FromToRotation(foot.position-knee.position,from+d*l-knee.position)*knee.rotation;
   foot.rotation=Quaternion.FromToRotation(Vector3.up,normal)*rot;
   if(keep){v.slip=Max(v.slip,Vector3.Distance(foot.position,prev));v.planted++;}
   prev=foot.position;held=pin;
  }
 }
}
}
