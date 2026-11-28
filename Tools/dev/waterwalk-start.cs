// Play mode: put test agents on NavMesh points over shallow water and send each a short walk.
var world = LastEmber.World.WorldStreamer.Instance;
float level = LastEmber.World.RiverWater.Level;
var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
var points = new System.Collections.Generic.List<UnityEngine.Vector3>();
for (int t = 0; t < tri.indices.Length; t += 3)
{
    var a = tri.vertices[tri.indices[t]]; var b = tri.vertices[tri.indices[t + 1]]; var c = tri.vertices[tri.indices[t + 2]];
    for (int i = 0; i <= 4; i++)
        for (int j = 0; i + j <= 4; j++)
        {
            var p = a + (b - a) * (i / 4f) + (c - a) * (j / 4f);
            if (world.TerrainAt(p) == null) continue;
            if (level - world.GroundHeight(p) > 0.15f && p.y > level - 0.1f) points.Add(p);
        }
}
int step = UnityEngine.Mathf.Max(1, points.Count / 60), made = 0;
for (int i = 0; i < points.Count && made < 60; i += step)
{
    var go = new UnityEngine.GameObject("ProbeAgent");
    go.transform.position = points[i];
    var agent = go.AddComponent<UnityEngine.AI.NavMeshAgent>();
    agent.obstacleAvoidanceType = UnityEngine.AI.ObstacleAvoidanceType.NoObstacleAvoidance;
    agent.speed = 0.3f;
    if (!agent.Warp(points[i])) continue;
    agent.SetDestination(points[(i + step) % points.Count]);
    made++;
}
return "points over water on the mesh surface=" + points.Count + " agents=" + made;
