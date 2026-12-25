using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>What a person of your tribe was told to do. Saved by number: only add at the end.</summary>
    public enum PersonOrder { Follow, Wait, Live }

    /// <summary>What a person is good at. Saved by number: only add at the end.</summary>
    public enum PersonTalent { Hunting, Wood, Fire, Cooking }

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
        public Vector3 position, post;
        public float yaw, health;
        public float fed;           // 100 full .. 0 starving
        public float miseryHours;   // starving or freezing; too much of it and they leave
        public double needsHour;    // needs are worked out up to here

        public PersonSave Clone()
        {
            var copy = (PersonSave)MemberwiseClone();
            copy.look = look.Clone();
            return copy;
        }
    }
}
