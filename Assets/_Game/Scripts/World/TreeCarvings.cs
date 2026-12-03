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
        public void Begin(Vector3 position, Vector3 normal)
        {
            int size = Settings.carvingPixels;
            GameEvents.CarvingRequested(size, pixels =>
            {
                if (!CarvingPixels.Any(pixels)) return;
                Place(new CarvingSave { position = position, normal = normal, size = size, pixels = CarvingPixels.Pack(pixels) });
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
            // A quad faces -Z, so look into the bark.
            var go = Instantiate(settings.carvingPrefab, s.position + s.normal * 0.01f, Quaternion.LookRotation(-s.normal));
            go.transform.localScale = Vector3.one * settings.carvingSize;
            var tex = CarvingPixels.ToTexture(pixels, s.size, settings.carvingColor, Color.clear);
            go.GetComponent<Renderer>().material.SetTexture("_BaseMap", tex);
            marks.Add(go);
            data.Add(s);
        }

        private static void Remove(GameObject mark)
        {
            if (mark == null) return;
            var r = mark.GetComponent<Renderer>();
            Destroy(r.material.GetTexture("_BaseMap"));
            Destroy(r.material);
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
