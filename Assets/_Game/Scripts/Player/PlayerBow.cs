using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Survival;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// Shooting the bow in the hand (#68): hold LMB to draw, let go to shoot, RMB lets the string down. A short draw
    /// shoots weaker. Held at full draw the arms tire and the aim wanders. Driven by PlayerEquipment.
    /// </summary>
    public class PlayerBow : MonoBehaviour
    {
        /// <summary>Less than this share of a full draw only lets the string down.</summary>
        public const float MinDraw = 0.25f;
        private const float ShotCooldown = 0.35f;

        private PlayerContext ctx;
        private FirstPersonHands hands;
        private ItemDefinition bow;
        private GameObject nocked;
        private float draw, held, cooldown;

        public bool Drawing => bow != null;
        /// <summary>Speed (m/s) an arrow let go now would have.</summary>
        public float Speed => bow != null ? ShotSpeed(bow, draw, ctx.Vitals.Sheltered ? 0f : Weather.Rain) : 0f;

        public void Init(PlayerContext player, FirstPersonHands fpHands) { ctx = player; hands = fpHands; }

        public static float ShotSpeed(ItemDefinition bow, float draw01, float rain) =>
            bow.shoots.throwSpeed * Mathf.Lerp(bow.weakestShot, 1f, draw01) * (1f - bow.rainSlack * Mathf.Clamp01(rain));

        /// <summary>Seconds to a full draw: a strong body and a practised arm pull faster.</summary>
        public static float DrawSeconds(ItemDefinition bow, float body, float skill) => bow.drawSeconds / Mathf.Max(0.1f, body * skill);

        /// <summary>Where the arrow leaves from.</summary>
        public static Vector3 Start(Transform cam) => cam.position + cam.forward * 0.35f - cam.up * 0.06f;

        /// <summary>Every frame with the item in the hand (null when nothing may be used).</summary>
        public void Tick(ItemDefinition item, Transform model, int slot)
        {
            cooldown -= Time.deltaTime;
            bool isBow = item != null && item.shoots != null;
            if (bow != null && item != bow) LetDown();
            if (isBow)
            {
                var c = ctx.Controls;
                if (bow == null) { if (c.Use.WasPressedThisFrame() && cooldown <= 0f) Begin(item, model); }
                else if (c.Aim.WasPressedThisFrame()) LetDown();
                else if (!c.Use.IsPressed()) { if (draw < MinDraw) LetDown(); else Shoot(slot); }
                else Pull();
            }
            hands.SetBow(isBow ? model : null, item, nocked != null ? nocked.transform : null, draw, bow != null ? Wander() : Vector2.zero);
        }

        private void Begin(ItemDefinition item, Transform model)
        {
            if (!ctx.Bag.Inventory.Has(item.shoots)) { GameEvents.Message(Loc.Format("msg.noarrows", item.shoots.Title.ToLowerInvariant()), MessageKind.Denied); cooldown = ShotCooldown; return; }
            if (!ctx.Vitals.Model.TrySpendStamina(ctx.Vitals.Settings.attackStaminaCost)) return;
            bow = item;
            draw = held = 0f;
            nocked = Instantiate(item.shoots.worldPrefab, model);
            foreach (var mb in nocked.GetComponentsInChildren<MonoBehaviour>()) Destroy(mb);
            foreach (var col in nocked.GetComponentsInChildren<Collider>()) Destroy(col);
            foreach (var t in nocked.GetComponentsInChildren<Transform>()) t.gameObject.layer = model.gameObject.layer;
            PlayerAudio.Play(PlayerAudio.Sfx.BowDraw, 0.45f);
        }

        private void Pull()
        {
            if (draw < 1f) { draw = Mathf.Min(1f, draw + Time.deltaTime / DrawSeconds(bow, GameSession.Human.carryMultiplier, ctx.Skills.Model.DrawSpeed)); return; }
            held += Time.deltaTime * TireRate;
            if (held > bow.steadySeconds && !ctx.Vitals.Model.TrySpendStamina(ctx.Vitals.Settings.attackStaminaCost * Time.deltaTime)) LetDown();
        }

        private float TireRate => 1f / (GameSession.Human.carryMultiplier * ctx.Skills.Model.DrawSpeed);

        /// <summary>Degrees the aim wanders: a beginner's hand, the cold, tired arms. Seen on the bow, so it can be timed.</summary>
        private Vector2 Wander()
        {
            float cold = Mathf.InverseLerp(ctx.Vitals.Settings.lowThreshold, 0f, ctx.Vitals.Model.Warmth) * 4f;
            float tired = Mathf.Clamp01((held - bow.steadySeconds) / bow.steadySeconds) * bow.tiredSpread;
            float slow = Time.time * 0.9f, fast = Time.time * 7f;
            Vector2 Noise(float t) => new Vector2(Mathf.PerlinNoise(t, 3f) - 0.5f, Mathf.PerlinNoise(8f, t) - 0.5f) * 2f;
            return Noise(slow) * ctx.Skills.Model.ThrowSpread + Noise(fast) * (cold + tired);
        }

        private void Shoot(int slot)
        {
            var inv = ctx.Bag.Inventory;
            var cam = ctx.Camera.transform;
            var off = Wander();
            float speed = Speed;
            var used = bow;
            LetDown();
            cooldown = ShotCooldown;
            for (int i = 0; i < inv.SlotCount; i++)
            {
                if (inv[i] == null || inv[i].item != used.shoots) continue;
                ThrownProjectile.Launch(inv.TakeSlot(i, 1), Start(cam), cam.rotation * Quaternion.Euler(-off.y, off.x, 0f) * Vector3.forward * speed, gameObject);
                PlayerAudio.Play(PlayerAudio.Sfx.BowShoot);
                ctx.Look.Shake(0.03f);
                GameEvents.ArmSwung(false, 0.5f);
                GameEvents.SkillPractice(Skill.Strength, "draw", 0.5f);
                if (inv.WearSlot(slot)) GameEvents.Message(Loc.Format("msg.toolbroke", used.Title.ToLowerInvariant()));
                return;
            }
        }

        private void LetDown()
        {
            bow = null;
            draw = held = 0f;
            if (nocked != null) Destroy(nocked);
            nocked = null;
        }
    }
}
