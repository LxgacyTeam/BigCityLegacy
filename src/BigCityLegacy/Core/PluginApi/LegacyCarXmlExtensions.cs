using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Xml;
using UnityEngine;

internal static class LegacyCarXmlExtensions
{
    private const string Element = "BCLPluginData";
    private const int PerPlugin = 4096, Total = 16384;
    private sealed class Entry : IDisposable
    {
        internal LegacyPluginContext Owner; internal Func<CarControl, string> Write; internal Action<CarControl, string> Read;
        public void Dispose() { entries.Remove(this); Owner.Untrack(this); }
    }
    private static readonly List<Entry> entries = new List<Entry>();
    internal static bool HasReaders => entries.Any(e => e.Read != null);
    internal static IDisposable Register(LegacyPluginContext owner, Func<CarControl, string> write, Action<CarControl, string> read)
    {
        owner.Check(); if (write == null && read == null) throw new ArgumentException("Supply a CarXml writer or reader.");
        if (entries.Any(e => e.Owner == owner)) throw new InvalidOperationException("One CarXml extension per plugin.");
        var entry = new Entry { Owner = owner, Write = write, Read = read }; entries.Add(entry); return owner.Track(entry);
    }
    internal static bool SupportsReader(string guid,int protocol)
        => entries.Any(e=>!e.Owner.IsDisposed && e.Owner.Owner && e.Owner.Owner.isActiveAndEnabled &&
            e.Read!=null && string.Equals(e.Owner.Plugin.Guid,guid,StringComparison.OrdinalIgnoreCase) && e.Owner.Plugin.ProtocolVersion==protocol);
    internal static void Write(CarControl car, XmlDocument document)
    {
        if (!car || document?.DocumentElement == null || document.DocumentElement.Name != "CarMat") return;
        var root = document.DocumentElement; var data = root.SelectSingleNode(Element) as XmlElement;
        foreach (var entry in entries.OrderByDescending(e => e.Owner.Internal).ToArray())
        {
            if (entry.Owner.IsDisposed || !entry.Owner.Owner || !entry.Owner.Owner.isActiveAndEnabled || entry.Write == null) continue;
            try
            {
                string text = entry.Write(car);
                var bytes = text == null ? null : new UTF8Encoding(false, true).GetBytes(text);
                if (bytes != null && bytes.Length > PerPlugin) throw new ArgumentException("CarXml plugin data limit is 4096 bytes.");
                if (data == null) { data = document.CreateElement(Element); root.AppendChild(data); }
                var copy = (XmlElement)data.CloneNode(true);
                foreach (XmlNode child in copy.ChildNodes.Cast<XmlNode>().ToArray()) if (child is XmlElement item && string.Equals(item.GetAttribute("guid"), entry.Owner.Plugin.Guid, StringComparison.OrdinalIgnoreCase)) copy.RemoveChild(child);
                if (bytes != null)
                {
                    var item = document.CreateElement("Plugin"); item.SetAttribute("guid", entry.Owner.Plugin.Guid);
                    item.SetAttribute("protocol", entry.Owner.Plugin.ProtocolVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)); item.InnerText = Convert.ToBase64String(bytes); copy.AppendChild(item);
                }
                if (Encoding.UTF8.GetByteCount(copy.OuterXml) > Total) throw new ArgumentException("Total CarXml plugin extension limit is 16384 bytes.");
                root.ReplaceChild(copy, data); data = copy;
            }
            catch (Exception ex) { entry.Owner.Logger.LogError("CarXml writer: " + ex); }
        }
    }
    internal static void Read(CarControl car, string xml)
    {
        if (!car || string.IsNullOrEmpty(xml) || xml.IndexOf(Element, StringComparison.Ordinal) < 0) return;
        try
        {
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(new System.IO.StringReader(xml), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = LegacyCarXmlCodec.MaxBytes })) document.Load(reader);
            var data = document.DocumentElement?.SelectSingleNode(Element) as XmlElement;
            if (data == null || Encoding.UTF8.GetByteCount(data.OuterXml) > Total || data.ChildNodes.Count > 64) return;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (XmlNode node in data.ChildNodes)
            {
                if (!(node is XmlElement item) || item.Name != "Plugin") continue;
                string guid = item.GetAttribute("guid"); if (!seen.Add(guid) || item.InnerText.Length > (PerPlugin + 2) / 3 * 4) continue;
                var entry = entries.FirstOrDefault(e => string.Equals(e.Owner.Plugin.Guid, guid, StringComparison.OrdinalIgnoreCase));
                if (entry == null || entry.Owner.IsDisposed || !entry.Owner.Owner || !entry.Owner.Owner.isActiveAndEnabled || entry.Read == null || item.GetAttribute("protocol") != entry.Owner.Plugin.ProtocolVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)) continue;
                try { byte[] bytes = Convert.FromBase64String(item.InnerText); if (bytes.Length <= PerPlugin) entry.Read(car, new UTF8Encoding(false, true).GetString(bytes)); }
                catch (Exception ex) { entry.Owner.Logger.LogError("CarXml reader: " + ex); }
            }
        }
        catch (Exception ex) { BigCityLegacyPlugin.Log?.LogDebug("Ignored malformed CarXml extension: " + ex.Message); }
    }
}
