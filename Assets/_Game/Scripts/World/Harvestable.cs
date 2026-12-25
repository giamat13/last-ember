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
    public class Harvestable : MonoBehaviour, IInteractable, IKeepsProgress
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
        [Tooltip("A soft plant you walk through: a passing body flattens it for a while, bent the way it went (#97).")]
        public bool trodden;
        public float holdSeconds = 0.6f;
        [Tooltip("Trees: what is left drops to the ground at the end of its last fruit season.")]
        public bool fruitFalls;
        [Tooltip("That many last days of the season the fruit comes down.")]
        public int fallDays = 2;
        [Tooltip("Fallen fruit lands this far from the trunk (m).")]
        public Vector2 fallRadius = new Vector2(0.6f, 2f);
        [Tooltip("Sometimes something else comes with it (leaves off a berry bush). Never in winter: the leaves are gone.")]
        public ItemDefinition bonus;
        [Range(0f, 1f)] public float bonusChance;
        public int bonusMax = 2;
        [Tooltip("Roots: with this tool in hand it is dug out, faster and with more.")]
        public ItemDefinition digTool;
        public float digSpeed = 1.8f;
        public int digExtra = 1;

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
        /// <summary>There is something to gather now.</summary>
        public bool Ready => HasYield;
        private bool Digging(ItemDefinition held) => digTool != null && held == digTool;

        private void Update()
        {
            if (harvestsLeft <= 0 && emptySince >= 0 && GameClock.TotalHours - emptySince > regrowDays * 24.0)
            {
                harvestsLeft = harvestsBeforeEmpty;
                emptySince = -1;
            }
            if (fruitFalls && HasYield && SeasonEnding) DropFruit();
            bool yield = HasYield;
            if (shownYield == (yield ? 1 : 0)) return;
            shownYield = yield ? 1 : 0;
            if (fruitVisual != null && fruitVisual.activeSelf != yield) fruitVisual.SetActive(yield);
            if (emptyVisual != null && emptyVisual.activeSelf == yield) emptyVisual.SetActive(!yield);
        }

        private bool SeasonEnding => GameClock.DaysLeftInSeason < fallDays &&
            !IsInSeason(seasons, onlySummerAutumn, (Season)(((int)GameClock.Season + 1) % 4));

        private void DropFruit()
        {
            // online the host drops it and everyone gets it; a guest must not drop a second lot
            if (SaveService.SavingDisabled) return;
            int n = Random.Range(minAmount, maxAmount + 1);
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle.normalized * Random.Range(fallRadius.x, fallRadius.y);
                Vector3 p = transform.position + new Vector3(o.x, 3f, o.y);
                if (!Physics.Raycast(p, Vector3.down, out var ground, 8f, ~0, QueryTriggerInteraction.Ignore)) continue;
                WorldItem.Spawn(new ItemStack(gives, 1, GameClock.TotalHours), ground.point + Vector3.up * 0.15f, Random.rotation);
            }
            harvestsLeft = 0;
            emptySince = GameClock.TotalHours;
            GameEvents.WorldChanged(new WorldChange { kind = "plant", position = transform.position, a = harvestsLeft, hour = emptySince });
        }

        public string GetDisplayName(PlayerContext p) =>
            gives != null && !string.IsNullOrEmpty(gives.unknownName) ? ItemKnowledge.Name(gives) : Loc.Name("plant", displayName, displayName);
        public string GetActionLabel(PlayerContext p) => HasYield ? Loc.Get(Digging(p.HeldItem) ? "hud.dig" : "hud.gather") : null;
        public float Progress { get; set; }

        public float GetHoldSeconds(PlayerContext p) => holdSeconds / (p.Skills.Model.GatherSpeed * (Digging(p.HeldItem) ? digSpeed : 1f));

        public void Interact(PlayerContext p) => Take(Taker.Of(p));

        public void Take(Taker p)
        {
            if (!HasYield) return;
            int n = Random.Range(minAmount, maxAmount + 1);
            if (Random.value < p.Skills.ExtraYieldChance) n++;
            if (Digging(p.Held)) n += digExtra;
            int added = p.Give(gives, n);
            if (added <= 0) return;
            p.Practice(Skill.Gathering, gives.id);
            // a better gatherer (Gathering skill) keeps the leaves more often
            if (bonus != null && GameClock.Season != Season.Winter && Random.value < bonusChance + p.Skills.ExtraYieldChance)
                p.Give(bonus, Random.Range(1, bonusMax + 1));
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.6f);
            harvestsLeft--;
            if (harvestsLeft <= 0) emptySince = GameClock.TotalHours;
            GameEvents.WorldChanged(new WorldChange { kind = "plant", position = transform.position, a = harvestsLeft, hour = emptySince });
        }
    }
}
