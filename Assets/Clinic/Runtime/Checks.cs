using UnityEngine;
using System.IO;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
namespace Clinic {
public partial class ClinicGame {
 int n;
 void Require(bool ok,string msg){if(!ok)throw new System.Exception(msg);}
 void Matrix(){
  int count=0;var m=motor;
  foreach(int hz in new[]{30,60,120})for(int dir=0;dir<8;dir++)for(int lean=-1;lean<=1;lean++)for(int bits=0;bits<16;bits++){
   var c=new Command{x=Mathf.Sin(dir*Mathf.PI/4),z=Mathf.Cos(dir*Mathf.PI/4),run=(bits&1)!=0,sprint=(bits&2)!=0,sit=(bits&4)!=0,lean=lean};
   m.Warp(new Vector3(0,.005f,0));m.crouch=0;m.lean=0;
   for(int i=0;i<5;i++)m.Tick(default,1/60f);
   int j=m.jumps;
   for(int i=0;i<hz/2;i++){c.jump=(bits&8)!=0&&i==hz/4;m.Tick(c,1f/hz);}
   Require(m.Position.magnitude<4&&m.Position.y>-.08f&&Mathf.Abs(m.lean-lean)<.07f&&m.velocity.magnitude<=5.56f&&m.jumps-j==(((bits&8)!=0&&!c.sit)?1:0),"matrix "+count);
   count++;
  }
  m.Warp(new Vector3(-4.9f,.01f,6));m.crouch=1;
  for(int i=0;i<30;i++)m.Tick(default,.016f);
  Require(m.crouch>.9f,"headroom");
  m.Warp(new Vector3(0,.22f,0));m.crouch=0;
  int start=m.jumps;
  for(int i=0;i<20;i++)m.Tick(new Command{jump=i==6},.016f);
  Require(m.jumps>start,"buffer");
  m.Warp(new Vector3(4.8f,.97f,8.68f));for(int i=0;i<10;i++)m.Tick(default,.016f);
  for(int i=0;i<36&&m.ground;i++)m.Tick(new Command{z=1,sprint=true},.016f);
  Require(!m.ground,"ledge");start=m.jumps;
  for(int i=0;i<4;i++)m.Tick(new Command{jump=i==3},.016f);
  Require(m.jumps>start,"grace");
  var g=InputSystem.AddDevice<Gamepad>();
  InputSystem.QueueStateEvent(g,new GamepadState{leftStick=Vector2.up,rightStick=Vector2.right,rightTrigger=1}.WithButton(GamepadButton.South));
  InputSystem.Update();var pad=Command.Read(0,0,.1f,160);
  InputSystem.RemoveDevice(g);Require(pad.z>.9f&&pad.sprint&&pad.jump&&pad.yaw>0,"gamepad");
  m.Warp(Vector3.zero);m.phase=m.lean=m.crouch=0;
  Debug.Log("CLINIC MATRIX PASS "+count);
 }
 void Test(ref Command c){
  try{
   n++;if(n==3)Matrix();if(n<=4)return;
   c=new Command{z=n<236?1:0,sprint=n>=90&&n<212,run=n>53,jump=n==132,lean=n>54&&n<85?1:0,sit=n>245&&n<276};

   if(n==43||n==235){third=!third;view.Mode(!third);}
   if(n==300)c.gesture=2;
   if(n==365){
    Debug.Log($"CLINIC TOUR pos={motor.Position} land={motor.landings} steps={fx.events} surfaces={fx.materials} planted={view.planted} slip={view.slip}");
    Require(motor.Position.z>11&&fx.materials==7&&view.planted>50&&view.slip<.006f,"tour");File.WriteAllText(Path.Combine(report,"ok.txt"),"PASS");Application.Quit();
   }
  }catch(System.Exception ex){Debug.LogException(ex);Application.Quit(4);}
 }
}
}
