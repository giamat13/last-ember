using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>Reuses stick and stone objects so walking around creates no garbage.</summary>
    public sealed class LooseItemPool
    {
        private readonly Dictionary<GroundObjectKind, Stack<GameObject>> free = new Dictionary<GroundObjectKind, Stack<GameObject>>();
        private readonly WorldGenSettings settings;
        private readonly Transform store;

        public LooseItemPool(WorldGenSettings settings, Transform owner)
        {
            this.settings = settings;
            store = new GameObject("LooseItemPool").transform;
            store.SetParent(owner, false);
        }

        public GameObject Get(GroundObject o, Transform parent)
        {
            var rot = Quaternion.Euler(o.tiltX, o.yaw, o.tiltZ);
            GameObject go = null;
            if (free.TryGetValue(o.kind, out var stack))
                while (go == null && stack.Count > 0) go = stack.Pop();
            if (go == null)
            {
                var prefab = o.kind == GroundObjectKind.Stick ? settings.stickPrefab
                    : o.kind == GroundObjectKind.Flint ? settings.flintPrefab : o.kind == GroundObjectKind.Obsidian ? settings.obsidianPrefab
                    : o.kind == GroundObjectKind.Shell ? settings.shellPrefab : settings.stonePrefab;
                if (prefab == null) return null;
                go = Object.Instantiate(prefab, o.position, rot, parent);
                // Aimable but never in the way: the player walks over them and they do not block building.
                foreach (var col in go.GetComponentsInChildren<Collider>()) col.isTrigger = true;
            }
            else
            {
                go.transform.SetParent(parent, false);
                go.transform.SetPositionAndRotation(o.position, rot);
                go.SetActive(true);
            }
            go.transform.localScale = Vector3.one * o.scale;
            return go;
        }

        public void Release(GroundObjectKind kind, GameObject go)
        {
            go.SetActive(false);
            go.transform.SetParent(store, false);
            if (!free.TryGetValue(kind, out var stack)) free[kind] = stack = new Stack<GameObject>();
            stack.Push(go);
        }
    }
}
