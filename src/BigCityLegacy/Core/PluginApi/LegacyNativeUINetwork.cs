using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using BigCityLegacy.Api;
using Newtonsoft.Json;
using UnityEngine;

internal static class LegacyNativeUINetwork
{
    private sealed class Packet { public int Kind; public uint Id; public bool Result; public LegacyAlertOptions Alert; public LegacyDialogOptions Dialog; }
    private sealed class Pending { internal LegacyPluginContext Owner; internal LegacyNetworkPeer Peer; internal float Deadline; internal TaskCompletionSource<bool> Completion=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously); }
    private static readonly Dictionary<uint,Pending> pending=new Dictionary<uint,Pending>();
    private static ILegacyNetworkChannel channel;
    private static uint sequence;
    internal static void Initialize()
    {
        var context=LegacyPluginApiHost.InternalContext;
        channel=context.Network.OpenChannel(65001,Receive);
        context.Events.Network.Disconnected.Subscribe(e=>{foreach(var pair in new List<KeyValuePair<uint,Pending>>(pending))if(ReferenceEquals(pair.Value.Peer,e.Peer)){pending.Remove(pair.Key);pair.Value.Completion.TrySetException(new InvalidOperationException("UI peer disconnected."));}});
    }
    private static byte[] Encode(Packet packet) {var data=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(packet));if(data.Length>16384)throw new ArgumentException("UI message exceeds transport limit.");return data;}
    internal static bool Alert(LegacyNetworkPeer peer,LegacyAlertOptions alert)
    {LegacyPluginApiHost.CheckThread();if(!UnityEngine.Networking.NetworkServer.active)throw new InvalidOperationException("Remote UI requires a server.");LegacyAlerts.Validate(alert);return channel.Send(Encode(new Packet {Kind=1,Alert=alert}),peer);}
    internal static Task<bool> Dialog(LegacyPluginContext owner,LegacyNetworkPeer peer,LegacyDialogOptions options,float timeout)
    {
        LegacyPluginApiHost.CheckThread();if(!UnityEngine.Networking.NetworkServer.active||peer==null)throw new InvalidOperationException("Remote dialog requires a server peer.");
        if(float.IsNaN(timeout)||timeout<1||timeout>3600||pending.Count>=64)throw new ArgumentException("Dialog timeout 1..3600 seconds; maximum 64 pending dialogs.");
        options=options.Copy();uint id=++sequence;if(id==0)id=++sequence;
        var item=new Pending {Owner=owner,Peer=peer,Deadline=Time.realtimeSinceStartup+timeout};var bytes=Encode(new Packet {Kind=2,Id=id,Dialog=options});pending.Add(id,item);
        try{if(!channel.Send(bytes,peer))throw new InvalidOperationException("No negotiated UI peer.");}catch(Exception e){pending.Remove(id);item.Completion.TrySetException(e);}return item.Completion.Task;
    }
    private static async void Receive(LegacyNetworkMessage message)
    {
        try
        {
            var packet=JsonConvert.DeserializeObject<Packet>(new UTF8Encoding(false,true).GetString(message.Payload),new JsonSerializerSettings {MaxDepth=8,MissingMemberHandling=MissingMemberHandling.Error});if(packet==null)return;
            if(message.IsServer){if(packet.Kind==3&&pending.TryGetValue(packet.Id,out var item)&&ReferenceEquals(item.Peer,message.Sender)){pending.Remove(packet.Id);item.Completion.TrySetResult(packet.Result);}return;}
            if(!message.Sender.IsServer)return;
            if(packet.Kind==1)LegacyAlerts.Show(packet.Alert);
            else if(packet.Kind==2&&packet.Id!=0)
            {bool result=await LegacyDialogs.ShowAsync(packet.Dialog);await LegacyPluginApiHost.InternalContext.InvokeAsync(()=>channel.Send(Encode(new Packet {Kind=3,Id=packet.Id,Result=result}),message.Sender));}
        }
        catch(Exception ex){BigCityLegacyPlugin.Log?.LogWarning("Native UI packet: "+ex.Message);}
    }
    internal static void Tick(){foreach(var pair in new List<KeyValuePair<uint,Pending>>(pending))if(pair.Value.Owner.IsDisposed){pending.Remove(pair.Key);pair.Value.Completion.TrySetCanceled();}else if(Time.realtimeSinceStartup>=pair.Value.Deadline){pending.Remove(pair.Key);pair.Value.Completion.TrySetException(new TimeoutException("Remote dialog timed out."));}}
}
