using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// Places an item's model in the first-person fist. The hand anchor sits in the hollow of the curled fingers;
    /// the item is turned and scaled, then moved so the middle of its mesh lies in that hollow (plus the item's
    /// small heldPosition nudge). Centring on the mesh, not the model's origin, is what keeps any item from
    /// floating above the hand, whatever pivot its model was exported with.
    /// </summary>
    public static class HeldItemPose
    {
        public static void Apply(Transform held, ItemDefinition item)
        {
            held.localPosition = Vector3.zero;
            held.localRotation = Quaternion.Euler(item.heldEuler);
            held.localScale = Vector3.one * item.heldScale;
            if (item.grip == HandGrip.Bow) held.localPosition = item.heldPosition; // held at its handle, not at the middle of wood and string
            else if (TryLocalBounds(held, held.parent, out var b)) held.localPosition = item.heldPosition - b.center;
            else held.localPosition = item.heldPosition;
        }

        /// <summary>Bounds of all meshes under root, in space's local coordinates.</summary>
        public static bool TryLocalBounds(Transform root, Transform space, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            var toSpace = space != null ? space.worldToLocalMatrix : Matrix4x4.identity;
            var meshes = new System.Collections.Generic.List<(Mesh mesh, Transform t)>();
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>()) meshes.Add((mf.sharedMesh, mf.transform));
            foreach (var sk in root.GetComponentsInChildren<SkinnedMeshRenderer>()) meshes.Add((sk.sharedMesh, sk.transform));
            foreach (var (mesh, t) in meshes)
            {
                if (mesh == null) continue;
                var mb = mesh.bounds;
                var m = toSpace * t.localToWorldMatrix;
                for (int i = 0; i < 8; i++)
                {
                    var p = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; }
                    else bounds.Encapsulate(p);
                }
            }
            return any;
        }
    }
}
