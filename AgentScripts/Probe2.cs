using UnityEngine;
public static class Probe2
{
    public static string Run()
    {
        var s = "";
        var p = LastEmber.Player.PlayerContext.Local.transform.position;
        foreach (var n in Object.FindObjectsByType<LastEmber.World.NettlePatch>(FindObjectsSortMode.None))
        {
            if ((n.transform.position - p).magnitude > 8f) continue;
            foreach (var r in n.GetComponentsInChildren<Renderer>())
                s += $"{r.name} rot={r.transform.rotation.eulerAngles} b={r.bounds.size} en={r.enabled}\n";
        }
        return s;
    }
}
