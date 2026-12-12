using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>Drawings the player carved into tree bark, so they can find their way back. One per side of a tree.</summary>
    public class TreeCarvings : MonoBehaviour, ISaveParticipant
    {
        private readonly List<CarvingSave> data = new List<CarvingSave>();
        private readonly List<GameObject> marks = new List<GameObject>();

        private ProgressSettings Settings => GetComponent<PlayerInventory>().Database.Progress;

        private void OnEnable() => SaveService.Register(this);
        private void OnDisable() => SaveService.Unregister(this);
        private void OnDestroy() => ClearMarks();

        /// <summary>Opens the drawing screen; the drawing goes on the bark at the point, facing out along normal.</summary>
        /// <param name="bark">The tree's bark shape, or null to bend the patch around a round trunk.</param>
        public void Begin(Vector3 position, Vector3 normal, float trunkRadius, BarkProfile bark, Vector3 treeBase,
            float rotation, float widthScale, float heightScale)
        {
            var s = Settings;
            int size = s.carvingPixels;
            float width = Mathf.Min(s.carvingSize, trunkRadius * s.carvingMaxArc * Mathf.Deg2Rad);
            var save = new CarvingSave { position = position, normal = normal, size = size, width = width, radius = trunkRadius };
            if (bark != null && bark.Rows > 0)
            {
                save.columns = save.rows = s.carvingGrid;
                save.patch.AddRange(bark.Wrap(treeBase, rotation, widthScale, heightScale, position, width, s.carvingOutset, save.columns, save.rows));
            }
            GameEvents.CarvingRequested(size, pixels =>
            {
                if (!CarvingPixels.Any(pixels)) return;
                save.pixels = CarvingPixels.Pack(pixels);
                Place(save);
                PlayerAudio.Play(PlayerAudio.Sfx.Craft);
            });
        }

        private void Place(CarvingSave s)
        {
            var settings = Settings;
            var pixels = CarvingPixels.Unpack(s.pixels, s.size);
            if (settings.carvingPrefab == null || pixels == null || s.normal == Vector3.zero) return;
            for (int i = data.Count - 1; i >= 0; i--)
                if ((data[i].position - s.position).sqrMagnitude < settings.carvingSameSpot * settings.carvingSameSpot &&
                    Vector3.Dot(data[i].normal, s.normal) > 0.7f)
                {
                    Remove(marks[i]);
                    marks.RemoveAt(i); data.RemoveAt(i);
                }
            if (s.patch != null && s.columns > 0 && s.rows > 0 && s.patch.Count == (s.columns + 1) * (s.rows + 1))
            {
                var onBark = Instantiate(settings.carvingPrefab, Vector3.zero, Quaternion.identity);
                onBark.GetComponent<MeshFilter>().sharedMesh = CarvingPixels.Patch(s.patch.ToArray(), s.columns, s.rows);
                Finish(onBark, pixels, s);
                return;
            }
            // No bark shape known: bend the patch around a round trunk.
            float width = s.width > 0f ? s.width : settings.carvingSize;
            float bend = s.radius > 0f ? s.radius + settings.carvingOutset : 1000f;
            var axis = s.position - s.normal * (s.radius > 0f ? s.radius : bend - settings.carvingOutset);
            var go = Instantiate(settings.carvingPrefab, axis, Quaternion.LookRotation(s.normal));
            go.GetComponent<MeshFilter>().sharedMesh = CarvingPixels.BarkPatch(width, bend);
            Finish(go, pixels, s);
        }

        private void Finish(GameObject go, bool[] pixels, CarvingSave s)
        {
            var tex = CarvingPixels.ToTexture(pixels, s.size, Settings.carvingColor, Color.clear);
            go.GetComponent<Renderer>().material.SetTexture("_BaseMap", tex);
            marks.Add(go);
            data.Add(s);
        }

        /// <summary>Drawings on a trunk that is no longer there.</summary>
        public void RemoveAround(Vector3 trunkBase, float radius)
        {
            for (int i = data.Count - 1; i >= 0; i--)
            {
                var d = data[i].position - trunkBase;
                if (d.x * d.x + d.z * d.z > radius * radius) continue;
                Remove(marks[i]);
                marks.RemoveAt(i); data.RemoveAt(i);
            }
        }

        private static void Remove(GameObject mark)
        {
            if (mark == null) return;
            var r = mark.GetComponent<Renderer>();
            Destroy(r.material.GetTexture("_BaseMap"));
            Destroy(r.material);
            Destroy(mark.GetComponent<MeshFilter>().sharedMesh);
            Destroy(mark);
        }

        private void ClearMarks()
        {
            foreach (var m in marks) Remove(m);
            marks.Clear();
        }

        public void Capture(SaveData save) => save.carvings.AddRange(data);

        public void Restore(SaveData save)
        {
            ClearMarks();
            data.Clear();
            // carved into the old land's trees; after the land changed they would float
            var world = WorldStreamer.Instance;
            if (world != null && world.GroundChangedOnLoad) return;
            foreach (var s in save.carvings) Place(s);
        }
    }
}
