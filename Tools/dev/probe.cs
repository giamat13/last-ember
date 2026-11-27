var sb = new System.Text.StringBuilder();
var w = LastEmber.World.WorldStreamer.Instance;
sb.AppendLine("playing=" + UnityEditor.EditorApplication.isPlaying + " frame=" + UnityEngine.Time.frameCount + " t=" + UnityEngine.Time.time.ToString("F1"));
if (w != null)
{
    sb.AppendLine("seed=" + LastEmber.Core.GameSession.Seed + " spawn=" + w.SpawnPoint + " visibleChunks=" + w.VisibleChunkCount);
}
sb.AppendLine("activeTerrains=" + UnityEngine.Terrain.activeTerrains.Length);
var ctx = LastEmber.Player.PlayerContext.Local;
if (ctx != null)
{
    var p = ctx.transform.position;
    sb.AppendLine("player=" + p + " ground=" + (w != null ? w.GroundHeight(p).ToString("F2") : "?") + " health=" + ctx.Vitals.Model.Health.ToString("F0"));
}
var tri = UnityEngine.AI.NavMesh.CalculateTriangulation();
sb.AppendLine("navVerts=" + tri.vertices.Length + " navTris=" + (tri.indices.Length / 3));
var sp = UnityEngine.Object.FindFirstObjectByType<LastEmber.AI.AnimalSpawner>();
if (sp != null) sb.AppendLine("hares=" + sp.Hares.Count + " wolves=" + sp.Wolves.Count);
var qm = LastEmber.Core.QualityManager.Instance;
if (qm != null) sb.AppendLine("quality=" + qm.Level + " view=" + qm.ViewDistance + " fps=" + qm.AverageFps.ToString("F1"));
sb.AppendLine("pickups=" + UnityEngine.Object.FindObjectsByType<LastEmber.World.WorldItem>(UnityEngine.FindObjectsSortMode.None).Length
    + " harvestables=" + UnityEngine.Object.FindObjectsByType<LastEmber.World.Harvestable>(UnityEngine.FindObjectsSortMode.None).Length
    + " water=" + UnityEngine.Object.FindObjectsByType<LastEmber.World.RiverWater>(UnityEngine.FindObjectsSortMode.None).Length);
int trees = 0; foreach (var t in UnityEngine.Terrain.activeTerrains) trees += t.terrainData.treeInstanceCount;
sb.AppendLine("trees=" + trees);
return sb.ToString();
