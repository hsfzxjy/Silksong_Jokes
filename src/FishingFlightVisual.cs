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
        internal float Width { get { return mesh.bounds.size.x * Mathf.Abs(Object.transform.localScale.x); } }
        internal float Bottom { get { return Mathf.Min(mesh.bounds.min.y*Object.transform.localScale.y,mesh.bounds.max.y*Object.transform.localScale.y); } }
        internal float Height { get { return mesh.bounds.size.y * Mathf.Abs(Object.transform.localScale.y); } }

        FishingFlightVisual(GameObject obj, Mesh mesh) { Object = obj; this.mesh = mesh; }
        static T Field<T>(object instance, string name)
        {
            var f = instance.GetType().GetField(name, Flags);
            if (f == null) throw new MissingFieldException(instance.GetType().FullName, name);
            return (T)f.GetValue(instance);
        }

        internal static FishingFlightVisual Create(GameObject prefab, Vector3 position)
        {
            var type = Type.GetType("tk2dBaseSprite, TeamCherry.TK2D", true);
            var property = type.GetProperty("CurrentSprite", Flags);
            foreach (var sprite in prefab.GetComponentsInChildren(type, true))
            {
                if (sprite == null || (sprite.gameObject != prefab && !sprite.gameObject.activeSelf)) continue;
                var original = sprite.GetComponent<MeshRenderer>();
                if (original == null || original.sharedMaterial == null || !original.enabled) continue;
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
            if (Object != null) UnityEngine.Object.Destroy(Object);
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
        }
    }
}

