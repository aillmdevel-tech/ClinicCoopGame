using System;
using System.IO;
using System.Linq;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
using UnityEngine.InputSystem;
namespace Clinic {
public partial class ClinicGame {
 const string Protocol="ward05.pc.3";
 IWire wire;Lobby? room;bool steam,busy,hosting,overlay;string status="Одиночная смена",testing;
 int epoch,selected;uint app;float last;
 static float Now=>Time.realtimeSinceStartup;
 partial void BootOnline(){
  testing=Arg("nettest");
  if(testing!=""){
   Time.captureFramerate=0;Application.targetFrameRate=45;
   int port=int.Parse(Arg("port"));hosting=testing=="host";self=hosting?0:-1;
   wire=new LocalWire(port,hosting,Accept,45,hosting?port:port+int.Parse(testing));last=Now;
   TestStart();return;
  }
  if(report!="")return;
  var file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"steam_appid.txt");
  if(!File.Exists(file))file=Path.Combine(Path.GetDirectoryName(Application.dataPath),"steam_appid.txt");
  string raw=Environment.GetEnvironmentVariable("SteamAppId");
  if(string.IsNullOrEmpty(raw)&&File.Exists(file))raw=File.ReadAllText(file).Trim();
  if(!uint.TryParse(raw,out app)||app==0){status="Одиночная смена   /   нет Steam App ID";return;}
  try{
   SteamClient.Init(app,false);steam=SteamClient.IsValid;
   if(!steam)return;
   SteamNetworkingUtils.InitRelayNetworkAccess();
   SteamFriends.OnGameLobbyJoinRequested+=Invite;
   SteamFriends.OnGameRichPresenceJoinRequested+=Presence;
   SteamFriends.OnGameOverlayActivated+=Overlay;
   status="Steam   /   одиночная смена";
   var args=Environment.GetCommandLineArgs();int i=Array.IndexOf(args,"+connect_lobby");
   if(i>=0&&i+1<args.Length&&ulong.TryParse(args[i+1],out ulong id))Join(id);
  }catch(Exception ex){status="Steam недоступен • одиночная смена";Debug.LogWarning(ex.Message);}
 }
 void Overlay(bool visible){overlay=visible;if(visible)SetMenu(true);}
 void Invite(Lobby lobby,SteamId friend)=>Join(lobby.Id);
 void Presence(Friend friend,string line){
  if(line!=null&&line.StartsWith("+connect_lobby ")&&ulong.TryParse(line.Substring(15),out ulong id))Join(id);
 }
 void PresenceOn(Lobby l){
  SteamFriends.SetRichPresence("connect","+connect_lobby "+(ulong)l.Id);
  SteamFriends.SetRichPresence("ward_session",((ulong)l.Id).ToString());
 }
 void Leave(string message){
  epoch++;busy=false;
  wire?.Dispose();wire=null;room?.Leave();room=null;
  if(steam)SteamFriends.ClearRichPresence();
  ClearPeers();self=0;hosting=false;status=message;
  if(owner!=-1){owner=-1;caseVelocity=Vector3.zero;}
  sequence=eventNum=lastFrame=0;pending=default;debt=Vector3.zero;
  Array.Clear(history,0,history.Length);
 }
 async void Host(){
  if(!steam||busy||wire!=null)return;busy=true;int ticket=++epoch;
  try{
   var result=await SteamMatchmaking.CreateLobbyAsync(4);
   if(epoch!=ticket){result?.Leave();return;}
   if(!result.HasValue)throw new Exception("Нет лобби");
   var l=result.Value;room=l;
   if(!l.SetFriendsOnly()||!l.SetData("protocol",Protocol)||!l.SetJoinable(true))throw new Exception("Настройки лобби");
   wire=new ValveWire(l,true,Accept);hosting=true;self=0;PresenceOn(l);
   status="Смена для друзей • I пригласить";
  }catch(Exception e){Leave("Не удалось создать • "+e.Message);}
  finally{if(epoch==ticket)busy=false;}
 }
 async void Join(ulong id){
  if(!steam||busy||id==0||(room.HasValue&&(ulong)room.Value.Id==id))return;
  Leave("Вход в смену…");busy=true;int ticket=++epoch;
  try{
   var result=await SteamMatchmaking.JoinLobbyAsync((SteamId)id);
   if(epoch!=ticket){result?.Leave();return;}
   if(!result.HasValue)throw new Exception("Лобби закрыто");
   var l=result.Value;room=l;
   if(l.GetData("protocol")!=Protocol||l.Owner.Id==SteamClient.SteamId)throw new Exception("Версия или владелец");
   wire=new ValveWire(l,false,Accept);self=-1;last=Now;PresenceOn(l);status="Подключение…";
   SetMenu(false);
  }catch(Exception e){Leave("Ошибка входа • "+e.Message);}
  finally{if(epoch==ticket)busy=false;}
 }
 partial void Friends(){
  if(!steam||!room.HasValue)return;
  if(!SteamUtils.IsOverlayEnabled){status="Включите оверлей Steam";return;}
  SteamFriends.OpenGameInviteOverlay(room.Value.Id);
 }
 partial void NetMenu(){
  GUILayout.Label(status);
  if(!steam||busy)return;
  var pad=Event.current.type==EventType.Layout?Gamepad.current:null;
  if(room.HasValue){
   if(GUILayout.Button("Пригласить друга  •  I / Y")||pad!=null&&pad.buttonNorth.wasPressedThisFrame)Friends();
   if(GUILayout.Button("Покинуть лобби  •  B")||pad!=null&&pad.buttonEast.wasPressedThisFrame)Leave("Одиночная смена");
  }else{
   if(GUILayout.Button("Создать лобби друзей   •   A")||pad!=null&&pad.buttonSouth.wasPressedThisFrame)Host();
   if(Event.current.type==EventType.Layout)RefreshFriends();
   if(friendList.Length>0){
    if(pad!=null)selected+=(pad.dpad.down.wasPressedThisFrame?1:0)-(pad.dpad.up.wasPressedThisFrame?1:0);
    selected=(selected+friendList.Length)%friendList.Length;
    GUILayout.Label("Крестовина   ↑ ↓     X   подключиться");
   }
   for(int i=0;i<Math.Min(4,friendList.Length);i++){
    var f=friendList[i];
    if(GUILayout.Button((selected==i?"›   ":"")+"К другу  /  "+f.Name)||pad!=null&&pad.buttonWest.wasPressedThisFrame&&i==selected){
     if(ulong.TryParse(f.GetRichPresence("ward_session"),out var id))Join(id);
    }
   }
  }
 }
 Friend[] friendList=Array.Empty<Friend>();float scanTime;
 void RefreshFriends(){
  if(Now<scanTime)return;scanTime=Now+2;
  friendList=SteamFriends.GetFriends().Where(f=>!string.IsNullOrEmpty(f.GetRichPresence("ward_session"))).Take(4).ToArray();
 }
 partial void StopOnline(){
  Leave("");
  if(!steam)return;
  SteamFriends.OnGameLobbyJoinRequested-=Invite;SteamFriends.OnGameRichPresenceJoinRequested-=Presence;SteamFriends.OnGameOverlayActivated-=Overlay;
  SteamClient.Shutdown();steam=false;
 }
}
}
