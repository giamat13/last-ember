using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Online: what one player builds or takes apart shows up for everyone. A guest tells the host,
    /// the host builds it too and passes it on to the other guests.
    /// </summary>
    public static class CoopBuild
    {
        private const string BuiltChannel = "build";
        private const string RemovedChannel = "unbuild";
        private const string FireChannel = "fire";
        private const string DropChannel = "drop";
        private const string WorldChannel = "wchange";
        private const string BagChannel = "bag";
        private const string TakeChannel = "take";

        [System.Serializable]
        private class Taken { public string id; public int left; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            GameEvents.OnStructureBuilt -= SendBuilt;
            GameEvents.OnStructureBuilt += SendBuilt;
            GameEvents.OnStructureRemoved -= SendRemoved;
            GameEvents.OnStructureRemoved += SendRemoved;
            CoopNet.Listen(BuiltChannel, OnBuilt);
            CoopNet.Listen(RemovedChannel, OnRemoved);
            GameEvents.OnStructureChanged -= SendFire;
            GameEvents.OnStructureChanged += SendFire;
            CoopNet.Listen(FireChannel, OnFire);
            GameEvents.OnItemDropped -= SendDrop;
            GameEvents.OnItemDropped += SendDrop;
            GameEvents.OnItemTaken -= SendTaken;
            GameEvents.OnItemTaken += SendTaken;
            CoopNet.Listen(DropChannel, OnDrop);
            GameEvents.OnWorldChanged -= SendWorld;
            GameEvents.OnWorldChanged += SendWorld;
            CoopNet.Listen(WorldChannel, OnWorld);
            GameEvents.OnBagChanged -= SendBag;
            GameEvents.OnBagChanged += SendBag;
            CoopNet.Listen(BagChannel, OnBag);
            CoopNet.Listen(TakeChannel, OnTaken);
        }

        private static void Share(string channel, string text, ulong except = ulong.MaxValue)
        {
            if (CoopNet.IsHost) CoopNet.SendToGuests(channel, text, except);
            else if (CoopNet.IsGuest) CoopNet.SendToHost(channel, text);
        }

        private static void SendBuilt(StructureSave s) => Share(BuiltChannel, JsonUtility.ToJson(s));

        private static void SendRemoved(string recipe, Vector3 at) =>
            Share(RemovedChannel, JsonUtility.ToJson(new StructureSave { recipe = recipe, position = at }));

        private static void OnBuilt(ulong from, string text)
        {
            var s = Parse(text);
            if (s == null) return;
            // the host says who built it, not the guest
            if (CoopNet.IsHost && CoopModeration.ClientIds.TryGetValue(from, out var by)) { s.by = by; text = JsonUtility.ToJson(s); }
            GameEvents.RemoteStructureBuilt(s);
            if (CoopNet.IsHost) CoopNet.SendToGuests(BuiltChannel, text, from);
        }

        private static void OnRemoved(ulong from, string text)
        {
            var s = Parse(text);
            if (s == null) return;
            PlacedStructures.RemoveAt(s.recipe, s.position);
            if (CoopNet.IsHost) CoopNet.SendToGuests(RemovedChannel, text, from);
        }

        private static void SendFire(StructureSave s) => Share(FireChannel, JsonUtility.ToJson(s));

        private static void OnFire(ulong from, string text)
        {
            var s = Parse(text);
            if (s == null || !float.IsFinite(s.fuelMinutes) || !float.IsFinite(s.emberMinutesLeft)) return;
            var me = PlayerContext.Local;
            if (me != null) PlacedStructures.ApplyState(s, me.Bag.Database);
            if (CoopNet.IsHost) CoopNet.SendToGuests(FireChannel, text, from);
        }

        private static void SendDrop(DroppedItemSave s) => Share(DropChannel, JsonUtility.ToJson(s));

        private static void SendTaken(string id, int left)
        {
            if (!string.IsNullOrEmpty(id)) Share(TakeChannel, JsonUtility.ToJson(new Taken { id = id, left = left }));
        }

        private static void OnDrop(ulong from, string text)
        {
            DroppedItemSave s;
            try { s = JsonUtility.FromJson<DroppedItemSave>(text); } catch (System.ArgumentException) { return; }
            var me = PlayerContext.Local;
            if (s == null || s.stack == null || string.IsNullOrEmpty(s.id) || me == null
                || !float.IsFinite(s.position.x) || !float.IsFinite(s.position.y) || !float.IsFinite(s.position.z)) return;
            var stack = s.stack.ToStack(me.Bag.Database);
            if (stack == null || stack.count <= 0) return;
            WorldItem.Quiet = true;
            try
            {
                var w = WorldItem.Spawn(stack, s.position, s.rotation);
                if (w != null) w.netId = s.id;
            }
            finally { WorldItem.Quiet = false; }
            if (CoopNet.IsHost) CoopNet.SendToGuests(DropChannel, text, from);
        }

        private static void SendBag(BagSave s) => Share(BagChannel, JsonUtility.ToJson(s));

        private static void OnBag(ulong from, string text)
        {
            BagSave s;
            try { s = JsonUtility.FromJson<BagSave>(text); } catch (System.ArgumentException) { return; }
            var me = PlayerContext.Local;
            if (s == null || string.IsNullOrEmpty(s.id) || s.stacks == null || me == null || !float.IsFinite(s.position.x)
                || !float.IsFinite(s.position.y) || !float.IsFinite(s.position.z)) return;
            DroppedBag.ApplyRemote(s, me.Bag.Database);
            if (CoopNet.IsHost) CoopNet.SendToGuests(BagChannel, text, from);
        }

        private static void SendWorld(WorldChange c) => Share(WorldChannel, JsonUtility.ToJson(c));

        private static void OnWorld(ulong from, string text)
        {
            WorldChange c;
            try { c = JsonUtility.FromJson<WorldChange>(text); } catch (System.ArgumentException) { return; }
            if (c == null || string.IsNullOrEmpty(c.kind) || !float.IsFinite(c.position.x) || !float.IsFinite(c.position.y)
                || !float.IsFinite(c.position.z)) return;
            GameEvents.RemoteWorldChanged(c);
            if (CoopNet.IsHost) CoopNet.SendToGuests(WorldChannel, text, from);
        }

        private static void OnTaken(ulong from, string text)
        {
            Taken t;
            try { t = JsonUtility.FromJson<Taken>(text); } catch (System.ArgumentException) { return; }
            if (t == null) return;
            WorldItem.ApplyTaken(t.id, Mathf.Max(0, t.left));
            if (CoopNet.IsHost) CoopNet.SendToGuests(TakeChannel, text, from);
        }

        // Anything from the network is checked before it is trusted.
        private static StructureSave Parse(string text)
        {
            try
            {
                var s = JsonUtility.FromJson<StructureSave>(text);
                return s != null && !string.IsNullOrEmpty(s.recipe) && float.IsFinite(s.position.x) && float.IsFinite(s.position.y)
                       && float.IsFinite(s.position.z) ? s : null;
            }
            catch (System.ArgumentException) { return null; }
        }
    }
}
