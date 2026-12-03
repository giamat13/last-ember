using UnityEngine;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Building
{
    /// <summary>Stones laid on the ground in a shape the player drew; one stone per square of the drawing.</summary>
    public class StoneShape : MonoBehaviour
    {
        public string Packed { get; private set; }
        public int Size { get; private set; }
        public int Count { get; private set; }

        /// <summary>Builds the stones around this object's position, centred on the drawing. Null if the drawing is unreadable.</summary>
        public static StoneShape Create(string packed, int size, ItemDefinition stone, ProgressSettings s, bool solid)
        {
            var cells = CarvingPixels.Unpack(packed, size);
            var source = stone != null && stone.worldPrefab != null ? stone.worldPrefab.GetComponentInChildren<MeshFilter>() : null;
            if (cells == null || source == null) return null;
            var mats = source.GetComponent<MeshRenderer>().sharedMaterials;
            var scale = source.transform.lossyScale * s.shapeStoneScale;

            var go = new GameObject("StoneShape");
            var shape = go.AddComponent<StoneShape>();
            shape.Packed = packed; shape.Size = size;
            var rng = new System.Random(packed.GetHashCode());
            float half = (size - 1) * 0.5f;
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    if (!cells[y * size + x]) continue;
                    var t = new GameObject("Stone").transform;
                    t.SetParent(go.transform, false);
                    t.localPosition = new Vector3((x - half) * s.shapeSpacing, 0f, (y - half) * s.shapeSpacing);
                    t.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                    t.localScale = scale * (0.85f + 0.3f * (float)rng.NextDouble());
                    t.gameObject.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
                    t.gameObject.AddComponent<MeshRenderer>().sharedMaterials = mats;
                    if (solid) t.gameObject.AddComponent<SphereCollider>(); // sizes itself to the stone mesh
                    shape.Count++;
                }
            return shape;
        }

        /// <summary>Sets each stone on the ground under it (call once it is in place, before it has colliders in the way).</summary>
        public void Settle()
        {
            int mask = ~LayerMask.GetMask("Player", "FirstPerson", "Animal");
            foreach (Transform t in transform)
            {
                var c = t.GetComponent<Collider>();
                if (c != null) c.enabled = false;
            }
            foreach (Transform t in transform)
                if (Physics.Raycast(t.position + Vector3.up * 1.5f, Vector3.down, out var hit, 3f, mask, QueryTriggerInteraction.Ignore))
                    t.position = hit.point;
            foreach (Transform t in transform)
            {
                var c = t.GetComponent<Collider>();
                if (c != null) c.enabled = true;
            }
        }
    }
}
