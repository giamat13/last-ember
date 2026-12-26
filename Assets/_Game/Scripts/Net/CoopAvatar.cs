using System;
using LastEmber.AI;
using LastEmber.Core;
using LastEmber.Player;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// One player's body as others see it. The owner moves it to where their first-person player stands
    /// (owner-authority NetworkTransform sends it). The host's avatar also carries the world clock to guests,
    /// and a guest starts next to the host instead of at the world's start point.
    /// </summary>
    public class CoopAvatar : NetworkBehaviour
    {
        [SerializeField] private GameObject body;
        [SerializeField, Min(0.1f)] private float clockSendSeconds = 1f;
        [SerializeField, Min(0.001f)] private float clockToleranceHours = 0.05f;
        [SerializeField] private Vector3 guestStartOffset = new Vector3(1.5f, 0f, 1.5f);
        [Tooltip("The name shows only when looking right at the player this close (no floating markers).")]
        [SerializeField, Min(1f)] private float nameDistance = 12f;
        [SerializeField, Range(0.01f, 0.5f)] private float nameAimRadius = 0.12f; // share of the screen around its centre
        [SerializeField] private float nameHeight = 2.05f;
        [SerializeField] private float sleepLift = 0.15f;
        [SerializeField, Min(8)] private int nameFontSize = 20;

        // Written by the host only (server-write is the default).
        private readonly NetworkVariable<double> hostHours = new NetworkVariable<double>();
        private readonly NetworkVariable<int> hostSeasonShift = new NetworkVariable<int>(); // Christmas winter

        // Written by its own player: the user name others see.
        private readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Written by its own player: how they look (CharacterLook as JSON).
        private readonly NetworkVariable<FixedString4096Bytes> look = new NetworkVariable<FixedString4096Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Written by its own player: crouching, and away (/afk or the pause menu: body hidden, world keeps running).
        private readonly NetworkVariable<bool> crouching = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> covered = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> away = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> burning = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private ParticleSystem flames;
        // Written by its own player: what is in their right hand (item id) and whether it burns.
        private readonly NetworkVariable<FixedString64Bytes> held = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // the worn neck item (moon amulet), hung on the chest of the body the others see
        private readonly NetworkVariable<FixedString64Bytes> neck = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private NeckCharm charm;
        private readonly NetworkVariable<bool> heldLit = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private CharacterHands hands;
        private readonly NetworkVariable<bool> down = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        /// <summary>The other players animals here may go for: alive, not away.</summary>
        public static System.Collections.Generic.IEnumerable<Transform> OthersAlive()
        {
            foreach (var a in all)
                if (a != null && a.IsSpawned && !a.IsOwner && !a.away.Value && !a.down.Value) yield return a.transform;
        }
        private readonly NetworkVariable<bool> sleeping = new NetworkVariable<bool>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private static readonly System.Collections.Generic.List<CoopAvatar> all = new System.Collections.Generic.List<CoopAvatar>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Hook()
        {
            all.Clear();
            GameSession.LocalAway = false;
            GameSession.EveryoneAsleep = () =>
            {
                foreach (var a in all) if (a != null && !a.IsOwner && !a.away.Value && !a.sleeping.Value) return false;
                return true;
            };
        }

        // Written by the host: may this player use cheats (owner or op'ed, checked against their account).
        private readonly NetworkVariable<bool> mayCheat = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> protect = new NetworkVariable<bool>(); // the host's "protect buildings"
        public static bool LocalProtect { get; private set; }

        /// <summary>The host said this computer's player may use cheats.</summary>
        public static bool LocalMayCheat { get; private set; }

        private string provenUid, provenName; // host side: who this player really is

        public string PlayerName => playerName.Value.ToString();
        public bool Crouching => crouching.Value;
        public string HeldId => held.Value.ToString();
        public bool HeldLit => heldLit.Value;
        public string NeckId => neck.Value.ToString();
        public bool Covered => covered.Value;
        public bool Sleeping => sleeping.Value;
        public bool Burning => burning.Value;
        public bool Down => down.Value;
        public string LookJson => look.Value.ToString();
        /// <summary>Everyone's avatar, this computer's own included.</summary>
        public static System.Collections.Generic.IReadOnlyList<CoopAvatar> All => all;
        /// <summary>This player runs the world and nobody else is in it.</summary>
        public static bool AloneAsHost => all.Count == 1 && all[0].IsServer && all[0].IsOwner;
        private GUIStyle nameStyle;

        private float sendTimer;
        private TimeOfDay clock;
        private bool placedGuest;
        private CharacterModel bodyModel;
        /// <summary>The body others see.</summary>
        public CharacterModel Model => body.GetComponent<CharacterModel>();

        public override void OnNetworkSpawn()
        {
            DontDestroyOnLoad(gameObject); // a guest connects in the menu, then loads the world scene
            body.SetActive(!IsOwner);
            all.Add(this);
            if (IsServer) protect.Value = CoopPermissions.ProtectBuilds;
            if (IsOwner)
            {
                playerName.Value = new FixedString64Bytes(CoopModeration.LocalName());
                PlayerAppearance.Changed += SendLook;
                if (PlayerAppearance.Current != null) SendLook(PlayerAppearance.Current);
                protect.OnValueChanged += OnProtect;
                LocalProtect = protect.Value;
                mayCheat.OnValueChanged += OnMayCheat;
                LocalMayCheat = mayCheat.Value;
                if (!IsServer && Cloud.SignedIn) Prove();
                if (IsServer) GameEvents.OnAfkRequested += SetAway;
                GameEvents.OnMenuAway += SetMenuAway;
                GameEvents.OnArmSwung += SendSwing;
                GameEvents.OnCallMade += SendCall;
            }
            else
            {
                look.OnValueChanged += ShowLook;
                ShowLook(default, look.Value);
            }
        }

        public override void OnNetworkDespawn()
        {
            PlayerAppearance.Changed -= SendLook;
            look.OnValueChanged -= ShowLook;
            mayCheat.OnValueChanged -= OnMayCheat;
            protect.OnValueChanged -= OnProtect;
            GameEvents.OnAfkRequested -= SetAway;
            GameEvents.OnMenuAway -= SetMenuAway;
            GameEvents.OnArmSwung -= SendSwing;
            GameEvents.OnCallMade -= SendCall;
            all.Remove(this);
            if (IsOwner) { LocalMayCheat = false; GameSession.LocalAway = false; }
        }

        private void SendSwing(bool thrust, float seconds) => SwingRpc(thrust, seconds);

        [Rpc(SendTo.NotOwner)]
        private void SwingRpc(bool thrust, float seconds)
        {
            if (hands == null || !body.activeInHierarchy) return;
            hands.Swing(thrust, seconds);
            GameEvents.OtherSwung(GetInstanceID(), thrust, seconds);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Swing, transform.position);
        }

        // A shout or whistle (#97): the host lets it through (not too often) and the others hear it from this body.
        private const float MinSecondsBetweenCalls = 1.5f; // host guard against a flood, below the caller's own cooldown
        private float lastCallTime = -10f;

        private void SendCall(int kind) => CallRpc(kind);

        [Rpc(SendTo.Server)]
        private void CallRpc(int kind)
        {
            if (kind != PlayerCall.Shout && kind != PlayerCall.Whistle) return; // a guest's number is not trusted
            if (Time.time - lastCallTime < MinSecondsBetweenCalls) return;
            lastCallTime = Time.time;
            if (kind == PlayerCall.Whistle && !IsOwner && Tribe.Instance != null) Tribe.Instance.Whistled(transform); // the host's own: Tribe hears it itself
            HeardRpc(kind);
        }

        [Rpc(SendTo.NotOwner)]
        private void HeardRpc(int kind)
        {
            if (away.Value || down.Value) return;
            GameEvents.CallHeard(transform.position + Vector3.up * 1.6f, kind);
        }

        private bool afk, inMenu;

        private void SetMenuAway(bool on)
        {
            inMenu = on;
            ApplyAway();
        }

        private void ApplyAway() => GameSession.LocalAway = away.Value = afk || inMenu;

        private void SetAway(bool on)
        {
            afk = on;
            ApplyAway();
            GameEvents.Message(Loc.Get(on ? "afk.on" : "afk.off"), MessageKind.Event);
        }

        private void OnMayCheat(bool _, bool now) => LocalMayCheat = now;
        private void OnProtect(bool _, bool now) => LocalProtect = now;

        // A guest proves their account with a token the host checks with the cloud (a name alone could be faked).
        private async void Prove()
        {
            try { ProveRpc(await Cloud.Token()); }
            catch (CloudException e) { Debug.LogWarning("Could not prove the account: " + e.Message); }
        }

        [Rpc(SendTo.Server)]
        private void ProveRpc(string token) => Check(token);

        private async void Check(string token)
        {
            try
            {
                string uid = await Cloud.UidOfToken(token);
                if (string.IsNullOrEmpty(uid)) return;
                var user = Cloud.SignedIn ? await Cloud.Get("users/" + uid) : null;
                provenUid = uid;
                provenName = Cloud.Str(user, "name");
                if (IsSpawned) mayCheat.Value = CoopPermissions.MayCheat(provenUid, provenName);
                if (uid == CoopPermissions.OwnerUid && CoopModeration.ClientIds.TryGetValue(OwnerClientId, out var id))
                    WorldPlayers.Remember(CoopPermissions.Players, id, PlayerName).owner = true;
            }
            catch (CloudException e) { Debug.LogWarning("Could not check a player's account: " + e.Message); }
        }

        /// <summary>The connected player with this name (any case), this computer's own included; null if none.</summary>
        public static CoopAvatar Named(string name) =>
            all.Find(a => a != null && a.IsSpawned && string.Equals(a.PlayerName, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Everyone connected, for command completion.</summary>
        public static System.Collections.Generic.IEnumerable<string> Names()
        {
            foreach (var a in all) if (a != null && a.IsSpawned && a.PlayerName.Length > 0) yield return a.PlayerName;
        }

        /// <summary>Host: does another connected player already go by this name?</summary>
        public static bool NameTaken(string name, ulong except) => all.Exists(a =>
            a != null && a.IsSpawned && a.OwnerClientId != except && string.Equals(a.PlayerName, name, StringComparison.OrdinalIgnoreCase));

        /// <summary>Asks the host to run a command line on that player's computer.</summary>
        public static void RunOn(CoopAvatar target, string line)
        {
            var mine = all.Find(a => a != null && a.IsSpawned && a.IsOwner);
            var text = new FixedString512Bytes();
            text.CopyFromTruncated(line);
            if (mine != null) mine.RunForRpc(target.OwnerClientId, text);
        }

        [Rpc(SendTo.Server)]
        private void RunForRpc(ulong target, FixedString512Bytes line, RpcParams rpc = default)
        {
            // the host checked itself before sending; a guest must be op'ed here
            if (rpc.Receive.SenderClientId != OwnerClientId || !(IsOwnedByServer || mayCheat.Value)) return;
            var to = Of(target);
            if (to != null) to.RunRpc(PlayerName, line);
        }

        [Rpc(SendTo.Owner)]
        private void RunRpc(FixedString64Bytes who, FixedString512Bytes line) =>
            GameEvents.CommandFromPlayer(who.ToString(), line.ToString());

        /// <summary>Host: this client's body, or null.</summary>
        public static CoopAvatar Of(ulong client) => all.Find(a => a != null && a.OwnerClientId == client);

        public bool MayModerate => mayCheat.Value;

        /// <summary>Host: after op/deop, tells every guest whether they may cheat now.</summary>
        public static void RefreshCheats()
        {
            foreach (var a in FindObjectsByType<CoopAvatar>(FindObjectsSortMode.None))
                if (a.IsSpawned && a.IsServer && !a.IsOwner && a.provenUid != null)
                    a.mayCheat.Value = CoopPermissions.MayCheat(a.provenUid, a.provenName);
        }

        private void SendLook(CharacterLook mine) => look.Value = new FixedString4096Bytes(JsonUtility.ToJson(mine));

        private void ShowLook(FixedString4096Bytes _, FixedString4096Bytes now)
        {
            string json = now.ToString();
            var model = body.GetComponent<CharacterModel>();
            if (model != null) model.Apply(string.IsNullOrEmpty(json) ? new CharacterLook() : JsonUtility.FromJson<CharacterLook>(json));
        }

        private void OnGUI()
        {
            if (!IsSpawned || IsOwner || away.Value || Camera.main == null) return;
            var me = PlayerContext.Local;
            if (me != null && (me.InputBlocked || (me.View != null && me.View.Filming))) return; // not over an open window or the trade film
            var cam = Camera.main;
            Vector3 head = transform.position + Vector3.up * nameHeight;
            Vector3 view = cam.WorldToViewportPoint(head);
            if (view.z <= 0f || view.z > nameDistance) return;
            if (Mathf.Abs(view.x - 0.5f) > nameAimRadius || Mathf.Abs(view.y - 0.5f) > nameAimRadius * 2f) return;
            nameStyle ??= new GUIStyle(GUI.skin.label) { fontSize = nameFontSize, alignment = TextAnchor.MiddleCenter };
            var point = cam.WorldToScreenPoint(head);
            GUI.Label(new Rect(point.x - 150f, Screen.height - point.y - 20f, 300f, 30f), PlayerName, nameStyle);
        }

        private void LateUpdate()
        {
            var local = PlayerContext.Local;
            if (!IsSpawned || local == null) return;

            if (IsOwner)
            {
                var p = local.transform;
                transform.SetPositionAndRotation(p.position, Quaternion.Euler(0f, p.eulerAngles.y, 0f));
                if (crouching.Value != local.Motor.IsCrouching) crouching.Value = local.Motor.IsCrouching;
                if (covered.Value != local.Vitals.IsCoveredWithHide) covered.Value = local.Vitals.IsCoveredWithHide;
                if (sleeping.Value != local.Asleep) sleeping.Value = local.Asleep;
                bool onFire = local.Vitals.IsOnFire && !local.Vitals.IsDead;
                if (burning.Value != onFire) burning.Value = onFire;
                if (down.Value != local.Vitals.IsDead) down.Value = local.Vitals.IsDead;
                var stack = local.Equipment.HeldStack;
                var id = new FixedString64Bytes(stack != null ? stack.item.id : "");
                if (!held.Value.Equals(id)) held.Value = id;
                bool lit = stack != null && stack.lit && !stack.item.smoulders;
                if (heldLit.Value != lit) heldLit.Value = lit;
                var neckId = new FixedString64Bytes(local.Vitals.WornNeck ?? "");
                if (!neck.Value.Equals(neckId)) neck.Value = neckId;
            }
            else
            {
                if (body.activeSelf == away.Value)
                {
                    body.SetActive(!away.Value);
                    foreach (var c in GetComponents<Collider>()) c.enabled = !away.Value; // nobody bumps into an away host
                }
                if (bodyModel == null) bodyModel = body.GetComponent<CharacterModel>();
                if (bodyModel != null) { bodyModel.Crouching = crouching.Value; bodyModel.Covered = covered.Value; }
                if (burning.Value && flames == null && local.Motor.Settings != null && local.Motor.Settings.burnFlameMaterial != null)
                    flames = PlayerBurning.BodyFlames(body.transform, local.Motor.Settings);
                if (flames != null && burning.Value != flames.isEmitting)
                {
                    if (burning.Value) flames.Play(); else flames.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (hands == null) hands = body.AddComponent<CharacterHands>();
                bool empty = sleeping.Value || down.Value || held.Value.IsEmpty;
                if (charm == null) charm = body.AddComponent<NeckCharm>();
                charm.Show(neck.Value.IsEmpty || local.Bag.Database == null ? null : local.Bag.Database.Get(neck.Value.ToString()));
                hands.Hold(empty || local.Bag.Database == null ? null : local.Bag.Database.Get(held.Value.ToString()), heldLit.Value);
                // asleep: lying on the back instead of standing on the bed
                body.transform.localRotation = sleeping.Value ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                body.transform.localPosition = sleeping.Value ? new Vector3(0f, sleepLift, 0f) : Vector3.zero;
            }

            if (!IsOwnedByServer) return;
            if (IsServer) SendClock();
            else FollowHost(local);
        }

        private void SendClock()
        {
            sendTimer += Time.unscaledDeltaTime;
            if (sendTimer < clockSendSeconds) return;
            sendTimer = 0f;
            hostHours.Value = GameClock.TotalHours;
            hostSeasonShift.Value = GameClock.SeasonShiftDays;
        }

        // This is the host's avatar, seen by a guest.
        private void FollowHost(PlayerContext local)
        {
            if (!placedGuest && GameManager.Instance != null && GameManager.Instance.WorldReady)
            {
                placedGuest = true;
                local.Motor.Teleport(transform.position + guestStartOffset);
            }

            GameClock.SeasonShiftDays = hostSeasonShift.Value;
            double hours = hostHours.Value;
            if (hours <= 0.0 || Math.Abs(GameClock.TotalHours - hours) <= clockToleranceHours) return;
            if (clock == null) clock = FindFirstObjectByType<TimeOfDay>();
            if (clock != null) clock.SetTime(hours);
        }
    }
}
