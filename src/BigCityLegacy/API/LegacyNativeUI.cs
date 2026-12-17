using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using BigCityLegacy.UI;
using System.Reflection.Emit;

namespace BigCityLegacy.Api
{
    public interface ILegacyNativeUI
    {
        string LanguageCode { get; }
        IReadOnlyList<LegacyNetworkPeer> Clients { get; }
        void Alert(LegacyAlertOptions options);
        string Text(string english, string russian);
        IDisposable RegisterGameSetting(LegacySettingsMenuItem item);
        IDisposable RegisterHotkey(string id, string title, Action action, params KeyCode[] keys);
        IDisposable RegisterLauncher(string title, Action open);
        IDisposable RegisterSettings(Action<LegacyPluginMenuContext> draw);
        bool Alert(LegacyNetworkPeer peer, LegacyAlertOptions options);
        Task<bool> DialogAsync(LegacyNetworkPeer peer, LegacyDialogOptions options, float timeoutSeconds = 120);
    }
    public sealed class LegacyAlertOptions
    {
        public string Message = "", MessageRu, Title = "", TitleRu;
        public LegacyAlertDisplay Display = LegacyAlertDisplay.Small;
        public float Duration = 6, HintWidth = 650;
        public bool BlockInput = true;
        public bool Markdown;
    }
}

internal sealed class NativeUIRegistration : IDisposable
{
    private Action dispose;
    internal NativeUIRegistration(Action dispose) { this.dispose = dispose; }
    public void Dispose() { var action=dispose;dispose=null;action?.Invoke(); }
}
internal sealed class LegacyNativeUIDraw : MonoBehaviour
{ private void OnGUI() { using(LegacyClientUI.Scope(-25000))LegacyNativeUI.Draw(); } }
internal sealed class LegacySettingsLayoutMetadata : MonoBehaviour
{ internal LegacySettingsMenuItem Item; private static int next; internal int Sequence=++next; }
internal static class LegacyNativeUI
{
    internal sealed class Binding : IDisposable
    {
        internal LegacyPluginContext Owner; internal string Id, Title; internal KeyCode[] Keys; internal Action Action;
        public void Dispose()
        {
            Bindings.Remove(this);
            Owner.Untrack(this);
            if (Owner.Internal) LegacySettingsMenuHelper.Unregister("bcl.hotkey."+Id);
            if (capture==this)
            {
                capture=null;
                captured.Clear();
            }
        }
        internal string Key => "BCL.NativeUI.Key."+Owner.Plugin.Guid+"."+Id;
    }
    internal static readonly List<Binding> Bindings = new List<Binding>();
    internal static readonly Dictionary<string,Action<BigCityLegacy.Api.LegacyPluginMenuContext>> Settings = new Dictionary<string,Action<BigCityLegacy.Api.LegacyPluginMenuContext>>(StringComparer.OrdinalIgnoreCase);
    private static BigCityLegacy.UI.LegacyUIWindow launcher, warning;
    private static LegacyUIScrollView scroll;
    private static Binding capture;
    private static int captureEscapeFrame = -1;
    internal static bool IsCapturing => capture != null || captureEscapeFrame == Time.frameCount;
    private static readonly HashSet<KeyCode> captured=new HashSet<KeyCode>();
    private static readonly KeyCode[] allKeys=((KeyCode[])Enum.GetValues(typeof(KeyCode))).Where(k=>(int)k>0).Distinct().ToArray();
    private static float changed;
    private static readonly List<string> conflicts = new List<string>();
    private static bool dontShow;
    private const int CursorId = -184740;
    internal static string L(string en,string ru)=>LegacyLocalizer.Text(en,ru);
    internal static string Display(KeyCode[] keys)=>string.Join(" + ",keys.Select(k=>k.ToString().Replace("Left","")).ToArray());
    private static KeyCode Canonical(KeyCode k)=>k==KeyCode.RightShift?KeyCode.LeftShift:k==KeyCode.RightControl?KeyCode.LeftControl:k==KeyCode.RightAlt?KeyCode.LeftAlt:k;
    private static KeyCode[] Normalize(IEnumerable<KeyCode> keys)
    { var array=keys.Select(Canonical).Distinct().OrderBy(k=>(int)k).ToArray();if(array.Length<1||array.Length>3||array.Any(k=>!Enum.IsDefined(typeof(KeyCode),k))||array.Contains(KeyCode.None))throw new ArgumentException("Use 1..3 distinct keys.");return array; }
    internal static IDisposable Register(LegacyPluginContext owner,string id,string title,Action action,KeyCode[] keys, string _sort = "top", string _width = "half")
    {
        owner.Check();
        if (string.IsNullOrWhiteSpace(id) || id.Length>100 || action==null || Bindings.Any(b=>b.Owner==owner&&b.Id==id))
            throw new ArgumentException("Unique hotkey ID and action required.");
        var binding=new Binding
        {
            Owner=owner,
            Id=id,
            Title=title ?? id,
            Action=action,
            Keys=Normalize(keys)
        };
        string stored=PlayerPrefs.GetString(binding.Key,"");
        if (stored!="")
        {
            try
            {
                binding.Keys=Normalize(stored.Split(',').Select(s=>(KeyCode)int.Parse(s)));
            }
            catch{ }
        }
        Bindings.Add(binding);
        if (owner.Internal)
            RegisterNativeBinding(binding, _sort, _width);
        else
            EnsureMenu(owner);
            changed=Mathf.Max(.001f,Time.realtimeSinceStartup);
            return owner.Track(binding);
    }
    private static void Save(Binding b) { PlayerPrefs.SetString(b.Key,string.Join(",",b.Keys.Select(k=>((int)k).ToString()).ToArray()));PlayerPrefs.Save(); }
    private static bool Equal(KeyCode[] a,KeyCode[] b)=>a.SequenceEqual(b);
    private static bool Held(KeyCode k)=>Input.GetKey(k)||k==KeyCode.LeftControl&&Input.GetKey(KeyCode.RightControl)||k==KeyCode.LeftShift&&Input.GetKey(KeyCode.RightShift)||k==KeyCode.LeftAlt&&Input.GetKey(KeyCode.RightAlt);
    private static bool Down(KeyCode k)=>Input.GetKeyDown(k)||k==KeyCode.LeftControl&&Input.GetKeyDown(KeyCode.RightControl)||k==KeyCode.LeftShift&&Input.GetKeyDown(KeyCode.RightShift)||k==KeyCode.LeftAlt&&Input.GetKeyDown(KeyCode.RightAlt);
    private static KeyCode[] Current(KeyCode main)
    { var keys=new List<KeyCode>{Canonical(main)};foreach(var k in new[]{KeyCode.LeftControl,KeyCode.LeftAlt,KeyCode.LeftShift})if(Held(k))keys.Add(k);return keys.Distinct().OrderBy(k=>(int)k).ToArray(); }
    internal static void Resolve()
    {
        var used=new List<KeyCode[]>();
        foreach(var b in Bindings.OrderBy(b=>b.Owner.Internal?0:1).ThenBy(b=>b.Owner.Plugin.Guid,StringComparer.OrdinalIgnoreCase).ThenBy(b=>b.Id,StringComparer.Ordinal))
        {
            if(used.Any(k=>Equal(k,b.Keys)))
            {
                string before=Display(b.Keys);var next=b.Keys;
                foreach(var modifier in new[]{KeyCode.LeftAlt,KeyCode.LeftControl,KeyCode.LeftShift})
                {if(next.Length>=3)break;if(next.Contains(modifier))continue;var candidate=Normalize(next.Concat(new[]{modifier}));if(!used.Any(k=>Equal(k,candidate))){next=candidate;break;}}
                if(used.Any(k=>Equal(k,next)))
                    for(int i=0;i<12;i++){var candidate=Normalize(new[]{KeyCode.LeftControl,KeyCode.LeftAlt,(KeyCode)((int)KeyCode.F1+i)});if(!used.Any(k=>Equal(k,candidate))){next=candidate;break;}}
                if(used.Any(k=>Equal(k,next))){ conflicts.Add(b.Owner.Plugin.Name+": "+b.Title+" — "+L("no available shortcut; disabled","нет свободной комбинации; отключено"));b.Owner.Logger.LogError("No free hotkey: "+b.Title);b.Keys=Array.Empty<KeyCode>();continue; }
                b.Keys=next;Save(b);conflicts.Add(b.Owner.Plugin.Name+": "+b.Title+" — "+before+" → "+Display(next));
            }
            used.Add(b.Keys);
        }
    }
    internal static void EnsureMenu(LegacyPluginContext owner)
    {
        if(!BigCityLegacy.Api.LegacyPluginMenus.Entries.ContainsKey(owner.Plugin.Guid))owner.RegisterMenu(owner.Plugin.Name);
    }
    internal static bool HasSettings(string guid)=>Settings.ContainsKey(guid)||(guid!=BigCityLegacyPlugin.PluginGuid&&Bindings.Any(b=>b.Owner.Plugin.Guid==guid))||BigCityLegacy.Api.LegacyPluginMenus.Entries.TryGetValue(guid,out var r)&&r.OpenMenu!=null;
    internal static bool HasControls(string guid)=>guid!=BigCityLegacyPlugin.PluginGuid&&(Bindings.Any(b=>b.Owner.Plugin.Guid==guid)||BigCityLegacy.Api.LegacyPluginMenus.Entries.TryGetValue(guid,out var r)&&r.OpenMenu!=null);
    internal static void BeginCapture(Binding binding) {if(MenuSettingBut.waitBut)MenuSettingBut.waitBut.Cansel();capture=binding;captured.Clear();}
    internal static string BindingLabel(Binding binding)=>binding.Title+"\t["+(capture==binding?L("Press keys, then release (Esc cancels)","Нажмите и отпустите клавиши (Esc — отмена)"):Display(binding.Keys))+"]";
    private static void RegisterNativeBinding(Binding binding, string _sort, string _width)
    {
        bool previous=LegacySettingsMenuHelper.RegisteringInternal;LegacySettingsMenuHelper.RegisteringInternal=true;
        try {
            var item=LegacySettingsMenuHelper.RegisterButton("bcl.hotkey." + binding.Id, "Keyboard" ,BindingLabel(binding) ,() => BeginCapture(binding), sort: _sort, width: _width);
            item.OnCreated=go=>{var display=go.AddComponent<LegacyNativeHotkeyLabel>();display.Binding=binding;};
        } finally {LegacySettingsMenuHelper.RegisteringInternal=previous;}
    }
    internal static bool IsHeld(string id) => capture==null && Bindings.Any(b=>b.Owner.Internal&&b.Id==id&&b.Keys.Length>0&&b.Keys.All(Held));
    internal static void Initialize()
    {
        var owner=LegacyPluginApiHost.InternalContext;
        Register(owner,"map",L("Map\t\t\t\t", "Карта\t\t\t\t"),LegacyQuickMap.Press,new[]{KeyCode.M});
        Register(owner,"launcher",L("Plugin Launcher\t\t\t\t", "Меню плагинов\t\t\t\t"),Toggle,new[]{KeyCode.BackQuote}, "bottom", "full");
    }
    private static void Toggle()
    {
        if(launcher==null){launcher=new LegacyUIWindow(L("Plugins","Плагины"),new Rect(80,90,420,460),new LegacyUIWindowOptions { ShowCloseButton=true,InputBlockMode=LegacyUIInputBlockMode.Window,BackdropBlur=true });scroll=new LegacyUIScrollView(new Rect()) { ShowHorizontalScrollbar=false };launcher.Visible=false;}
        launcher.Visible=!launcher.Visible;
    }
    internal static void Tick()
    {
        if(changed>0){changed=0;Resolve();}
        if(conflicts.Count>0&&Time.realtimeSinceStartup>5&&!PlayerPrefs.HasKey("BCL.NativeUI.HideConflicts")&&warning==null)
            warning=new LegacyUIWindow(L("Hotkey conflicts","Конфликты сочетаний клавиш"),new Rect(120,120,680,360),new LegacyUIWindowOptions {ShowCloseButton=true,InputBlockMode=LegacyUIInputBlockMode.Window,BackdropBlur=true});
        if(capture!=null)
        {
            if(Input.GetKeyDown(KeyCode.Escape)){captureEscapeFrame=Time.frameCount;capture=null;captured.Clear();}
            else {
                foreach(var key in allKeys)if(Input.GetKeyDown(key))captured.Add(Canonical(key));
                if(captured.Count>3)captured.Clear();
                if(captured.Count>0&&!captured.Any(Held)){capture.Keys=Normalize(captured);Save(capture);capture=null;captured.Clear();Resolve();}
            }
        }
        else if(!LegacyDialogUI.ModalVisible&&!LegacyAlertUI.ModalVisible&&GUIUtility.keyboardControl==0&&!(EventSystem.current&&EventSystem.current.currentSelectedGameObject&&EventSystem.current.currentSelectedGameObject.GetComponent<InputField>()))
            foreach(var b in Bindings.ToArray())if(!b.Owner.IsDisposed&&b.Owner.Owner&&b.Owner.Owner.isActiveAndEnabled&&b.Keys.Length>0&&b.Keys.All(Held)&&b.Keys.Any(Down)&&Equal(b.Keys,allKeys.Where(Held).Select(Canonical).Distinct().OrderBy(k=>(int)k).ToArray()))
                try{b.Action();}catch(Exception e){b.Owner.Logger.LogError(e);}
        LegacyApiCursor.Set(CursorId,launcher!=null&&launcher.IsRendered||warning!=null&&warning.IsRendered);
    }
    internal static void DrawControls(string guid,Rect area)
    {
        float y=area.y;
        foreach(var b in Bindings.Where(b=>b.Owner.Plugin.Guid==guid).ToArray())
        {LegacyUI.Label(new Rect(area.x,y,area.width*.55f,30),b.Title);if(LegacyUI.Button(new Rect(area.x+area.width*.55f,y,area.width*.45f,30),capture==b?L("Press keys… (Esc cancels)","Нажмите клавиши… (Esc — отмена)"):Display(b.Keys)))BeginCapture(b);y+=36;}
        if(BigCityLegacy.Api.LegacyPluginMenus.Entries.TryGetValue(guid,out var entry)&&entry.OpenMenu!=null)
        {string key="BCL.NativeUI.LauncherHidden."+guid;bool enabled=!PlayerPrefs.HasKey(key);bool next=LegacyUI.Toggle(new Rect(area.x,y,area.width,30),enabled,L("Show in Plugin Launcher","Показывать в меню плагинов"));if(next!=enabled){if(next)PlayerPrefs.DeleteKey(key);else PlayerPrefs.SetInt(key,1);PlayerPrefs.Save();}}
    }
    internal static void Draw()
    {
        if(launcher!=null)launcher.Title=L("Plugins","Плагины");
        if(launcher!=null&&launcher.IsRendered)launcher.Draw(a=>{scroll.ViewRect=a;scroll.Draw(c=>{float y=c.y;foreach(var entry in BigCityLegacy.Api.LegacyPluginMenus.Entries.Values.Where(e=>e.OpenMenu!=null&&!PlayerPrefs.HasKey("BCL.NativeUI.LauncherHidden."+e.Guid)).OrderByDescending(e=>PlayerPrefs.HasKey("BCL.NativeUI.Pin."+e.Guid)).ThenBy(e=>e.Title,StringComparer.CurrentCultureIgnoreCase).ToArray())
        {var rect=new Rect(c.x,y,c.width,32);string pin="BCL.NativeUI.Pin."+entry.Guid;if(Event.current.type==EventType.MouseDown&&Event.current.button==1&&rect.Contains(Event.current.mousePosition)){if(PlayerPrefs.HasKey(pin))PlayerPrefs.DeleteKey(pin);else PlayerPrefs.SetInt(pin,1);PlayerPrefs.Save();Event.current.Use();}if(LegacyUI.Button(rect,(PlayerPrefs.HasKey(pin)?"★ ":"")+entry.Title)){launcher.Close();try{entry.OpenMenu();}catch(Exception ex){BigCityLegacyPlugin.Log.LogError(ex);}}y+=36;}});});
        if(warning!=null&&warning.IsRendered)warning.Draw(a=>{LegacyUI.HintBox(new Rect(a.x,a.y,a.width,a.height-70),string.Join("\n",conflicts.ToArray()));dontShow=LegacyUI.Toggle(new Rect(a.x,a.yMax-64,a.width,28),dontShow,L("Don't show again","Больше не показывать"));if(LegacyUI.Button(new Rect(a.x,a.yMax-30,a.width,28),L("Close","Закрыть"))){if(dontShow){PlayerPrefs.SetInt("BCL.NativeUI.HideConflicts",1);PlayerPrefs.Save();}warning.Close();conflicts.Clear();}});
    }
}

internal sealed class LegacyNativeHotkeyLabel : MonoBehaviour
{
    internal LegacyNativeUI.Binding Binding;
    private void LateUpdate()
    {
        var button=GetComponent<MenuButtonEvent>();if(Binding==null||!button||!button.text)return;
        string value=LegacyNativeUI.BindingLabel(Binding);if(button.text.text!=value)button.text.text=value;
    }
}
