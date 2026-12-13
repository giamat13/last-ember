using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// Lightning in a thunderstorm (#193): strikes come from the seed and the clock, so every player sees the same tree
    /// burn and nothing is saved. Only trees near the local player are lit.
    /// </summary>
    public class LightningStrikes : MonoBehaviour
    {
        public WeatherModel Model { get; set; }

        private readonly Dictionary<(long slot, int x, int z), BurningTree> fires = new Dictionary<(long, int, int), BurningTree>();
        private readonly List<(long, int, int)> dead = new List<(long, int, int)>();
        private float nextCheck;
        private Light flash;
        private LineRenderer bolt;
        private float flashLeft, thunderIn = -1f;
        private Vector3 thunderAt;

        private void Update()
        {
            if (flashLeft > 0f && (flashLeft -= Time.deltaTime) <= 0f) { flash.enabled = false; bolt.enabled = false; }
            if (thunderIn >= 0f && (thunderIn -= Time.deltaTime) < 0f)
                AudioSource.PlayClipAtPoint(ProceduralAudio.GetRandom("thunder"), thunderAt, SoundSettings.Effects);

            if ((nextCheck -= Time.deltaTime) > 0f) return;
            nextCheck = 0.5f;
            var s = Weather.Settings;
            var world = WorldStreamer.Instance;
            var ctx = PlayerContext.Local;
            if (s == null || Model == null || world == null || ctx == null) return;

            double now = GameClock.TotalHours;
            double len = Mathf.Max(0.05f, s.strikeSlotHours);

            dead.Clear();
            foreach (var f in fires)
                if (f.Value == null || now > f.Key.slot * len + s.treeBurnHours || now < f.Key.slot * len
                    || !world.TryNearestTree(f.Value.transform.position, 0.5f, out _, out _, out _)) dead.Add(f.Key);
            foreach (var key in dead)
            {
                if (fires[key] != null) Destroy(fires[key].gameObject);
                fires.Remove(key);
            }

            float cell = s.strikeCellMetres;
            Vector3 p = ctx.transform.position;
            int px = Mathf.FloorToInt(p.x / cell), pz = Mathf.FloorToInt(p.z / cell);
            long last = (long)System.Math.Floor(now / len);
            for (long slot = (long)System.Math.Floor((now - s.treeBurnHours) / len) + 1; slot <= last; slot++)
                for (int x = px - 1; x <= px + 1; x++)
                    for (int z = pz - 1; z <= pz + 1; z++)
                    {
                        if (fires.ContainsKey((slot, x, z)) || !Model.StrikeIn(slot, x, z, out float u, out float v)) continue;
                        var at = new Vector3((x + u) * cell, 0f, (z + v) * cell);
                        at.y = world.GroundHeight(at);
                        if (!world.TryNearestTree(at, s.strikeTreeReach, out var tree, out float radius, out float height)) continue;
                        fires[(slot, x, z)] = BurningTree.Spawn(tree, radius, height);
                        if (now - slot * len < 0.05) Strike(tree + Vector3.up * height, p);
                    }
        }

        private void Strike(Vector3 top, Vector3 listener)
        {
            if (flash == null)
            {
                var go = new GameObject("LightningFlash");
                go.transform.SetParent(transform, false);
                go.transform.rotation = Quaternion.Euler(60f, 30f, 0f);
                flash = go.AddComponent<Light>();
                flash.type = LightType.Directional;
                flash.color = new Color(0.75f, 0.8f, 1f);
                flash.intensity = 1.5f;
                bolt = go.AddComponent<LineRenderer>();
                bolt.sharedMaterial = Weather.Settings.flakeMaterial;
                bolt.widthMultiplier = 0.5f;
                bolt.positionCount = 10;
            }
            for (int i = 0; i < 10; i++)
            {
                var jag = i == 9 ? Vector3.zero : new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
                bolt.SetPosition(i, top + Vector3.up * ((9 - i) / 9f * 60f) + jag);
            }
            flash.enabled = bolt.enabled = true;
            flashLeft = 0.2f;
            thunderAt = Vector3.MoveTowards(listener, top, 10f); // heard from its side, not faded away by the distance
            thunderIn = Vector3.Distance(listener, top) / 340f;
        }
    }
}
