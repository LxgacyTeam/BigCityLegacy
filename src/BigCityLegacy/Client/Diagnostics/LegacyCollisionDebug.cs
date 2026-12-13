using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Emit;
using BigCityLegacy.UI;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

internal sealed class LegacyCollisionDebug : MonoBehaviour
{
    private static LegacyCollisionDebug instance;
    private readonly bool[] categories={false,false,true,true,false};
    private readonly Dictionary<Collider,Outline> outlines=new Dictionary<Collider,Outline>();
    private readonly Dictionary<Mesh,Vector3[][]> meshPaths=new Dictionary<Mesh,Vector3[][]>();
    private readonly Dictionary<Camera,bool> wireCameras=new Dictionary<Camera,bool>();
    private LegacyUIWindow window;
    private Material material;
    private readonly LegacyWireframeRendering renderState=new LegacyWireframeRendering();
    private bool enabledDrawing,wireframe,wireBaseState;
    private int wireFrame;
    private float nextScan,distance=100;
    private int fallbackCount,limitedCount;
    private const int VertexBudget=250000,MeshEdgeLimit=40000;

    private sealed class Outline
    {
        internal GameObject Root;
        internal Collider Collider;
        internal bool Fallback;
        internal int Signature,Vertices,Lines;
    }
    internal static void Open(GameObject host)
    {
        if(!instance)instance=host.AddComponent<LegacyCollisionDebug>();
        instance.window.Visible=true;
    }
    private static string L(string ru,string en)=>LegacyLocalizer.IsRussianLanguage?ru:en;
    private void Awake()
    {
        instance=this;
        window=new LegacyUIWindow("Collision Debug",new Rect(80,100,430,530),new LegacyUIWindowOptions {
            BackdropBlur=true,ShowCloseButton=true,Draggable=true,ClampToScreen=true,InputBlockMode=LegacyUIInputBlockMode.None});
        window.Visible=false;
        var shader=Shader.Find("Hidden/Internal-Colored");
        if(!shader)shader=Shader.Find("Sprites/Default");
        if(shader)
        {
            material=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
            material.SetInt("_ZWrite",0);material.SetInt("_Cull",(int)CullMode.Off);
            material.SetInt("_ZTest",(int)CompareFunction.LessEqual);
        }
        Camera.onPreCull+=BeforeCull;Camera.onPreRender+=BeforeCamera;Camera.onPostRender+=AfterCamera;
    }
    private void OnGUI()
    {
        using(LegacyClientUI.Scope(-12000))window.Draw(area=>
        {
            float y=area.y;
            bool next=LegacyUI.Toggle(new Rect(area.x,y,area.width,26),enabledDrawing,L("Отображать коллайдеры","Draw colliders"));y+=34;
            if(next!=enabledDrawing){enabledDrawing=next;nextScan=0;if(!next)Clear();}
            string[] labels={"Ground",L("Карта","Map"),L("Автомобили","Vehicles"),L("Люди (включая игрока)","People (including player)"),L("Прочие объекты","Other objects")};
            for(int i=0;i<categories.Length;i++)
            {
                bool value=LegacyUI.Toggle(new Rect(area.x+12,y,area.width-12,26),categories[i],labels[i]);y+=30;
                if(value!=categories[i]){categories[i]=value;nextScan=0;}
            }
            SetWireframe(LegacyUI.Toggle(new Rect(area.x,y,area.width,26),wireframe,L("Wireframe сцены","Scene wireframe")));y+=34;
            LegacyUI.Label(new Rect(area.x,y,area.width,24),L("Дальность: ","Distance: ")+Mathf.RoundToInt(distance)+" m");y+=25;
            float range=LegacyUI.HorizontalSlider(new Rect(area.x,y,area.width,20),distance,10,500);y+=26;
            if(Mathf.Abs(range-distance)>1){distance=range;nextScan=0;}
            LegacyUI.Label(new Rect(area.x,y,area.width,48),L("Коллайдеров: ","Colliders: ")+outlines.Count+
                " | AABB: "+fallbackCount+" | "+L("Лимит: ","Limited: ")+limitedCount);
            y+=46;
            LegacyUI.Label(new Rect(area.x,y,area.width,44),L("AABB: нечитаемые или слишком сложные меши.","AABB: unreadable or overly complex meshes."));
        });
    }
    private void LateUpdate()
    {
        if(wireCameras.Count>0 && wireFrame!=Time.frameCount){GL.wireframe=wireBaseState;wireCameras.Clear();}
        renderState.Tick();
        if(!enabledDrawing || !material)return;
        foreach(var pair in outlines.ToArray())
        {
            var collider=pair.Key;
            if(!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
            {Remove(pair.Key);continue;}
            int signature=Signature(collider);
            if(signature!=pair.Value.Signature){Remove(collider);nextScan=0;}
            else if(pair.Value.Fallback)
            {var bounds=collider.bounds;pair.Value.Root.transform.SetPositionAndRotation(bounds.center,Quaternion.identity);pair.Value.Root.transform.localScale=bounds.size;}
        }
        if(Time.unscaledTime<nextScan)return;
        nextScan=Time.unscaledTime+.5f;
        Vector3 position=Camera.main?Camera.main.transform.position:hCamera.firstCamPos;
        var candidates=Object.FindObjectsOfType<Collider>()
            .Where(c=>c && c.enabled && c.gameObject.activeInHierarchy && categories[Category(c)] && c.bounds.SqrDistance(position)<distance*distance)
            .OrderBy(c=>c.bounds.SqrDistance(position)).ToArray();
        var desired=new HashSet<Collider>(candidates);
        foreach(var old in outlines.Keys.ToArray())if(!desired.Contains(old))Remove(old);
        int vertices=outlines.Values.Sum(o=>o.Vertices),lines=outlines.Values.Sum(o=>o.Lines);limitedCount=0;
        foreach(var collider in candidates)
        {
            if(outlines.ContainsKey(collider))continue;
            var paths=Paths(collider,out bool fallback);
            int size=paths.Sum(p=>p.Length);
            if(vertices+size>VertexBudget || lines+paths.Length>2048){limitedCount++;continue;}
            var outline=new Outline{Collider=collider,Fallback=fallback,Signature=Signature(collider),Vertices=size,Lines=paths.Length};
            outline.Root=new GameObject("BCL Collider outline"){hideFlags=HideFlags.HideAndDontSave,layer=2};
            if(fallback){outline.Root.transform.position=collider.bounds.center;outline.Root.transform.localScale=collider.bounds.size;}
            else outline.Root.transform.SetParent(collider.transform,false);
            foreach(var path in paths)
            {
                var part=new GameObject("Wire"){hideFlags=HideFlags.HideAndDontSave,layer=2};part.transform.SetParent(outline.Root.transform,false);
                var line=part.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=material;
                line.shadowCastingMode=ShadowCastingMode.Off;line.receiveShadows=false;
                line.startWidth=line.endWidth=.012f;line.startColor=line.endColor=Colors[Category(collider)];
                line.positionCount=path.Length;line.SetPositions(path);
            }
            outlines.Add(collider,outline);vertices+=size;lines+=paths.Length;
        }
        fallbackCount=outlines.Values.Count(o=>o.Fallback);
        // Streamed Ground meshes can disappear; do not retain their vertices indefinitely.
        foreach(var mesh in meshPaths.Keys.Where(m=>!m).ToArray())meshPaths.Remove(mesh);
        var usedMeshes=new HashSet<Mesh>(outlines.Keys.OfType<MeshCollider>().Where(m=>m && m.sharedMesh).Select(m=>m.sharedMesh));
        foreach(var mesh in meshPaths.Keys.Where(m=>!usedMeshes.Contains(m)).ToArray())meshPaths.Remove(mesh);
    }
    private static readonly Color[] Colors={Color.green,new Color(1,.7f,0),Color.cyan,Color.magenta,Color.white};
    internal static int Category(Collider collider)
    {
        if(collider.GetComponent<ControlTriggers>())return 4;
        if(collider.GetComponentInParent<CarControl>())return 2;
        if(collider.GetComponentInParent<PlayerControl>())return 3;
        for(var t=collider.transform;t;t=t.parent)
        {
            if(t.name.StartsWith("Ground",StringComparison.OrdinalIgnoreCase))return 0;
            if(t.name=="Map" || t.name.StartsWith("Map(",StringComparison.Ordinal) || t.name=="City")return 1;
        }
        return collider.gameObject.isStatic?1:4;
    }
    private static int Signature(Collider c)
    {
        unchecked
        {
            int h=c.transform.lossyScale.GetHashCode();
            if(c is MeshCollider m)return h*31+(m.sharedMesh?m.sharedMesh.GetInstanceID():0);
            if(c is BoxCollider b)return h^b.center.GetHashCode()^b.size.GetHashCode();
            if(c is SphereCollider s)return h^s.center.GetHashCode()^s.radius.GetHashCode();
            if(c is CapsuleCollider p)return h^p.center.GetHashCode()^p.radius.GetHashCode()^p.height.GetHashCode()^p.direction;
            if(c is CharacterController cc)return h^cc.center.GetHashCode()^cc.radius.GetHashCode()^cc.height.GetHashCode();
            return h;
        }
    }
    internal Vector3[][] Paths(Collider c,out bool fallback)
    {
        fallback=false;
        if(c is BoxCollider box)return new[]{Box(box.center,box.size)};
        if(c is SphereCollider sphere)return Round(c,sphere.center,sphere.radius,0,1);
        if(c is CapsuleCollider capsule)return Round(c,capsule.center,capsule.radius,capsule.height,capsule.direction);
        if(c is CharacterController character)return Round(c,character.center,character.radius,character.height,1);
        if(c is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.isReadable)
        {
            if(!meshPaths.TryGetValue(mesh.sharedMesh,out var paths))
            {
                paths=MeshWire(mesh.sharedMesh);
                meshPaths[mesh.sharedMesh]=paths;
            }
            if(paths.Length>0)return paths;
        }
        fallback=true;return new[]{Box(Vector3.zero,Vector3.one)};
    }
    // Connected graph walks visit each edge and return along the same edge. Unlike
    // concatenated triangle lists they never draw stray lines between disconnected parts.
    internal static Vector3[][] MeshWire(Mesh mesh)
    {
        var raw=mesh.vertices;var triangles=mesh.triangles;
        var unique=new Dictionary<Vector3,int>();var vertices=new List<Vector3>();var remap=new int[raw.Length];
        for(int i=0;i<raw.Length;i++)
        {if(!unique.TryGetValue(raw[i],out int id)){id=vertices.Count;unique.Add(raw[i],id);vertices.Add(raw[i]);}remap[i]=id;}
        var edges=new HashSet<ulong>();
        var adjacent=new Dictionary<int,List<int>>();
        void Edge(int a,int b)
        {
            if(a==b)return;int lo=Math.Min(a,b),hi=Math.Max(a,b);
            if(!edges.Add(((ulong)(uint)lo<<32)|(uint)hi))return;
            if(!adjacent.TryGetValue(a,out var aa))adjacent[a]=aa=new List<int>();aa.Add(b);
            if(!adjacent.TryGetValue(b,out var bb))adjacent[b]=bb=new List<int>();bb.Add(a);
        }
        // Do not display a partial mesh as if it were the full collision hull.
        for(int i=0;i+2<triangles.Length;i+=3)
        {Edge(remap[triangles[i]],remap[triangles[i+1]]);Edge(remap[triangles[i+1]],remap[triangles[i+2]]);Edge(remap[triangles[i+2]],remap[triangles[i]]);if(edges.Count>MeshEdgeLimit)return Array.Empty<Vector3[]>();}
        var result=new List<Vector3[]>();var visited=new HashSet<ulong>();var cursor=new Dictionary<int,int>();
        foreach(int start in adjacent.Keys)
        {
            if(adjacent[start].All(b=>visited.Contains(Key(start,b))))continue;
            var path=new List<Vector3>{vertices[start]};var stack=new Stack<int>();stack.Push(start);
            while(stack.Count>0)
            {
                int a=stack.Peek();cursor.TryGetValue(a,out int index);
                var neighbours=adjacent[a];
                while(index<neighbours.Count && visited.Contains(Key(a,neighbours[index])))index++;
                if(index<neighbours.Count){int b=neighbours[index];cursor[a]=index+1;visited.Add(Key(a,b));stack.Push(b);path.Add(vertices[b]);}
                else {cursor[a]=index;stack.Pop();if(stack.Count>0)path.Add(vertices[stack.Peek()]);}
            }
            result.Add(path.ToArray());if(result.Count>128)return Array.Empty<Vector3[]>();
        }
        return result.ToArray();
    }
    private static ulong Key(int a,int b)=>((ulong)(uint)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
    private static Vector3[] Box(Vector3 center,Vector3 size)
    {
        int[] walk={0,1,3,2,0,4,5,1,5,7,3,7,6,2,6,4};
        return walk.Select(i=>center+Vector3.Scale(size*.5f,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1))).ToArray();
    }
    private static Vector3[][] Round(Collider collider,Vector3 center,float radius,float height,int direction)
    {
        var scale=collider.transform.lossyScale;
        scale=new Vector3(Mathf.Abs(scale.x),Mathf.Abs(scale.y),Mathf.Abs(scale.z));
        int u=(direction+1)%3,v=(direction+2)%3;
        float r=radius*(height==0?Mathf.Max(scale.x,Mathf.Max(scale.y,scale.z)):Mathf.Max(scale[u],scale[v]));
        float half=Mathf.Max(0,height*scale[direction]*.5f-r);
        Vector3 Local(Vector3 p)=>center+new Vector3(p.x/Mathf.Max(.00001f,scale.x),p.y/Mathf.Max(.00001f,scale.y),p.z/Mathf.Max(.00001f,scale.z));
        var result=new List<Vector3[]>();
        foreach(float offset in new[]{-half,half})
        {
            var ring=new Vector3[33];
            for(int i=0;i<ring.Length;i++){float angle=i*Mathf.PI/16;var p=Vector3.zero;p[direction]=offset;p[u]=Mathf.Cos(angle)*r;p[v]=Mathf.Sin(angle)*r;ring[i]=Local(p);}result.Add(ring);
        }
        for(int side=0;side<4;side++)
        {
            var arc=new Vector3[34];float angle=side*Mathf.PI/2;
            for(int i=0;i<17;i++)
            {
                float a=i*Mathf.PI/32;var p=Vector3.zero;p[direction]=half+Mathf.Sin(a)*r;p[u]=Mathf.Cos(a)*r*Mathf.Cos(angle);p[v]=Mathf.Cos(a)*r*Mathf.Sin(angle);arc[i]=Local(p);
                p[direction]=-half-Mathf.Sin(a)*r;arc[33-i]=Local(p);
            }
            // Separate upper/lower arcs: joining the poles would draw an internal line.
            result.Add(arc.Take(17).ToArray());result.Add(arc.Skip(17).ToArray());
            var top=Vector3.zero;top[direction]=half;top[u]=r*Mathf.Cos(angle);top[v]=r*Mathf.Sin(angle);
            var bottom=top;bottom[direction]=-half;result.Add(new[]{Local(top),Local(bottom)});
        }
        return result.ToArray();
    }
    private void SetWireframe(bool value)
    {
        if(wireframe==value)return;
        wireframe=value;
        if(value)renderState.Begin();else renderState.Restore();
    }
    private void BeforeCull(Camera camera){if(wireframe)renderState.Apply(camera);}
    internal static void RefreshWireframeEffects(){if(instance && instance.wireframe)instance.renderState.Tick();}
    private void BeforeCamera(Camera camera)
    {if(!wireframe || !camera || camera.cameraType!=CameraType.Game)return;if(wireCameras.Count==0)wireBaseState=GL.wireframe;wireFrame=Time.frameCount;wireCameras[camera]=GL.wireframe;GL.wireframe=true;}
    private void AfterCamera(Camera camera)
    {if(wireCameras.TryGetValue(camera,out bool old)){GL.wireframe=old;wireCameras.Remove(camera);}}
    private void Remove(Collider collider)
    {if(outlines.TryGetValue(collider,out var outline)){if(outline.Root)Destroy(outline.Root);outlines.Remove(collider);}}
    private void Clear(){foreach(var o in outlines.Values)if(o.Root)Destroy(o.Root);outlines.Clear();meshPaths.Clear();fallbackCount=limitedCount=0;}
    private void OnDisable(){Clear();SetWireframe(false);if(wireCameras.Count>0)GL.wireframe=wireBaseState;wireCameras.Clear();}
    private void OnDestroy(){Camera.onPreCull-=BeforeCull;Camera.onPreRender-=BeforeCamera;Camera.onPostRender-=AfterCamera;OnDisable();if(material)Destroy(material);instance=null;}
}

[HarmonyPatch(typeof(Reporter), "drawDebugEnableBut")]
internal static class ReporterDebugButtonsPatch
{
    private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> source)
    {
        bool inserted=false;
        var space=AccessTools.Method(typeof(GUILayout),nameof(GUILayout.Space),new[]{typeof(float)});
        foreach(var instruction in source)
        {
            yield return instruction;
            // The first Space is inside the native debug row, after BeginHorizontal
            // and the Cam.me guard. Insert at the start so the actions stay visible.
            if(!inserted && instruction.Calls(space))
            {
                yield return new CodeInstruction(OpCodes.Ldarg_0);
                yield return CodeInstruction.Call(typeof(ReporterDebugButtonsPatch),nameof(Buttons));
                inserted=true;
            }
        }
        if(!inserted)throw new InvalidOperationException("Reporter.drawDebugEnableBut row insertion point not found");
    }
    private static void Buttons(Reporter reporter)
    {
        if(GUILayout.Button("Collision Debug",GUILayout.MinWidth(reporter.size.x*4),GUILayout.Height(reporter.size.y*2)))
            LegacyCollisionDebug.Open(BigCityLegacyPlugin.Instance.gameObject);
        GUILayout.Space(reporter.size.x);
        if(GUILayout.Button("Perfmon",GUILayout.MinWidth(reporter.size.x*4),GUILayout.Height(reporter.size.y*2)))
            LegacyPerformanceMonitor.ToggleFromMenu(BigCityLegacyPlugin.Instance.gameObject);
        GUILayout.Space(reporter.size.x);
    }
}
