// Play mode: walks the player's body straight into the nearest tree and reports how close it got.
var ctx = LastEmber.Player.PlayerContext.Local;
var sp = ctx.transform.position;
var best = UnityEngine.Vector3.zero; float bd = 1e18f;
foreach (var t in UnityEngine.Terrain.activeTerrains)
{
    var td = t.terrainData;
    foreach (var tree in td.treeInstances)
    {
        var p = UnityEngine.Vector3.Scale(tree.position, td.size) + t.transform.position;
        float d = (p - sp).sqrMagnitude;
        if (d < bd) { bd = d; best = p; }
    }
}
var cc = ctx.GetComponent<UnityEngine.CharacterController>();
var start = best + new UnityEngine.Vector3(-3f, 0f, 0f);
start.y = LastEmber.World.WorldStreamer.Instance.GroundHeight(start) + 0.2f;
cc.enabled = false; ctx.transform.position = start; cc.enabled = true;
UnityEngine.Physics.SyncTransforms();
float closest = 99f;
for (int i = 0; i < 80; i++)
{
    cc.Move(new UnityEngine.Vector3(0.08f, -0.05f, 0f));
    var d = ctx.transform.position - best; d.y = 0f;
    if (d.magnitude < closest) closest = d.magnitude;
}
return "closest to trunk centre=" + closest.ToString("0.00") + " m (below " + cc.radius.ToString("0.00") + " m means walking through)";
