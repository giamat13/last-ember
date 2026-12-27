using System.Collections.Generic;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Hunting the way the player does: creep close, throw the spear or shoot the bow, finish it by hand, fetch what was thrown.</summary>
    public partial class PersonBrain
    {
        private AnimalBrain prey;
        private float chaseUntil, nextShot, restHunt, aimedSince;

        private int ArrowSlot(ItemDefinition arrow) => FindSlot(i => i == arrow ? 1f : 0f);
        private int BowSlot => FindSlot(i => i.shoots != null && Bag.Has(i.shoots) ? i.shoots.arrowDamage : 0f);
        private int SpearSlot => FindSlot(i => i.throwable && i.toolType == ToolType.Spear ? i.damage : 0f);
        private bool Armed => BowSlot >= 0 || SpearSlot >= 0;

        private static IEnumerable<AnimalBrain> AnimalsLying(Vector3 centre, float radius)
        {
            foreach (var c in FindObjectsByType<Carcass>(FindObjectsSortMode.None))
                if (c.enabled && c.TryGetComponent<AnimalBrain>(out var dead) && dead.IsDead && !dead.IsProxy && Flat(c.transform.position - centre) < radius) yield return dead;
        }

        /// <summary>Alone they go for what they can bring down; more hunters together dare more.</summary>
        private bool Seek(Vector3 centre)
        {
            if (Time.time < restHunt || !Armed) return false;
            int hunters = 0;
            foreach (var p in All)
                if (p.Data.joined && !p.IsDead && !p.IsProxy && p.Armed && (p == this || p.Data.talent == PersonTalent.Hunting) && Flat(p.transform.position - transform.position) < S.togetherRange) hunters++;
            AnimalBrain best = null;
            float near = S.seesPrey * (1f + 0.5f * Skills.Perception01);
            foreach (var a in AnimalBrain.All)
            {
                if (!Fair(a) || a.Definition.predator || a.Definition.health > S.preyHealth * hunters || Flat(a.transform.position - centre) > S.huntRadius) continue;
                float d = Flat(a.transform.position - transform.position);
                // they know a hare outruns them: only worth it from where they can already reach it
                if (a == outran && Time.time < outranUntil || a.Definition.runSpeed > Sprint * S.outrunsBy && d > Mathf.Max(Range, S.closeChase)) continue;
                if (d < near) { near = d; best = a; }
            }
            if (best != null) Chase(best);
            return best != null;
        }

        private AnimalBrain outran;
        private float outranUntil;

        private float Sprint => S.runSpeed * Skills.SprintFactor;

        /// <summary>How far they can throw or shoot; 0 with neither.</summary>
        private float Range => (BowSlot >= 0 ? S.bowRange : SpearSlot >= 0 ? S.throwRange : 0f) * (0.7f + 0.5f * Skills.Level01(Skill.Throwing));

        private static bool Fair(AnimalBrain a) => a != null && a.isActiveAndEnabled && !a.IsDead && !a.IsProxy && !a.IsTrapped && !(a is CompanionBrain);

        /// <summary>You struck an animal: those with you join in (the careful leave the beasts to you).</summary>
        private void JoinYourHunt()
        {
            if (prey != null || Data.job == PersonJob.Rest || WeaponSlot < 0 && !Armed) return;
            // a predator that comes close to you is theirs to meet, before it strikes; the careful throw from where they stand
            foreach (var a in AnimalBrain.All)
                if (Leader != null && Fair(a) && a.Definition.predator && (Stands || Armed) && Flat(a.transform.position - Leader.position) < S.guardRange)
                {
                    Chase(a);
                    return;
                }
            foreach (var a in AnimalBrain.All)
                if (Fair(a) && Time.time - a.PlayerHitAt < S.joinsHuntSeconds && (Stands || !a.Definition.predator) && Flat(a.transform.position - transform.position) < S.togetherRange * 1.5f)
                {
                    Chase(a);
                    return;
                }
        }

        private void Chase(AnimalBrain a)
        {
            chore = null;
            prey = a;
            chaseUntil = Time.time + S.chaseSeconds * (1f + Skills.Level01(Skill.Running));
            aimedSince = 0f;
        }

        /// <summary>True while busy with the prey.</summary>
        private bool Hunt(Vector3 centre)
        {
            Data.doing = "hunt";
            bool over = !Fair(prey) || Time.time > chaseUntil || Flat(prey.transform.position - centre) > S.huntFollow;
            if (over)
            {
                bool got = prey != null && prey.IsDead;
                if (got && Leader != null && Flat(Leader.position - transform.position) < S.togetherRange) Bond(S.trustHunt);
                prey = null;
                inHand = null;
                Crouched = false;
                nextLook = 0f;
                if (!got) restHunt = Time.time + S.huntRestSeconds;
                return false;
            }
            Lying = false;
            Vector3 to = prey.transform.position - transform.position;
            float dist = Flat(to);
            int bow = BowSlot, spear = bow >= 0 ? -1 : SpearSlot;
            int slot = bow >= 0 ? bow : spear >= 0 ? spear : WeaponSlot;
            inHand = slot >= 0 ? Bag[slot].item : null;

            if (Strikes(prey)) { Stop(); return true; }
            if (bow < 0 && spear < 0)
            {
                // the spear is out there: get it back before going on
                var mine = Thrown();
                if (mine != null)
                {
                    Crouched = false;
                    if (Flat(mine.transform.position - transform.position) < 1.8f) mine.TakeInto(Bag);
                    else Go(mine.transform.position, S.runSpeed);
                    return true;
                }
            }
            float range = Range;
            // it is pulling away and out of reach: let it go
            if (prey.CurrentSpeed > Sprint && dist > Mathf.Max(range, S.closeChase))
            {
                outran = prey;
                outranUntil = Time.time + S.outranSeconds;
                chaseUntil = 0f;
                return true;
            }
            Vector3 eye = transform.position + Vector3.up * 1.5f, heart = Middle(prey);
            bool clear = dist <= range && !Physics.Linecast(eye, heart, ~LayerMask.GetMask("Player", "FirstPerson", "Animal", "Water"), QueryTriggerInteraction.Ignore);
            if (clear)
            {
                Stop();
                Crouched = false;
                to.y = 0f;
                if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(to);
                if (aimedSince <= 0f) aimedSince = Time.time;
                if (Time.time - aimedSince >= S.aimSeconds / Skills.DrawSpeed && Time.time >= nextShot) Loose(slot, eye, heart);
                return true;
            }
            aimedSince = 0f;
            bool creeps = range > 0f && dist < S.creepRange && prey.CurrentSpeed < 1f;
            Crouched = creeps;
            Go(prey.transform.position, creeps ? S.walkSpeed : S.runSpeed * Skills.SprintFactor);
            return true;
        }

        private static Vector3 Middle(AnimalBrain a)
        {
            var body = a.GetComponentInChildren<Collider>();
            return body != null ? body.bounds.center : a.transform.position + Vector3.up * 0.5f;
        }

        /// <summary>Lets the arrow or the spear go, ahead of a running animal, as straight as their skill allows.</summary>
        private void Loose(int slot, Vector3 eye, Vector3 at)
        {
            var weapon = Bag[slot].item;
            bool shoots = weapon.shoots != null;
            float speed = shoots ? weapon.shoots.throwSpeed : weapon.throwSpeed;
            float flight = (at - eye).magnitude / Mathf.Max(1f, speed);
            at += prey.transform.forward * (prey.CurrentSpeed * flight);
            var stack = Bag.TakeSlot(shoots ? ArrowSlot(weapon.shoots) : slot, 1);
            if (stack == null) return;
            if (shoots)
            {
                int bow = FindSlot(i => i == weapon ? 1f : 0f);
                if (bow >= 0) Bag.WearSlot(bow);
            }
            float off = Skills.ThrowSpread;
            Vector3 dir = Quaternion.Euler(UnityEngine.Random.Range(-off, off), UnityEngine.Random.Range(-off, off), 0f) * AimAt(eye, at, speed);
            ThrownProjectile.Launch(stack, eye + dir * 0.7f, dir * speed, gameObject);
            PlayerAudio.PlayAt(shoots ? PlayerAudio.Sfx.BowShoot : PlayerAudio.Sfx.Throw, eye);
            hands.Swing(true, 0.5f);
            Practice(Skill.Throwing, shoots ? "shoot" : "throw", 2f);
            nextShot = Time.time + S.shotSeconds;
            aimedSince = 0f;
        }

        /// <summary>The flat one of the two directions that carry a throw onto a point; too far: half a right angle up.</summary>
        public static Vector3 AimAt(Vector3 from, Vector3 to, float speed)
        {
            Vector3 flat = to - from;
            float up = flat.y;
            flat.y = 0f;
            float d = flat.magnitude, g = -Physics.gravity.y, v2 = speed * speed;
            if (d < 0.01f) return (to - from).normalized;
            float root = v2 * v2 - g * (g * d * d + 2f * up * v2);
            float angle = root > 0f ? Mathf.Atan((v2 - Mathf.Sqrt(root)) / (g * d)) : Mathf.PI / 4f;
            return flat / d * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
        }

        /// <summary>The nearest thing they threw that still lies there.</summary>
        private WorldItem Thrown()
        {
            WorldItem best = null;
            float near = S.huntFollow;
            foreach (var w in WorldItem.Dropped)
            {
                float d = w != null && w.thrownBy == gameObject ? Flat(w.transform.position - transform.position) : float.MaxValue;
                if (d < near && !Shunned(w.transform.position)) { near = d; best = w; }
            }
            return best;
        }

        private WorldItem fetching;
        private float fetchUntil;

        /// <summary>Once the hunt or the danger is over they go and take back what they threw (#239).</summary>
        private bool RetrievesThrown()
        {
            var it = Thrown();
            if (it == null || Bag.SpaceFor(it.item) <= 0) return false;
            if (it != fetching) { fetching = it; fetchUntil = Time.time + S.choreSeconds; }
            if (Time.time > fetchUntil) { Shun(it.transform.position); return false; } // no way to it
            Data.doing = "gather";
            Lying = Crouched = false;
            if (Flat(it.transform.position - transform.position) > 1.8f) Go(it.transform.position, S.walkSpeed * 1.5f);
            else { Stop(); it.TakeInto(Bag); }
            return true;
        }

        /// <summary>A blow by hand at an animal in reach.</summary>
        private bool Strikes(AnimalBrain at)
        {
            Vector3 to = at.transform.position - transform.position;
            int slot = WeaponSlot;
            var weapon = slot >= 0 ? Bag[slot].item : null;
            if (Flat(to) > (weapon != null ? Mathf.Max(S.hitReach, weapon.reach) : S.hitReach)) return false;
            if (Time.time < nextHit) return true;
            nextHit = Time.time + S.hitSeconds / Skills.SwingSpeed;
            hands.Swing(weapon == null || weapon.toolType == ToolType.Spear, S.hitSeconds * 0.5f);
            float damage = Mathf.Max(S.hitDamage, weapon != null ? weapon.damage : 0f) * (Data.talent == PersonTalent.Hunting ? S.hunterDamage : 1f);
            if (slot >= 0) Bag.WearSlot(slot);
            Practice(Skill.Strength, "hit");
            at.TakeHit(new HitInfo { Damage = damage, Point = at.transform.position + Vector3.up * 0.5f, Direction = to.normalized, Source = gameObject });
            return true;
        }
    }
}
