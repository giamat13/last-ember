// Play mode: where do the test agents really stand, compared with the ground under them?
var world = LastEmber.World.WorldStreamer.Instance;
float level = LastEmber.World.RiverWater.Level;
int n = 0, onSurface = 0, floating = 0; float worst = 0f, sum = 0f;
var samples = new System.Text.StringBuilder();
foreach (var agent in UnityEngine.Object.FindObjectsByType<UnityEngine.AI.NavMeshAgent>(UnityEngine.FindObjectsSortMode.None))
{
    if (agent.name != "ProbeAgent") continue;
    var q = agent.transform.position;
    float ground = world.GroundHeight(q);
    float hitY = float.NaN;
    if (UnityEngine.Physics.Raycast(q + UnityEngine.Vector3.up * 3f, UnityEngine.Vector3.down, out var hit, 20f,
            ~UnityEngine.LayerMask.GetMask("Water", "Animal", "Player"), UnityEngine.QueryTriggerInteraction.Ignore)) hitY = hit.point.y;
    float gap = q.y - (float.IsNaN(hitY) ? ground : hitY);
    n++; sum += gap;
    if (level - ground > 0.15f && q.y > level - 0.1f) onSurface++;
    if (gap > 0.2f) floating++;
    worst = UnityEngine.Mathf.Max(worst, gap);
    if (samples.Length < 300) samples.Append($" [y={q.y:0.00} ground={ground:0.00} solid={hitY:0.00} next={agent.nextPosition.y:0.00}]");
}
return $"level={level:0.00} agents={n} onSurface={onSurface} floating={floating} meanGap={(n > 0 ? sum / n : 0f):0.00} worstGap={worst:0.00}" + samples;
