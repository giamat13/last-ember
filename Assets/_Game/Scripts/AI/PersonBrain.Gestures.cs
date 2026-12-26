using LastEmber.Core;
using LastEmber.Player;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// How they say things without a window: an arm raised to your whistle, a shout and a pointed arm at a predator,
    /// a quiet point at game while you creep, a wave when you come home. Each computer works it out for itself, so guests see it too.
    /// </summary>
    public partial class PersonBrain
    {
        private const float LookAroundSeconds = 0.5f;
        private float nextGestureLook, answerAt, nextWarning, nextPointing;
        private bool youWereAway;
        private static float nextWarningMessage;

        private Vector3 Mouth => transform.position + Vector3.up;

        private void Heard(Vector3 at, int kind)
        {
            if (kind == PlayerCall.Whistle) Whistled(at);
        }

        private void Called(int kind)
        {
            if (kind == PlayerCall.Whistle && PlayerContext.Local != null) Whistled(PlayerContext.Local.transform.position);
        }

        private void Whistled(Vector3 at)
        {
            if (!Data.joined || IsDead || Flat(at - transform.position) > S.whistleAnswerRange) return;
            answerAt = Time.time + UnityEngine.Random.Range(S.answerSeconds.x, S.answerSeconds.y);
        }

        private void Gestures()
        {
            var me = PlayerContext.Local;
            if (me == null || IsDead || Lying || !Data.joined && !Data.visitor) return;
            if (answerAt > 0f && Time.time >= answerAt)
            {
                answerAt = 0f;
                PlayerAudio.PlayNamedAt(PlayerCall.ClipName(PlayerCall.Shout), Mouth, 0.5f, S.whistleAnswerRange);
                Raise(2f, false);
            }
            if (Time.time < nextGestureLook) return;
            nextGestureLook = Time.time + LookAroundSeconds;
            float yours = Flat(me.transform.position - transform.position);

            if (Data.order == PersonOrder.Live || Data.visitor)
            {
                if (yours > S.welcomeAwayRange) youWereAway = true;
                else if (youWereAway && yours < S.welcomeRange) { youWereAway = false; PointAt(me.transform.position, 0f); Raise(3f, true); return; }
            }

            // the careful look out further, keen senses further still
            float warns = S.warnRange * (1f + S.perceptionWarnBonus * Skills.Perception01) * (Data.brave ? 1f : S.carefulWarnRange) * (OnWatch() ? S.watchWarnBonus : 1f);
            foreach (var a in AnimalBrain.All)
            {
                if (a == null || !a.isActiveAndEnabled || a.IsDead || a.IsTrapped || a is CompanionBrain) continue;
                float near = Flat(a.transform.position - transform.position);
                if (a.Definition.predator)
                {
                    if (near > warns || Time.time < nextWarning) continue;
                    nextWarning = Time.time + S.warnSeconds;
                    PlayerAudio.PlayNamedAt(PlayerCall.ClipName(PlayerCall.Shout), Mouth, 0.8f, warns * 2f);
                    PointAt(a.transform.position, 3f);
                    if (yours < warns * 2f && Time.time >= nextWarningMessage)
                    {
                        nextWarningMessage = Time.time + S.warnSeconds;
                        GameEvents.Message(Loc.Format("msg.person.warns", Data.name));
                    }
                    return;
                }
                if (near > S.seesPrey || yours > S.helpRadius || Time.time < nextPointing || !me.Motor.IsCrouching) continue;
                nextPointing = Time.time + S.pointSeconds;
                PointAt(a.transform.position, 3f);
                return;
            }
        }

        private void PointAt(Vector3 at, float seconds)
        {
            Vector3 to = at - transform.position;
            to.y = 0f;
            // standing still, they turn to it; a guest's copy is turned by the host
            if (!IsProxy && to.sqrMagnitude > 0.1f && agent.velocity.sqrMagnitude < 0.01f) transform.rotation = Quaternion.LookRotation(to);
            if (seconds > 0f) hands.Aim(at + Vector3.up, seconds, false);
        }

        private void Raise(float seconds, bool wave) =>
            hands.Aim(transform.position + Vector3.up * 4f + transform.forward * 0.8f + transform.right * 0.8f, seconds, wave);
    }
}
