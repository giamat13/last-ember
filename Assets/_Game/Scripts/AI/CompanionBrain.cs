using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.AI
{
    /// <summary>
    /// The orphaned wolf pup (#78). Fed meat from the hand on a few different days, it grows into a wolf that follows you
    /// (or stays to guard a place), catches the scent of game, finishes what you wound and warns of predators.
    /// </summary>
    public class CompanionBrain : AnimalBrain, IInteractable
    {
        public const float PupScale = 0.5f;
        [SerializeField] private float grownScale = 0.95f;
        [SerializeField] private float growDays = 6f;
        [SerializeField] private float warnRange = 30f;
        [SerializeField] private float guardRange = 10f;
        [SerializeField] private float helpRange = 40f;
        [SerializeField] private float scentRange = 40f;
        [SerializeField] private float perceptionRangeBonus = 0.5f; // your keen senses read its signs from farther off
        [SerializeField] private float woundedMemory = 30f;
        [SerializeField] private float warnEvery = 30f;
        [SerializeField] private float scentEvery = 90f;
        [SerializeField] private float catchUpDistance = 50f;

        private int fedDays, lastFedDay, tamedDay;
        private float nextWarn, nextScent, lastStrike;
        private Vector3 post;

        public bool Tamed => tamedDay > 0;
        public bool Stays { get; private set; }
        public bool Follows => fedDays > 0 && !Stays;

        /// <summary>Different days of feeding it takes; someone who reads animals well needs one less.</summary>
        public static int DaysToTame(float perception01) => perception01 >= 0.7f ? 2 : 3;

        protected override void OnSpawned()
        {
            fedDays = lastFedDay = tamedDay = 0;
            Stays = false;
            nextWarn = nextScent = 0f;
            Grow();
        }

        private void Grow() => transform.localScale = Vector3.one *
            (Tamed ? Mathf.Lerp(PupScale, grownScale, (GameClock.Day - tamedDay) / growDays) : PupScale);

        protected override void Think(float dt, float distToPlayer)
        {
            var ctx = PlayerContext.Local;
            if (fedDays == 0 || ctx == null) { Stop(); return; }
            Grow();
            Vector3 home = Stays ? post : ctx.transform.position;
            float senseBonus = 1f + perceptionRangeBonus * ctx.Skills.Model.Perception01;

            if (Tamed)
            {
                Warn(home, senseBonus);
                var target = FindTarget(home);
                if (target != null) { Attack(target); return; }
            }

            if (Stays)
            {
                if ((transform.position - post).sqrMagnitude > 4f) MoveTo(post, definition.walkSpeed * 2f);
            }
            else Follow(ctx);

            if (Tamed && Arrived()) Sniff(dt, senseBonus);
        }

        private void Follow(PlayerContext ctx)
        {
            var me = ctx.transform;
            Vector3 heel = me.position - me.forward * 2f + me.right * 1.5f;
            float dist = Vector3.Distance(transform.position, me.position);
            if (dist > catchUpDistance && agent.enabled) agent.Warp(me.position - me.forward * 8f); // left behind: it catches up out of sight
            else if (dist > 3.5f) MoveTo(heel, dist > 8f ? definition.runSpeed : definition.walkSpeed * 2f);
        }

        /// <summary>Game you have wounded, or a predator that came too close.</summary>
        private AnimalBrain FindTarget(Vector3 home)
        {
            foreach (var a in living)
            {
                if (a == this || a.IsDead || a is CompanionBrain) continue;
                bool wounded = Time.time - a.PlayerHitAt < woundedMemory && Near(a, transform.position, helpRange);
                if (wounded || (a.Definition.predator && Near(a, home, guardRange))) return a;
            }
            return null;
        }

        private static bool Near(AnimalBrain a, Vector3 from, float range) => (a.transform.position - from).sqrMagnitude < range * range;

        private void Attack(AnimalBrain target)
        {
            MoveTo(target.transform.position, definition.runSpeed);
            if (Vector3.Distance(transform.position, target.transform.position) > definition.attackRange + 0.5f ||
                Time.time - lastStrike < definition.attackCooldown) return;
            lastStrike = Time.time;
            PlayerAudio.PlayNamedAt("growl", transform.position, 0.8f, 25f);
            Strike(target);
        }

        private void Warn(Vector3 home, float senseBonus)
        {
            if (Time.time < nextWarn) return;
            foreach (var a in living)
            {
                if (a.IsDead || !a.Definition.predator || !Near(a, home, warnRange * senseBonus)) continue;
                nextWarn = Time.time + warnEvery;
                PlayerAudio.PlayNamedAt("growl", transform.position, 1f, 40f);
                GameEvents.Message(Loc.Get("msg.pup.warn"));
                // wakes a sleeper, unless the fire already keeps the hunter off
                if (HeatSource.FearSourceAt(home) == null) GameEvents.Danger(transform.position);
                return;
            }
        }

        private void Sniff(float dt, float senseBonus)
        {
            foreach (var a in living)
            {
                if (a == this || a.IsDead || a.Definition.predator || a is CompanionBrain || !Near(a, transform.position, scentRange * senseBonus)) continue;
                FaceTowards(a.transform.position, dt); // it points at the game
                if (Time.time >= nextScent)
                {
                    nextScent = Time.time + scentEvery;
                    GameEvents.Message(Loc.Get("msg.pup.scent"), MessageKind.Ambient);
                }
                return;
            }
        }

        protected override void OnHurt(HitInfo hit) { } // loyal: it does not run from a stray blow

        // ---------- Feeding and orders ----------
        // shortcut: only the host (or single player) can feed and order it; a guest sees it at pup size. Send requests if co-op friends ask.

        private bool Usable => !IsDead && !IsProxy;

        public string GetDisplayName(PlayerContext p) =>
            IsDead ? Loc.Format("name.dead", definition.displayName) : Loc.Get(Tamed ? "name.tamewolf" : "name.pup");

        public string GetActionLabel(PlayerContext p) =>
            !Usable ? null : Loc.Get(!Tamed ? "hud.pup.feed" : Stays ? "hud.pup.follow" : "hud.pup.stay");

        public float GetHoldSeconds(PlayerContext p) => 0f;

        public void Interact(PlayerContext p)
        {
            if (!Usable) return;
            if (Tamed)
            {
                Stays = !Stays;
                post = transform.position;
                Stop();
                GameEvents.Message(Loc.Get(Stays ? "msg.pup.stays" : "msg.pup.comes"));
                return;
            }
            if (fedDays > 0 && lastFedDay == GameClock.Day) { GameEvents.Message(Loc.Get("msg.pup.full"), MessageKind.Denied); return; }
            var meat = FindMeat(p.Bag.Inventory);
            if (meat == null || !p.Bag.Inventory.Remove(meat, 1)) { GameEvents.Message(Loc.Get("msg.pup.nomeat"), MessageKind.Denied); return; }
            PlayerAudio.PlayNamedAt("eat", transform.position, 0.6f, 15f);
            lastFedDay = GameClock.Day;
            fedDays++;
            if (fedDays >= DaysToTame(p.Skills.Model.Perception01)) tamedDay = Mathf.Max(1, GameClock.Day);
            GameEvents.Message(Loc.Get(Tamed ? "msg.pup.tamed" : "msg.pup.fed"));
        }

        private ItemDefinition FindMeat(Inventory inv)
        {
            foreach (var s in inv.Slots)
                if (s != null && s.item != null && s.count > 0 && definition.Eats(s.item.id)) return s.item;
            return null;
        }

        // ---------- Saving ----------

        public override AnimalSave Capture(string kind)
        {
            var s = base.Capture(kind);
            s.fedDays = fedDays; s.lastFedDay = lastFedDay; s.tamedDay = tamedDay; s.stay = Stays;
            if (Stays) s.position = post;
            return s;
        }

        public override void Restore(AnimalSave s)
        {
            fedDays = s.fedDays; lastFedDay = s.lastFedDay; tamedDay = s.tamedDay; Stays = s.stay;
            post = s.position;
            Grow();
            base.Restore(s);
        }
    }
}
