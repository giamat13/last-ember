using LastEmber.Net;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// The one a tame wolf obeys, whoever that is: the player who runs the world (empty id, as in old saves),
    /// another player (their player id) or a person of the tribe ("person:" + id). Used where the wolf really lives: on the host.
    /// </summary>
    public sealed class WolfMaster
    {
        public const string Runner = "";
        private const string PersonPrefix = "person:";
        private const float SwimDepth = 1f; // feet this deep: another player or a person is swimming

        private readonly PlayerContext me;
        private readonly CoopAvatar other;
        private readonly PersonBrain person;

        private WolfMaster(PlayerContext me, CoopAvatar other, PersonBrain person) { this.me = me; this.other = other; this.person = person; }

        public bool Here => me != null || other != null || person != null;
        public PersonBrain Person => person;
        public Transform transform => me != null ? me.transform : other != null ? other.transform : person.transform;
        public bool Dead => me != null ? me.Vitals.IsDead : other != null ? other.Down : person.IsDead;
        public bool Asleep => me != null ? me.Sleep != null && me.Sleep.Asleep : other != null ? other.Sleeping : person.Lying;
        public bool Swims => me != null ? me.Motor.IsSwimming : RiverWater.HasWater && transform.position.y < RiverWater.Level - SwimDepth;
        // shortcut: a guest's skills stay on their computer, so their wolf reads them as a beginner. Send them along if guests notice.
        public float Perception01 => me != null ? me.Skills.Model.Perception01 : person != null ? person.Skills.Perception01 : 0f;
        public float ExtraYieldChance => me != null ? me.Skills.Model.ExtraYieldChance : person != null ? person.Skills.ExtraYieldChance : 0f;

        public static string IdOf(PersonBrain p) => PersonPrefix + p.Data.id;
        public static bool IsPerson(string id) => id != null && id.StartsWith(PersonPrefix);

        /// <summary>Host: the id of this player or person; null when it is not known who that is.</summary>
        public static string IdOf(Transform who)
        {
            if (who == null) return null;
            if (who.TryGetComponent<PersonBrain>(out var p)) return IdOf(p);
            if (!who.TryGetComponent<CoopAvatar>(out var a) || a.IsOwner) return Runner;
            return CoopModeration.ClientIds.TryGetValue(a.OwnerClientId, out var id) ? id : null;
        }

        /// <summary>Host: the one with this id, or null while they are not here (offline, or put away far from you).</summary>
        public static WolfMaster Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return PlayerContext.Local != null ? new WolfMaster(PlayerContext.Local, null, null) : null;
            if (IsPerson(id))
            {
                var p = PersonBrain.All.Find(x => !x.IsProxy && IdOf(x) == id);
                return p != null ? new WolfMaster(null, null, p) : null;
            }
            var avatar = CoopAvatar.Of(ClientOf(id));
            return avatar != null && avatar.IsSpawned ? new WolfMaster(null, avatar, null) : null;
        }

        /// <summary>Host: the connected computer of this player; ulong.MaxValue = none (a person, or not connected).</summary>
        public static ulong ClientOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return CoopNet.HostId;
            foreach (var pair in CoopModeration.ClientIds) if (pair.Value == id && pair.Key != CoopNet.HostId) return pair.Key;
            return ulong.MaxValue;
        }

        /// <summary>Host: what the one with this id is called; empty when nobody knows.</summary>
        public static string NameOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return CoopModeration.LocalName() ?? "";
            if (IsPerson(id))
            {
                var p = PersonBrain.All.Find(x => IdOf(x) == id);
                return p != null ? p.Data.name : "";
            }
            var known = CoopPermissions.Players.Find(x => x.id == id);
            return known != null ? known.name ?? "" : "";
        }
    }
}
