using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Walkable area for animals, built only around the player in an endless world. It is rebuilt in the background
    /// when the player has moved far enough or new ground has appeared; unchanged tiles are reused.
    /// </summary>
    public class LocalNavMesh : MonoBehaviour
    {
        [Tooltip("Side of the square around the player that animals can walk in (m).")]
        [SerializeField] private float size = 240f;
        [SerializeField] private float height = 400f;
        [Tooltip("The area moves in steps of this many metres.")]
        [SerializeField] private float step = 32f;
        [SerializeField] private float voxelSize = 0.3f;
        [SerializeField] private int tileSize = 128;
        [SerializeField] private LayerMask layers = ~0;
        [SerializeField] private int agentTypeId;
        [Tooltip("Water shallower than this (m) is still walkable.")]
        [SerializeField] private float wadeDepth = 0.3f;

        private const int NotWalkableArea = 1;

        private NavMeshData data;
        private NavMeshDataInstance instance;
        private readonly List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        private readonly List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
        private AsyncOperation building;
        private Vector3 lastCenter = new Vector3(float.MaxValue, 0f, 0f);
        private bool dirty = true;

        public bool IsBuilding => building != null && !building.isDone;
        public float Size => size;

        private void OnEnable()
        {
            data = new NavMeshData(agentTypeId);
            instance = NavMesh.AddNavMeshData(data);
            GameEvents.OnWorldAreaChanged += MarkDirty;
        }

        private void OnDisable()
        {
            GameEvents.OnWorldAreaChanged -= MarkDirty;
            instance.Remove();
            if (data != null) Destroy(data);
        }

        private void MarkDirty() => dirty = true;

        private void Update()
        {
            if (IsBuilding) return;
            Vector3 p = PlayerContext.Local != null ? PlayerContext.Local.transform.position
                : Camera.main != null ? Camera.main.transform.position : transform.position;
            var center = new Vector3(Mathf.Round(p.x / step) * step, 0f, Mathf.Round(p.z / step) * step);
            if (!dirty && center == lastCenter) return;
            dirty = false;
            lastCenter = center;

            var bounds = new Bounds(center + Vector3.up * (height * 0.5f - 50f), new Vector3(size, height, size));
            markups.Clear();
            var streamer = WorldStreamer.Instance;
            if (streamer != null)
                foreach (var root in streamer.NavMeshIgnoreRoots)
                    if (root != null && root.gameObject.activeInHierarchy)
                        markups.Add(new NavMeshBuildMarkup { root = root, overrideIgnore = true, ignoreFromBuild = true, applyToChildren = true });

            NavMeshBuilder.CollectSources(bounds, layers, NavMeshCollectGeometry.PhysicsColliders, 0, markups, sources);
            if (RiverWater.HasWater)
            {
                // Animals wade at the edge but don't walk on river beds and lake floors.
                float top = RiverWater.Level - wadeDepth, bottom = top - 60f;
                sources.Add(new NavMeshBuildSource
                {
                    shape = NavMeshBuildSourceShape.ModifierBox,
                    transform = Matrix4x4.Translate(new Vector3(center.x, (top + bottom) * 0.5f, center.z)),
                    size = new Vector3(size, top - bottom, size),
                    area = NotWalkableArea,
                });
            }
            var s = NavMesh.GetSettingsByID(agentTypeId);
            s.overrideVoxelSize = true; s.voxelSize = voxelSize;
            s.overrideTileSize = true; s.tileSize = tileSize;
            // Without this, animals stand on the simplified mesh, which floats over shallow water and dips.
            s.buildHeightMesh = true;
            building = NavMeshBuilder.UpdateNavMeshDataAsync(data, s, sources, bounds);
        }
    }
}
