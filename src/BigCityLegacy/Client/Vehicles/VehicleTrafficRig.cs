using System;
using UnityEngine;

namespace LegacyCarBundles
{
    // Shared by the editor and loader. Old packages are repaired before instantiation.
    internal static class VehicleTrafficRig
    {
        internal static void Ensure(CarControl car,ControlTriggers template=null)
        {
            if(!car || !car.body)return;
            int layer=LayerMask.NameToLayer("Triggers");
            if(layer<0)throw new InvalidOperationException("Missing native Triggers layer. Use a project prepared from PC 9.4 resources.");
            var triggers=car.triggers;
            if(!triggers || !triggers.transform.IsChildOf(car.transform))
                triggers=car.GetComponentInChildren<ControlTriggers>(true);
            if(!triggers)
            {
                var node=new GameObject("CarTriggers");
                node.transform.SetParent(car.body.transform,false);
                triggers=node.AddComponent<ControlTriggers>();
                var box=node.AddComponent<BoxCollider>();
                box.isTrigger=true;
                Bounds bounds=BodyBounds(car);
                var source=template?template.GetComponent<BoxCollider>():null;
                if(source && template.control)
                {
                    Bounds native=BodyBounds(template.control as CarControl);
                    box.center=bounds.center+(source.center-native.center);
                    box.size=new Vector3(
                        Mathf.Max(.5f,bounds.size.x+Mathf.Max(.3f,source.size.x-native.size.x)),
                        Mathf.Max(2.5f,bounds.size.y+Mathf.Max(.6f,source.size.y-native.size.y)),
                        Mathf.Max(12f,bounds.size.z+Mathf.Max(8f,source.size.z-native.size.z)));
                }
                else
                {
                    box.center=bounds.center+Vector3.forward*6.5f;
                    box.size=new Vector3(Mathf.Max(2.5f,bounds.size.x+.4f),Mathf.Max(2.5f,bounds.size.y+.8f),Mathf.Max(14f,bounds.size.z+10f));
                }
            }
            triggers.gameObject.layer=layer;
            triggers.control=car;
            var link=triggers.GetComponent<ControlLink>()??triggers.gameObject.AddComponent<ControlLink>();
            link.control=car;
            car.triggers=triggers;
        }
        private static Bounds BodyBounds(CarControl car)
        {
            if(!car)return new Bounds(Vector3.zero,new Vector3(2,1.5f,4.5f));
            var mesh=car.body_collider as MeshCollider;
            if(mesh && mesh.sharedMesh)return mesh.sharedMesh.bounds;
            var box=car.body_collider as BoxCollider;
            if(box)return new Bounds(box.center,box.size);
            return car.bounds;
        }
    }
}
