using System;
using LastEmber.Core;
using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>Whoever gathers, cuts or digs: you, or one of your people (#70). The world's things give to this, by the same rules.</summary>
    public class Taker
    {
        public bool You;
        public Transform Body;
        public Inventory Bag;
        public SkillModel Skills;
        public ItemDatabase Items;
        public ItemDefinition Held;
        /// <summary>Into the bag; returns how many fitted.</summary>
        public Func<ItemDefinition, int, int> Give;
        public Action<Skill, string> Practice;

        public static Taker Of(PlayerContext p) => new Taker
        {
            You = true, Body = p.transform, Bag = p.Bag.Inventory, Skills = p.Skills.Model, Items = p.Bag.Database, Held = p.HeldItem,
            Give = p.Bag.Give, Practice = (skill, action) => GameEvents.SkillPractice(skill, action),
        };
    }
}
