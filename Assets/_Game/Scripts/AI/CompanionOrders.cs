using UnityEngine;
using LastEmber.Core;
using LastEmber.Net;
using LastEmber.Player;

namespace LastEmber.AI
{
    /// <summary>Orders to the tamed wolf: the G key and the "wolf" console command (not a cheat).</summary>
    public static class CompanionOrders
    {
        private const float SicRange = 60f;

        public static readonly string[] Words = { "follow", "sit", "calm", "defend", "hunt", "home", "attack", "off", "share", "status", "health", "hunger", "age" };

        /// <summary>Yours; with several, the closest.</summary>
        public static CompanionBrain Mine
        {
            get
            {
                var me = PlayerContext.Local;
                return me == null ? null : CompanionBrain.Closest(c => c.Mine, me.transform.position, float.MaxValue);
            }
        }

        /// <summary>Attack the animal or player under the crosshair; at nothing, call it off.</summary>
        public static void SicLooked(PlayerContext p)
        {
            var wolf = Mine;
            if (wolf == null || p.Camera == null) return;
            if (wolf.ThrowStick(p)) return; // a stick in your hand: you throw it and the wolf fetches it
            var cam = p.Camera.transform;
            var hits = Physics.RaycastAll(cam.position, cam.forward, SicRange, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
            foreach (var hit in hits)
            {
                if (hit.transform.IsChildOf(p.transform)) continue;
                var animal = hit.collider.GetComponentInParent<AnimalBrain>();
                if (animal == wolf) continue;
                var other = hit.collider.GetComponentInParent<CoopAvatar>();
                if (other != null && !other.IsOwner) { SicPlayer(wolf, other); return; }
                wolf.Sic(animal, null);
                return;
            }
            wolf.Sic(null, null);
        }

        private static void SicPlayer(CompanionBrain wolf, CoopAvatar other)
        {
            if (!CoopPermissions.Pvp) GameEvents.Message(Loc.Get("msg.pup.nopvp"), MessageKind.Denied);
            else wolf.Sic(null, other.transform);
        }

        /// <summary>The wolf whose head I am, the closest: only that one can I share or give away.</summary>
        public static CompanionBrain Head =>
            PlayerContext.Local == null ? null : CompanionBrain.Closest(c => c.Decides, PlayerContext.Local.transform.position, float.MaxValue);

        /// <summary>wolf follow | sit | calm | defend | hunt | attack &lt;player&gt; | off | share &lt;player&gt; on|off | status | health|hunger|age set|add &lt;n&gt;</summary>
        public static void Run(string[] parts)
        {
            var wolf = Mine;
            if (wolf == null) { GameEvents.Message(Loc.Get("wolf.none"), MessageKind.Denied); return; }
            string word = parts.Length > 1 ? parts[1].ToLowerInvariant() : "";
            switch (word)
            {
                case "follow": wolf.SetPosition(false); return;
                case "sit": wolf.SetPosition(true); return;
                case "calm": wolf.SetCalm(true); return;
                case "defend": wolf.SetCalm(false); return;
                case "hunt": wolf.SetHunt(); return;
                case "home": wolf.SetHome(); return;
                case "off": wolf.Sic(null, null); return;
                case "status":
                    GameEvents.Message(Loc.Format("wolf.status", Mathf.RoundToInt(wolf.Health01 * 100f), Mathf.RoundToInt(wolf.Fed),
                        Mathf.RoundToInt(wolf.Stamina * 100f), wolf.Running, wolf.Hunting, wolf.Scent,
                        Loc.Get("wolf.modename." + (int)wolf.CurrentMode), wolf.AgeDays));
                    return;
                case "health" when parts.Length == 4:
                case "hunger" when parts.Length == 4:
                case "age" when parts.Length == 4:
                    if (!float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n) ||
                        (parts[2] != "set" && parts[2] != "add")) break;
                    if (wolf.IsProxy) { GameEvents.Message(Loc.Get("wolf.hostonly"), MessageKind.Denied); return; }
                    if (!GameSession.CheatsAllowed()) { GameEvents.Message(Loc.Get("cheat.denied"), MessageKind.Denied); return; }
                    GameManager.Instance?.RecordCheat(string.Join(" ", parts));
                    bool add = parts[2] == "add";
                    // like the player's: hunger here is how full it is
                    if (word == "health") wolf.SetHealth(add ? wolf.Health + n : n);
                    else if (word == "age") wolf.SetAge(add ? wolf.AgeDays + n : n); // in days
                    else wolf.SetFed(add ? wolf.Fed + n : n);
                    return;
                case "share" when parts.Length > 3 && (parts[parts.Length - 1] == "on" || parts[parts.Length - 1] == "off"):
                    var friend = CoopAvatar.Named(string.Join(" ", parts, 2, parts.Length - 3));
                    if (friend == null || friend.IsOwner) break;
                    if (Head == null) GameEvents.Message(Loc.Get("msg.wolf.onlyhead"), MessageKind.Denied);
                    else Head.Share(friend, parts[parts.Length - 1] == "on");
                    return;
                case "attack" when parts.Length > 2:
                    var other = CoopAvatar.Named(string.Join(" ", parts, 2, parts.Length - 2));
                    if (other != null && !other.IsOwner) { SicPlayer(wolf, other); return; }
                    break;
            }
            GameEvents.Message(Loc.Get("wolf.usage"), MessageKind.Denied);
        }
    }
}
