using System;
using System.Collections.Generic;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;
using UnityEngine;
using UnityEngine.AI;

namespace LastEmber.AI
{
    /// <summary>A tribe passing through: a few people and their fire for a day, with things to swap. One you fed may stay.</summary>
    public partial class Tribe
    {
        private double nextVisit; // game hours; 0 = not planned yet

        private void TryVisit(PlayerContext ctx)
        {
            double now = GameClock.TotalHours;
            if (nextVisit <= 0.0) nextVisit = now + UnityEngine.Random.Range(S.visitEveryHours.x, S.visitEveryHours.y);
            if (now < nextVisit || ctx.Vitals.IsDead || Count(p => p.visitor) > 0) return;
            float angle = UnityEngine.Random.value * 360f, d = UnityEngine.Random.Range(S.meetingDistance.x, S.meetingDistance.y);
            if (Visit(ctx, ctx.transform.position + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * d, false))
                // keen senses come across more of them
                nextVisit = now + UnityEngine.Random.Range(S.visitEveryHours.x, S.visitEveryHours.y) / (1f + S.perceptionMeetingBonus * ctx.Skills.Model.Perception01);
        }

        private bool Visit(PlayerContext ctx, Vector3 at, bool inSight)
        {
            if (!Physics.Raycast(at + Vector3.up * 200f, Vector3.down, out var ground, 400f, ~LayerMask.GetMask("Water"), QueryTriggerInteraction.Ignore)) return false;
            if (!NavMesh.SamplePosition(ground.point, out var hit, 4f, NavMesh.AllAreas) || !inSight && AnimalSpawner.Visible(ctx, hit.position)) return false;
            if (LastEmber.World.RiverWater.HasWater && hit.position.y < LastEmber.World.RiverWater.Level) return false;
            MakeFire(ctx, hit.position);
            int people = UnityEngine.Random.Range(S.visitorCount.x, S.visitorCount.y + 1);
            for (int i = 0; i < people; i++)
            {
                Vector3 seat = hit.position + Quaternion.Euler(0f, i * 360f / people, 0f) * Vector3.forward * 2.2f;
                if (!NavMesh.SamplePosition(seat, out var spot, 3f, NavMesh.AllAreas)) continue;
                var p = Stranger();
                p.visitor = true;
                p.hurt = false;
                p.health = S.maxHealth;
                p.fed = S.visitorFed;
                p.post = hit.position;
                p.leavesAtHour = GameClock.TotalHours + S.visitHours;
                var db = ctx.Bag.Database;
                for (int n = 0; n < S.visitorCarries && S.visitorGoods.Length > 0; n++)
                {
                    var item = db.Get(S.visitorGoods[UnityEngine.Random.Range(0, S.visitorGoods.Length)]);
                    if (item != null) p.bag.Add(new ItemStack(item, UnityEngine.Random.Range(1, Mathf.Min(3, item.maxStack) + 1), GameClock.TotalHours).ToSave());
                }
                PersonBrain.Create(p, spot.position, false);
            }
            Say("msg.tribe.visit");
            return true;
        }

        /// <summary>Their campfire, built as any other: its smoke gives them away, and it stays behind when they go.</summary>
        private static void MakeFire(PlayerContext ctx, Vector3 at)
        {
            var builder = ctx.GetComponent<BuildMode>();
            var recipe = ctx.Bag.Database.recipes.Find(r => r != null && r.id == "campfire");
            if (builder == null || recipe == null || !builder.FindSpot(recipe, at, new Vector2(0f, 0.5f), out var pos, out float heading)) return;
            var theirs = new Inventory(32, 100000f);
            foreach (var need in recipe.ingredients) theirs.Add(need.item, need.count, GameClock.TotalHours);
            if (!builder.BuildFrom(theirs, recipe, pos, heading)) return;
            foreach (var e in PlacedStructures.All)
                if (e.Instance.TryGetComponent<Campfire>(out var fire) && (fire.transform.position - pos).sqrMagnitude < 0.04f)
                {
                    theirs.Add(ctx.Bag.Database.Get("stick"), 1, GameClock.TotalHours);
                    fire.LightFrom(theirs);
                    return;
                }
        }

        /// <summary>Time to move on: one you fed may ask to stay instead.</summary>
        private bool Stays(PersonBrain p)
        {
            var me = PlayerContext.Local;
            if (!p.Data.visitor || p.Data.fedBy.Count == 0 || me == null || Count(x => x.joined) >= S.maxPeople) return false;
            if (UnityEngine.Random.value >= S.visitorStaysChance) { p.Data.fedBy.Clear(); return false; } // asked once
            p.Join(me.transform);
            return true;
        }
    }
}
