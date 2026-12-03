using System.Reflection;
using UnityEngine;
using LastEmber.Player;
using LastEmber.World;
public static class CarveCheck
{
    /// <summary>Carve a cross into the nearest tree the way the game does, then look at it from the side (degrees).</summary>
    public static string Run(float side)
    {
        var p = PlayerContext.Local;
        Terrain bestT = null; TreeInstance best = default; float bd = 1e9f;
        foreach (var t in Terrain.activeTerrains)
            foreach (var tree in t.terrainData.treeInstances)
            {
                var w = Vector3.Scale(tree.position, t.terrainData.size) + t.transform.position;
                float dist = (w - p.transform.position).sqrMagnitude;
                if (dist < bd) { bd = dist; best = tree; bestT = t; }
            }
        var proto = bestT.terrainData.treePrototypes[best.prototypeIndex].prefab;
        var basePos = Vector3.Scale(best.position, bestT.terrainData.size) + bestT.transform.position;
        float r = proto.GetComponent<CapsuleCollider>().radius * best.widthScale;
        var dir = p.transform.position - basePos; dir.y = 0f; dir.Normalize();
        var point = basePos + dir * r + Vector3.up * 1.5f;
        p.GetComponent<TreeCarvings>().Begin(point, dir, r, proto.GetComponent<BarkProfile>(), basePos, best.rotation, best.widthScale, best.heightScale);
        var panel = Object.FindObjectOfType<LastEmber.UI.CarvingPanel>(true);
        var px = (bool[])typeof(LastEmber.UI.CarvingPanel).GetField("pixels", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(panel);
        CarvingPixels.Stroke(px, 64, new Vector2(8, 8), new Vector2(56, 56), 2.5f);
        CarvingPixels.Stroke(px, 64, new Vector2(8, 56), new Vector2(56, 8), 2.5f);
        panel.Close(true);
        var look = Quaternion.Euler(0f, side, 0f) * dir;
        var cc = p.GetComponent<CharacterController>(); if (cc) cc.enabled = false;
        p.transform.position = basePos + look * 0.9f;
        p.transform.rotation = Quaternion.LookRotation(-look);
        if (cc) cc.enabled = true;
        return $"proto {proto.name} r={r:F2}";
    }
}
