// Play mode: puts the player 12 m from the nearest hare and runs straight after it at sprint speed.
// Writes one line per second to %TEMP%/le_chase.txt until the hare is within spear reach or 30 s pass.
var player = LastEmber.Player.PlayerContext.Local.transform;
LastEmber.AI.HareBrain hare = null;
foreach (var h in UnityEngine.Object.FindObjectsByType<LastEmber.AI.HareBrain>(UnityEngine.FindObjectsSortMode.None))
    if (!h.IsDead && (hare == null || UnityEngine.Vector3.Distance(h.transform.position, player.position) < UnityEngine.Vector3.Distance(hare.transform.position, player.position)))
        hare = h;
if (hare == null) return "no hare in the world yet";
var body = player.GetComponent<UnityEngine.CharacterController>();
var start = hare.transform.position + new UnityEngine.Vector3(12f, 0f, 0f);
UnityEngine.RaycastHit ground;
if (UnityEngine.Physics.Raycast(start + UnityEngine.Vector3.up * 50f, UnityEngine.Vector3.down, out ground, 100f, ~0, UnityEngine.QueryTriggerInteraction.Ignore))
    start = ground.point;
body.enabled = false; player.position = start + UnityEngine.Vector3.up * 0.2f; body.enabled = true;
// A zero-damage hit startles it, so the chase starts with the hare already running.
hare.TakeHit(new LastEmber.AI.HitInfo { Damage = 0f, Source = player.gameObject, Point = hare.transform.position });

var log = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "le_chase.txt");
System.IO.File.WriteAllText(log, "");
float time = 0f, next = 0f; int frame = -1;
UnityEditor.EditorApplication.CallbackFunction step = null;
step = () =>
{
    if (!UnityEditor.EditorApplication.isPlaying || hare == null) { UnityEditor.EditorApplication.update -= step; return; }
    if (UnityEngine.Time.frameCount == frame) return;
    frame = UnityEngine.Time.frameCount;
    float dt = UnityEngine.Time.deltaTime;
    time += dt;
    var to = hare.transform.position - player.position; to.y = 0f;
    body.Move((to.normalized * 6.2f + UnityEngine.Vector3.down * 8f) * dt);
    bool caught = to.magnitude < 2.4f;
    if (time >= next || caught)
    {
        next += 1f;
        System.IO.File.AppendAllText(log, "t=" + time.ToString("0.0") + " distance=" + to.magnitude.ToString("0.0")
            + " hare=" + hare.CurrentSpeed.ToString("0.0") + " tired=" + hare.IsTired + " fleeing=" + hare.IsFleeing + "\n");
    }
    if (caught || time > 30f)
    {
        System.IO.File.AppendAllText(log, caught ? "CAUGHT\n" : "NOT CAUGHT\n");
        UnityEditor.EditorApplication.update -= step;
    }
};
UnityEditor.EditorApplication.update += step;
return "chase started";
