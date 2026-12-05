using LastEmber.Building;
using LastEmber.Core;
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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            GameEvents.OnStructureBuilt -= SendBuilt;
            GameEvents.OnStructureBuilt += SendBuilt;
            GameEvents.OnStructureRemoved -= SendRemoved;
            GameEvents.OnStructureRemoved += SendRemoved;
            CoopNet.Listen(BuiltChannel, OnBuilt);
            CoopNet.Listen(RemovedChannel, OnRemoved);
            GameEvents.OnFireChanged -= SendFire;
            GameEvents.OnFireChanged += SendFire;
            CoopNet.Listen(FireChannel, OnFire);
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
            Campfire.ApplyRemote(s);
            if (CoopNet.IsHost) CoopNet.SendToGuests(FireChannel, text, from);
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
