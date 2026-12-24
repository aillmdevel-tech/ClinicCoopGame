using UnityEngine;
using System.Collections.Generic;
namespace Clinic {
public class Ward {
 readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();readonly Shader lit,flat;
 public Transform crate;public Vector3 station=new Vector3(0,.73f,17);public Vector3 supply=new Vector3(0,.45f,2.4f);public Transform gate;
 public Material Ink(string hex,bool glow=false){
  string id=hex+(glow?"*":"");if(mats.TryGetValue(id,out var m))return m;
  ColorUtility.TryParseHtmlString("#"+hex,out var c);m=new Material(glow?flat:lit);m.color=c;m.SetFloat("_Smoothness",.14f);mats[id]=m;return m;
 }
 public GameObject Box(string n,float x,float y,float z,float w,float h,float d,string color,bool solid=true,bool glow=false){
  var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.position=new Vector3(x,y,z);o.transform.localScale=new Vector3(w,h,d);
  o.GetComponent<Renderer>().sharedMaterial=Ink(color,glow);o.GetComponent<Collider>().enabled=solid;
  return o;
 }
 void Label(string text,float x,float y,float z,float size,float yaw=0){
  var m=new GameObject(text).AddComponent<TextMesh>();m.text=text;m.fontSize=64;m.characterSize=size/6.4f;m.anchor=TextAnchor.MiddleCenter;
  m.transform.SetPositionAndRotation(new Vector3(x,y,z),Quaternion.Euler(0,yaw,0));m.color=new Color(.85f,.95f,.89f);
 }
 public Ward(Shader l,Shader u){
  lit=l;flat=u;RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=new Color(.50f,.56f,.61f);
  RenderSettings.fog=true;RenderSettings.fogColor=new Color(.068f,.115f,.14f);RenderSettings.fogMode=FogMode.Exponential;RenderSettings.fogDensity=.021f;
  var sun=new GameObject("High windows").AddComponent<Light>();sun.type=LightType.Directional;sun.transform.rotation=Quaternion.Euler(53,-33,0);sun.intensity=.84f;sun.shadows=LightShadows.Soft;
  for(int j=0;j<3;j++)Box(new[]{"Tile","Rubber","Grate"}[j],0,-.08f,-1+8*j,14,.16f,8,new[]{"82908B","536F69","687678"}[j]);
  Box("Roof",0,3.82f,7,14,.2f,24,"7B827D");
  for(int i=-4;i<19;i++)Box("Joint",0,.001f,i,13.95f,.001f,.009f,"3D5551",false);
  for(int i=-6;i<7;i++)Box("Joint",i,.001f,7,.009f,.001f,24,"3D5551",false);
  for(int side=-1;side<=1;side+=2){
   Box("Wall",side*7.1f,1.9f,7,.2f,3.8f,24,"9CABA0");Box("Wainscot",side*6.986f,.72f,7,.03f,1.44f,24,"25504D",false);
   Box("Rail",side*6.94f,1.44f,7,.08f,.055f,24,"DAD3B8",false);
   Box("Back",0,1.9f,7+side*12.1f,14,3.8f,.2f,"42635E");
   for(int j=0;j<6;j++){
    float z=-3+4*j;
    Box("Frame",side*6.93f,1.35f,z,.11f,2.7f,1.68f,"142C32",false);
    Box("Door",side*6.86f,1.31f,z,.06f,2.62f,1.56f,"38605F",false);
    Box("Glass",side*6.81f,1.79f,z,.06f,.55f,.84f,"13242D",false);
    Box("Handle",side*6.76f,1.12f,z+.52f,.09f,.055f,.2f,"C2AE79",false);
    Label("0"+(j+1),side*6.8f,2.36f,z,.22f,side*90);
   }
   for(int j=0;j<3;j++){
    float z=3+j*5;
    Box("Structural pier",side*3.2f,1.86f,z,.63f,3.72f,.56f,"637574");
    Box("Band",side*3.2f,1.55f,z,.65f,.26f,.58f,"D18440",false);
   }
   Box("Lane",side*1.58f,.002f,7,.06f,.002f,24,"C39C54",false);
  }
  for(int j=0;j<6;j++){
   float z=-3+4*j;Box("Luminaire",0,3.64f,z,2.5f,.095f,.54f,"1D343B",false);
   for(int k=-1;k<=1;k++)Box("Tube",0,3.58f,z+.14f*k,2.34f,.038f,.07f,"E2FFF1",false,true);
   var light=new GameObject("Fluorescent").AddComponent<Light>();light.transform.position=new Vector3(0,3.19f,z);light.type=LightType.Point;light.range=6.9f;light.intensity=4.95f;
   light.color=j%3==1?new Color(1,.84f,.65f):new Color(.65f,1,.94f);
  }
  for(int j=0;j<6;j++) Box("Grate",4.82f,.08f*(j+1),4+j*.59f,2,.16f*(j+1),.59f,"798782");
  Box("Grate",4.82f,.48f,8.1f,2,.96f,1.72f,"778580");
  Box("Crawl",-4.92f,2.34f,6,3.44f,1.89f,2.4f,"274B50");Label("LOW CLEARANCE",-4.92f,1.74f,4.78f,.22f);
  Box("Barrier",.64f,.21f,8.5f,2.3f,.42f,.55f,"BD743D");
  Box("Bay",0,2.53f,18.93f,5.4f,1.32f,.12f,"142E33");Label("+   TRAUMA     /     01",0,2.53f,18.84f,.42f);
  Box("Intake",0,.34f,17,1.86f,.68f,.88f,"247675");Box("Top",0,.695f,17,1.95f,.03f,.95f,"D4CDA7");
  Label("SUPPLY",0,.45f,16.54f,.22f);
  crate=Box("Medical case",0,.18f,2.4f,.54f,.36f,.35f,"C46329",false).transform;
  void Part(float y,float z,float w,float h,float d,string c){var o=Box("Case detail",0,.18f+y,2.4f+z,w,h,d,c,false);o.transform.SetParent(crate,true);}
  Part(.1f,0,.56f,.025f,.37f,"293538");Part(0,-.18f,.165f,.05f,.013f,"F8F6D6");Part(0,-.18f,.05f,.165f,.014f,"F8F6D6");Part(.256f,0,.2f,.036f,.043f,"15262A");
  foreach(int side in new[]{-1,1}){Part(.218f,0,.027f,.08f,.044f,"15262A");crate.GetChild(crate.childCount-1).position+=Vector3.right*.086f*side;}
  Physics.SyncTransforms();
 }
}
}
