using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>
    /// Plays the Blender clips of a rigged animal (#35): Idle, Walk, Run, Eat, Attack (predators) and Death,
    /// chosen from what the brain is doing. Clip speed follows the real ground speed so feet don't slide.
    /// </summary>
    public class AnimalAnimator : MonoBehaviour
    {
        [SerializeField] private Animation anim;
        [Tooltip("The Blender clips. An Animation component does not keep clips added by code, so they are listed here and added when it wakes.")]
        [SerializeField] private AnimationClip[] clips;
        [Tooltip("Metres the animal covers in one Walk clip loop.")]
        [SerializeField] private float walkStrideMeters = 1.1f;
        [Tooltip("Metres the animal covers in one Run clip loop.")]
        [SerializeField] private float runStrideMeters = 2.4f;
        [Tooltip("Lying on its side after death: the collider is lowered to this height (centre).")]
        [SerializeField] private float deadColliderHeight = 0.2f;
        [SerializeField] private float fadeSeconds = 0.2f;

        private AnimalBrain brain;
        private CapsuleCollider body;
        private Vector3 colliderRest;
        private float enabledAt, lastAttack;
        private bool deadShown;
        private string playing;

        private void Awake()
        {
            brain = GetComponent<AnimalBrain>();
            body = GetComponent<CapsuleCollider>();
            if (body != null) colliderRest = body.center;
            foreach (var clip in clips ?? System.Array.Empty<AnimationClip>())
            {
                string clipName = clip.name.Substring(clip.name.LastIndexOf('|') + 1);
                if (anim[clipName] == null) anim.AddClip(clip, clipName);
            }
            foreach (AnimationState s in anim)
                s.wrapMode = s.name == "Death" ? WrapMode.ClampForever : s.name == "Attack" ? WrapMode.Once : WrapMode.Loop;
        }

        private void OnEnable()
        {
            enabledAt = Time.time;
            deadShown = false;
            lastAttack = brain != null ? brain.LastAttackAt : 0f;
            if (body != null) body.center = colliderRest;
            Play("Idle", 0f);
        }

        private void Update()
        {
            if (brain == null) return;
            if (brain.IsDead)
            {
                if (deadShown) return;
                deadShown = true;
                Play("Death", fadeSeconds);
                // a carcass loaded from a save (or seen late) is already lying down
                if (Time.time - enabledAt < 0.5f && anim["Death"] != null) anim["Death"].normalizedTime = 1f;
                if (body != null) body.center = new Vector3(colliderRest.x, deadColliderHeight, colliderRest.z);
                return;
            }
            if (brain.IsAsleep) return;

            if (brain.LastAttackAt > lastAttack && anim["Attack"] != null)
            {
                lastAttack = brain.LastAttackAt;
                Play("Attack", 0.08f, true);
            }
            if (playing == "Attack" && anim.IsPlaying("Attack") && anim["Attack"].normalizedTime < 0.95f) return;

            float speed = brain.IsProxy ? brain.ProxySpeed : brain.CurrentSpeed;
            var def = brain.Definition;
            float runFrom = def != null ? (def.walkSpeed + def.runSpeed) * 0.5f : 3f;
            if (speed > runFrom) Move("Run", speed, runStrideMeters);
            else if (speed > 0.1f) Move("Walk", speed, walkStrideMeters);
            else Play(WantsToGraze() ? "Eat" : "Idle", fadeSeconds * 2f);
        }

        // Head down to graze when standing calm, like the old procedural gait did.
        private bool WantsToGraze()
        {
            var chosen = brain.HeadDown;
            if (chosen.HasValue) return chosen.Value;
            bool calm = !(brain is HareBrain h && (h.IsFrozen || h.IsFleeing));
            return calm && Mathf.PerlinNoise(Time.time * 0.3f, transform.position.x) > 0.45f;
        }

        private void Move(string clip, float speed, float stride)
        {
            Play(clip, fadeSeconds);
            var s = anim[clip];
            if (s != null) s.speed = speed * s.length / Mathf.Max(0.1f, stride * transform.lossyScale.x); // pups and legends are scaled copies
        }

        private void Play(string clip, float fade, bool restart = false)
        {
            if (anim == null || anim[clip] == null || (clip == playing && !restart)) return;
            playing = clip;
            anim[clip].speed = 1f;
            if (restart) anim[clip].time = 0f;
            if (fade <= 0f) anim.Play(clip);
            else anim.CrossFade(clip, fade);
        }
    }
}
