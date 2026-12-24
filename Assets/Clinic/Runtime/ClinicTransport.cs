using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Steamworks;
using Steamworks.Data;
using UnityEngine;
namespace Clinic {
internal interface IWire:IDisposable {
 void Read();void Send(ulong peer,byte[] bytes,bool important);
}
// Development transport. Only loopback addresses can participate.
internal sealed class LocalWire:IWire {
 readonly UdpClient client;
 readonly int server;
 readonly bool host;
 readonly Action<ulong,byte[]> packet;
 readonly Queue<(float due,int port,byte[] data)> pending=new Queue<(float,int,byte[])>();
 readonly float lag;
 internal LocalWire(int port,bool hosting,Action<ulong,byte[]> receive,float ms,int localPort){
  server=port;host=hosting;packet=receive;lag=ms*.001f;
  client=new UdpClient(new IPEndPoint(IPAddress.Loopback,host?port:localPort));
  client.Client.Blocking=false;
 }
 public void Read(){
  for(int i=0;i<64&&client.Available>0;i++){
   IPEndPoint source=null;
   try{
    var data=client.Receive(ref source);
    if(IPAddress.IsLoopback(source.Address)&&(host||source.Port==server)&&data.Length<=1100)
     pending.Enqueue((Time.realtimeSinceStartup+lag,source.Port,data));
   }catch(SocketException){break;}
  }
  while(pending.Count>0&&pending.Peek().due<=Time.realtimeSinceStartup){
   var msg=pending.Dequeue();packet((ulong)msg.port,msg.data);
  }
 }
 public void Send(ulong id,byte[] bytes,bool important){
  try{client.Send(bytes,bytes.Length,new IPEndPoint(IPAddress.Loopback,host?(int)id:server));}catch(SocketException){}
 }
 public void Dispose()=>client.Dispose();
}
internal sealed class ValveWire:IWire,ISocketManager,IConnectionManager {
 readonly Action<ulong,byte[]> packet;
 readonly Dictionary<ulong,Connection> peers=new Dictionary<ulong,Connection>();
 readonly Lobby lobby;readonly bool host;readonly ulong server;
 SocketManager listen;ConnectionManager link;bool closed,connected;float retry;
 public ValveWire(Lobby room,bool hosting,Action<ulong,byte[]> receive){
  lobby=room;host=hosting;server=room.Owner.Id;packet=receive;
  if(host)listen=SteamNetworkingSockets.CreateRelaySocket(0,this);else Connect();
 }
 void Connect(){
  retry=Time.realtimeSinceStartup+6;link=SteamNetworkingSockets.ConnectRelay((SteamId)server,0,this);
 }
 bool Member(ulong id)=>lobby.Members.Any(f=>(ulong)f.Id==id);
 public void OnConnecting(Connection c,ConnectionInfo info){
  ulong id=info.Identity.SteamId;
  if(closed||id==0||!Member(id)||peers.Count>=3&&!peers.ContainsKey(id)){c.Close();return;}
  c.Accept();
 }
 public void OnConnected(Connection c,ConnectionInfo info){
  ulong id=info.Identity.SteamId;
  if(!Member(id)){c.Close();return;}
  if(peers.TryGetValue(id,out var prev)&&prev.Id!=c.Id)prev.Close();
  peers[id]=c;
 }
 public void OnDisconnected(Connection c,ConnectionInfo info){
  ulong id=info.Identity.SteamId;
  if(peers.TryGetValue(id,out var prev)&&prev.Id==c.Id)peers.Remove(id);
 }
 public void OnMessage(Connection c,NetIdentity from,IntPtr p,int len,long seq,long time,int channel){
  ulong id=from.SteamId;
  if(peers.TryGetValue(id,out var known)&&known.Id==c.Id)Deliver(id,p,len);
 }
 public void OnConnecting(ConnectionInfo info){}
 public void OnConnected(ConnectionInfo info){connected=true;}
 public void OnDisconnected(ConnectionInfo info){connected=false;retry=Time.realtimeSinceStartup+1.2f;}
 public void OnMessage(IntPtr p,int len,long seq,long time,int channel)=>Deliver(server,p,len);
 void Deliver(ulong id,IntPtr src,int n){
  if(closed||n<=0||n>1100)return;
  var data=new byte[n];Marshal.Copy(src,data,0,n);packet(id,data);
 }
 public void Read(){
  if(host)listen.Receive(64);
  else{
   if(!connected&&Time.realtimeSinceStartup>retry){link?.Close();Connect();}
   link?.Receive(64);
  }
 }
 public void Send(ulong id,byte[] bytes,bool important){
  var type=important?SendType.Reliable:SendType.Unreliable|SendType.NoNagle;
  if(host){if(peers.TryGetValue(id,out var c))c.SendMessage(bytes,type);}
  else if(connected)link.Connection.SendMessage(bytes,type);
 }
 public void Dispose(){
  closed=true;link?.Close();
  foreach(var c in peers.Values.ToArray())c.Close();
  listen?.Close();peers.Clear();
 }
}
}
