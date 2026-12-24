using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.Mathf;
namespace Clinic {
[DefaultExecutionOrder(400)]
public partial class ClinicGame:MonoBehaviour {
 public GameObject actor; public Shader lit,flat; public AudioClip[] bank;
 MedicMotor motor;MedicView view;Footfalls fx;Ward world;Camera eyes;
 float sensitivity,padRate,camHeight=1.61f,bob,tilt,shock;bool third,menu;string report;
 int owner=-1,self;bool delivered;Vector3 casePos=new Vector3(0,.18f,2.4f),caseVelocity;int serial;
 public static string Arg(string key){
  var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"-"+key);return i<0||i+1>=args.Length?"":args[i+1];
 }
 void Start(){
  Application.runInBackground=true;QualitySettings.vSyncCount=0;Application.targetFrameRate=120;
  world=new Ward(lit,flat);motor=new MedicMotor(new GameObject("Medic"));view=new MedicView(actor,true);fx=new Footfalls(bank,flat);
  eyes=new GameObject("Medic POV").AddComponent<Camera>();eyes.tag="MainCamera";eyes.nearClipPlane=.027f;eyes.farClipPlane=65;eyes.fieldOfView=73;
  eyes.gameObject.AddComponent<AudioListener>();
  sensitivity=PlayerPrefs.GetFloat("Mouse",.107f);padRate=PlayerPrefs.GetFloat("Stick",187);
  report=Arg("proof");if(report!=""){Directory.CreateDirectory(report);Application.targetFrameRate=60;Time.captureFramerate=60;}
  else SetMenu(false);
  view.Pose(Vector3.zero,0,0,0,0,.016f);
  BootOnline();
 }
 partial void BootOnline();
 partial void Pump(ref Command c,float dt);
 partial void Broadcast(Command c,float dt);
 partial void NetMenu();
 partial void Friends();
 partial void StopOnline();
 void SetMenu(bool value){
  menu=value;
  if(report!="")return;
  Cursor.lockState=menu?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=menu;
 }
 void OnApplicationQuit(){StopOnline();}
 void Update(){
  var k=Keyboard.current;var g=Gamepad.current;
  if((k!=null&&k.escapeKey.wasPressedThisFrame)||(g!=null&&g.startButton.wasPressedThisFrame))SetMenu(!menu);
  if((k!=null&&k.vKey.wasPressedThisFrame)||(g!=null&&g.selectButton.wasPressedThisFrame)){third=!third;view.Mode(!third);}
  if(k!=null&&k.iKey.wasPressedThisFrame)Friends();
  if(menu&&g!=null)padRate=Clamp(padRate+g.leftStick.ReadValue().x*130*Time.deltaTime,75,420);
  var c=menu||!Application.isFocused?new Command{yaw=motor.yaw,pitch=motor.pitch}:Command.Read(motor.yaw,motor.pitch,sensitivity,padRate);
  float dt=Min(Time.deltaTime,.05f);
  if(report!=""&&Arg("nettest")=="")Test(ref c);
  Pump(ref c,dt);
  int old=motor.steps,was=motor.landings;
  int ticks=Max(1,CeilToInt(dt*90));
  for(int i=0;i<ticks;i++){var input=c;input.jump&=i==0;motor.Tick(input,dt/ticks);}
  if(c.gesture>0)view.Emote(c.gesture);
  if(old!=motor.steps||was!=motor.landings){
   bool land=was!=motor.landings;
   fx.Step(motor.Position,motor.yaw,motor.steps%2==0?1:-1,motor.velocity.magnitude,land);
   if(land)shock=Min(.084f,motor.land*.096f);
  }
  fx.Tick(dt);
  view.Pose(motor.Position,c.yaw,motor.velocity.magnitude,motor.crouch,motor.phase,dt);
  if(self==0){Interact(0,motor.Position,c);SimCase(dt);}
  Broadcast(c,dt);
 }
 Vector3 Carry(Vector3 pos,float yaw)=>pos+Vector3.up*.88f+Quaternion.Euler(0,yaw,0)*new Vector3(-.23f,0,.51f);
 void Interact(int id,Vector3 pos,Command c){
  if(delivered)return;
  if(owner==id){
   casePos=Carry(pos,c.yaw);
   if(c.use&&Vector3.Distance(pos,world.station)<2.25f){owner=-1;delivered=true;casePos=world.station+Vector3.up*.16f;caseVelocity=Vector3.zero;serial++;}
   else if(c.drop||c.use){owner=-1;caseVelocity=Quaternion.Euler(-22,c.yaw,0)*Vector3.forward*4;serial++;}
  }else if(c.use&&owner<0&&Vector3.Distance(pos,casePos)<2.35f&&!Physics.Linecast(pos+Vector3.up,casePos,1,QueryTriggerInteraction.Ignore)){owner=id;serial++;}
 }
 void SimCase(float dt){
  if(owner!=-1||delivered)return;
  caseVelocity.y-=14*dt;
  if(Physics.SphereCast(casePos,.168f,caseVelocity.normalized,out var hit,caseVelocity.magnitude*dt+.012f,1,QueryTriggerInteraction.Ignore)){
   casePos=hit.point+hit.normal*.18f;caseVelocity=Vector3.Reflect(caseVelocity,hit.normal)*.32f;
   if(caseVelocity.sqrMagnitude<.09f)caseVelocity=Vector3.zero;
  }else casePos+=caseVelocity*dt;
  if(casePos.y<-.4f||Abs(casePos.x)>7||casePos.z>19||casePos.z< -5){casePos=new Vector3(0,.4f,2.4f);caseVelocity=Vector3.zero;}
 }
 void LateUpdate(){
  float dt=Min(Time.deltaTime,.05f);var m=motor;float v=m.velocity.magnitude;
  GuestBones(dt);
  view.Solve(m.velocity,m.ground,m.lean,m.pitch,m.land,dt);
  var heading=Quaternion.Euler(0,m.yaw,0);
  bob=Lerp(bob,m.ground?Clamp01(v/3.4f):0,1-Exp(-dt*11));
  tilt=Lerp(tilt,Vector3.Dot(m.velocity,heading*Vector3.right)*-.29f,1-Exp(-dt*9));
  shock*=Exp(-dt*13);
  camHeight=Lerp(camHeight,1.61f-.56f*m.crouch,1-Exp(-dt*25));
  float cycle=m.phase*PI*2;
  var org=m.Position+Vector3.up*(camHeight+.019f*bob*Sin(2*cycle)-shock);
  float pose=third?0:view.show;
  Vector3 off=heading*new Vector3(m.lean*.31f+Sin(cycle)*bob*.017f,0,.076f-(view.signal==5?.095f:.043f)*pose);
  var rot=Quaternion.Euler(m.pitch+pose*7+.24f*bob*Sin(2*cycle)+shock*18,m.yaw+pose*11,tilt-m.lean*9.8f+.32f*bob*Sin(cycle));
  if(third)off=rot*new Vector3(.6f,.33f,-3.18f);
  if(Physics.SphereCast(org,.114f,off.normalized,out var hit,off.magnitude,1,QueryTriggerInteraction.Ignore))off=off.normalized*Max(0,hit.distance-.025f);
  eyes.transform.SetPositionAndRotation(org+off,rot);eyes.fieldOfView=Lerp(eyes.fieldOfView,72+7*InverseLerp(2.3f,5.55f,v)-m.crouch*2,1-Exp(-dt*6));
  if(report!=""&&Arg("nettest")==""&&(n==5||n==24||n==134||n==253||n==342))Snapshot(n.ToString());
  if(owner>=0&&owner==self)view.Hold(world.crate);
  else if(owner>=0&&people[owner]!=null)people[owner].visual.Hold(world.crate);
  else {
   world.crate.position=Vector3.Distance(world.crate.position,casePos)>1||self==0||delivered?casePos:Vector3.Lerp(world.crate.position,casePos,1-Exp(-dt*29));
   if(delivered)world.crate.rotation=Quaternion.identity;
  }
 }
 void Snapshot(string id){
  var rt=RenderTexture.GetTemporary(1152,648,24);var prev=RenderTexture.active;
  eyes.targetTexture=rt;eyes.Render();RenderTexture.active=rt;
  var tex=new Texture2D(1152,648,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1152,648),0,0);tex.Apply();
  File.WriteAllBytes(Path.Combine(report,id+".png"),tex.EncodeToPNG());
  RenderTexture.active=prev;eyes.targetTexture=null;RenderTexture.ReleaseTemporary(rt);Destroy(tex);
 }
 void OnGUI(){
  float s=Screen.height/720f;GUI.matrix=Matrix4x4.Scale(new Vector3(s,s,1));float w=Screen.width/s;
  var label=new GUIStyle(GUI.skin.label){fontSize=18,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleCenter};
  GUI.Label(new Rect(w/2-8,345,16,30),"+",label);
  string task=delivered?"01    /    СМЕНА ЗАВЕРШЕНА":owner==self?"Доставьте кейс в TRAUMA  01    •    F / X":owner>=0?"Помогите напарнику доставить кейс":"Возьмите оранжевый кейс    •    F / X";
  GUI.Box(new Rect(w/2-238,646,476,44),"");GUI.Label(new Rect(w/2-234,646,468,44),task,label);
  GUI.Label(new Rect(22,18,550,36),"NIGHT WARD   /   01      •      ESC   настройки       V   камера");
  if(!menu)return;
  GUILayout.BeginArea(new Rect(w/2-212,79,424,551),GUI.skin.box);
  GUILayout.Label("НОЧНАЯ СМЕНА",label);GUILayout.Space(9);
  GUILayout.Label("Мышь  "+sensitivity.ToString("F3"));sensitivity=GUILayout.HorizontalSlider(sensitivity,.022f,.38f);
  GUILayout.Label("Геймпад  "+RoundToInt(padRate));padRate=GUILayout.HorizontalSlider(padRate,75,420);
  GUILayout.Label("WASD  •  Shift бег  •  Alt спринт  •  Ctrl присед\nSpace прыжок   Q / E наклоны   F взять   G бросить\n1–5 жесты   V камера   I друзья");
  GUILayout.Label("Стики  •  RT бег / спринт  •  A прыжок  •  B присед\nLB / RB наклоны   X взять   Y бросить   View камера\nКрестовина и R3 жесты   Start меню");
  NetMenu();
  if(GUILayout.Button("Продолжить",GUILayout.Height(36)))SetMenu(false);
  if(GUILayout.Button("Выйти",GUILayout.Height(32)))Application.Quit();
  GUILayout.EndArea();
 }
 void OnDestroy(){if(report==""){PlayerPrefs.SetFloat("Mouse",sensitivity);PlayerPrefs.SetFloat("Stick",padRate);}}
}
}
