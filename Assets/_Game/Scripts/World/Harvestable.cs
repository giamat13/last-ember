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
        [Tooltip("If set, there is fruit only in these seasons (overrides onlySummerAutumn).")]
        public Season[] seasons;
        [Tooltip("Child objects shown only while there is something to gather (e.g. the berries).")]
        public GameObject fruitVisual;
        [Tooltip("Optional alternate plant appearance shown when no harvest is available.")]
        public GameObject emptyVisual;
        public float holdSeconds = 0.6f;
        [Tooltip("Sometimes something else comes with it (leaves off a berry bush). Never in winter: the leaves are gone.")]
        public ItemDefinition bonus;
        [Range(0f, 1f)] public float bonusChance;
        public int bonusMax = 2;

        private int harvestsLeft;
        private double emptySince = -1;

        private bool restored;
        private int shownYield = -1; // -1 = not synced yet; skips native activeSelf calls on ~1000 plants per frame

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

        private bool InSeason => IsInSeason(seasons, onlySummerAutumn, GameClock.Season);

        /// <summary>Fruit only in the listed seasons; with none listed, the old summer-and-autumn switch decides.</summary>
        public static bool IsInSeason(Season[] seasons, bool onlySummerAutumn, Season now)
        {
            if (seasons != null && seasons.Length > 0) return System.Array.IndexOf(seasons, now) >= 0;
            return !onlySummerAutumn || now == Season.Summer || now == Season.Autumn;
        }

        private bool HasYield => harvestsLeft > 0 && InSeason;

        private void Update()
        {
            if (harvestsLeft <= 0 && emptySince >= 0 && GameClock.TotalHours - emptySince > regrowDays * 24.0)
            {
                harvestsLeft = harvestsBeforeEmpty;
                emptySince = -1;
            }
            bool yield = HasYield;
            if (shownYield == (yield ? 1 : 0)) return;
            shownYield = yield ? 1 : 0;
            if (fruitVisual != null && fruitVisual.activeSelf != yield) fruitVisual.SetActive(yield);
            if (emptyVisual != null && emptyVisual.activeSelf == yield) emptyVisual.SetActive(!yield);
        }

        public string GetDisplayName(PlayerContext p) =>
            gives != null && !string.IsNullOrEmpty(gives.unknownName) ? ItemKnowledge.Name(gives) : displayName;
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
            // a better gatherer (Gathering skill) keeps the leaves more often
            if (bonus != null && GameClock.Season != Season.Winter && Random.value < bonusChance + p.Skills.Model.ExtraYieldChance)
                p.Bag.Give(bonus, Random.Range(1, bonusMax + 1));
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.6f);
            harvestsLeft--;
            if (harvestsLeft <= 0) emptySince = GameClock.TotalHours;
            GameEvents.WorldChanged(new WorldChange { kind = "plant", position = transform.position, a = harvestsLeft, hour = emptySince });
        }
    }
}
