using System;
using System.Globalization;
using System.Text;
using BepInEx;
using BigCityLegacy.Api;
using UnityEngine;

namespace PluginApiExample
{
    [BepInPlugin(Guid, "BCL transport and events example", "1.0.0")]
    [BepInDependency("com.bigcitylegacy.baseplugin", "1.5.0")]
    [LegacyPluginApi(1, LegacyPluginFeatureLevel.ClientOptional)]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Guid = "com.example.bcl.transport";
        private ILegacyPluginContext context;
        private ILegacyNetworkChannel state, updates;
        private int spawnedVehicles;
        private float nextUpdate;

        private void Awake()
        {
            context = LegacyPluginApi.CreateContext(this);
            var notifications = context.Settings.Bind("General", "Notifications", true, "Show client notifications.");
            // Message IDs belong to this GUID. Other plugins can also use IDs 1 and 2.
            state = context.Network.OpenChannel(1, request: message =>
            {
                if (!message.IsServer || message.Payload.Length != 0)
                    throw new ArgumentException("Only empty client queries are accepted.");
                if (context.Game.TryGetPlayer(message.Sender.Player, out var character))
                    context.Logger.LogDebug("Query from " + character.name);
                return Encoding.UTF8.GetBytes(spawnedVehicles.ToString(CultureInfo.InvariantCulture));
            });
            updates = context.Network.OpenChannel(2, receive: message =>
            {
                // This plugin only accepts server -> client updates on channel 2.
                if (message.IsServer || !message.Sender.IsServer || message.Payload.Length > 64) return;
                context.Logger.LogDebug("Server counter: " + Encoding.UTF8.GetString(message.Payload));
            });
            context.Events.Vehicle.Spawned.Subscribe(e =>
            {
                if (e.IsServer) spawnedVehicles++;
            });
            context.Events.Network.Ready.Subscribe(e =>
            {
                if (!e.IsServer && e.Peer.IsServer) QueryServer(e.Peer);
            });
            // Helpers remain usable without an online session.
            if (!context.IsDedicatedServer)
                context.UI.RegisterMenu("Plugin API example", open: () =>
                {
                    if (notifications.Value) context.UI.Alert("The example context is active.", LegacyAlertDisplay.Hint);
                });
        }

        private async void QueryServer(LegacyNetworkPeer server)
        {
            var current = context;
            try
            {
                byte[] result = await state.RequestAsync(Array.Empty<byte>(), server, timeoutSeconds: 5);
                if (result.Length > 64) return;
                string text = Encoding.UTF8.GetString(result);
                // Also safe if a continuation runs on a worker thread.
                await current.InvokeAsync(() => current.Logger.LogInfo("Vehicles spawned on server: " + text));
            }
            catch (Exception ex) { Logger.LogWarning("Example RPC: " + ex.Message); }
        }
        private void Update()
        {
            if (context == null || context.IsDisposed || !context.Network.IsServer || Time.realtimeSinceStartup < nextUpdate) return;
            nextUpdate = Time.realtimeSinceStartup + 1;
            // Reuse a channel for a continuous pipeline; BCL sends only to compatible peers.
            updates.Broadcast(Encoding.UTF8.GetBytes(spawnedVehicles.ToString(CultureInfo.InvariantCulture)));
        }
        private void OnDestroy() { context?.Dispose(); context = null; }
    }
}
