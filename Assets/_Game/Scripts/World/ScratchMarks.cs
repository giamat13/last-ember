using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>The marks a sharp tool leaves on stone and wood. The oldest is reused when there are too many.</summary>
    public class ScratchMarks : MonoBehaviour, ISaveParticipant
    {
        private readonly List<Transform> marks = new List<Transform>();
        private readonly List<ScratchSave> data = new List<ScratchSave>();
        private int next;

        private void OnEnable() => SaveService.Register(this);
        private void OnDisable() => SaveService.Unregister(this);

        private void OnDestroy()
        {
            foreach (var m in marks) if (m != null) Destroy(m.gameObject);
        }

        public void Add(Vector3 position, Vector3 normal) =>
            Place(new ScratchSave { position = position, normal = normal, roll = Random.Range(0f, 360f) });

        private void Place(ScratchSave s)
        {
            var settings = GetComponent<PlayerInventory>().Database.Progress;
            if (settings.scratchPrefab == null || settings.maxScratches <= 0 || s.normal == Vector3.zero) return;
            // A quad faces -Z, so look into the surface.
            var rotation = Quaternion.LookRotation(-s.normal) * Quaternion.Euler(0f, 0f, s.roll);
            var position = s.position + s.normal * 0.008f;
            if (marks.Count < settings.maxScratches)
            {
                marks.Add(Instantiate(settings.scratchPrefab, position, rotation).transform);
                data.Add(s);
                return;
            }
            marks[next].SetPositionAndRotation(position, rotation);
            data[next] = s;
            next = (next + 1) % marks.Count;
        }

        public void Capture(SaveData save)
        {
            // Oldest first, so the oldest stays the first to go after loading.
            for (int i = 0; i < data.Count; i++) save.scratches.Add(data[(next + i) % data.Count]);
        }

        public void Restore(SaveData save)
        {
            OnDestroy();
            marks.Clear(); data.Clear(); next = 0;
            // marks were cut into the old land's rocks and trees; after the land changed they would float
            var world = WorldStreamer.Instance;
            if (world != null && world.GroundChangedOnLoad) return;
            foreach (var s in save.scratches) Place(s);
        }
    }
}
