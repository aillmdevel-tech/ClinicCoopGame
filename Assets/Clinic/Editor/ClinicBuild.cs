using UnityEditor;
using UnityEngine;
using System.Linq;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEditor.Animations;
using System;
using Clinic;
public class ClinicBuild {
 const string model="Assets/Clinic/Actor/Sanitar.prefab";
 static GameObject Actor()=>AssetDatabase.LoadAssetAtPath<GameObject>(model);
 public static void Model(){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var obj=UnityEngine.Object.Instantiate(Actor());
  var ani=obj.GetComponent<Animator>();
  var clips=ani.runtimeAnimatorController.animationClips.Distinct().ToList();
  if(clips.Count!=32 || !obj.GetComponent<WardRetroMotion>())throw new Exception("missing character assets "+clips.Count);
  clips.Single(c=>c.name=="Idle").SampleAnimation(obj,.12f);
  var cam=new GameObject("Inspect").AddComponent<Camera>();
  cam.orthographic=true;cam.orthographicSize=.27f;cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.31f,.39f,.39f);
  var light=new GameObject("Room").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(38,147,0);light.intensity=1.6f;
  RenderSettings.ambientMode=UnityEngine.Rendering.AmbientMode.Flat;RenderSettings.ambientLight=Color.gray;
  var target=new Vector3(0,1.57f,0);
  var rt=new RenderTexture(650,600,24);cam.targetTexture=rt;
  var tex=new Texture2D(1300,600,TextureFormat.RGB24,false);
  for(int j=0;j<2;j++){
   cam.transform.position=target+Quaternion.Euler(0,j*73,0)*Vector3.forward*1.6f;cam.transform.LookAt(target);
   cam.Render();RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,650,600),650*j,0);
  }
  tex.Apply();File.WriteAllBytes("ClinicWork/Proof/Mask.png",tex.EncodeToPNG());
  Debug.Log("CLINIC MODEL PASS "+clips.Count);
 }

 const string path="Assets/Clinic/Shift.unity";
 public static void Prepare(){
  var ctr=AssetDatabase.LoadAssetAtPath<AnimatorController>("Assets/Clinic/Actor/WardRetro.controller");
  var machine=ctr.layers[0].stateMachine;
  var clips=ctr.animationClips.Distinct().ToDictionary(c=>c.name);
  if(!ctr.parameters.Any(p=>p.name=="Velocity")){
   ctr.AddParameter("Velocity",AnimatorControllerParameterType.Float);
   ctr.AddParameter("Lowered",AnimatorControllerParameterType.Float);
   foreach(string pre in new[]{"","FP_"}){
    var state=ctr.CreateBlendTreeInController(pre+"Travel",out var posture);
    posture.blendParameter="Lowered";posture.useAutomaticThresholds=false;
    foreach(int low in new[]{0,1}){
     var tree=new BlendTree{name=pre+(low==0?"Ground":"Crouched"),blendParameter="Velocity",useAutomaticThresholds=false};
     AssetDatabase.AddObjectToAsset(tree,ctr);
     tree.AddChild(clips[pre+"Idle"],0);
     tree.AddChild(clips[pre+(low==0?"Walk":"CrouchWalk")],low==0?1.65f:1.1f);
     if(low==0)tree.AddChild(clips[pre+"Run"],3.65f);
     posture.AddChild(tree,low);
    }
   }
   EditorUtility.SetDirty(ctr);AssetDatabase.SaveAssets();
  }
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var game=new GameObject("Night Ward").AddComponent<ClinicGame>();
  game.actor=Actor();game.lit=Shader.Find("Universal Render Pipeline/Lit");game.flat=Shader.Find("Universal Render Pipeline/Unlit");
  game.bank=new[]{"Tile","Rubber","Grate","Land","Gear"}.Select(n=>AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Clinic/Sounds/"+n+".wav")).ToArray();
  if(game.bank.Any(x=>!x))throw new Exception("Audio");
  EditorSceneManager.SaveScene(scene,path);
  Build();
 }
 public static void Build(){
  string file=System.Environment.GetEnvironmentVariable("CLINIC_BUILD")??"ClinicWork/Windows/Clinic.exe";
  var res=BuildPipeline.BuildPlayer(new[]{path},file,BuildTarget.StandaloneWindows64,BuildOptions.None);
  Debug.Log("CLINIC BUILD "+res.summary.result+" errors="+res.summary.totalErrors);
  if(res.summary.totalErrors>0)throw new Exception("build");
 }
}
