using System;
using System.Reflection;
using UnityEngine;

namespace JokesMod
{
    // Render-only snapshot of an original TK2D actor sprite. Never instantiate
    // the enemy, its colliders, HealthManager or FSM until landing.
    internal sealed class FishingFlightVisual : IDisposable
    {
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        internal readonly GameObject Object;
        readonly Mesh mesh;
        readonly FishingFlightVisual[] parts;
        readonly float pairWidth,pairHeight,pairBottom;
        internal float Width { get { return parts!=null?pairWidth:mesh.bounds.size.x * Mathf.Abs(Object.transform.localScale.x); } }
        internal float Bottom { get { return parts!=null?pairBottom:Mathf.Min(mesh.bounds.min.y*Object.transform.localScale.y,mesh.bounds.max.y*Object.transform.localScale.y); } }
        internal float Height { get { return parts!=null?pairHeight:mesh.bounds.size.y * Mathf.Abs(Object.transform.localScale.y); } }

        FishingFlightVisual(GameObject obj, Mesh mesh) { Object = obj; this.mesh = mesh; }
        FishingFlightVisual(GameObject root,FishingFlightVisual a,FishingFlightVisual b)
        {
            Object=root;parts=new[]{a,b};
            pairWidth=a.Width+b.Width+.5f;pairBottom=Mathf.Min(a.Bottom,b.Bottom);
            pairHeight=Mathf.Max(a.Bottom+a.Height,b.Bottom+b.Height)-pairBottom;
        }
        internal static FishingFlightVisual CreateNativePair(GameObject prefab,Vector3 position,string firstName,string secondName)
        {
            FishingFlightVisual a=null,b=null;GameObject root=null;
            try
            {
                var first=prefab.transform.Find(firstName);var second=prefab.transform.Find(secondName);
                if(first==null||second==null)throw new InvalidOperationException("Native boss pair is incomplete");
                a=CreateBoss(first.gameObject,position);b=CreateBoss(second.gameObject,position);
                root=new GameObject("Jokes fishing (visual only)");root.transform.position=position;
                a.Object.name="Boss visual A";b.Object.name="Boss visual B";
                a.Object.transform.SetParent(root.transform,true);b.Object.transform.SetParent(root.transform,true);
                a.Object.transform.localPosition=new Vector3(-(b.Width+.5f)/2f,0,0);
                b.Object.transform.localPosition=new Vector3((a.Width+.5f)/2f,0,0);
                return new FishingFlightVisual(root,a,b);
            }
            catch {if(a!=null)a.Dispose();if(b!=null)b.Dispose();if(root!=null)UnityEngine.Object.Destroy(root);throw;}
        }

        static T Field<T>(object instance, string name)
        {
            var f = instance.GetType().GetField(name, Flags);
            if (f == null) throw new MissingFieldException(instance.GetType().FullName, name);
            return (T)f.GetValue(instance);
        }

        internal static FishingFlightVisual Create(GameObject prefab, Vector3 position)
        { return CreateCore(prefab,position,false); }
        internal static FishingFlightVisual CreateBoss(GameObject prefab, Vector3 position)
        { return CreateCore(prefab,position,true); }
        static FishingFlightVisual CreateCore(GameObject prefab, Vector3 position, bool allowDormant)
        {
            var type = Type.GetType("tk2dBaseSprite, TeamCherry.TK2D", true);
            var property = type.GetProperty("CurrentSprite", Flags);
            foreach (var sprite in prefab.GetComponentsInChildren(type, true))
            {
                if (sprite == null || (sprite.gameObject != prefab && !sprite.gameObject.activeSelf)) continue;
                var original = sprite.GetComponent<MeshRenderer>();
                if (original == null || original.sharedMaterial == null ) continue;
                var definition = property.GetValue(sprite, null);
                if (definition == null) continue;
                var positions = Field<Vector3[]>(definition, "positions");
                var uv = Field<Vector2[]>(definition, "uvs");
                var indices = Field<int[]>(definition, "indices");
                if (positions == null || positions.Length < 3 || uv == null || uv.Length != positions.Length || indices == null || indices.Length < 3) continue;
                var mesh = new Mesh();
                GameObject visual = null;
                try
                {
                    // Use a uniform white vertex tint; preserve the real texture,
                    // UVs, triangle order, renderer material and native scale.
                    mesh.vertices = positions;
                    mesh.uv = uv;
                    mesh.triangles = indices;
                    var colors = new Color32[positions.Length];
                    for (int i = 0; i < colors.Length; i++) colors[i] = new Color32(255,255,255,255);
                    mesh.colors32 = colors;
                    mesh.RecalculateBounds();
                    visual = new GameObject("Jokes fishing (visual only)");
                    visual.transform.position = position;
                    var scale = (Vector3)type.GetField("_scale", Flags).GetValue(sprite);
                    visual.transform.localScale = Vector3.Scale(sprite.transform.lossyScale, scale);
                    var mf = visual.AddComponent<MeshFilter>();
                    mf.sharedMesh = mesh;
                    var mr = visual.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = original.sharedMaterial;
                    mr.sortingLayerID = original.sortingLayerID;
                    mr.sortingOrder = original.sortingOrder + 1;
                    return new FishingFlightVisual(visual, mesh);
                }
                catch
                {
                    if (visual != null) UnityEngine.Object.Destroy(visual);
                    UnityEngine.Object.Destroy(mesh);
                    throw;
                }
            }
            throw new InvalidOperationException("Enemy has no usable TK2D sprite.");
        }
        public void Dispose()
        {
            if(parts!=null)foreach(var part in parts)part.Dispose();
            if (Object != null) UnityEngine.Object.Destroy(Object);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
        }
    }
}

