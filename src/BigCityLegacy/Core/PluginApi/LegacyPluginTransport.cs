using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BigCityLegacy.Api;
using UnityEngine;
using UnityEngine.Networking;

namespace BigCityLegacy.Api
{
    public sealed class LegacyNetworkEnvelope
    {
        public string PluginId { get; internal set; }
        public ushort MessageId { get; internal set; }
        public int ProtocolVersion { get; internal set; }
        public byte[] Payload { get; internal set; }
    }
    /// <summary>Opaque, session-bound destination. Never construct or persist a peer between sessions.</summary>
    public sealed class LegacyNetworkPeer
    {
        internal LegacyNetworkPeer() { }
        public int ConnectionId { get; internal set; }
        public NetInputControl Player { get; internal set; }
        public bool IsServer { get; internal set; }
        internal NetworkConnection Connection;
        internal uint Session;
    }
    public sealed class LegacyNetworkMessage
    {
        public LegacyNetworkPeer Sender { get; internal set; }
        public LegacyNetworkEnvelope Envelope { get; internal set; }
        public bool IsServer { get; internal set; }
        public byte[] Payload => Envelope.Payload;
    }
    public interface ILegacyNetworkChannel : IDisposable
    {
        ushort MessageId { get; }
        bool Send(byte[] payload, LegacyNetworkPeer peer = null);
        int Broadcast(byte[] payload);
        Task<byte[]> RequestAsync(byte[] payload, LegacyNetworkPeer peer = null, float timeoutSeconds = 10f, CancellationToken cancellation = default(CancellationToken));
    }
    public interface ILegacyNetworkService
    {
        bool IsServer { get; }
        bool IsReady { get; }
        IReadOnlyList<LegacyNetworkPeer> Peers { get; }
        ILegacyNetworkChannel OpenChannel(ushort messageId, Action<LegacyNetworkMessage> receive = null, Func<LegacyNetworkMessage, byte[]> request = null);
        IDisposable ExtendCarXml(Func<CarControl, string> write, Action<CarControl, string> read);
    }
}

internal sealed class LegacyNetworkService : ILegacyNetworkService
{
    private readonly LegacyPluginContext owner;
    internal LegacyNetworkService(LegacyPluginContext owner) { this.owner = owner; }
    public bool IsServer { get { owner.Check(); return NetworkServer.active; } }
    public bool IsReady => Peers.Count != 0;
    public IReadOnlyList<LegacyNetworkPeer> Peers { get { owner.Check(); return LegacyPluginTransport.Peers(owner).ToArray(); } }
    public ILegacyNetworkChannel OpenChannel(ushort messageId, Action<LegacyNetworkMessage> receive = null, Func<LegacyNetworkMessage, byte[]> request = null)
    { owner.Check(); return LegacyPluginTransport.Open(owner, messageId, receive, request); }
    public IDisposable ExtendCarXml(Func<CarControl, string> write, Action<CarControl, string> read) => LegacyCarXmlExtensions.Register(owner, write, read);
}
internal sealed class LegacyNetworkChannel : ILegacyNetworkChannel
{
    internal readonly LegacyPluginContext Owner;
    internal Action<LegacyNetworkMessage> Receive;
    internal Func<LegacyNetworkMessage, byte[]> Request;
    internal bool Disposed;
    public ushort MessageId { get; }
    internal LegacyNetworkChannel(LegacyPluginContext owner, ushort id, Action<LegacyNetworkMessage> receive, Func<LegacyNetworkMessage, byte[]> request)
    { Owner = owner; MessageId = id; Receive = receive; Request = request; }
    private void Check() { Owner.Check(); if (Disposed) throw new ObjectDisposedException("Network channel"); }
    public bool Send(byte[] payload, LegacyNetworkPeer peer = null) { Check(); return LegacyPluginTransport.Send(this, peer, 3, 0, payload); }
    public int Broadcast(byte[] payload)
    { Check(); if (!NetworkServer.active) throw new InvalidOperationException("Broadcast requires a server."); int count = 0; foreach (var peer in LegacyPluginTransport.Peers(Owner).Where(p => !p.IsServer).ToArray()) if (Send(payload, peer)) count++; return count; }
    public Task<byte[]> RequestAsync(byte[] payload, LegacyNetworkPeer peer = null, float timeoutSeconds = 10f, CancellationToken cancellation = default(CancellationToken))
    { Check(); return LegacyPluginTransport.Request(this, peer, payload, timeoutSeconds, cancellation); }
    public void Dispose() { if (Disposed) return; LegacyPluginApiHost.CheckThread(); Disposed = true; LegacyPluginTransport.Remove(this); Receive = null; Request = null; Owner.Untrack(this); }
}
internal static class LegacyPluginTransport
{
    internal const short MessageId = 18474;
    internal const int MaxPayload = 16384, MaxPacket = MaxPayload + 600;
    private sealed class Budget
    {
        private double time = Time.realtimeSinceStartup, messages = 240, bytes = 262144;
        internal bool Take(int size)
        {
            double now = Time.realtimeSinceStartup, delta = Math.Max(0, now - time); time = now;
            messages = Math.Min(240, messages + delta * 120); bytes = Math.Min(262144, bytes + delta * 131072);
            if (messages < 1 || bytes < size) return false; messages--; bytes -= size; return true;
        }
    }
    private sealed class Session
    {
        internal LegacyNetworkPeer Peer;
        internal List<LegacyPluginRecord> Capabilities;
        internal bool Ready, HelloSent;
        internal float Deadline;
        internal readonly Budget Incoming = new Budget(), Outgoing = new Budget();
    }
    private sealed class Pending
    {
        internal uint Id; internal Session Session; internal LegacyNetworkChannel Channel; internal float Deadline; internal CancellationToken Cancellation;
        internal readonly TaskCompletionSource<byte[]> Completion = new TaskCompletionSource<byte[]>(TaskCreationOptions.RunContinuationsAsynchronously);
    }
    private static readonly Dictionary<NetworkConnection, Session> sessions = new Dictionary<NetworkConnection, Session>();
    private static Session server;
    private static NetworkClient client;
    private static readonly List<LegacyNetworkChannel> channels = new List<LegacyNetworkChannel>();
    private static readonly Dictionary<uint, Pending> pending = new Dictionary<uint, Pending>();
    private static uint generation, requestId;
    private static uint Next(ref uint value) { if (++value == 0) ++value; return value; }
    internal static void StartServer() { StopServer(); NetworkServer.RegisterHandler(MessageId, ReceiveServer); }
    internal static void StopServer() { foreach (var session in sessions.Values.ToArray()) Lost(session, true); sessions.Clear(); }
    internal static void StartClient(NetworkClient value) { StopClient(); client = value; value.RegisterHandler(MessageId, ReceiveClient); }
    internal static void StopClient() { if (server != null) Lost(server, false); server = null; client = null; }
    internal static void Admit(NetConnect connect, IList<LegacyPluginRecord> records, int apiVersion)
    {
        if (connect?.conn == null || apiVersion != LegacyPluginApi.TransportProtocolVersion || records == null) return;
        Forget(connect.conn);
        sessions[connect.conn] = new Session { Peer = new LegacyNetworkPeer { Connection = connect.conn, ConnectionId = connect.conn.connectionId, Session = Next(ref generation) },
            Capabilities = records.ToList(), Deadline = Time.realtimeSinceStartup + 30f };
    }
    internal static void Forget(NetworkConnection connection)
    { if (connection != null && sessions.TryGetValue(connection, out var s)) { sessions.Remove(connection); Lost(s, true); } }
    private static void Lost(Session session, bool onServer)
    {
        bool wasReady = session.Ready; session.Ready = false;
        foreach (var p in pending.Values.Where(p => p.Session == session).ToArray()) { pending.Remove(p.Id); p.Completion.TrySetException(new InvalidOperationException("Network session ended.")); }
        if (wasReady) LegacyGameEventBus.Emit("network.disconnected", new LegacyNetworkEvent { Peer = session.Peer, IsServer = onServer }, owner => Supports(owner, session));
    }
    internal static IEnumerable<LegacyNetworkPeer> Peers(LegacyPluginContext owner)
    {
        IEnumerable<Session> all = sessions.Values;
        if (server != null) all = all.Concat(new[] { server });
        return all.Where(s => s.Ready && Supports(owner, s)).Select(s => s.Peer);
    }
    private static bool Supports(LegacyPluginContext owner, Session session)
    {
        if (owner.IsDisposed || !owner.Owner || !owner.Owner.isActiveAndEnabled || !LegacyPlugins.GetStatus(owner.Plugin.Guid).IsEnabled || owner.Plugin.FeatureLevel == LegacyPluginFeatureLevel.ClientOnly || owner.Plugin.FeatureLevel == LegacyPluginFeatureLevel.ServerOnly) return false;
        return session.Capabilities.Any(p => string.Equals(p.Guid, owner.Plugin.Guid, StringComparison.OrdinalIgnoreCase) && p.ApiProtocol == LegacyPluginApi.ProtocolVersion &&
            p.PluginProtocol == owner.Plugin.ProtocolVersion && p.IsEnabled && p.FeatureLevel != LegacyPluginFeatureLevel.ServerOnly && p.FeatureLevel != LegacyPluginFeatureLevel.ClientOnly);
    }
    internal static LegacyNetworkChannel Open(LegacyPluginContext owner, ushort id, Action<LegacyNetworkMessage> receive, Func<LegacyNetworkMessage, byte[]> request)
    {
        if (id == 0 || channels.Any(c => c.Owner == owner && c.MessageId == id)) throw new ArgumentException("Channel IDs must be unique, nonzero, and local to this plugin.");
        if (channels.Count(c => c.Owner == owner) >= 64) throw new InvalidOperationException("Maximum 64 channels per context.");
        var channel = new LegacyNetworkChannel(owner, id, receive, request); channels.Add(channel); return owner.Track(channel);
    }
    internal static void Remove(LegacyNetworkChannel channel)
    {
        channels.Remove(channel);
        foreach (var p in pending.Values.Where(p => p.Channel == channel).ToArray()) { pending.Remove(p.Id); p.Completion.TrySetCanceled(); }
    }
    internal static void CancelContext(LegacyPluginContext owner) { foreach (var c in channels.Where(c => c.Owner == owner).ToArray()) c.Dispose(); }
    private static Session Destination(LegacyPluginContext owner, LegacyNetworkPeer peer)
    {
        Session session = null;
        if (peer != null && peer.IsServer) session = server;
        else if (NetworkServer.active) { if (peer != null) sessions.TryGetValue(peer.Connection, out session); }
        else session = server;
        return session != null && session.Ready && (peer == null || ReferenceEquals(peer, session.Peer)) && Supports(owner, session) ? session : null;
    }
    private static void ValidatePayload(byte[] data) { if (data == null || data.Length > MaxPayload) throw new ArgumentException("PTAPI payload limit is 16384 bytes."); }
    internal static bool Send(LegacyNetworkChannel channel, LegacyNetworkPeer peer, byte kind, uint correlation, byte[] payload)
    {
        ValidatePayload(payload);
        var s = Destination(channel.Owner, peer); if (s == null) return false;
        return SendToSession(channel, s, kind, correlation, payload);
    }
    private static bool SendToSession(LegacyNetworkChannel channel, Session s, byte kind, uint correlation, byte[] payload)
    {
        ValidatePayload(payload);
        if (channel.Disposed || !s.Ready || !Supports(channel.Owner, s)) return false;
        if (!channel.Owner.Internal && !s.Outgoing.Take(payload.Length + 200)) return false;
        return s.Peer.Connection.Send(MessageId, new Packet { Kind = kind, Session = s.Peer.Session, Plugin = channel.Owner.Plugin.Guid,
            PluginProtocol = channel.Owner.Plugin.ProtocolVersion, Id = channel.MessageId, Correlation = correlation, Payload = payload });
    }
    internal static Task<byte[]> Request(LegacyNetworkChannel channel, LegacyNetworkPeer peer, byte[] payload, float timeout, CancellationToken cancellation)
    {
        ValidatePayload(payload);
        if (float.IsNaN(timeout) || timeout < .1f || timeout > 120f) throw new ArgumentOutOfRangeException(nameof(timeout));
        if (cancellation.IsCancellationRequested) return Task.FromCanceled<byte[]>(cancellation);
        var s = Destination(channel.Owner, peer) ?? throw new InvalidOperationException("No negotiated plugin peer.");
        if (pending.Count >= (channel.Owner.Internal ? 256 : 224) || !channel.Owner.Internal && pending.Values.Count(p => p.Channel.Owner == channel.Owner) >= 64) throw new InvalidOperationException("PTAPI request queue is full.");
        uint id = Next(ref requestId);
        var p = new Pending { Id = id, Session = s, Channel = channel, Deadline = Time.realtimeSinceStartup + timeout, Cancellation = cancellation };
        pending.Add(id, p);
        try
        {
            if (!Send(channel, peer, 4, id, payload)) throw new InvalidOperationException("PTAPI send failed or rate limit exceeded.");
        }
        catch (Exception ex) { pending.Remove(id); p.Completion.TrySetException(ex); }
        return p.Completion.Task;
    }
    internal static void Tick()
    {
        foreach (var p in pending.Values.ToArray())
        {
            if (p.Cancellation.IsCancellationRequested) { pending.Remove(p.Id); p.Completion.TrySetCanceled(); }
            else if (Time.realtimeSinceStartup >= p.Deadline) { pending.Remove(p.Id); p.Completion.TrySetException(new TimeoutException("PTAPI request timed out.")); }
        }
        foreach (var s in sessions.Values.ToArray())
        {
            if (s.Ready) continue;
            if (s.HelloSent)
            {
                if (Time.realtimeSinceStartup >= s.Deadline) { sessions.Remove(s.Peer.Connection); Lost(s, true); }
                continue;
            }
            if (!s.Peer.Connection.isReady) continue;
            NetInputControl player = null;
            for (int i = 0; i < NetManager.curCount; i++) { var input = NetManager.netControlsByIndex[i]; if (input && input.isConnected && input.netConnect && input.netConnect.conn == s.Peer.Connection) { player = input; break; } }
            if (!player) continue;
            s.Peer.Player = player;
            var records = LegacyApiCapabilities.Records();
            s.HelloSent = s.Peer.Connection.Send(MessageId, new Packet { Kind = 1, Session = s.Peer.Session, Payload = LegacyApiCapabilities.EncodeBytes(records, LegacyPluginApi.TransportProtocolVersion) });
            if (s.HelloSent) s.Deadline = Time.realtimeSinceStartup + 30f;
        }
    }
    private static void ReceiveServer(NetworkMessage message)
    { if (message.conn != null && sessions.TryGetValue(message.conn, out var s)) Receive(message, s, true); }
    private static void ReceiveClient(NetworkMessage message)
    {
        if (client == null || message.conn != client.connection) return;
        if (server == null) server = new Session { Peer = new LegacyNetworkPeer { Connection = message.conn, ConnectionId = message.conn.connectionId, IsServer = true } };
        Receive(message, server, false);
    }
    private static void Receive(NetworkMessage message, Session s, bool onServer)
    {
        try
        {
            var reader = Frame(message.reader);
            if (!s.Incoming.Take(reader.Length)) return;
            var packet = reader.ReadMessage<Packet>();
            if (packet.Kind == 1 && !onServer && !s.HelloSent)
            {
                s.Capabilities = LegacyApiCapabilities.DecodeBytes(packet.Payload, out var version);
                if (version != LegacyPluginApi.TransportProtocolVersion || packet.Session == 0) return;
                s.Peer.Session = packet.Session; s.HelloSent = true;
                s.Ready = message.conn.Send(MessageId, new Packet { Kind = 2, Session = packet.Session });
                if (s.Ready) Ready(s, false); return;
            }
            if (packet.Session != s.Peer.Session) return;
            if (packet.Kind == 2 && onServer && s.HelloSent && !s.Ready) { s.Ready = true; Ready(s, true); return; }
            if (!s.Ready || packet.Kind < 3 || packet.Kind > 6) return;
            var owner = LegacyPluginApiHost.Find(packet.Plugin);
            if (owner == null || !owner.Owner || !owner.Owner.isActiveAndEnabled || !Supports(owner, s) || packet.PluginProtocol != owner.Plugin.ProtocolVersion) return;
            var channel = channels.FirstOrDefault(c => c.Owner == owner && c.MessageId == packet.Id);
            if (channel == null || channel.Disposed) return;
            if (packet.Kind == 5 || packet.Kind == 6)
            {
                if (!pending.TryGetValue(packet.Correlation, out var p) || p.Session != s || p.Channel != channel) return;
                pending.Remove(p.Id);
                if (packet.Kind == 6) p.Completion.TrySetException(new InvalidOperationException("Remote PTAPI handler failed or is unavailable."));
                else p.Completion.TrySetResult(packet.Payload); return;
            }
            var args = new LegacyNetworkMessage { Sender = s.Peer, IsServer = onServer, Envelope = new LegacyNetworkEnvelope { PluginId = owner.Plugin.Guid, MessageId = packet.Id, ProtocolVersion = packet.PluginProtocol, Payload = packet.Payload } };
            try
            {
                if (packet.Kind == 3) channel.Receive?.Invoke(args);
                else if (channel.Request != null) { var response = channel.Request(args); SendToSession(channel, s, 5, packet.Correlation, response ?? Array.Empty<byte>()); }
                else SendToSession(channel, s, 6, packet.Correlation, Array.Empty<byte>());
            }
            catch (Exception ex) { owner.Logger.LogError("PTAPI channel " + packet.Id + ": " + ex); if (packet.Kind == 4) SendToSession(channel, s, 6, packet.Correlation, Array.Empty<byte>()); }
        }
        catch (Exception ex) { BigCityLegacyPlugin.Log?.LogDebug("Rejected PTAPI packet: " + ex.Message); }
    }
    private static void Ready(Session s, bool onServer) => LegacyGameEventBus.Emit("network.ready", new LegacyNetworkEvent { Peer = s.Peer, IsServer = onServer }, owner => Supports(owner, s));
    // HLAPI HandleFragment passes a reader at offset 4 over the *capacity* of
    // its reusable buffer, unlike ordinary messages (exact payload, offset 0).
    // Recover the native frame length before enforcing bounds/trailing bytes.
    internal static NetworkReader Frame(NetworkReader source)
    {
        if (source.Position == 0)
        { if (source.Length > MaxPacket) throw new FormatException("PTAPI packet is too large."); return source; }
        if (source.Position != 4) throw new FormatException("Unexpected UNet frame offset.");
        source.SeekZero(); int size = source.ReadUInt16(); short type = source.ReadInt16();
        if (type != MessageId || size > MaxPacket || size > source.Length - 4) throw new FormatException("Invalid UNet fragment frame.");
        return new NetworkReader(source.ReadBytes(size));
    }
    internal sealed class Packet : MessageBase
    {
        internal byte Kind; internal uint Session, Correlation; internal ushort Id; internal int PluginProtocol; internal string Plugin; internal byte[] Payload = Array.Empty<byte>();
        public override void Serialize(NetworkWriter writer)
        {
            writer.Write((byte)LegacyPluginApi.TransportProtocolVersion); writer.Write(Kind); writer.Write(Session);
            if (Kind == 2) return;
            if (Kind != 1) { writer.Write(Plugin); writer.Write(PluginProtocol); writer.Write(Id); writer.Write(Correlation); }
            ValidatePayload(Payload); writer.Write((ushort)Payload.Length); writer.Write(Payload, Payload.Length);
        }
        public override void Deserialize(NetworkReader reader)
        {
            if (reader.ReadByte() != LegacyPluginApi.TransportProtocolVersion) throw new FormatException("Unsupported PTAPI protocol.");
            Kind = reader.ReadByte(); Session = reader.ReadUInt32();
            if (Kind < 1 || Kind > 6) throw new FormatException("Invalid PTAPI operation.");
            if (Kind != 2)
            {
                if (Kind != 1)
                {
                    Plugin = reader.ReadString(); PluginProtocol = reader.ReadInt32(); Id = reader.ReadUInt16(); Correlation = reader.ReadUInt32();
                    if (Plugin == null || Plugin.Length > 128 || PluginProtocol < 1 || Id == 0 || (Kind == 3 ? Correlation != 0 : Correlation == 0)) throw new FormatException("Invalid PTAPI envelope.");
                }
                int count = reader.ReadUInt16(); if (count > MaxPayload || count > reader.Length - reader.Position) throw new FormatException("Invalid PTAPI payload length.");
                Payload = reader.ReadBytes(count);
            }
            if (reader.Position != reader.Length) throw new FormatException("Trailing PTAPI data.");
        }
    }
}
