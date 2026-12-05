using System;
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
        [SerializeField, Min(8)] private int nameFontSize = 20;

        // Written by the host only (server-write is the default).
        private readonly NetworkVariable<double> hostHours = new NetworkVariable<double>();

        // Written by its own player: the user name others see.
        private readonly NetworkVariable<FixedString64Bytes> playerName = new NetworkVariable<FixedString64Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        // Written by its own player: how they look (CharacterLook as JSON).
        private readonly NetworkVariable<FixedString512Bytes> look = new NetworkVariable<FixedString512Bytes>(
            default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        public string PlayerName => playerName.Value.ToString();
        private GUIStyle nameStyle;

        private float sendTimer;
        private TimeOfDay clock;
        private bool placedGuest;

        public override void OnNetworkSpawn()
        {
            DontDestroyOnLoad(gameObject); // a guest connects in the menu, then loads the world scene
            body.SetActive(!IsOwner);
            if (IsOwner)
            {
                playerName.Value = new FixedString64Bytes(string.IsNullOrEmpty(Cloud.UserName) ? Loc.Get("coop.noname") : Cloud.UserName);
                PlayerAppearance.Changed += SendLook;
                if (PlayerAppearance.Current != null) SendLook(PlayerAppearance.Current);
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
        }

        private void SendLook(CharacterLook mine) => look.Value = new FixedString512Bytes(JsonUtility.ToJson(mine));

        private void ShowLook(FixedString512Bytes _, FixedString512Bytes now)
        {
            string json = now.ToString();
            var model = body.GetComponent<CharacterModel>();
            if (model != null) model.Apply(string.IsNullOrEmpty(json) ? new CharacterLook() : JsonUtility.FromJson<CharacterLook>(json));
        }

        private void OnGUI()
        {
            if (!IsSpawned || IsOwner || Camera.main == null) return;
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
        }

        // This is the host's avatar, seen by a guest.
        private void FollowHost(PlayerContext local)
        {
            if (!placedGuest && GameManager.Instance != null && GameManager.Instance.WorldReady)
            {
                placedGuest = true;
                local.Motor.Teleport(transform.position + guestStartOffset);
            }

            double hours = hostHours.Value;
            if (hours <= 0.0 || Math.Abs(GameClock.TotalHours - hours) <= clockToleranceHours) return;
            if (clock == null) clock = FindFirstObjectByType<TimeOfDay>();
            if (clock != null) clock.SetTime(hours);
        }
    }
}
