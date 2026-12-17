using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace BigCityLegacy.Api
{
/// <summary>Local wire paths for collider overlays. Unreadable mesh colliders use a world AABB.</summary>
public static class LegacyCollisionOutlineGeometry
{
    private const int MeshEdgeLimit=40000;
    public static int Signature(Collider c)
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
    public static Vector3[][] Paths(Collider c, out bool fallback, IDictionary<Mesh, Vector3[][]> meshPaths = null)
    {
        fallback=false;
        if(c is BoxCollider box)return new[]{Box(box.center,box.size)};
        if(c is SphereCollider sphere)return Round(c,sphere.center,sphere.radius,0,1);
        if(c is CapsuleCollider capsule)return Round(c,capsule.center,capsule.radius,capsule.height,capsule.direction);
        if(c is CharacterController character)return Round(c,character.center,character.radius,character.height,1);
        if(c is MeshCollider mesh && mesh.sharedMesh && mesh.sharedMesh.isReadable)
        {
            Vector3[][] paths;
            if(meshPaths == null || !meshPaths.TryGetValue(mesh.sharedMesh,out paths))
            {
                paths=MeshWire(mesh.sharedMesh);
                if (meshPaths != null) meshPaths[mesh.sharedMesh]=paths;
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
}
}
