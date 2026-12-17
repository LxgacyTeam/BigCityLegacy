using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigCityLegacy.Api
{
    public interface ILegacyEvent<T> { IDisposable Subscribe(Action<T> handler, int priority = 0); }
    public interface ILegacyGameEvents
    {
        LegacyPlayerEvents Player { get; }
        LegacyVehicleEvents Vehicle { get; }
        LegacyWeaponEvents Weapon { get; }
        LegacyModeEvents Modes { get; }
        LegacyCsEvents CS { get; }
        LegacyNetworkEvents Network { get; }
    }
    public class LegacyControlEvent
    {
        public Control Control { get; internal set; }
        public bool IsServer { get; internal set; }
        public bool IsOnline { get; internal set; }
    }
    public sealed class LegacyDamageEvent : LegacyControlEvent
    {
        public float OriginalAmount { get; internal set; }
        public float Amount { get; set; }
        public WhoKill Source { get; internal set; }
        private bool cancelled;
        /// <summary>Cancellation is sticky: another subscriber cannot undo it.</summary>
        public bool Cancel { get => cancelled; set { cancelled |= value; } }
    }
    public sealed class LegacyHealthEvent : LegacyControlEvent
    {
        public float Previous { get; internal set; }
        public float Current { get; internal set; }
        public bool IsInitialization { get; internal set; }
    }
    public sealed class LegacySeatEvent : LegacyControlEvent
    { public Control PreviousVehicle { get; internal set; } public Control Vehicle { get; internal set; } }
    public sealed class LegacyPlayerConnectionEvent
    {
        public NetInputControl Player { get; internal set; }
        public string Nickname { get; internal set; }
        public string PreviousNickname { get; internal set; }
        public bool IsServer { get; internal set; }
    }
    public sealed class LegacyChatEvent
    {
        public NetInputControl Player { get; internal set; }
        public string Text { get; set; }
        private bool cancelled;
        public bool Cancel { get => cancelled; set { cancelled |= value; } }
    }
    public sealed class LegacyWeaponSelectionEvent : LegacyControlEvent
    {
        public Weapone Previous { get; internal set; }
        public Weapone Current { get; internal set; }
    }
    public sealed class LegacyWeaponEvent
    {
        public Weapone Weapon { get; internal set; }
        public bool IsServer { get; internal set; }
        private bool cancelled;
        public bool Cancel { get => cancelled; set { cancelled |= value; } }
    }
    public sealed class LegacyModeEvent
    {
        public Net_BaseEvent Mode { get; internal set; }
        public int PreviousState { get; internal set; }
        public int State { get; internal set; }
        public bool IsServer { get; internal set; }
    }
    public sealed class LegacyNetworkEvent
    {
        public LegacyNetworkPeer Peer { get; internal set; }
        public bool IsServer { get; internal set; }
    }
    public sealed class LegacyNetworkLifecycleEvent
    { public bool IsServer { get; internal set; } }
    public sealed class LegacyPlayerEvents
    {
        public ILegacyEvent<LegacyControlEvent> Spawned { get; internal set; }
        public ILegacyEvent<LegacyControlEvent> Despawned { get; internal set; }
        public ILegacyEvent<LegacyControlEvent> Respawned { get; internal set; }
        public ILegacyEvent<LegacyHealthEvent> Died { get; internal set; }
        public ILegacyEvent<LegacyHealthEvent> HealthChanged { get; internal set; }
        public ILegacyEvent<LegacyDamageEvent> BeforeDamage { get; internal set; }
        public ILegacyEvent<LegacySeatEvent> VehicleChanged { get; internal set; }
        public ILegacyEvent<LegacyPlayerConnectionEvent> Connected { get; internal set; }
        public ILegacyEvent<LegacyPlayerConnectionEvent> Disconnected { get; internal set; }
        public ILegacyEvent<LegacyPlayerConnectionEvent> NicknameChanged { get; internal set; }
        public ILegacyEvent<LegacyChatEvent> BeforeChat { get; internal set; }
    }
    public sealed class LegacyVehicleEvents
    {
        public ILegacyEvent<LegacyControlEvent> Spawned { get; internal set; }
        public ILegacyEvent<LegacyControlEvent> Despawned { get; internal set; }
        public ILegacyEvent<LegacyHealthEvent> Destroyed { get; internal set; }
        public ILegacyEvent<LegacyHealthEvent> HealthChanged { get; internal set; }
        public ILegacyEvent<LegacyDamageEvent> BeforeDamage { get; internal set; }
        public ILegacyEvent<LegacyControlEvent> Repaired { get; internal set; }
    }
    public sealed class LegacyWeaponEvents
    {
        public ILegacyEvent<LegacyWeaponEvent> BeforeFire { get; internal set; }
        /// <summary>A native Fire call completed; not a confirmation of a hit or ammunition consumption.</summary>
        public ILegacyEvent<LegacyWeaponEvent> FireCalled { get; internal set; }
        public ILegacyEvent<LegacyWeaponSelectionEvent> Selected { get; internal set; }
    }
    public sealed class LegacyModeEvents { public ILegacyEvent<LegacyModeEvent> StateChanged { get; internal set; } }
    public sealed class LegacyCsEvents
    {
        public ILegacyEvent<LegacyModeEvent> MatchStarted { get; internal set; }
        public ILegacyEvent<LegacyModeEvent> MatchEnded { get; internal set; }
    }
    public sealed class LegacyNetworkEvents
    {
        public ILegacyEvent<LegacyNetworkLifecycleEvent> Started { get; internal set; }
        public ILegacyEvent<LegacyNetworkLifecycleEvent> Stopped { get; internal set; }
        public ILegacyEvent<LegacyNetworkEvent> Ready { get; internal set; }
        public ILegacyEvent<LegacyNetworkEvent> Disconnected { get; internal set; }
    }
    public interface ILegacyGameActions
    {
        /// <summary>Finds the local character after the game initializes its input.</summary>
        bool TryGetLocalPlayer(out PlayerControl player);
        /// <summary>Finds the active character represented by a network player on this game instance.</summary>
        bool TryGetPlayer(NetInputControl networkPlayer, out PlayerControl player);
        /// <summary>Finds the given car or the car the active character is seated in.</summary>
        bool TryGetVehicle(Control control, out CarControl vehicle);
        /// <summary>Finds the locally known network owner of an active vehicle.</summary>
        bool TryGetVehicleOwner(CarControl vehicle, out NetInputControl networkPlayer);
        /// <summary>Reads the active native waypoint on this client.</summary>
        bool TryGetUserWaypoint(out Vector3 position);
        /// <summary>Places the native user waypoint and requests its road route.</summary>
        bool TrySetUserWaypoint(Vector3 position);
        /// <summary>Adds a local marker. Pass null for the native waypoint sprite.</summary>
        IDisposable AddMapMarker(Vector3 position, Color color, string label = null, Sprite icon = null, bool route = false);
        /// <summary>Creates a local race checkpoint with a one-shot callback on collection.</summary>
        ILegacyMapCheckpoint AddMapCheckpoint(Vector3 position, Quaternion rotation, float radius = 12f,
            bool finish = false, bool showIcon = true, bool showEventPoint = true, Action collected = null);
        float Health(Control target);
        void Damage(Control target, float amount);
        void SetHealth(Control target, float health);
        void Teleport(Control target, Vector3 position, Quaternion rotation);
        void Respawn(NetInputControl player, Vector3 position, Quaternion rotation);
        void Repair(CarControl vehicle);
    }

    public interface ILegacyMapCheckpoint : IDisposable
    {
        float Radius { get; set; }
    }
}

internal static class LegacyGameEventBus
{
    internal sealed class Entry : IDisposable
    {
        internal LegacyPluginContext Owner; internal string Key; internal Delegate Handler; internal int Priority; internal long Order;
        public void Dispose() { if (Handler == null) return; Entries.Remove(this); Handler = null; Owner.Untrack(this); }
    }
    private static readonly List<Entry> Entries = new List<Entry>();
    private static readonly Dictionary<string, int> Depth = new Dictionary<string, int>();
    private static long order;
    internal static IDisposable Subscribe<T>(LegacyPluginContext owner, string key, Action<T> handler, int priority)
    {
        owner.Check(); if (handler == null) throw new ArgumentNullException(nameof(handler));
        var e = new Entry { Owner = owner, Key = key, Handler = handler, Priority = owner.Internal ? int.MaxValue : Mathf.Clamp(priority, -1000, 1000), Order = ++order };
        Entries.Add(e); return owner.Track(e);
    }
    internal static void Emit<T>(string key, T args, Func<LegacyPluginContext, bool> filter = null)
    {
        if (Entries.Count == 0) return;
        var snapshot = Entries.FindAll(e => e.Key == key);
        if (snapshot.Count == 0) return;
        Depth.TryGetValue(key, out int depth);
        if (depth >= 16) { BigCityLegacyPlugin.Log?.LogWarning("Recursive API event skipped: " + key); return; }
        Depth[key] = depth + 1;
        try
        {
            snapshot.Sort((a, b) => { int p = b.Priority.CompareTo(a.Priority); return p != 0 ? p : a.Order.CompareTo(b.Order); });
            foreach (var e in snapshot)
            {
                if (e.Handler == null || e.Owner.IsDisposed || !e.Owner.Owner || !e.Owner.Owner.isActiveAndEnabled) continue;
                if (filter != null && !filter(e.Owner)) continue;
                try { ((Action<T>)e.Handler)(args); } catch (Exception ex) { e.Owner.Logger.LogError("Event " + key + ": " + ex); }
            }
        }
        finally { Depth[key] = depth; }
    }
    internal static bool BeforeChat(NetInputControl player, ref string text)
    {
        var args = new BigCityLegacy.Api.LegacyChatEvent { Player = player, Text = text };
        Emit("player.chat", args);
        if (args.Cancel || args.Text == null || args.Text.Length > 2048) return false;
        text = args.Text; return true;
    }
    internal static BigCityLegacy.Api.LegacyControlEvent Control(Control c) => new BigCityLegacy.Api.LegacyControlEvent { Control = c, IsServer = NetManager.isServer, IsOnline = NetManager.isOnlineClient || NetManager.isServer };
    internal static void Life(Control c, string key)
    { if (c is PlayerControl) Emit("player." + key, Control(c)); else if (c is CarControl) Emit("vehicle." + key, Control(c)); }
}
internal sealed class LegacyEventStream<T> : BigCityLegacy.Api.ILegacyEvent<T>
{
    private readonly LegacyPluginContext owner; private readonly string key;
    internal LegacyEventStream(LegacyPluginContext owner, string key) { this.owner = owner; this.key = key; }
    public IDisposable Subscribe(Action<T> handler, int priority = 0) => LegacyGameEventBus.Subscribe(owner, key, handler, priority);
}
internal sealed class LegacyGameEvents : BigCityLegacy.Api.ILegacyGameEvents
{
    public BigCityLegacy.Api.LegacyPlayerEvents Player { get; }
    public BigCityLegacy.Api.LegacyVehicleEvents Vehicle { get; }
    public BigCityLegacy.Api.LegacyWeaponEvents Weapon { get; }
    public BigCityLegacy.Api.LegacyModeEvents Modes { get; }
    public BigCityLegacy.Api.LegacyCsEvents CS { get; }
    public BigCityLegacy.Api.LegacyNetworkEvents Network { get; }
    internal LegacyGameEvents(LegacyPluginContext c)
    {
        Player = new BigCityLegacy.Api.LegacyPlayerEvents {
            Spawned = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"player.spawn"), Despawned = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"player.despawn"),
            Respawned = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"player.respawn"), Died = new LegacyEventStream<BigCityLegacy.Api.LegacyHealthEvent>(c,"player.died"),
            HealthChanged = new LegacyEventStream<BigCityLegacy.Api.LegacyHealthEvent>(c,"player.health"), BeforeDamage = new LegacyEventStream<BigCityLegacy.Api.LegacyDamageEvent>(c,"player.damage"),
            VehicleChanged = new LegacyEventStream<BigCityLegacy.Api.LegacySeatEvent>(c,"player.seat"), Connected = new LegacyEventStream<BigCityLegacy.Api.LegacyPlayerConnectionEvent>(c,"player.connected"),
            Disconnected = new LegacyEventStream<BigCityLegacy.Api.LegacyPlayerConnectionEvent>(c,"player.disconnected"), NicknameChanged = new LegacyEventStream<BigCityLegacy.Api.LegacyPlayerConnectionEvent>(c,"player.nickname"),
            BeforeChat = new LegacyEventStream<BigCityLegacy.Api.LegacyChatEvent>(c,"player.chat") };
        Vehicle = new BigCityLegacy.Api.LegacyVehicleEvents {
            Spawned = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"vehicle.spawn"), Despawned = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"vehicle.despawn"),
            Destroyed = new LegacyEventStream<BigCityLegacy.Api.LegacyHealthEvent>(c,"vehicle.died"), HealthChanged = new LegacyEventStream<BigCityLegacy.Api.LegacyHealthEvent>(c,"vehicle.health"),
            BeforeDamage = new LegacyEventStream<BigCityLegacy.Api.LegacyDamageEvent>(c,"vehicle.damage"), Repaired = new LegacyEventStream<BigCityLegacy.Api.LegacyControlEvent>(c,"vehicle.repaired") };
        Weapon = new BigCityLegacy.Api.LegacyWeaponEvents { BeforeFire = new LegacyEventStream<BigCityLegacy.Api.LegacyWeaponEvent>(c,"weapon.before"), FireCalled = new LegacyEventStream<BigCityLegacy.Api.LegacyWeaponEvent>(c,"weapon.fire"), Selected = new LegacyEventStream<BigCityLegacy.Api.LegacyWeaponSelectionEvent>(c,"weapon.selected") };
        Modes = new BigCityLegacy.Api.LegacyModeEvents { StateChanged = new LegacyEventStream<BigCityLegacy.Api.LegacyModeEvent>(c,"mode.state") };
        CS = new BigCityLegacy.Api.LegacyCsEvents { MatchStarted = new LegacyEventStream<BigCityLegacy.Api.LegacyModeEvent>(c,"cs.start"), MatchEnded = new LegacyEventStream<BigCityLegacy.Api.LegacyModeEvent>(c,"cs.end") };
        Network = new BigCityLegacy.Api.LegacyNetworkEvents {
            Started = new LegacyEventStream<BigCityLegacy.Api.LegacyNetworkLifecycleEvent>(c,"network.started"), Stopped = new LegacyEventStream<BigCityLegacy.Api.LegacyNetworkLifecycleEvent>(c,"network.stopped"),
            Ready = new LegacyEventStream<BigCityLegacy.Api.LegacyNetworkEvent>(c,"network.ready"), Disconnected = new LegacyEventStream<BigCityLegacy.Api.LegacyNetworkEvent>(c,"network.disconnected") };
    }
}
internal sealed partial class LegacyGameActions : BigCityLegacy.Api.ILegacyGameActions
{
    private readonly LegacyPluginContext owner;
    internal LegacyGameActions(LegacyPluginContext owner) { this.owner = owner; }

    public bool TryGetLocalPlayer(out PlayerControl player)
    {
        player = null;
        if (owner.IsDedicatedServer) return false;
        var input = InputControl.GetFirstUser();
        return input && input.isUser() && TryGetActive(input.currentPlayer, out player);
    }

    public bool TryGetPlayer(NetInputControl networkPlayer, out PlayerControl player)
    {
        owner.Check();
        player = null;
        return networkPlayer && networkPlayer.isActiveAndEnabled &&
            TryGetActive(networkPlayer.control as PlayerControl, out player);
    }

    public bool TryGetVehicle(Control control, out CarControl vehicle)
    {
        owner.Check();
        vehicle = null;
        return control && control.isActiveAndEnabled &&
            TryGetActive(control as CarControl ?? control.parent_control as CarControl, out vehicle);
    }

    public bool TryGetVehicleOwner(CarControl vehicle, out NetInputControl networkPlayer)
    {
        owner.Check();
        networkPlayer = null;
        if (!vehicle || !vehicle.isActiveAndEnabled) return false;
        var netControl = vehicle.net_control;
        return netControl && netControl.control == vehicle && netControl.ownerNetInput &&
            TryGetActive(netControl.ownerNetInput.GetComponent<NetInputControl>(), out networkPlayer);
    }

    private static bool TryGetActive<T>(T candidate, out T result) where T : Behaviour
    {
        result = candidate && candidate.isActiveAndEnabled ? candidate : null;
        return result != null;
    }

    private void Check(Control c) { owner.Check(); Mutation(); if (!c) throw new ArgumentNullException(nameof(c)); if (!NetManager.isServer && (NetManager.isOnlineClient || c.net_control)) throw new InvalidOperationException("This action requires server authority or offline play."); }
    private void Mutation() { if (!owner.Internal && LegacyPluginApiHost.AuthorityDepth != 0) throw new InvalidOperationException("An internal BCL operation has priority over reentrant plugin mutations."); }
    private void Run(Action action) { if (owner.Internal) LegacyPluginApiHost.Authoritative(action); else action(); }
    private static void Finite(float v) { if (float.IsNaN(v) || float.IsInfinity(v)) throw new ArgumentException("Value must be finite."); }
    public float Health(Control target) { owner.Check(); if (!target) throw new ArgumentNullException(nameof(target)); return target.live; }
    public void Damage(Control target, float amount) { Check(target); Finite(amount); if (amount < 0 || amount > 100000) throw new ArgumentOutOfRangeException(nameof(amount)); Run(() => target.MinusLive(target.body_pos, amount, default(WhoKill))); }
    public void SetHealth(Control target, float health) { Check(target); Finite(health); if (health < 0 || health > 100) throw new ArgumentOutOfRangeException(nameof(health)); Run(() => target.SetLive(health)); }
    public void Teleport(Control target, Vector3 position, Quaternion rotation)
    {
        Check(target); Validate(position, rotation);
        if (target.parent_control) throw new InvalidOperationException("Teleport the parent vehicle or respawn the player outside it.");
        if (target.net_control && !target.net_control.smoothSync) throw new InvalidOperationException("Network control is not initialized.");
        Run(() => { target.SetPosAndRot(position, rotation);
            if (target.net_control) target.net_control.smoothSync.teleport(nTime.NetworkTimeCached, position, rotation, true); });
    }
    internal static void Validate(Vector3 p, Quaternion q)
    { Finite(p.x); Finite(p.y); Finite(p.z); Finite(q.x); Finite(q.y); Finite(q.z); Finite(q.w); if (q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w < .0001f) throw new ArgumentException("Invalid rotation."); }
    public void Respawn(NetInputControl player, Vector3 position, Quaternion rotation)
    { owner.Check(); Mutation(); if (!NetManager.isServer || !player || !player.spawn || !player.input || !player.input.currentPlayer) throw new InvalidOperationException("Respawn requires a live server player."); Validate(position, rotation); Run(() => player.spawn.Spawn(position, rotation, true, true)); }
    public void Repair(CarControl vehicle) { Check(vehicle); Run(() => { if (vehicle.net_control) vehicle.net_control.Cmd_FixIt(); else vehicle.FixIt(false); }); }
}
