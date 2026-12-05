using System;
using LastEmber.Core;
using LastEmber.Player;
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

        // Written by the host only (server-write is the default).
        private readonly NetworkVariable<double> hostHours = new NetworkVariable<double>();

        private float sendTimer;
        private TimeOfDay clock;
        private bool placedGuest;

        public override void OnNetworkSpawn()
        {
            DontDestroyOnLoad(gameObject); // a guest connects in the menu, then loads the world scene
            body.SetActive(!IsOwner);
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
