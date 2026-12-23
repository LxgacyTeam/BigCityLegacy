using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Xml;
using UnityEngine;
using UnityEngine.Networking;

internal static class LegacyRaceXmlNetwork
{
    internal const int InlineBudget = 128 * 1024;
    internal const int MaxBytes = 4 * 1024 * 1024;
    private const int NativeBudget = 30000;
    private const short MessageId = 18475;
    private const string Marker = "bcl.race.v1", Inline = "bcl.race.z";
    private const byte Request = 0, Header = 1, Chunk = 2, Ack = 3, Ready = 4;
    private const float Timeout = 90f;

    private sealed class Payload
    {
        internal string Hash;
        internal byte[] Packed;
        internal readonly HashSet<NetworkConnection> ReadyPeers = new HashSet<NetworkConnection>();
        internal readonly Dictionary<NetworkConnection, PendingJoin> Pending =
            new Dictionary<NetworkConnection, PendingJoin>();
    }

    private sealed class PendingJoin
    {
        internal NetInputControl Input;
        internal string Data;
        internal ushort Id;
    }

    private sealed class ClientTrack
    {
        internal NetRace Race;
        internal string Token, Source, Xml;
        internal float LastRequest = -10f;
        internal bool Deferred, Confirmed;
        internal LegacyCarXmlTransfer Transfer;
    }

    private static ConditionalWeakTable<NetRace, Payload> payloads = new ConditionalWeakTable<NetRace, Payload>();
    private static readonly Dictionary<NetworkConnection, LegacyCarXmlTransfer> sending =
        new Dictionary<NetworkConnection, LegacyCarXmlTransfer>();
    private static readonly Dictionary<uint, ClientTrack> tracks = new Dictionary<uint, ClientTrack>();
    private static int cursor;

    internal static string Prepare(NetRace race, string xml)
    {
        payloads.Remove(race);
        byte[] source = LegacyCarXmlCodec.Utf8.GetBytes(xml);
        if (source.Length <= NativeBudget) return xml;
        if (source.Length > MaxBytes) throw new InvalidDataException("Race XML exceeds 4 MiB.");

        string hash = LegacyCarXmlCodec.Hash(source);
        byte[] packed;
        using (var buffer = new MemoryStream())
        {
            using (var zip = new DeflateStream(buffer, CompressionMode.Compress, true))
                zip.Write(source, 0, source.Length);
            packed = buffer.ToArray();
        }
        payloads.Add(race, new Payload { Hash = hash, Packed = packed });
        string marker = "<root " + Marker + "=\"" + hash + "\"";
        if (source.Length <= InlineBudget && (packed.Length + 2) / 3 * 4 + marker.Length + Inline.Length + 8 < NativeBudget)
            return marker + " " + Inline + "=\"" + Convert.ToBase64String(packed) + "\" />";
        return marker + " />";
    }

    private static string Expand(byte[] compressed, string hash)
    {
        using (var input = new MemoryStream(compressed, false))
        using (var zip = new DeflateStream(input, CompressionMode.Decompress))
        using (var output = new MemoryStream())
        {
            var buffer = new byte[8192];
            int count;
            while ((count = zip.Read(buffer, 0, buffer.Length)) > 0)
            {
                if (output.Length + count > MaxBytes) throw new InvalidDataException("Expanded race XML exceeds 4 MiB.");
                output.Write(buffer, 0, count);
            }
            byte[] data = output.ToArray();
            if (LegacyCarXmlCodec.Hash(data) != hash) throw new InvalidDataException("Race XML checksum mismatch.");
            string xml = LegacyCarXmlCodec.Utf8.GetString(data);
            using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings
            { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxBytes }))
            {
                if (reader.MoveToContent() != XmlNodeType.Element || reader.Name != "root")
                    throw new InvalidDataException("Invalid race XML root.");
                while (reader.Read()) { }
            }
            return xml;
        }
    }

    internal static void StartServer() { StopServer(); NetworkServer.RegisterHandler(MessageId, ReceiveServer); }
    internal static void StopServer()
    {
        payloads = new ConditionalWeakTable<NetRace, Payload>();
        sending.Clear();
        cursor = 0;
    }
    internal static void StartClient(NetworkClient client) { StopClient(); client.RegisterHandler(MessageId, ReceiveClient); }
    internal static void StopClient() => tracks.Clear();

    internal static bool MayJoin(NetRace race, NetInputControl input, string data, ushort id)
    {
        if (!payloads.TryGetValue(race, out var payload)) return true;
        var connection = input && input.netConnect ? input.netConnect.conn : null;
        if (connection == null) return false;
        if (payload.ReadyPeers.Contains(connection)) return true;
        if (race.state == Net_BaseEvent.CurState.Lobbi)
            payload.Pending[connection] = new PendingJoin { Input = input, Data = data, Id = id };
        return false;
    }

    internal static void CancelJoin(NetRace race, NetInputControl input)
    {
        if (input && input.netConnect && input.netConnect.conn != null &&
            payloads.TryGetValue(race, out var payload))
            payload.Pending.Remove(input.netConnect.conn);
    }

    internal static void Observe(NetRace race)
    {
        string xml = race.eventDataXml;
        if (race.netId.Value == 0 || string.IsNullOrEmpty(xml) ||
            !xml.StartsWith("<root " + Marker + "=", StringComparison.Ordinal)) return;
        if (tracks.TryGetValue(race.netId.Value, out var previous) && previous.Race == race && previous.Source == xml) return;
        try
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new StringReader(xml), new XmlReaderSettings
            { XmlResolver = null, DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = NativeBudget }))
                document.Load(reader);
            string token = document.DocumentElement.GetAttribute(Marker);
            if (!LegacyCarXmlCodec.IsHash(token)) return;
            string packed = document.DocumentElement.GetAttribute(Inline);
            var track = new ClientTrack { Race = race, Token = token, Source = xml };
            if (packed.Length > 0) track.Xml = Expand(Convert.FromBase64String(packed), token);
            tracks[race.netId.Value] = track;
        }
        catch (Exception ex) { Debug.LogWarning("[BCL race] Invalid route descriptor: " + ex.Message); }
    }

    internal static string Resolve(NetRace race)
    {
        if (string.IsNullOrEmpty(race.eventDataXml) || !race.eventDataXml.StartsWith("<root " + Marker + "=", StringComparison.Ordinal))
            return race.eventDataXml;
        Observe(race);
        if (!tracks.TryGetValue(race.netId.Value, out var track) || track.Race != race) return null;
        if (track.Xml == null) track.Deferred = true;
        return track.Xml;
    }

    private static bool Send(NetworkConnection connection, byte kind, uint id, Action<NetworkWriter> body)
    {
        if (connection == null || !connection.isReady) return false;
        var writer = new NetworkWriter();
        writer.StartMessage(MessageId);
        writer.Write(kind);
        writer.Write(id);
        body(writer);
        writer.FinishMessage();
        return connection.SendWriter(writer, 0);
    }

    private static void ReceiveServer(NetworkMessage message)
    {
        try
        {
            var reader = message.reader;
            byte kind = reader.ReadByte();
            uint id = reader.ReadUInt32();
            if (message.conn == null || !message.conn.isReady) return;
            var node = NetworkServer.FindLocalObject(new NetworkInstanceId(id));
            var race = node ? node.GetComponent<NetRace>() : null;
            var identity = node ? node.GetComponent<NetworkIdentity>() : null;
            if (!race || !identity || identity.observers == null || !identity.observers.Contains(message.conn) ||
                !payloads.TryGetValue(race, out var payload)) return;

            if (kind == Ack)
            {
                if (sending.TryGetValue(message.conn, out var transfer) && transfer.Id == id)
                {
                    transfer.Ack(reader.ReadInt32(), Time.realtimeSinceStartup);
                    if (transfer.Acknowledged == transfer.Count) sending.Remove(message.conn);
                }
                return;
            }
            if (kind != Ready && kind != Request || reader.ReadString() != payload.Hash) return;
            if (kind == Ready)
            {
                payload.ReadyPeers.Add(message.conn);
                if (sending.TryGetValue(message.conn, out var complete) && complete.Id == id)
                    sending.Remove(message.conn);
                if (payload.Pending.TryGetValue(message.conn, out var pending))
                {
                    payload.Pending.Remove(message.conn);
                    if (pending.Input && race.state == Net_BaseEvent.CurState.Lobbi)
                        race.AddPlayer(pending.Input, pending.Data, pending.Id);
                }
            }
            else if (!sending.ContainsKey(message.conn) && !payload.ReadyPeers.Contains(message.conn))
            {
                sending.Add(message.conn, new LegacyCarXmlTransfer
                { Id = id, Bytes = payload.Packed, Token = payload.Hash, LastProgress = Time.realtimeSinceStartup });
            }
        }
        catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is IndexOutOfRangeException) { }
    }

    private static void ReceiveClient(NetworkMessage message)
    {
        ClientTrack track = null;
        try
        {
            var reader = message.reader;
            byte kind = reader.ReadByte();
            uint id = reader.ReadUInt32();
            if (!tracks.TryGetValue(id, out track) || !track.Race || track.Xml != null) return;
            float now = Time.realtimeSinceStartup;
            if (kind == Header)
            {
                string hash = reader.ReadString();
                int length = reader.ReadInt32();
                if (hash == track.Token && length > 0 && length <= MaxBytes + 65536)
                    track.Transfer = new LegacyCarXmlTransfer { Id = id, Bytes = new byte[length], LastProgress = now };
                return;
            }
            var transfer = track.Transfer;
            if (kind != Chunk || transfer == null) return;
            int index = reader.ReadInt32();
            int lengthOfChunk = reader.ReadUInt16();
            if (lengthOfChunk > LegacyCarXmlTransfer.ChunkSize) throw new InvalidDataException("Oversized race XML chunk.");
            transfer.Add(index, reader.ReadBytes(lengthOfChunk), now);
            if (transfer.Received == transfer.Count)
            {
                track.Xml = Expand(transfer.Bytes, track.Token);
                track.Transfer = null;
            }
            Send(message.conn, Ack, id, writer => writer.Write(transfer.Received));
        }
        catch (Exception ex)
        {
            if (track != null) track.Transfer = null;
            Debug.LogWarning("[BCL race] Route transfer failed: " + ex.Message);
        }
    }

    internal static void Tick()
    {
        float now = Time.realtimeSinceStartup;
        if (sending.Count != 0)
        {
            var peers = new List<NetworkConnection>(sending.Keys);
            int budget = 32;
            for (int i = 0; i < peers.Count && budget > 0; i++)
            {
                var connection = peers[(cursor + i) % peers.Count];
                if (!sending.TryGetValue(connection, out var transfer)) continue;
                if (!connection.isReady || now - transfer.LastProgress > Timeout)
                {
                    sending.Remove(connection);
                    continue;
                }
                if (!transfer.Begun)
                {
                    transfer.Begun = Send(connection, Header, transfer.Id, writer =>
                    { writer.Write(transfer.Token); writer.Write(transfer.Bytes.Length); });
                    continue;
                }
                while (budget > 0 && transfer.Sent < transfer.Count &&
                    transfer.Sent - transfer.Acknowledged < LegacyCarXmlTransfer.Window)
                {
                    int index = transfer.Sent++, offset = index * LegacyCarXmlTransfer.ChunkSize;
                    int size = Math.Min(LegacyCarXmlTransfer.ChunkSize, transfer.Bytes.Length - offset);
                    bool sent = Send(connection, Chunk, transfer.Id, writer =>
                    {
                        writer.Write(index);
                        writer.Write((ushort)size);
                        var bytes = new byte[size];
                        Buffer.BlockCopy(transfer.Bytes, offset, bytes, 0, size);
                        writer.Write(bytes, size);
                    });
                    if (!sent) { transfer.Sent--; break; }
                    budget--;
                }
            }
            cursor = (cursor + 1) % peers.Count;
        }

        if (tracks.Count == 0) return;
        var client = ClientScene.readyConnection;
        if (client == null || !client.isReady) return;
        foreach (var id in new List<uint>(tracks.Keys))
        {
            var track = tracks[id];
            if (!track.Race) { tracks.Remove(id); continue; }
            if (track.Xml != null)
            {
                if (!track.Confirmed) track.Confirmed = Send(client, Ready, id, writer => writer.Write(track.Token));
                if (track.Deferred)
                {
                    track.Deferred = false;
                    if (track.Race.state == Net_BaseEvent.CurState.BeginRace || track.Race.state == Net_BaseEvent.CurState.Race)
                    {
                        try { RacePatches.StartClientRace(track.Race, track.Xml); }
                        catch (Exception ex) { Debug.LogWarning("[BCL race] Could not initialize the route: " + ex.Message); }
                    }
                }
            }
            else if (now - track.LastRequest >= 3f && (track.Transfer == null || now - track.Transfer.LastProgress > Timeout))
            {
                track.Transfer = null;
                if (Send(client, Request, id, writer => writer.Write(track.Token))) track.LastRequest = now;
            }
        }
    }
}
