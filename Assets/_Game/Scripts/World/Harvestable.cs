using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// A plant you gather from with E (berry bush, dry ferns). Gives a few items, then regrows after some game days.
    /// Berries only grow in summer and autumn.
    /// </summary>
    public class Harvestable : MonoBehaviour, IInteractable
    {
        public string displayName = "Bush";
        public ItemDefinition gives;
        public int minAmount = 2;
        public int maxAmount = 4;
        public int harvestsBeforeEmpty = 2;
        public float regrowDays = 2f;
        public bool onlySummerAutumn;
        [Tooltip("Child objects shown only while there is something to gather (e.g. the berries).")]
        public GameObject fruitVisual;
        [Tooltip("Optional alternate plant appearance shown when no harvest is available.")]
        public GameObject emptyVisual;
        public float holdSeconds = 0.6f;

        private int harvestsLeft;
        private double emptySince = -1;

        private bool restored;

        private void Awake()
        {
            if (!restored) harvestsLeft = harvestsBeforeEmpty;
        }

        public bool IsUntouched => harvestsLeft >= harvestsBeforeEmpty;

        public PlantSave Capture(int id) => new PlantSave { id = id, harvestsLeft = harvestsLeft, emptySinceHour = emptySince };

        public void Restore(PlantSave s)
        {
            restored = true;
            harvestsLeft = Mathf.Clamp(s.harvestsLeft, 0, harvestsBeforeEmpty);
            emptySince = s.emptySinceHour;
        }

        private bool InSeason
        {
            get
            {
                if (!onlySummerAutumn) return true;
                var s = GameClock.Season;
                return s == Season.Summer || s == Season.Autumn;
            }
        }

        private bool HasYield => harvestsLeft > 0 && InSeason;

        private void Update()
        {
            if (harvestsLeft <= 0 && emptySince >= 0 && GameClock.TotalHours - emptySince > regrowDays * 24.0)
            {
                harvestsLeft = harvestsBeforeEmpty;
                emptySince = -1;
            }
            if (fruitVisual != null && fruitVisual.activeSelf != HasYield) fruitVisual.SetActive(HasYield);
            if (emptyVisual != null && emptyVisual.activeSelf == HasYield) emptyVisual.SetActive(!HasYield);
        }

        public string GetDisplayName(PlayerContext p) => displayName;
        public string GetActionLabel(PlayerContext p) => HasYield ? Loc.Get("hud.gather") : null;
        public float GetHoldSeconds(PlayerContext p) => holdSeconds / p.Skills.Model.GatherSpeed;

        public void Interact(PlayerContext p)
        {
            if (!HasYield) return;
            int n = Random.Range(minAmount, maxAmount + 1);
            if (Random.value < p.Skills.Model.ExtraYieldChance) n++;
            int added = p.Bag.Give(gives, n);
            if (added <= 0) return;
            GameEvents.SkillPractice(Skill.Gathering, gives.id);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.6f);
            harvestsLeft--;
            if (harvestsLeft <= 0) emptySince = GameClock.TotalHours;
        }
    }
}
