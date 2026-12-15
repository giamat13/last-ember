using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Calls to find the others (#97): H shouts, Shift+H whistles, from where you stand. Another player's call is heard in
    /// 3D from where it was made: fainter with distance, muffled behind a hill, out of earshot past its range (a sharp
    /// ear hears further). A heard call shows a brief arrow towards it, a direction only, never a distance or a name.
    /// Online the call goes through the host (CoopAvatar); no network object is made for it.
    /// </summary>
    public class PlayerCall : MonoBehaviour
    {
        public const int Shout = 0, Whistle = 1;

        [Tooltip("Metres a shout and a whistle carry.")]
        [SerializeField] private float shoutRange = 250f;
        [SerializeField] private float whistleRange = 380f;
        [Tooltip("Hear calls this much further at full Perception (0.3 = +30%).")]
        [SerializeField] private float perceptionBonus = 0.3f;
        [Tooltip("Real seconds before you can call again.")]
        [SerializeField] private float cooldownSeconds = 2.5f;
        [SerializeField] private float volume = 1f;
        [Tooltip("Loudness of a call with a hill or a rock between you and it.")]
        [SerializeField] private float blockedVolume = 0.35f;
        [Tooltip("Height (m) of the mouth above the feet.")]
        [SerializeField] private float mouthHeight = 1.6f;

        private PlayerContext ctx;
        private float nextCall;
        private int groundMask;

        public static string ClipName(int kind) => kind == Whistle ? "whistle" : "shout";

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            groundMask = ~LayerMask.GetMask("Animal", "Player", "FirstPerson", "Water");
        }

        private void OnEnable() => GameEvents.OnCallHeard += Heard;
        private void OnDisable() => GameEvents.OnCallHeard -= Heard;

        private void Update()
        {
            if (ctx == null || ctx != PlayerContext.Local || ctx.InputBlocked || ctx.Vitals.IsDead) return;
            if (!ctx.Controls.Call.WasPressedThisFrame() || Time.time < nextCall) return;
            nextCall = Time.time + cooldownSeconds;
            Make(ctx.Controls.Sprint.IsPressed() ? Whistle : Shout);
        }

        /// <summary>Calls out from here: heard here at once, and sent to the others.</summary>
        public void Make(int kind)
        {
            PlayerAudio.PlayNamedAt(ClipName(kind), transform.position + Vector3.up * mouthHeight, volume, Range(kind));
            GameEvents.CallMade(kind);
        }

        public float Range(int kind) => kind == Whistle ? whistleRange : shoutRange;

        /// <summary>How far this player hears a call: further with a sharp ear.</summary>
        public float HearingRange(int kind) =>
            Range(kind) * (1f + (ctx != null && ctx.Skills != null ? ctx.Skills.Model.Perception01 : 0f) * perceptionBonus);

        private void Heard(Vector3 at, int kind)
        {
            if (ctx == null || ctx != PlayerContext.Local || ctx.Vitals.IsDead) return;
            float range = HearingRange(kind);
            Vector3 ear = transform.position + Vector3.up * mouthHeight;
            if ((at - ear).sqrMagnitude > range * range) return;
            bool blocked = Physics.Linecast(ear, at, groundMask, QueryTriggerInteraction.Ignore);
            PlayerAudio.PlayNamedAt(ClipName(kind), at, volume * (blocked ? blockedVolume : 1f), range);
            GameEvents.CallDirection(at);
        }
    }
}
