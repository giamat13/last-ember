using System.Collections.Generic;
using LastEmber.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace LastEmber.Net
{
    /// <summary>
    /// Who may use cheats in a world: its owner (the account that created it, even when someone else runs it)
    /// and the players the owner gave cheats with "op name" ("deop name" takes them back).
    /// A world made without an account belongs to whoever plays it on that computer.
    /// </summary>
    public sealed class CoopPermissions : ISaveParticipant
    {
        private static readonly CoopPermissions instance = new CoopPermissions();

        public static string OwnerUid { get; private set; } = "";

        /// <summary>Players may hurt each other in this world (the host decides every hit).</summary>
        public static bool Pvp { get; private set; }
        /// <summary>Players may not take apart what others built (off: they may).</summary>
        public static bool ProtectBuilds { get; private set; }
        private static readonly HashSet<string> ops = new HashSet<string>();
        /// <summary>Everyone who joined this world, with who is banned.</summary>
        public static List<KnownPlayer> Players { get; private set; } = new List<KnownPlayer>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            SaveService.Register(instance);
            GameSession.CheatsAllowed = Allowed;
            GameSession.BuildsProtected = () => CoopSession.IsGuest ? CoopAvatar.LocalProtect : ProtectBuilds;
            GameSession.MyKey = () => CoopSession.IsGuest ? Unity.Services.Authentication.AuthenticationService.Instance.PlayerId : "";
            GameEvents.OnOpRequested -= Op;
            GameEvents.OnOpRequested += Op;
            GameEvents.OnPvpRequested -= SetPvp;
            GameEvents.OnPvpRequested += SetPvp;
            SceneManager.activeSceneChanged -= Reset;
            SceneManager.activeSceneChanged += Reset;
        }

        // A new world starts with no owner and no ops; a loaded one gets them back in Restore.
        private static void Reset(Scene from, Scene to)
        {
            OwnerUid = "";
            ops.Clear();
            Players = new List<KnownPlayer>();
            Pvp = false;
            ProtectBuilds = false;
        }

        /// <summary>True for the world's owner, given their account (or a world with no owner).</summary>
        public static bool IsOwner(string uid) => string.IsNullOrEmpty(OwnerUid) || uid == OwnerUid;

        /// <summary>May this account (uid, lower-case user name) use cheats here?</summary>
        public static bool MayCheat(string uid, string name) =>
            IsOwner(uid) || (!string.IsNullOrEmpty(name) && ops.Contains(name.ToLowerInvariant()));

        private static bool Allowed()
        {
            if (CoopSession.IsGuest) return CoopAvatar.LocalMayCheat; // the host decides
            return MayCheat(Cloud.SignedIn ? Cloud.Uid : null, Cloud.UserName);
        }

        private static void Op(string name, bool grant)
        {
            if (CoopSession.IsGuest || !IsOwner(Cloud.SignedIn ? Cloud.Uid : null))
            {
                GameEvents.Message(Loc.Get("op.notowner"), MessageKind.Denied);
                return;
            }
            string key = name.ToLowerInvariant();
            if (grant) ops.Add(key); else ops.Remove(key);
            CoopAvatar.RefreshCheats();
            GameEvents.Message(Loc.Format(grant ? "op.done" : "deop.done", name), MessageKind.Event);
        }

        private static void SetPvp(bool on)
        {
            if (CoopSession.IsGuest || !IsOwner(Cloud.SignedIn ? Cloud.Uid : null))
            {
                GameEvents.Message(Loc.Get("pvp.notowner"), MessageKind.Denied);
                return;
            }
            Pvp = on;
            var world = WorldLibrary.ActiveRecord;
            if (world != null) WorldLibrary.SetPvp(world.id, on);
            GameEvents.Message(Loc.Get(on ? "pvp.on" : "pvp.off"), MessageKind.Event);
        }

        public void Capture(SaveData data)
        {
            if (string.IsNullOrEmpty(OwnerUid) && Cloud.SignedIn && !CoopSession.IsGuest) OwnerUid = Cloud.Uid;
            data.ownerUid = OwnerUid;
            data.pvp = Pvp;
            data.protectBuilds = ProtectBuilds;
            data.ops = new List<string>(ops);
            data.players = Players;
        }

        public void Restore(SaveData data)
        {
            OwnerUid = data.ownerUid ?? "";
            var world = WorldLibrary.ActiveRecord;
            Pvp = world != null ? world.pvp : data.pvp; // the menu setting wins on the owner's computer
            ProtectBuilds = world != null ? world.protectBuilds : data.protectBuilds;
            Players = data.players ?? new List<KnownPlayer>();
            ops.Clear();
            if (data.ops != null) foreach (var n in data.ops) ops.Add(n);
        }
    }
}
