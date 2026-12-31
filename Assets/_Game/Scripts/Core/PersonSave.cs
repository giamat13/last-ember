using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>What a person of your tribe was told to do. Saved by number: only add at the end.</summary>
    public enum PersonOrder { Follow, Wait, Live }

    /// <summary>What a person is good at. Saved by number: only add at the end.</summary>
    public enum PersonTalent { Hunting, Wood, Fire, Cooking }

    /// <summary>What a person of your tribe spends the day on. Saved by number: only add at the end.</summary>
    public enum PersonJob { Any, Wood, Cook, Hunt, Gather, Fish, Make, Rest }

    /// <summary>A person met in the world or living with you (#70, #81).</summary>
    [Serializable]
    public class PersonSave
    {
        public string id, name, species;
        public CharacterLook look = new CharacterLook();
        public PersonTalent talent;
        public bool brave;          // stands and fights; otherwise runs to a fire or to you
        public bool joined;
        public bool hurt;           // not joined yet: a wound to treat (otherwise hungry)
        public double leavesAtHour; // not joined yet: gone after this hour
        public PersonOrder order;
        public PersonJob job;       // old saves: whatever is needed
        public Vector3 position, post;
        public float yaw, health;
        public float fed;           // 100 full .. 0 starving
        public float miseryHours;   // starving or freezing; too much of it and they leave
        public int coldNights;       // nights running the tribe fire was out (0 in old saves)
        public double needsHour;    // needs are worked out up to here
        public bool hasHome;         // has been told to live somewhere
        public Vector3 home;         // kept while they are out with you
        public double followUntil;   // game hour they head home by themselves
        public float trust;         // 0..100, how close to you (old saves: 0)
        public double trustHour, giftHour; // next swap that counts, next gift
        public bool visitor;        // passing through with their tribe, gone at leavesAtHour
        public bool declined;       // their tribe was asked to join ours and said no
        public string doing;         // what they are busy with now (person.doing.*)
        public string asked;          // item id or "food" you asked for (null: nothing)
        public double askedUntil;     // game hour they give up and bring what they have
        public double jobUntil;     // game hour they go back to whatever is needed; old saves: set when first seen
        // what they carry and know (old saves: empty, filled the first time they are shown)
        public List<StackSave> bag = new List<StackSave>();
        public string held;         // item id in the hand
        public bool heldLit;
        public List<SkillSave> skills = new List<SkillSave>();
        public List<string> recipes = new List<string>(), foods = new List<string>();
        public List<string> fedBy = new List<string>(); // players who fed them while a stranger ("" = who runs the world)
        public double nextIdeaHour;
        public string necklace;      // item id round their neck (old saves: none)

        public PersonSave Clone()
        {
            var copy = (PersonSave)MemberwiseClone();
            copy.look = look.Clone();
            copy.bag = new List<StackSave>(bag);
            copy.skills = new List<SkillSave>(skills);
            copy.recipes = new List<string>(recipes);
            copy.foods = new List<string>(foods);
            return copy;
        }
    }
}
