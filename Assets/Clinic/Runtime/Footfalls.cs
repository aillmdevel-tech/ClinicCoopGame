using UnityEngine;
using static UnityEngine.Mathf;
namespace Clinic {
public class Footfalls {
 struct Mark{public Transform t;public float until;public Vector3 v;public bool dust;}
 readonly Mark[] pool=new Mark[180];int cur;
 readonly AudioSource[] players=new AudioSource[10];int voice;
 readonly AudioClip[] sound;readonly Material dirt,sole;
 public int events;public int materials;
 public Footfalls(AudioClip[] bank,Shader shader){
  sound=bank;
  dirt=new Material(shader);dirt.color=new Color(.48f,.45f,.41f);sole=new Material(shader);sole.color=new Color(.1f,.14f,.135f);
  var parent=new GameObject("Footfall pool").transform;
  for(int j=0;j<players.Length;j++){
   var a=new GameObject("Foley").AddComponent<AudioSource>();a.transform.SetParent(parent);a.spatialBlend=.79f;a.minDistance=2.5f;a.maxDistance=14;a.dopplerLevel=0;players[j]=a;
  }
  for(int j=0;j<pool.Length;j++){
   var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.GetComponent<Collider>().enabled=false;
   o.transform.SetParent(parent);o.SetActive(false);pool[j].t=o.transform;
  }
 }
 void Play(int index,Vector3 p,float volume){
  if(sound==null||sound.Length<=index||!sound[index])return;
  var a=players[voice++%players.Length];a.transform.position=p;a.pitch=Random.Range(.91f,1.1f);a.clip=sound[index];a.volume=volume;a.Play();
 }
 void Stamp(Vector3 pos,Quaternion rot,Vector3 size,bool dust){
  ref Mark m=ref pool[cur++%pool.Length];m.t.SetPositionAndRotation(pos,rot);m.t.localScale=size;m.t.gameObject.SetActive(true);
  m.t.GetComponent<Renderer>().sharedMaterial=dust?dirt:sole;
  m.until=Time.time+(dust?Random.Range(.21f,.48f):5);m.dust=dust;
  m.v=Random.insideUnitSphere*.38f;m.v.y=Random.Range(.12f,.48f);
 }
 public void Step(Vector3 p,float yaw,int side,float speed,bool land){
  var r=Quaternion.Euler(0,yaw,0);
  if(!Physics.Raycast(p+Vector3.up*.38f+r*Vector3.right*(.12f*side),Vector3.down,out var hit,.76f,1))return;
  int mat=hit.collider.name=="Rubber"?1:hit.collider.name=="Grate"?2:0;materials|=1<<mat;events++;
  r=Quaternion.FromToRotation(Vector3.up,hit.normal)*r;
  Play(land?3:mat,hit.point,land?.74f:Clamp(.24f+speed*.063f,.24f,.58f));
  if(land||speed>2)Play(4,hit.point+Vector3.up,.14f);
  if(mat!=2){
   var q=hit.point+hit.normal*.004f;
   Stamp(q-r*Vector3.forward*.07f,r,new Vector3(.074f,.002f,.061f),false);
   for(int i=0;i<4;i++)Stamp(q+r*Vector3.forward*(.002f+.032f*i),r,new Vector3(.089f-.004f*i,.002f,.024f),false);
  }
  for(int i=0;i<(land?19:mat==1?7:3);i++)Stamp(hit.point+hit.normal*.025f,Random.rotation,Vector3.one*Random.Range(.006f,.021f),true);
 }
 public void Tick(float dt){
  for(int i=0;i<pool.Length;i++){ref var m=ref pool[i];if(!m.t.gameObject.activeSelf)continue;
   if(Time.time>=m.until)m.t.gameObject.SetActive(false);
   else if(m.dust){m.v+=Vector3.down*dt;m.t.position+=m.v*dt;m.t.localScale*=Exp(-dt*4);}
  }
 }
}
}
