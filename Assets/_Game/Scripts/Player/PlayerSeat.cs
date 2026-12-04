using UnityEngine;
using LastEmber.Core;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// Sitting on a seat (#187): eyes drop, you can look around and feed the fire, you cannot walk.
    /// Facing a fire you warm faster and rest drains slower (<see cref="PlayerVitals.Seated"/>). Get up with E on
    /// the seat, Space, or a move key.
    /// </summary>
    public class PlayerSeat : MonoBehaviour
    {
        public bool Seated => ctx != null && ctx.Vitals.Seated;

        private PlayerContext ctx;
        private float satAt;
        // The E press that sat you down must not also count as a move to stand up.
        private const float StandKeyDelaySeconds = 0.4f;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        public void SitOn(Vector3 seatTop)
        {
            if (Seated || ctx.Asleep || ctx.Vitals.IsDead) return;
            ctx.Motor.Teleport(seatTop);
            var fire = HeatSource.FearSourceAt(seatTop);
            if (fire != null)
            {
                Vector3 to = fire.transform.position - seatTop;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
            }
            ctx.Vitals.Seated = true;
            ctx.Look.EyeDrop = ctx.Vitals.Settings.seatedEyeDrop;
            satAt = Time.unscaledTime;
        }

        public void StandUp()
        {
            if (!Seated) return;
            ctx.Vitals.Seated = false;
            ctx.Look.EyeDrop = 0f;
        }

        private void Update()
        {
            if (!Seated) return;
            if (ctx.Asleep || ctx.Vitals.IsDead) { StandUp(); return; }
            if (ctx.InputBlocked || Time.unscaledTime - satAt < StandKeyDelaySeconds) return;
            var c = ctx.Controls;
            if (c.Jump.WasPressedThisFrame() || c.Move.ReadValue<Vector2>().sqrMagnitude > 0.25f) StandUp();
        }
    }
}
