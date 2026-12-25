using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

// Films a trade in play mode: frames into Screenshots/<name>/, fixed 30 fps game time.
// who: "me" = the player with a person, "people" = two persons, seen by the player from the side.
public static class TradeFilm
{
    static StackSave Save(ItemDefinition d, int n) => new StackSave { item = d.id, count = n };

    public static async Task<string> Film(string who, string giveCsv, string takeCsv, string name, int maxFrames, int every)
    {
        var me = PlayerContext.Local; var db = me.Bag.Database;
        foreach (var p in PersonBrain.All.ToArray()) Object.Destroy(p.gameObject);
        var tut = Object.FindFirstObjectByType<LastEmber.UI.TutorialPanel>(); if (tut != null) tut.End();
        // a level, open spot
        Vector3 home = me.transform.position; float best = 1e9f; Vector3 spot = home; Quaternion face = me.transform.rotation;
        for (int i = 0; i < 4000 && best > 0.1f; i++)
        {
            Vector3 q = home + Quaternion.Euler(0, i * 137.5f, 0) * Vector3.forward * (3f + i * 0.012f); float lo = 1e9f, hi = -1e9f; bool ok = true;
            for (int k = 0; k < 9 && ok; k++)
            {
                Vector3 o = q + (k == 8 ? Vector3.zero : Quaternion.Euler(0, k * 45, 0) * Vector3.forward * 1.8f);
                if (!Physics.Raycast(o + Vector3.up * 30f, Vector3.down, out var h, 80f, ~0, QueryTriggerInteraction.Ignore) || !(h.collider is TerrainCollider || h.collider.name.StartsWith("Chunk") || h.collider.name.StartsWith("Terrain"))) { ok = false; break; }
                lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y); if (k == 8) q.y = h.point.y;
            }
            if (!ok || hi - lo > best || q.y < home.y - 1.5f) continue;
            best = hi - lo; spot = q;
        }
        var cc = me.GetComponent<CharacterController>(); cc.enabled = false; me.transform.position = spot + Vector3.up * 0.1f; cc.enabled = true;
        await Task.Delay(200);
        Vector3 fwd = Vector3.ProjectOnPlane(me.transform.forward, Vector3.up).normalized;
        PersonBrain Spawn(Vector3 at) { Tribe.Instance.SpawnDebug(at); var x = PersonBrain.All.Last(); x.Join(me.transform); x.Do(PersonBrain.Act.Order, 1, me.transform); return x; }
        var a = Spawn(me.transform.position + fwd * 2.2f);
        var b = who == "people" ? Spawn(me.transform.position + fwd * 2.2f + me.transform.right * 1.8f) : null;
        await Task.Delay(1200);
        var deal = new PersonBrain.Deal();
        foreach (var id in giveCsv.Split(',').Where(x => x != "" && x != "wolf")) { var p = id.Split(':'); int n = p.Length > 1 ? int.Parse(p[1]) : 1; deal.give.Add(Save(db.Get(p[0]), n)); (b != null ? b.Bag : me.Bag.Inventory).Add(db.Get(p[0]), n, GameClock.TotalHours); }
        foreach (var id in takeCsv.Split(',').Where(x => x != "")) { var p = id.Split(':'); int n = p.Length > 1 ? int.Parse(p[1]) : 1; deal.take.Add(Save(db.Get(p[0]), n)); a.Bag.Add(db.Get(p[0]), n, GameClock.TotalHours); }

        if (giveCsv.Contains("wolf"))
        {
            deal.give.RemoveAll(x => x.item == "wolf"); deal.giveWolf = true;
            Object.FindAnyObjectByType<AnimalSpawner>().TrySpawnDebug("wolf_pup", me.transform.position + me.transform.right * 2.5f, out var ab, out var err);
            var w = (CompanionBrain)ab; const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
            typeof(CompanionBrain).GetField("fedDays", F).SetValue(w, 3); typeof(CompanionBrain).GetField("tamedDay", F).SetValue(w, 1); w.SetAge(20); w.SetFed(100); w.SetMode(CompanionBrain.Mode.FollowDefend);
            await Task.Delay(300);
        }
        string dir = Path.Combine("Screenshots", name);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        string msgs = ""; void Heard(string m, MessageKind k) => msgs += m + " | "; GameEvents.OnMessage += Heard;
        Time.captureFramerate = 30;
        int last = Time.frameCount, n2 = 0, after = 0, shot = 0; bool seen = false;
        var log = new System.Text.StringBuilder();
        try
        {
            if (b != null) typeof(PersonBrain).GetMethod("Swap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(a, new object[] { deal, 0f, WolfMaster.IdOf(b) });
            else { log.Append($"bag {a.Bag.TotalWeight:0.0}/{a.Bag.MaxWeightKg:0.0} " + string.Join(",", deal.take.Select(t => t.item + a.Bag.Count(db.Get(t.item))))); var back = (PersonBrain.Deal)typeof(PersonBrain).GetMethod("Swap", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(a, new object[] { deal, 0f, "" }); log.Append(" back=" + back.message + " "); var ts = Object.FindFirstObjectByType<TradeShow>(); log.Append("show=" + ts + " all=" + PersonBrain.All.Count + " model=" + a.Model + " act=" + (a.Model != null && a.Model.gameObject.activeInHierarchy) + " tb=" + a.GetComponentInChildren<TradeBody>() + " mtb=" + me.GetComponentInChildren<TradeBody>(true) + " brew=" + me.Brewing + " swim=" + me.Motor.IsSwimming + " seat=" + me.Vitals.Seated + " a=" + a.transform.position + " me=" + me.transform.position + " "); PersonBrain.Receive(back); }
            while (n2 < maxFrames && after < 15)
            {
                await Task.Yield();
                if (Time.frameCount == last) continue;
                last = Time.frameCount;
                if (n2 % every == 0) ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"f{shot++:0000}.png"));
                n2++;
                bool on = Object.FindFirstObjectByType<TradeShow>() != null;
                seen |= on;
                float d = Vector3.Distance(me.Camera.transform.position, a.transform.position + Vector3.up); if (n2 > 50 && on && d < 1f) { var from = a.transform.position + Vector3.up * 1.2f; foreach (var h in Physics.OverlapSphere(me.Camera.transform.position, 0.5f)) if (!log.ToString().Contains(h.name)) log.Append(h.name + "/" + h.transform.root.name + "/" + h.isTrigger + " "); }
                if (!on) after++;
            }
        }
        finally { Time.captureFramerate = 0; GameEvents.OnMessage -= Heard; }
        return $"level {best:0.00} near: {log} frames {n2} seen={seen} apart={Vector3.Distance(a.transform.position, b != null ? b.transform.position : me.transform.position):0.00} brewing={me.Brewing} cam={me.Camera.transform.localPosition} msgs={msgs}";
    }
}
