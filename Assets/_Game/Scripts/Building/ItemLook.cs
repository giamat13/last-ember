using UnityEngine;
using LastEmber.Crafting;

namespace LastEmber.Building
{
    /// <summary>An item's look only (its meshes, no colliders or scripts), for showing it on a rack or in a basket.</summary>
    public static class ItemLook
    {
        public static GameObject Create(ItemDefinition item, Transform parent)
        {
            var view = new GameObject(item.id);
            view.transform.SetParent(parent, false);
            if (item.worldPrefab == null) return view;
            var root = item.worldPrefab.transform;
            foreach (var mf in item.worldPrefab.GetComponentsInChildren<MeshFilter>())
            {
                var part = new GameObject(mf.name, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(view.transform, false);
                part.transform.localPosition = root.InverseTransformPoint(mf.transform.position);
                part.transform.localRotation = Quaternion.Inverse(root.rotation) * mf.transform.rotation;
                part.transform.localScale = mf.transform.lossyScale;
                part.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = mf.GetComponent<MeshRenderer>().sharedMaterials;
            }
            return view;
        }

        /// <summary>World bounds of the look's renderers (false when it has none).</summary>
        public static bool TryBounds(GameObject view, out Bounds bounds)
        {
            bounds = default;
            var renderers = view.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return false;
            bounds = renderers[0].bounds;
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            return true;
        }
    }
}
