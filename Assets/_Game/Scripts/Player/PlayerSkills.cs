using System.Collections.Generic;
using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;

namespace LastEmber.Player
{
    /// <summary>
    /// Grows the hidden skills from what the player does. Nothing is shown: the player feels it in
    /// speed, weight carried, aim, and what catches the eye.
    /// </summary>
    public class PlayerSkills : MonoBehaviour
    {
        private PlayerContext ctx;
        private ProgressSettings settings;
        private float baseCarry = -1f;
        private float runMetres, carryMetres, swimSeconds;

        public SkillModel Model { get; private set; }

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            settings = GetComponent<PlayerInventory>().Database.Progress;
            Model = new SkillModel(settings.skills, GameSession.Human.skills);
        }

        private void OnEnable() => GameEvents.OnSkillPractice += Practice;
        private void OnDisable() => GameEvents.OnSkillPractice -= Practice;

        private void Start() => ApplyCarry();

        private void Practice(Skill skill, string action, float amount, bool failed)
        {
            Model.Practice(skill, action, amount, GameClock.TotalHours, GameClock.IsNight, failed);
            if (skill == Skill.Strength) ApplyCarry();
        }

        /// <summary>
        /// The kind of person changed during play: XP stays, but levels now follow the new person's learning speed,
        /// and the carry limit their body.
        /// </summary>
        public void ApplyHumanType()
        {
            var saved = new List<SkillSave>();
            Model.Capture(saved);
            Model = new SkillModel(settings.skills, GameSession.Human.skills);
            Model.Restore(saved);
            baseCarry = ctx.Bag.BaseCarryKg;
            ApplyCarry();
        }

        public void Restore(List<SkillSave> saved)
        {
            Model.Restore(saved);
            ApplyCarry();
        }

        private void ApplyCarry()
        {
            var inventory = ctx.Bag.Inventory;
            if (baseCarry < 0f) baseCarry = inventory.MaxWeightKg;
            inventory.MaxWeightKg = baseCarry * Model.CarryFactor;
        }

        private void Update()
        {
            var motor = ctx.Motor;
            float metres = motor.HorizontalSpeed * Time.deltaTime;
            if (motor.IsSwimming)
            {
                if (motor.HorizontalSpeed > 0.3f && (swimSeconds += Time.deltaTime) >= settings.swimSecondsPerPractice)
                {
                    swimSeconds = 0f;
                    GameEvents.SkillPractice(Skill.Swimming, "swim");
                }
                return;
            }
            if (motor.IsSprinting && (runMetres += metres) >= settings.runMetresPerPractice)
            {
                runMetres = 0f;
                GameEvents.SkillPractice(Skill.Running, "sprint");
            }
            if (ctx.Bag.Inventory.Load01 >= settings.heavyLoad && (carryMetres += metres) >= settings.carryMetresPerPractice)
            {
                carryMetres = 0f;
                GameEvents.SkillPractice(Skill.Strength, "carry");
            }
        }
    }
}
