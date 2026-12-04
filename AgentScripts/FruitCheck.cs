using System.Linq;
using UnityEngine;
using LastEmber.Player;
using LastEmber.World;

// Puts the 8 fruit plants in a row in front of the player (all with fruit) for a screenshot, or finds generated ones.
public static class FruitCheck
{
    public static string Row(float dist)
    {
        var p = PlayerContext.Local;
        var s = Object.FindObjectOfType<WorldStreamer>().Settings;
        var fwd = Vector3.ProjectOnPlane(p.transform.forward, Vector3.up).normalized;
        var right = Vector3.Cross(Vector3.up, fwd);
        var log = "";
        for (int i = 0; i < s.fruitPrefabs.Length; i++)
        {
            bool tree = FruitKinds.IsTree(i);
            float x = tree ? (i - 1.5f) * 7f : (i - 5.5f) * 2.2f;
            var pos = p.transform.position + fwd * (tree ? dist + 9f : dist) + right * x + Vector3.up * 50f;
            if (Physics.Raycast(pos, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            var g = Object.Instantiate(s.fruitPrefabs[i], pos, Quaternion.Euler(0f, i * 47f, 0f));
            var h = g.GetComponent<Harvestable>();
            h.seasons = null; h.onlySummerAutumn = false;
            log += $"{FruitKinds.Keys[i]} {pos} ";
        }
        return log;
    }

    public static string Count()
    {
        var hs = Object.FindObjectsOfType<Harvestable>().Where(h => h.name.StartsWith("PF_Fruit_")).ToList();
        return string.Join(", ", hs.GroupBy(h => h.name.Replace("(Clone)", "")).Select(g => g.Key + "=" + g.Count()));
    }
}
