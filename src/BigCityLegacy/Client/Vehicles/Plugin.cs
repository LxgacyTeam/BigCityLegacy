using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace LegacyCarBundles
{
    public sealed partial class Plugin : MonoBehaviour
    {
        private BepInEx.Configuration.ConfigFile Config => BigCityLegacyPlugin.Instance.Config;
        private BepInEx.Logging.ManualLogSource Logger => BigCityLegacyPlugin.Log;
        private BepInEx.PluginInfo Info => BigCityLegacyPlugin.Instance.Info;
        internal static void Initialize(GameObject host) { if (!instance) host.AddComponent<Plugin>(); }
        private const string ResourcePrefix = "LegacyCarBundles/";
        private static readonly Regex CarId = new Regex(@"\A[A-Za-z0-9][A-Za-z0-9_.-]{1,63}\z", RegexOptions.CultureInvariant);
        private static Plugin instance;
        private readonly Dictionary<string, CarPackage> packages = new Dictionary<string, CarPackage>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, CarPackage> views = new Dictionary<string, CarPackage>(StringComparer.Ordinal);
        private readonly Dictionary<string, ResourceLoading.Item> icons = new Dictionary<string, ResourceLoading.Item>(StringComparer.Ordinal);
        private Transform resourceRoot;
        private bool registeringCars;
        private bool dedicatedServer;

        private System.Collections.IEnumerator Start()
        {
            if (packages.Count == 0) yield break;
            for (int retry = 0; retry < 90; retry++)
            {
                RegisterCars();
                RegisterGarage();
                if (views.Count == packages.Count) { Trace("All vehicles registered: " + packages.Count); yield break; }
                if (retry == 0 || retry == 5 || retry == 15 || retry == 30 || retry == 60)
                    Trace("Registration wait " + retry + " s; registered=" + views.Count + "/" + packages.Count);
                yield return new WaitForSecondsRealtime(1f);
            }
            foreach (var entry in packages.Where(item => !views.ContainsKey("Cars/" + item.Value.Car.meshes_loader.res_name)))
                Logger.LogError("[CarLoader] Vehicle " + entry.Key + " was not registered: " +
                    (entry.Value.RegistrationFailure ?? entry.Value.WaitReason ?? "native car registry unavailable"));
        }

        private void Awake()
        {
            instance = this;
            dedicatedServer = LegacyCommandLine.HasServerArg();
            InitLoaderDiagnostics();
            using (var operation = new LoadOperation(this, "startup"))
            {
                try
                {
                    operation.Step("texture streaming");
                    if (!dedicatedServer) InitTextureStreaming();
                    var localDirectory = Path.Combine(Paths.GameRootPath, "BigCityLegacy", "vehicles");
                    var configuredDirectory = dedicatedServer ? LegacyCommandLine.GetArgValue("-vehiclesDir") : null;
                    var directory = string.IsNullOrWhiteSpace(configuredDirectory) ? localDirectory :
                        Path.GetFullPath(Path.Combine(Paths.GameRootPath, configuredDirectory));
                    operation.Step("scan " + directory);
                    Directory.CreateDirectory(directory);
                    var disabled = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    try
                    {
                        if (!dedicatedServer)
                            disabled.UnionWith(JsonConvert.DeserializeObject<string[]>(PlayerPrefs.GetString("BCL.Vehicles.Disabled", "[]")) ?? new string[0]);
                    }
                    catch (Exception error) { Logger.LogError("[CarLoader] Cannot read disabled vehicle list; using an empty list.\n" + error); }
                    string platform = Path.DirectorySeparatorChar == '\\' ? "win" :
                        Application.platform == RuntimePlatform.OSXPlayer ? "macos" : "linux";
                    Trace("Platform folder=" + platform + "; disabled=[" + string.Join(", ", disabled.ToArray()) + "]");
                    foreach (var file in Directory.GetFiles(directory, "*.zip").OrderBy(x => x))
                    using (var archiveOperation = new LoadOperation(this, "ZIP " + file))
                    {
                        try
                        {
                            archiveOperation.Step("open archive");
                            using (var source = File.OpenRead(file))
                            using (var archive = new ZipArchive(source, ZipArchiveMode.Read, true))
                            {
                                var entries = archive.Entries.Where(x => x.FullName.StartsWith(platform + "/", StringComparison.Ordinal) &&
                                    x.FullName.EndsWith(".carbundle", StringComparison.Ordinal) && x.FullName.Split('/').Length == 2).ToArray();
                                Trace("Entries=" + archive.Entries.Count + "; matching bundles=" + entries.Length);
                                if (entries.Length == 0) Trace("SKIP: no carbundle for " + platform + "; files=[" + string.Join(", ", archive.Entries.Select(e => e.FullName).ToArray()) + "]");
                                string archiveCache = null;
                                foreach (var entry in entries)
                                {
                                    string id = Path.GetFileNameWithoutExtension(entry.FullName);
                                    if (!CarId.IsMatch(id)) { Trace("SKIP invalid car ID: " + id); continue; }
                                    if (disabled.Contains(id)) { Trace("SKIP disabled: " + id); continue; }
                                    if (packages.ContainsKey(id)) { Trace("SKIP duplicate: " + id); continue; }
                                    try
                                    {
                                        string bundleFile;
                                        using (var extraction = new LoadOperation(this, "Archive " + id, id, startup: true))
                                        {
                                            if (archiveCache == null)
                                            {
                                                extraction.Step("Hash ZIP");
                                                archiveCache = CarBundleCache.ArchiveDirectory(localDirectory, platform, source);
                                            }
                                            extraction.Step("Resolve or extract cached carbundle");
                                            bundleFile = CarBundleCache.Extract(archiveCache, id, entry);
                                            extraction.Complete();
                                        }
                                        Trace("Bundle cache: " + bundleFile);
                                        LoadPackage(bundleFile);
                                    }
                                    catch (Exception error) { archiveOperation.Fail(error); }
                                }
                            }
                            archiveOperation.Complete();
                        }
                        catch (Exception error) { archiveOperation.Fail(error); }
                    }
                    LoadLooseBundles(directory, disabled);
                    var legacyDirectory = Path.Combine(Path.GetDirectoryName(Info.Location), "Cars");
                    if (Directory.Exists(legacyDirectory)) LoadLooseBundles(legacyDirectory, disabled);
                    foreach(var old in new[]{"Cars","_Cars"})
                    {
                        string path=Path.Combine(Paths.PluginPath,"LegacyCarBundles",old);
                        if(Directory.Exists(path))LoadLooseBundles(path,disabled);
                    }
                }
                catch (Exception error) { operation.Fail(error); }

                try
                {
                    operation.Step("install Harmony patches");
                    var harmony = BigCityLegacyPlugin.Harmony;
                    foreach (var type in typeof(Plugin).Assembly.GetTypes())
                        if (type.Namespace == "LegacyCarBundles" && type.GetCustomAttributes(typeof(HarmonyPatch), false).Length > 0)
                            harmony.CreateClassProcessor(type).Patch();
                    LampTint.Install(harmony);
                    Trace("Accepted vehicle packages=" + packages.Count);
                    if (packages.Count == 0) { operation.Complete(); return; }
                    var root = new GameObject("LegacyCarBundles Views");
                    root.SetActive(false);
                    DontDestroyOnLoad(root);
                    resourceRoot = root.transform;
                    operation.Step("initial registration");
                    RegisterCars();
                    RegisterGarage();
                    operation.Complete();
                }
                catch (Exception error) { operation.Fail(error); }
            }
        }

        private void LoadLooseBundles(string directory, HashSet<string> disabled)
        {
            Trace("Scan loose bundles: " + directory);
            foreach (var file in Directory.EnumerateFiles(directory, "*.carbundle").OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            {
                string id = Path.GetFileNameWithoutExtension(file);
                if (disabled.Contains(id)) { Trace("SKIP disabled: " + file); continue; }
                if (packages.ContainsKey(id)) { Trace("SKIP duplicate: " + file); continue; }
                LoadPackage(file);
            }
        }

        private void LoadPackage(string file)
        {
            AssetBundle bundle = null;
            using (var operation = new LoadOperation(this, "Bundle " + file, Path.GetFileNameWithoutExtension(file), startup: true))
            {
                try
                {
                    var id = Path.GetFileNameWithoutExtension(file);
                    if (!CarId.IsMatch(id) || packages.ContainsKey(id)) throw new InvalidDataException("Invalid or duplicate car ID: " + id);
                    operation.Step("AssetBundle.LoadFromFile (" + new FileInfo(file).Length + " bytes)");
                    bundle = AssetBundle.LoadFromFile(file);
                    if (!bundle) throw new InvalidDataException("Unity could not load the platform AssetBundle.");
                    operation.Step("inspect bundle assets/shaders");
                    Trace("Asset names=[" + string.Join(", ", DiagnosticsEnabled ? bundle.GetAllAssetNames() : new string[0]) + "]");
                    var copiedShaders = bundle.LoadAllAssets<Shader>();
                    foreach (var shader in copiedShaders) Trace("Bundled shader: " + shader.name + "; supported=" + shader.isSupported);
                    operation.Step("load car/view prefabs");
                    var prefab = bundle.LoadAsset<GameObject>("car");
                    var view = bundle.LoadAsset<GameObject>("view");
                    if (!prefab || prefab.name != id || !prefab.activeSelf || !view)
                        throw new InvalidDataException("Expected an active car prefab named " + id + " and its view prefab.");
                    TracePrefab(prefab);
                    TracePrefab(view);
                    operation.Step("validate car components");
                    var car = prefab.GetComponent<CarControl>();
                    var save = prefab.GetComponent<CarSaveLoad>();
                    var material = prefab.GetComponent<CarMaterial>();
                    if (DiagnosticsEnabled) Trace("Required references: CarControl=" + !!car +
                        "; body=" + (car && car.body) + "; tr_view=" + (car && car.tr_view) +
                        "; meshes_loader=" + (car && car.meshes_loader) + "; physics=" + (car && car.ph_car) +
                        "; sound=" + (car && car.sound) + "; save=" + !!save + "; material=" + !!material +
                        "; paint=" + !!prefab.GetComponent<CarPaintItems>() + "; wheels=" + (car && car.wheels != null ? car.wheels.Length : -1) +
                        "; seats=" + (car && car.sitdowns != null ? car.sitdowns.Length : -1));
                    if (!car || !car.body || !car.tr_view || !car.meshes_loader || !car.ph_car ||
                        car.meshes_loader.control != car || !car.sound || car.view.Cost < 0 ||
                        car.wheels == null || car.wheels.Length == 0 || car.wheels.Any(wheel => !wheel) ||
                        car.sitdowns == null || !car.sitdowns.Any(seat => seat && seat.steering_wheel) ||
                        !save || save.car != car || !material || material.car != car || !prefab.GetComponent<CarPaintItems>() ||
                        prefab.GetComponentsInChildren<Component>(true).Any(component => !component))
                        throw new InvalidDataException("Incomplete 9.4 car prefab. Check the components, wheels and driver seat in Unity.");
                    operation.Step("validate view LinkResource entries");
                    var links = view.GetComponents<LinkResource>();
                    foreach (var link in links) Trace("LinkResource name=" + link.name + "; guid=" + link.guid + "; resource=" + AssetLabel(link.resource));
                    if (links.Length == 0 || view.GetComponentsInChildren<Component>(true).Any(component => !component))
                        throw new InvalidDataException("The view prefab is missing its 9.4 LinkResource components.");
                    TraceResourceBindings(prefab, links);

                    // VR Camera is an authoring preview, not a native Cam.Type slot.
                    foreach (var camera in prefab.GetComponentsInChildren<Camera>(true))
                        if (camera.name == "VR") DestroyImmediate(camera);
                    operation.Step("collect materials");
                    var carMaterials = prefab.GetComponentsInChildren<Renderer>(true).SelectMany(renderer => renderer.sharedMaterials)
                        .Concat(links.Select(link => link.resource as Material))
                        .Concat(new[] { material.body.mat, material.wheel.mat })
                        .Concat(bundle.LoadAllAssets<Material>()).Where(asset => asset).Distinct().ToArray();
                    Trace("Unique materials=" + carMaterials.Length);
                    // LoadAllAssets does not enumerate every implicit shader dependency.
                    ValidateBundledShaders(copiedShaders.Concat(carMaterials.Select(asset => asset.shader)).Where(shader => shader).Distinct().ToArray(), carMaterials);
                    foreach (var asset in carMaterials)
                    {
                        operation.Step("restore material '" + asset.name + "'");
                        string usages = MaterialUsages(asset, prefab, view, links);
                        Trace("Used by: " + usages);
                        TraceMaterial(asset);
                        RestoreMaterialShader(asset, bundle, usages);
                        TraceMaterial(asset);
                    }

                    if(material.body.mat && material.body.mat.shader && material.body.mat.shader.name=="Custom/Car/Base")
                    {
                        if(material.body.mat.HasProperty("_Mettalic"))material.body.Mettalic=car.view.menuMettalic=material.body.mat.GetFloat("_Mettalic");
                        if(material.body.mat.HasProperty("_Gloss"))material.body.Gloss=car.view.menuGloss=material.body.mat.GetFloat("_Gloss");
                    }
                    operation.Step("configure textures");
                    var textures = carMaterials.SelectMany(asset => asset.GetTexturePropertyNames()
                        .Select(property => asset.GetTexture(property) as Texture2D))
                        .Concat(bundle.LoadAllAssets<Texture2D>()).Where(texture => texture).Distinct();
                    foreach (var texture in textures)
                    {
                        if (!texture || texture.mipmapCount <= 1) continue;
                        texture.filterMode = FilterMode.Trilinear;
                        texture.anisoLevel = Mathf.Max(8, texture.anisoLevel);
                        texture.mipMapBias = Mathf.Min(-.35f, texture.mipMapBias);
                    }
                    operation.Step("load preview");
                    var icon = bundle.LoadAsset<Texture2D>("Preview.png");
                    if (!icon) icon = bundle.LoadAsset<Texture2D>("icon");
                    if (!icon) icon = LoadIcon(Path.ChangeExtension(file, ".png"));
                    Trace("Preview=" + AssetLabel(icon));
                    operation.Step("load nativeBindings");
                    var package = new CarPackage { Bundle = bundle, Car = car, View = view, Links = links, Guid = StableGuid(id), Icon = icon };
                    var appearance = bundle.LoadAsset<TextAsset>("runtimeAppearance");
                    if (appearance)
                    {
                        try { package.DefaultAppearance = VehicleAppearanceDefaults.Parse(appearance.text); }
                        catch (Exception error) when (error is InvalidDataException || error is System.Xml.XmlException)
                        { Logger.LogWarning("Invalid appearance defaults for " + id + ": " + error.Message); }
                    }
                    var bindingAsset = bundle.LoadAsset<TextAsset>("nativeBindings");
                    if (!bindingAsset) throw new InvalidDataException("Missing native engine and wheel bindings.");
                    package.Bindings = JsonUtility.FromJson<NativeBindings>(bindingAsset.text);
                    Trace("nativeBindings=" + bindingAsset.text);
                    if (package.Bindings == null || string.IsNullOrEmpty(package.Bindings.engine) ||
                        string.IsNullOrEmpty(package.Bindings.wheelCar) || car.ph_car.engine ||
                        bundle.LoadAllAssets<CarEngine>().Length != 0)
                        throw new InvalidDataException("The vehicle must reference a native engine.");
                    if (string.IsNullOrEmpty(package.Bindings.fallbackCar)) package.Bindings.fallbackCar = DefaultFallback;
                    car.prefabName = id;
                    car.view.useSafeCost = car.view.Cost;
                    car.meshes_loader.res_name = ResourcePrefix + id;
                    if (package.Icon) car.view.sellTexName = ResourcePrefix + id;
                    operation.Step("accept package");
                    packages.Add(id, package);
                    // Unity 2019 reads streamed texture mip levels after the prefabs have been registered.
                    bundle = null;
                    Logger.LogInfo("Loaded vehicle prefab " + id);
                    operation.Complete();
                }
                catch (Exception error)
                {
                    operation.Fail(error);
                    if (bundle)
                    {
                        try { bundle.Unload(true); Trace("Rejected bundle unloaded"); }
                        catch (Exception cleanupError) { Logger.LogError("[CarLoader] Bundle cleanup failed: " + cleanupError); }
                    }
                }
            }
        }

        private Texture2D LoadIcon(string path)
        {
            if (!File.Exists(path)) return null;
            var icon = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (ImageConversion.LoadImage(icon, File.ReadAllBytes(path), true)) return icon;
                Logger.LogWarning("Invalid vehicle preview: " + Path.GetFileName(path));
            }
            catch (IOException error) { Logger.LogWarning("[CarLoader] Preview " + path + "\n" + error); }
            catch (UnauthorizedAccessException error) { Logger.LogWarning("[CarLoader] Preview " + path + "\n" + error); }
            Destroy(icon);
            return null;
        }

        [HarmonyPatch(typeof(CarEngine), nameof(CarEngine.Init))]
        private static class EngineMixerPatch
        {
            private static void Prefix(CarEngine __instance, CarPh phCar)
            {
                if (!IsCustom(phCar.car) || !__instance.source || !Settings.me || !Settings.me.links) return;
                var mixer = Settings.me.links.carEngine;
                if (mixer) __instance.source.outputAudioMixerGroup = mixer;
            }
        }

        private static string StableGuid(string id)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes("LegacyCarBundles/" + id)), 0, 16)
                    .Replace("-", "").ToLowerInvariant();
        }

        private void RegisterCars()
        {
            if (registeringCars) return;
            var cars = ControlArray.byType(ControlArray.Type.Car);
            if (!cars || cars.controls == null || cars.controls.Count == 0) return;
            registeringCars = true;
            try
            {
                foreach (var entry in packages)
                {
                    var id = entry.Key;
                    var package = entry.Value;
                    if (views.ContainsKey("Cars/" + package.Car.meshes_loader.res_name)) continue;
                    using (var operation = new LoadOperation(this, "Register " + id))
                    try
                    {
                        operation.Step("check ID/GUID collisions");
                        var existing = cars.controls.FirstOrDefault(item => string.Equals(item.name, id, StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(item.fileGUID, package.Guid, StringComparison.OrdinalIgnoreCase));
                        var links = ControlLinks.car;
                        if ((existing != null && existing.control != package.Car) ||
                            (links && links.links.Any(link => link.file != package.Car &&
                                (string.Equals(link.name, id, StringComparison.OrdinalIgnoreCase) || link.GUID == package.Guid))))
                            throw new InvalidDataException("Car ID or GUID already in use: " + id + " / " + package.Guid);
                        operation.Step("bind native engine, wheels, glass and lights");
                        if (!BindNativeParts(package, cars)) continue;
                        if (existing == null)
                        {
                            var item = new ControlArray.ControlItem { name = id, fileGUID = package.Guid, parent = cars };
                            item.SetLoadedControl(package.Car);
                            cars.controls.Add(item);
                        }
                        views["Cars/" + package.Car.meshes_loader.res_name] = package;
                        if (package.Icon)
                            icons[package.Car.view.getSellTextureFullPath] = new ResourceLoading.Item
                            { obj = package.Icon, state = ResourceLoading.Item.State.Loaded };
                        Logger.LogInfo("Registered car " + id);
                        package.RegistrationFailure = null;
                        operation.Complete();
                    }
                    catch (Exception error)
                    {
                        package.RegistrationFailure = error.Message;
                        RuntimeFailure(operation.Context, error);
                    }
                }
            }
            finally { registeringCars = false; }
        }

        private void RegisterGarage()
        {
            try
            {
                var cars = ControlArray.byType(ControlArray.Type.Car);
                var links = ControlLinks.car;
                if (!cars || !links) return;
                var additions = packages.Where(entry => cars.GetByName(entry.Key)?.control == entry.Value.Car &&
                    !links.links.Any(link => link.name == entry.Key)).Select(entry => new ControlLinks.Link
                    { name = entry.Key, GUID = entry.Value.Guid, file = entry.Value.Car }).ToArray();
                if (additions.Length > 0)
                {
                    links.links = links.links.Concat(additions).ToArray();
                    Trace("Garage added: " + string.Join(", ", additions.Select(item => item.name).ToArray()));
                }
            }
            catch (Exception error) { RuntimeFailure("Garage registration", error); }
        }

        private sealed class CarPackage
        {
            internal AssetBundle Bundle;
            internal CarControl Car;
            internal GameObject View;
            internal LinkResource[] Links;
            internal Texture2D Icon;
            internal string Guid;
            internal LinkResourceFile LoadedView;
            internal NativeBindings Bindings;
            internal System.Xml.XmlDocument DefaultAppearance;
            internal string WaitReason;
            internal string RegistrationFailure;
        }

        [Serializable]
        private sealed class NativeBindings
        {
            public string engine = "";
            public string wheelCar = "";
            public string[] wheelSlots = null;
            public string wheelModelCar = "";
            public string fallbackCar = "";
        }

        private bool BindNativeParts(CarPackage package, ControlArray cars)
        {
            var stock = cars.controls.FirstOrDefault(item => item.name == package.Bindings.wheelCar)?.control as CarControl;
            if (!stock && ControlLinks.car)
                stock = ControlLinks.car.links.FirstOrDefault(item => item.name == package.Bindings.wheelCar)?.file as CarControl;
            var engine = Resources.FindObjectsOfTypeAll<CarEngine>().FirstOrDefault(item => item.name == package.Bindings.engine);
            string wheelId=string.IsNullOrEmpty(package.Bindings.wheelModelCar)?package.Bindings.wheelCar:package.Bindings.wheelModelCar;
            var wheelStock=cars.controls.FirstOrDefault(item=>item.name==wheelId)?.control as CarControl;
            if(!wheelStock && ControlLinks.car) wheelStock=ControlLinks.car.links.FirstOrDefault(item=>item.name==wheelId)?.file as CarControl;
            if (!stock || !engine || !wheelStock)
                return WaitForNative(package, "stock='" + package.Bindings.wheelCar + "' found=" + !!stock +
                    "; engine='" + package.Bindings.engine + "' found=" + !!engine + "; wheelModel='" + wheelId + "' found=" + !!wheelStock);
            Trace("Native references resolved: stock=" + stock.name + "; engine=" + engine.name + "; wheelModel=" + wheelStock.name);
            package.Car.ph_car.engine = engine;
            var stockBody = stock.GetComponent<CarMaterial>().body.mat;
            var body = package.Car.GetComponent<CarMaterial>().body.mat;
            if (stockBody && body && body.shader == stockBody.shader)
            {
                foreach (var map in new[] { "_Sharps", "_Bullets", "_BulletsN" })
                {
                    if (!body.HasProperty(map) || body.GetTexture(map) || !stockBody.GetTexture(map)) continue;
                    body.SetTexture(map, stockBody.GetTexture(map));
                    body.SetTextureScale(map,stockBody.GetTextureScale(map));
                    body.SetTextureOffset(map,stockBody.GetTextureOffset(map));
                }
            }
            var nitroMounts = package.Car.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name == "Azot Pos" || t.GetComponent<WeaponeSetup>()?.SelectPrefab is WeaponeAzot1)
                .ToArray();
            if (nitroMounts.Length > 0)
            {
                var nativeNitro = stock.GetComponentsInChildren<WeaponeSetup>(true)
                    .Select(setup => setup.SelectPrefab).OfType<WeaponeAzot1>().FirstOrDefault();
                if (!nativeNitro) return WaitForNative(package, "native nitro unavailable on " + stock.name);
                foreach (var mount in nitroMounts)
                {
                    var setup = mount.GetComponent<WeaponeSetup>() ?? mount.gameObject.AddComponent<WeaponeSetup>();
                    setup.SelectPrefab = nativeNitro;
                }
            }
            // A projector with the exporter's Standard shader draws the receiving terrain batches solid.
            var nativeShadows = stock.GetComponentsInChildren<Projector>(true);
            foreach (var shadow in package.Car.GetComponentsInChildren<Projector>(true))
            {
                var source = nativeShadows.FirstOrDefault(p => p.name == shadow.name && p.material);
                if (source) shadow.material = source.material;
            }
            var nativePaint = stock.GetComponent<CarPaintItems>();
            if (nativePaint && nativePaint.CarPaintShader)
                package.Car.GetComponent<CarPaintItems>().CarPaintShader = nativePaint.CarPaintShader;
            for (int i=0;i<package.Car.wheels.Length;i++)
            {
                var wheel=package.Car.wheels[i];
                var slot=package.Bindings.wheelSlots != null && i<package.Bindings.wheelSlots.Length ? package.Bindings.wheelSlots[i] : wheel.name;
                var source = wheelStock.wheels.FirstOrDefault(item => item.name == slot);
                var filter = source ? source.GetComponent<MeshFilter>() : null;
                var renderer = source ? source.GetComponent<MeshRenderer>() : null;
                Trace("Wheel " + wheel.name + " <- " + wheelId + "/" + slot + "; mesh=" + AssetLabel(filter ? filter.sharedMesh : null));
                if (!filter || !filter.sharedMesh || !renderer)
                    throw new InvalidDataException("Native wheel mesh is unavailable: " + wheelId + "/" + slot + " for " + wheel.name);
                (wheel.GetComponent<MeshFilter>() ?? wheel.gameObject.AddComponent<MeshFilter>()).sharedMesh = filter.sharedMesh;
                (wheel.GetComponent<MeshRenderer>() ?? wheel.gameObject.AddComponent<MeshRenderer>()).sharedMaterials = renderer.sharedMaterials;
            }
            var wheelPaint = wheelStock.GetComponent<CarMaterial>().wheel.mat;
            if (wheelPaint && wheelPaint.shader && wheelPaint.shader.name == "Custom/Car/CarWheel")
            {
                var copy = Instantiate(wheelPaint);
                package.Car.carMaterial.wheel.mat = copy;
                foreach (var wheel in package.Car.wheels)
                {
                    var renderer = wheel.GetComponent<MeshRenderer>();
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(mat => mat && mat.shader &&
                        mat.shader.name == "Custom/Car/CarWheel" ? copy : mat).ToArray();
                }
            }
            VehicleTrafficRig.Ensure(package.Car, stock.triggers);
            Trace("Prepare windows");
            PrepareWindows(package, stock);
            Trace("Bind lights");
            BindNativeLights(package.Car, stock);
            package.WaitReason = null;
            return true;
        }

        private bool WaitForNative(CarPackage package, string reason)
        {
            if (package.WaitReason != reason) Trace("WAIT: " + reason);
            package.WaitReason = reason;
            return false;
        }

        [HarmonyPatch]
        private static class DetachedPanelPatch
        {
            private static System.Reflection.MethodBase TargetMethod() =>
                AccessTools.Method(AccessTools.Inner(typeof(CarDetail), "DetachedDetailCar"), "Init");

            private static void Postfix(Component __instance, GameObject __0)
            {
                var car = __0.GetComponentInParent<CarControl>();
                if (!car || !instance.packages.ContainsKey(car.prefabName)) return;
                var mesh = __instance.GetComponent<MeshFilter>().sharedMesh;
                var box = __instance.GetComponent<BoxCollider>();
                if (box && mesh) box.center = mesh.bounds.center;
            }
        }

        [HarmonyPatch(typeof(ControlArray), "InitControlItems")]
        private static class RegistryPatch
        {
            private static void Postfix() => instance.RegisterCars();
        }

        [HarmonyPatch(typeof(ControlLinks), "Awake")]
        private static class LinksPatch
        {
            private static void Postfix(ControlLinks __instance)
            {
                if (__instance.isCars) instance.RegisterGarage();
            }
        }

        [HarmonyPatch(typeof(EditCar_UI), "UpListShowCars")]
        private static class GarageListPatch
        {
            private static void Prefix() => instance.RegisterGarage();
        }

        [HarmonyPatch(typeof(EditCar_Preview), "GetLastOwnGUID")]
        private static class GarageSelectionPatch
        {
            private static void Postfix(ref string __result)
            {
                instance.RegisterGarage();
                var links = ControlLinks.car;
                var selected = __result;
                if (!string.IsNullOrEmpty(selected) && links && !links.links.Any(link => link.GUID == selected))
                    __result = links.links.FirstOrDefault()?.GUID;
            }
        }

        [HarmonyPatch(typeof(LinkResourceFile), "LoadFile")]
        private static class ViewPatch
        {
            private static bool Prefix(string resName, Action<LinkResourceFile> action)
            {
                if (resName == null || !instance.views.TryGetValue(resName, out var package)) return true;
                using (var operation = new LoadOperation(instance, "View " + resName, package.Car.prefabName))
                try
                {
                    if (!package.LoadedView)
                    {
                        operation.Step("create LinkResourceFile");
                        var holder = new GameObject(resName);
                        try
                        {
                            holder.transform.SetParent(instance.resourceRoot, false);
                            var view = holder.AddComponent<LinkResourceFile>();
                            view.res_name = resName;
                            view.loaded = package.View;
                            view.links = package.Links;
                            foreach (var link in view.links)
                            {
                                operation.Step("initialize link '" + link.name + "' guid=" + link.guid);
                                instance.Trace("Resource=" + AssetLabel(link.resource));
                                var mesh = link.mf ? link.mf.sharedMesh : null;
                                // Keep the CPU copy for custom collision and damage components.
                                if (mesh && mesh.isReadable) link.vb = mesh.vertices;
                                else link.Init();
                            }
                            view.isLoaded = true;
                            package.LoadedView = view;
                        }
                        catch { Destroy(holder); throw; }
                    }
                    else instance.Trace("Using cached LinkResourceFile");
                    operation.Step("invoke mesh loading callback");
                    action(package.LoadedView);
                    operation.Complete();
                    return false;
                }
                catch (Exception error) { instance.RuntimeFailure(operation.Context, error); throw; }
            }
        }

        [HarmonyPatch(typeof(MeshLoadFromResources), nameof(MeshLoadFromResources.Loaded))]
        private static class LoadedPaintPatch
        {
            private static void Prefix(MeshLoadFromResources __instance, out LoadOperation __state)
            {
                __state = null;
                if (!instance.DiagnosticsEnabled || !IsCustom(__instance.GetComponentInParent<CarControl>())) return;
                __state = new LoadOperation(instance, "Mesh " + ObjectPath(__instance.transform));
                __state.Step("MeshLoadFromResources.Loaded");
                instance.Trace("meshGuid=" + __instance.mesh_guid + "; materialGuids=[" +
                    string.Join(", ", __instance.mats_guids ?? new string[0]) + "]");
            }

            private static Exception Finalizer(MeshLoadFromResources __instance, Exception __exception, LoadOperation __state)
            {
                try
                {
                    if (__exception != null && IsCustom(__instance.GetComponentInParent<CarControl>()))
                        instance.RuntimeFailure("Mesh " + ObjectPath(__instance.transform), __exception);
                    else if (__exception == null) __state?.Complete();
                }
                finally { __state?.Dispose(); }
                return __exception;
            }

            private static void Postfix(MeshLoadFromResources __instance)
            {
                var car = __instance.GetComponentInParent<CarControl>();
                if (!car || string.IsNullOrEmpty(car.prefabName) || !instance.packages.ContainsKey(car.prefabName)) return;
                var renderer = __instance.GetComponent<MeshRenderer>();
                Material[] materials = null;
                if (renderer && car.carMaterial && car.carMaterial.body.usedMatreial)
                    materials = car.carMaterial.CheckSharedMats(renderer);
                // The prefab can already be active before the asynchronous mesh load finishes.
                // Re-run the native registration once its LinkResource/CPU vertices are available.
                var damage = __instance.GetComponent<CarDamageMesh>();
                if (!damage && renderer && (materials ?? renderer.sharedMaterials).Any(mat => mat && mat.shader && mat.shader.name == "Custom/Car/Base"))
                    damage = __instance.gameObject.AddComponent<CarDamageMesh>();
                if (damage && materials != null) damage.sharedMaterials = materials;
                if (damage && damage.enabled && car.damage && !car.isUsedInMenu)
                { damage.enabled = false; damage.enabled = true; }
                var glass = __instance.GetComponent<CustomWindowVisual>();
                if (glass) glass.Refresh();
            }
        }

        [HarmonyPatch(typeof(ResourceLoading), "GetItem")]
        private static class IconPatch
        {
            private static bool Prefix(string path, ref ResourceLoading.Item __result)
            {
                if (path == null || !instance.icons.TryGetValue(path, out var icon)) return true;
                __result = icon;
                return false;
            }
        }
    }
}
