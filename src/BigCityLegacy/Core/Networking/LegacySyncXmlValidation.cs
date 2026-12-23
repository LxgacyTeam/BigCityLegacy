using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using BigCityLegacy;
using HarmonyLib;
using UnityEngine.Networking;

internal static class LegacySyncXmlValidation
{
    private static readonly HashSet<string> CarSections = new HashSet<string>(StringComparer.Ordinal) {
        "CarMaterial", "CarPaint", "ExtendedCarTuning", "EnhancedBodyPaint", "EnhancedGlassPaint", "EnhancedPolicePaint",
        "EnhancedRimPaint", "EnhancedRimSizes", "EnhancedWheelModels", "EnhancedPlates", "EnhancedBodyParts", "BCLPluginData" };
    internal static bool AcceptOnServer(string xml, bool car) =>
        LegacyCommandLine.HasArg("-noXmlValidation") || Accept(xml, car);

    internal static bool Accept(string xml, bool car)
    {
        // Native clients send an empty string when no customization has been saved yet.
        if (string.IsNullOrEmpty(xml)) return true;
        int limit = car ? LegacyCarXmlCodec.MaxBytes : 30000;
        if (xml.Length > limit) return false;
        try
        {
            if (LegacyCarXmlCodec.Utf8.GetByteCount(xml) > limit) return false;
            var document = new XmlDocument { XmlResolver=null };
            using(var reader=XmlReader.Create(new StringReader(xml),new XmlReaderSettings {
                DtdProcessing=DtdProcessing.Prohibit, XmlResolver=null, MaxCharactersInDocument=car?LegacyCarXmlCodec.MaxBytes:30000 })) document.Load(reader);
            var root=document.DocumentElement;
            if(root==null || root.Name!=(car?"CarMat":"root") || root.NamespaceURI.Length!=0)return false;
            int nodes=0;
            foreach(XmlNode top in document.ChildNodes)
                if(top!=root && top.NodeType!=XmlNodeType.XmlDeclaration && top.NodeType!=XmlNodeType.Whitespace)return false;
            if (car) SvgVinylXml.ReadAssets(root);
            return Check(root,car,0,ref nodes);
        }
        catch(Exception e) when(e is XmlException || e is InvalidDataException || e is FormatException || e is ArgumentException) { return false; }
    }
    private static bool Check(XmlElement element,bool car,int depth,ref int nodes)
    {
        if(depth>8 || ++nodes>20000 || element.NamespaceURI.Length!=0 || element.Attributes.Count>48)return false;
        foreach(XmlAttribute attribute in element.Attributes)
            if(attribute.NamespaceURI.Length!=0 || attribute.Name.Length>64 || attribute.Value.Length>256)return false;
        if(!car)
        {
            if(depth==0 && element.Attributes.Cast<XmlAttribute>().Any(a=>a.Name!="Name"&&a.Name!="SexType"))return false;
            if(depth==1 && element.Name!="skins" || depth==2 && element.Name!="skin" || depth>2)return false;
            if(depth==0 && element.HasAttribute("SexType") && element.GetAttribute("SexType")!="0" && element.GetAttribute("SexType")!="1")return false;
            if(depth==2 && (!Enum.TryParse<PlayerSkin.Type>(element.GetAttribute("type"),out var skinType)||skinType==PlayerSkin.Type.Count))return false;
            if(depth==2 && element.Attributes.Cast<XmlAttribute>().Any(a=>a.Name!="select"&&a.Name!="type"))return false;
        }
        else
        {
            if(depth==0 && element.Attributes.Cast<XmlAttribute>().Any(a=>!new[]{"Name","EngineSel","DriveSel","BclBundleCar",LegacyCarXmlCodec.Marker}.Contains(a.Name)))return false;
            if (depth == 1 && element.Name == SvgVinylXml.Node) return true; // Validated by ReadAssets.
            if(depth==1 && !CarSections.Contains(element.Name))return false;
            if(depth>1)
            {
                string parent=element.ParentNode.Name;
                if(parent=="CarMaterial" && element.Name!="Body" && element.Name!="Wheels" || parent=="CarPaint"&&element.Name!="Items" || parent=="Items"&&element.Name!="Item")return false;
                if(!new[]{"Body","Wheels","Items","Item","Part","Front","Rear","Left","Right","Groups","Group","Inner","Outer","front","rear"}.Contains(element.Name))return false;
                if(element.Name=="Item" || parent=="CarMaterial")
                {
                    if(element.ChildNodes.Cast<XmlNode>().Any(n=>n.NodeType!=XmlNodeType.Whitespace))return false;
                    var allowed=element.Name=="Item"?new[]{"pos","rot","size_y","acpect","depth","color","sprite.name","ect.symmetry","ect.text","ect.font","ect.style"}:new[]{"Mettalic","Gloss","Color"};
                    if(element.Attributes.Cast<XmlAttribute>().Any(a=>!allowed.Contains(a.Name)))return false;
                    foreach(XmlAttribute attr in element.Attributes)
                    {
                        if (attr.Name == "sprite.name" || attr.Name == "ect.text") continue;
                        if (attr.Name.StartsWith("ect.", StringComparison.Ordinal))
                        {
                            if (attr.Name == "ect.symmetry")
                            {
                                if (attr.Value != "0" && attr.Value != "1" && !bool.TryParse(attr.Value, out _)) return false;
                            }
                            else if (!int.TryParse(attr.Value, out _)) return false;
                            continue;
                        }
                        var values=attr.Value.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                        int count=attr.Name=="pos"||attr.Name=="rot"?3:attr.Name=="Color"||attr.Name=="color"?4:1;
                        if(values.Length!=count)return false;
                        foreach(var text in values)
                            if(!float.TryParse(text.Replace(',','.'),System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out var number)||float.IsNaN(number)||float.IsInfinity(number)||Math.Abs(number)>100000)return false;
                    }
                }
            }
        }
        if(car && depth==1 && element.Name=="BCLPluginData")
        {
            if(element.OuterXml.Length>16384 || element.ChildNodes.Count>64)return false;
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(XmlNode node in element.ChildNodes)
            {
                if(node.NodeType==XmlNodeType.Whitespace)continue;
                if(!(node is XmlElement item) || item.Name!="Plugin" || item.Attributes.Count!=2 || item.ChildNodes.Cast<XmlNode>().Any(n=>n.NodeType!=XmlNodeType.Text))return false;
                string guid=item.GetAttribute("guid");int protocol;
                if(string.IsNullOrWhiteSpace(guid)||guid.Length>128||!seen.Add(guid)||!int.TryParse(item.GetAttribute("protocol"),out protocol)||protocol<1||item.InnerText.Length>5464||Convert.FromBase64String(item.InnerText).Length>4096)return false;
                if(NetworkServer.active && !LegacyCarXmlExtensions.SupportsReader(guid,protocol))return false;
            }
            return true;
        }
        foreach(XmlNode child in element.ChildNodes)
        {
            if(child is XmlElement item) {if(!Check(item,car,depth+1,ref nodes))return false;}
            else if(child.NodeType!=XmlNodeType.Whitespace && child.NodeType!=XmlNodeType.SignificantWhitespace)return false;
        }
        return true;
    }
}

[HarmonyPatch]
internal static class SyncXmlValidationPatches
{
    [HarmonyPatch(typeof(NetControl), "SetXmlDataServer"), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool State(NetControl __instance,string setXmlData)
        => !NetworkServer.active || LegacySyncXmlValidation.AcceptOnServer(setXmlData,__instance.objName!="Male");
    [HarmonyPatch(typeof(NetInputControl), "Cmd_DeliveryCar"), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool Delivery(string xmlData) => !NetworkServer.active || LegacySyncXmlValidation.AcceptOnServer(xmlData,true);

    [HarmonyPatch(typeof(Net_BaseLobby_Cmds), "Cmd_SetSelectCar"), HarmonyPrefix, HarmonyPriority(Priority.First)]
    private static bool RaceSelection(string xmlCar) => !NetworkServer.active ||
        LegacySyncXmlValidation.AcceptOnServer(xmlCar, true) && LegacyServerVinylLimit.Accept(xmlCar);
}
