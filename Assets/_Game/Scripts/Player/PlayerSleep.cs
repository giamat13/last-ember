using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// Sleep: you lie down and the world runs on as a time-lapse (fires burn down, animals roam, food spoils).
    /// You wake at sunrise (or after a day nap), when rested, by chance in the night, when hunger, thirst or cold
    /// gets to you, or at once when danger comes. Sleeping in a bed saves the game and makes it the place you wake
    /// after dying. With no rest left you fall asleep where you stand.
    /// </summary>
    public class PlayerSleep : MonoBehaviour
    {
        public bool Asleep { get; private set; }

        private PlayerContext ctx;
        private SurvivalSettings s;
        private double startHour, wakeHour, noPassOutBefore;
        private bool inBed, woken;
        private Vector3 bedSpot;
        private string wakeKey;
        private float startedRealTime;
        private bool fast; // the world is running at sleep speed
        // bed (1) or bare ground, times tonight's luck; conditions (cold, hunger, fire...) are applied every frame
        private float baseQuality, qualityHours, sleptHours;
        private readonly float[] troubleHours = new float[System.Enum.GetValues(typeof(VitalsModel.SleepTrouble)).Length];
        // The E press that lay you down must not also get you up in the same moment.
        private const float WakeKeyDelaySeconds = 0.5f;

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            s = ctx.Vitals.Settings;
        }

        private void OnEnable()
        {
            GameEvents.OnDanger += OnDanger;
            GameEvents.OnPlayerDamaged += OnDamaged;
            GameEvents.OnPlayerDied += OnDied;
        }

        private void OnDisable()
        {
            GameEvents.OnDanger -= OnDanger;
            GameEvents.OnPlayerDamaged -= OnDamaged;
            GameEvents.OnPlayerDied -= OnDied;
            if (Asleep) StopSleeping();
        }

        /// <summary>Lies down on a bed. Returns false (with a message) when you cannot sleep now.</summary>
        public bool SleepInBed(Vector3 lieAt, float yaw)
        {
            if (Asleep || ctx.Vitals.IsDead) return false;
            if (ctx.Vitals.Model.Rest >= VitalsModel.Max - 1f && !GameClock.IsNight)
            {
                GameEvents.Message(Loc.Get("msg.notsleepy"), MessageKind.Denied);
                return false;
            }
            ctx.Motor.Teleport(lieAt);
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            bedSpot = lieAt;
            Begin(true, 1f);
            return true;
        }

        /// <summary>You drop where you stand (a faint): sleep on the bare ground with a message.</summary>
        public void PassOut(string messageKey)
        {
            if (Asleep || ctx.Vitals.IsDead || ctx.Motor.InWater) return;
            GameEvents.Message(Loc.Get(messageKey), MessageKind.Ambient);
            Begin(false, s.groundSleepQuality);
        }

        private void Begin(bool bed, float quality)
        {
            Asleep = true;
            inBed = bed;
            woken = false;
            wakeKey = null;
            startHour = GameClock.TotalHours;
            startedRealTime = Time.unscaledTime;
            float toSunrise = Mathf.Repeat(GameClock.SunriseHour - GameClock.Hour, 24f);
            wakeHour = startHour + Mathf.Max(s.minSleepHours, GameClock.IsNight ? toSunrise + Random.Range(0f, 0.5f) : s.daySleepHours);
            ctx.Vitals.Sleeping = true;
            baseQuality = quality * Random.Range(s.minSleepDepth, 1f);
            qualityHours = sleptHours = 0f;
            System.Array.Clear(troubleHours, 0, troubleHours.Length);
            UpdateQuality(0f);
            ctx.Asleep = true;
            ctx.Look.EyeDrop = s.lyingEyeDrop;
            ctx.Look.Pitch = s.lyingPitch;
        }

        private void Update()
        {
            if (ctx.Vitals.IsDead) return;
            // Online the night passes only when everyone is asleep (an away host counts as asleep).
            bool wantFast = (Asleep || GameSession.LocalAway) && GameSession.EveryoneAsleep();
            if (wantFast != fast)
            {
                fast = wantFast;
                GameManager.Instance?.SetSpeed(fast ? s.sleepTimeScale : 1f, fast ? s.sleepPhysicsStepScale : 1f);
            }
            if (GameSession.LocalAway) return;
            var m = ctx.Vitals.Model;
            if (!Asleep)
            {
                // Too tired to stay up: you drop where you are (not in water).
                if (m.Rest <= 0f && GameClock.TotalHours >= noPassOutBefore && !ctx.Motor.InWater && !ctx.Vitals.IsOnFire)
                {
                    GameEvents.Message(Loc.Get("msg.passout"), MessageKind.Ambient);
                    Begin(false, s.groundSleepQuality);
                }
                return;
            }

            float hours = GameClock.ToGameHours(Time.deltaTime);
            UpdateQuality(hours);
            double slept = GameClock.TotalHours - startHour;
            var c = ctx.Controls;
            bool keysLive = Time.unscaledTime - startedRealTime > WakeKeyDelaySeconds;
            if (keysLive && (c.Interact.WasPressedThisFrame() || c.Jump.WasPressedThisFrame())) Wake("msg.wake.self");
            else if (woken) Wake(wakeKey);
            else if (GameClock.TotalHours >= wakeHour) Wake("msg.wake.morning");
            else if (!GameClock.IsNight && m.Rest >= VitalsModel.Max) Wake("msg.wake.rested");
            else if (slept >= s.minSleepHours)
            {
                float low = s.lowThreshold;
                string need = m.Warmth < low ? "msg.wake.cold" : m.Thirst < low ? "msg.wake.thirst" : m.Hunger < low ? "msg.wake.hunger" : null;
                if (need != null && Random.value < s.needWakeChancePerHour * hours) Wake(need);
                else if (GameClock.IsNight && Random.value < s.randomWakeChancePerHour * hours) Wake("msg.wake.night");
            }
        }

        private void OnDanger(Vector3 from)
        {
            // sharper senses (the Perception skill) hear danger coming from further away
            float reach = s.dangerWakeDistance * (1f + ctx.Skills.Model.Perception01 * s.dangerWakePerceptionBonus);
            float distance = Vector3.Distance(from, transform.position);
            // only a predator really close wakes you (not wolves pacing across the river)
            if (!Asleep || distance > reach) return;
            woken = true;
            wakeKey = "msg.wake.danger";
        }

        private void OnDamaged(float amount, DamageType type)
        {
            if (!Asleep || woken) return;
            // hunger, thirst, cold and sickness hurt every frame: they must not end a sleep the moment it starts
            bool slow = type == DamageType.Cold || type == DamageType.Dehydration || type == DamageType.Starvation || type == DamageType.Poison;
            if (slow && GameClock.TotalHours - startHour < s.minSleepHours) return;
            woken = true;
            wakeKey = "msg.wake.hurt";
        }

        private void OnDied()
        {
            if (Asleep) StopSleeping();
        }

        /// <summary>How deep you sleep right now: the bed, then cold, hunger, thirst, wet, pain and sleeping out in the open.</summary>
        private void UpdateQuality(float hours)
        {
            bool byFire = HeatSource.FearSourceAt(transform.position) != null;
            float q = baseQuality * ctx.Vitals.Model.SleepComfort(byFire, ctx.Vitals.Sheltered, ctx.Skills.Model.Perception01, out var worst);
            ctx.Vitals.SleepQuality = q;
            qualityHours += q * hours;
            sleptHours += hours;
            if (worst != VitalsModel.SleepTrouble.None) troubleHours[(int)worst] += hours;
        }

        private void Wake(string key)
        {
            double slept = GameClock.TotalHours - startHour;
            bool bed = inBed;
            StopSleeping();
            GameEvents.Message(Loc.Get(key), MessageKind.Ambient);
            if (ctx.Vitals.Model.Rest < s.poorSleepBelow)
            {
                int worst = 0;
                for (int i = 1; i < troubleHours.Length; i++) if (troubleHours[i] > troubleHours[worst]) worst = i;
                var trouble = (VitalsModel.SleepTrouble)worst;
                GameEvents.Message(Loc.Get(trouble == VitalsModel.SleepTrouble.None ? "msg.wake.poorly" : "msg.wake.poorly." + trouble.ToString().ToLowerInvariant()), MessageKind.Ambient);
            }
            if (slept >= s.minSleepHours && TryGetComponent<IdeaSystem>(out var ideas))
                ideas.DreamIdea(ctx.Vitals.Sheltered, sleptHours > 0f ? qualityHours / sleptHours : ctx.Vitals.SleepQuality);
            if (!bed) return;
            ctx.Vitals.SetSleepSpot(bedSpot);
            if (GameManager.Instance != null && GameManager.Instance.Autosave())
                GameEvents.Message(Loc.Get("save.sleep"));
        }

        private void StopSleeping()
        {
            Asleep = false;
            woken = false;
            // up with no rest left: a moment on your feet before dropping again (bodies that tire slower last longer)
            noPassOutBefore = GameClock.TotalHours + s.passOutGraceHours / GameSession.Human.restDrainMultiplier;
            ctx.Vitals.Sleeping = false;
            ctx.Asleep = false;
            ctx.Look.EyeDrop = 0f;
            ctx.Look.Pitch = 0f;
            GameManager.Instance?.SetSpeed(1f);
            fast = false;
        }
    }
}
