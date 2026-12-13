using System;
using System.Collections.Generic;
using UnityEngine;

namespace BigCityLegacy.Api
{
    public sealed class LegacyPluginMenuContext
    {
        public string PluginGuid { get; internal set; }
        public Rect Area { get; internal set; }
    }

    public sealed class LegacyPluginMenuRegistration : IDisposable
    {
        public string Guid { get; internal set; }

        public string Title;
        public Action OpenMenu;
        public Action<LegacyPluginMenuContext> DrawSettings;
        internal Action OnDisposed;
        public void Dispose()
        {
            LegacyPluginMenus.Remove(Guid, this);
            var callback = OnDisposed; OnDisposed = null; callback?.Invoke();
        }
    }

    public static class LegacyPluginMenus
    {
        internal static readonly Dictionary<string, LegacyPluginMenuRegistration> Entries = new Dictionary<string, LegacyPluginMenuRegistration>(StringComparer.OrdinalIgnoreCase);
        public static LegacyPluginMenuRegistration Register(string pluginGuid, string title, Action openMenu = null, Action<LegacyPluginMenuContext> drawSettings = null)
        {
            if (string.IsNullOrWhiteSpace(pluginGuid) || Entries.ContainsKey(pluginGuid))
                throw new ArgumentException("Unique plugin GUID required.");
            var r = new LegacyPluginMenuRegistration
            {
                Guid = pluginGuid,
                Title = title,
                OpenMenu = openMenu,
                DrawSettings = drawSettings
            };
            Entries.Add(pluginGuid, r);
            return r;
        }

        internal static void Remove(string guid, LegacyPluginMenuRegistration item)
        {
            if (Entries.TryGetValue(guid, out var current) && current == item)
                Entries.Remove(guid);
        }
    }
}
