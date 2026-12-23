using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Xml;

namespace BigCityLegacy
{
    public static class SvgVinylXml
    {
        public const int AssetBytes = 128 * 1024;
        public const int DocumentBytes = 1024 * 1024;
        public const string Node = "SvgAssets";
        public const string Prefix = "bcl-svg:";
        private const string Layers = "CarPaint/Items/Item | EnhancedGlassPaint/Items/Item";
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static bool IsReference(string name) => name != null && name.StartsWith(Prefix, StringComparison.Ordinal);

        public static XmlDocument ReadSvg(string source)
        {
            if (string.IsNullOrEmpty(source) || Utf8.GetByteCount(source) > AssetBytes)
                throw new InvalidDataException("SVG exceeds 128 KiB or is empty.");
            // Older vector editors write a DOCTYPE. Ignore it with no resolver or entity definitions.
            var settings = new XmlReaderSettings { XmlResolver = null, DtdProcessing = DtdProcessing.Ignore,
                MaxCharactersInDocument = AssetBytes, IgnoreProcessingInstructions = true };
            using (var input = new StringReader(source))
            using (var reader = XmlReader.Create(input, settings))
                while (reader.Read())
                    if (reader.Depth > 48) throw new InvalidDataException("SVG nesting exceeds 48 levels.");
            var document = new XmlDocument { XmlResolver = null };
            using (var input = new StringReader(source))
            using (var reader = XmlReader.Create(input, settings)) document.Load(reader);
            var root = document.DocumentElement;
            if (root == null || root.LocalName != "svg" || root.NamespaceURI != "http://www.w3.org/2000/svg")
                throw new InvalidDataException("Expected an SVG document.");
            return document;
        }

        public static string Reference(string source)
        {
            using (var sha = SHA256.Create())
                return Prefix + BitConverter.ToString(sha.ComputeHash(Utf8.GetBytes("svg-prototype-1\n0\n" + source)))
                    .Replace("-", "").ToLowerInvariant();
        }

        public static Dictionary<string, string> ReadAssets(XmlElement root)
        {
            var assets = new Dictionary<string, string>(StringComparer.Ordinal);
            var containers = root.SelectNodes(Node);
            if (containers.Count > 1) throw new InvalidDataException("Duplicate SVG asset container.");
            if (containers.Count == 1)
            {
                var container = (XmlElement)containers[0];
                if (container.GetAttribute("version") != "1")
                    throw new InvalidDataException("Unsupported SVG asset format.");
                foreach (XmlNode child in container.ChildNodes)
                {
                    if (!(child is XmlElement asset) || asset.Name != "Svg") throw new InvalidDataException("Invalid SVG asset.");
                    var source = new StringBuilder();
                    foreach (XmlNode part in asset.ChildNodes)
                    {
                        if (part is XmlCDataSection) source.Append(part.Value);
                        else if (part is XmlElement cr && cr.Name == "CR" && !cr.HasChildNodes && !cr.HasAttributes) source.Append('\r');
                        else throw new InvalidDataException("Invalid SVG text.");
                    }
                    string xml = source.ToString();
                    ReadSvg(xml);
                    string id = asset.GetAttribute("id");
                    if (id != Reference(xml) || assets.ContainsKey(id)) throw new InvalidDataException("Invalid or duplicate SVG ID.");
                    assets.Add(id, xml);
                }
            }
            foreach (XmlElement layer in root.SelectNodes(Layers))
            {
                string id = layer.GetAttribute("sprite.name");
                if (IsReference(id) && !assets.ContainsKey(id)) throw new InvalidDataException("Missing SVG asset: " + id);
            }
            return assets;
        }

        public static void WriteAssets(XmlElement root, Func<string, string> getSource)
        {
            var doc = root.OwnerDocument;
            var container = doc.CreateElement(Node);
            container.SetAttribute("version", "1");
            container.SetAttribute("IncludeInVP", "true");
            var written = new HashSet<string>(StringComparer.Ordinal);
            foreach (XmlElement layer in root.SelectNodes(Layers))
            {
                string id = layer.GetAttribute("sprite.name");
                if (!IsReference(id) || !written.Add(id)) continue;
                string source = getSource(id);
                if (source == null) continue;
                var asset = doc.CreateElement("Svg");
                asset.SetAttribute("id", id);
                // XML readers normalize literal CR. Record it explicitly to preserve the original SVG text.
                string[] lines = source.Split('\r');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i > 0) asset.AppendChild(doc.CreateElement("CR"));
                    string line = lines[i];
                    int offset = 0;
                    int close;
                    while ((close = line.IndexOf("]]>", offset, StringComparison.Ordinal)) >= 0)
                    {
                        asset.AppendChild(doc.CreateCDataSection(line.Substring(offset, close + 2 - offset)));
                        offset = close + 2;
                    }
                    if (offset < line.Length) asset.AppendChild(doc.CreateCDataSection(line.Substring(offset)));
                }
                container.AppendChild(asset);
            }
            foreach (XmlNode old in root.SelectNodes(Node)) root.RemoveChild(old);
            if (container.HasChildNodes) root.AppendChild(container);
        }
    }
}
