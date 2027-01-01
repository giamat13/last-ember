using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Player;
using LastEmber.World;

// #195 in play mode: stand at a river, a lake and a bog, read the label, drink and fill a cup.
public static class WaterCheck
{
    public static async Task<string> Run()
    {
        var ctx = PlayerContext.Local;
        var ws = WorldStreamer.Instance;
        RiverWater.FreezeOverride = false;
        foreach (var cc in Object.FindObjectsByType<LastEmber.UI.CharacterCreator>(FindObjectsSortMode.None)) cc.gameObject.SetActive(false);
        var log = new StringBuilder();
        string msg = null;
        GameEvents.OnMessage += (m, k) => msg = m;
        var start = ctx.transform.position;
        foreach (var want in new[] { "river", "lake", "bog" })
        {
            Vector3 water = default, stand = default; bool found = false;
            for (float r = 8; r < 6000 && !found; r += 8)
                for (int a = 0; a < 48 && !found; a++)
                {
                    float ang = a * Mathf.PI / 24f;
                    var p = new Vector3(start.x + Mathf.Cos(ang) * r, RiverWater.Level, start.z + Mathf.Sin(ang) * r);
                    if (ws.Noise.Height(p.x, p.z) > RiverWater.Level - 0.15f) continue;
                    string kind = RiverWater.IsBogAt(p) ? "bog" : RiverWater.IsLakeAt(p) ? "lake" : "river";
                    if (kind != want) continue;
                    for (int b = 0; b < 16 && !found; b++)
                    {
                        var dir = new Vector3(Mathf.Cos(b * Mathf.PI / 8f), 0, Mathf.Sin(b * Mathf.PI / 8f));
                        for (float d = 0.5f; d < 12f; d += 0.25f)
                        {
                            var q = p + dir * d;
                            float h = ws.Noise.Height(q.x, q.z);
                            if (h < RiverWater.Level + 0.02f) continue;
                            water = q - dir * 0.9f; stand = new Vector3(q.x, h + 0.3f, q.z); found = h < RiverWater.Level + 0.8f;
                            break;
                        }
                    }
                }
            if (!found) { log.Append(want + ": not found\n"); continue; }
            ctx.Motor.Teleport(stand);
            await Task.Delay(9000);
            var look = water - ctx.transform.position; look.y = 0;
            ctx.transform.rotation = Quaternion.LookRotation(look);
            RiverWater rw = null;
            for (float pitch = 20; pitch <= 85 && rw == null; pitch += 5)
            {
                ctx.Look.Pitch = pitch;
                await Task.Delay(300);
                rw = ctx.Interactor.Current as RiverWater;
            }
            if (rw == null) { log.Append($"{want}: water not targeted at {stand}\n"); continue; }
            var vit = ctx.Vitals.Model;
            vit.Thirst = 20f; vit.PoisonHoursLeft = 0f;
            msg = null;
            string label = rw.GetDisplayName(ctx);
            ScreenCapture.CaptureScreenshot($"Screenshots/Water/check_{want}.png");
            await Task.Delay(500);
            rw.Interact(ctx);
            string said = msg;
            float thirst = vit.Thirst;
            int sick = 0; float hours = 0f;
            for (int i = 0; i < 400; i++)
            {
                vit.PoisonHoursLeft = 0f; vit.Health = 100f;
                ctx.Vitals.DrinkWater((WaterSource)System.Enum.Parse(typeof(WaterSource), want, true));
                if (vit.PoisonHoursLeft > 0f) { sick++; hours = vit.PoisonHoursLeft; }
            }
            vit.PoisonHoursLeft = 0f;
            var inv = ctx.Bag.Inventory;
            int slot = ctx.Equipment.SelectedSlot;
            inv.PutInSlot(slot, new LastEmber.Crafting.ItemStack(ctx.Bag.Database.items.First(x => x.isCup), 1, GameClock.TotalHours));
            rw.Interact(ctx);
            var c = inv[slot].cup;
            log.Append($"{want}: label '{label}' msg '{said}' thirst 20->{thirst:F0} sick {sick}/400 for {hours:F1}h; cup filled {c.filled} source {c.source}\n");
            inv.PutInSlot(slot, null);
        }
        RiverWater.FreezeOverride = null;
        return log.ToString();
    }
}
