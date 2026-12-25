using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.World
{
    /// <summary>
    /// A nettle patch. Its look and yield come from <see cref="NettleGrowth"/> (season curves), so it sprouts
    /// in late winter, grows over weeks and dies back slowly. Green leaves are gathered in spring to autumn,
    /// dry stems in autumn and winter. (The sting on bare hands is not built yet.)
    /// </summary>
    public class NettlePatch : MonoBehaviour, IInteractable, IKeepsProgress
    {
        public ItemDefinition greenItem;
        public ItemDefinition dryItem;
        public GameObject greenRoot;
        public GameObject dryRoot;
        public int minGreen = 1;
        public int maxGreen = 3;
        [Tooltip("Green gatherings before the leaves are empty for a while.")]
        public int greenPerPlant = 3;
        public int dryPerPlant = 3;
        public float regrowDays = 4f;
        public float holdSeconds = 1f;

        // shortcut: the gathering counts are not saved (they reset when the world reloads), upgrade when plants save their state
        private int greenLeft;
        private int dryLeft;
        private double emptySince = -1;
        private NettleGrowth.State state;
        private long stateHour = -1;
        private long shownHour = -1; // the look only changes once per game hour

        private void Awake()
        {
            greenLeft = greenPerPlant;
            dryLeft = dryPerPlant;
        }

        private NettleGrowth.State State
        {
            get
            {
                long hour = (long)GameClock.TotalHours;
                if (hour != stateHour)
                {
                    stateHour = hour;
                    state = NettleGrowth.Sample(GameClock.TotalHours, GameClock.DaysPerSeason, GameClock.StartSeasonDayOffset);
                }
                return state;
            }
        }

        private bool HasGreen => greenLeft > 0 && State.green >= NettleGrowth.GreenThreshold;
        private bool HasDry => dryLeft > 0 && State.dry >= NettleGrowth.DryThreshold;

        private void Update()
        {
            if (emptySince >= 0 && GameClock.TotalHours - emptySince > regrowDays * 24.0)
            {
                greenLeft = greenPerPlant;
                emptySince = -1;
            }
            var s = State;
            // the dry stems come back once the new shoots have replaced them
            if (s.dry < NettleGrowth.DryThreshold) dryLeft = dryPerPlant;
            if (shownHour == stateHour) return;
            shownHour = stateHour;

            if (greenRoot != null)
            {
                bool shown = s.green > 0.02f;
                if (greenRoot.activeSelf != shown) greenRoot.SetActive(shown);
                greenRoot.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1f, s.green);
            }
            if (dryRoot != null)
            {
                bool shown = s.dry > 0.02f;
                if (dryRoot.activeSelf != shown) dryRoot.SetActive(shown);
                dryRoot.transform.localScale = Vector3.one * Mathf.Max(0.05f, s.dry);
            }
        }

        public string GetDisplayName(PlayerContext p) => Loc.Get("name.nettle");

        public string GetActionLabel(PlayerContext p) => HasGreen || HasDry ? Loc.Get("hud.gather") : null;

        public float Progress { get; set; }

        public float GetHoldSeconds(PlayerContext p) => holdSeconds / p.Skills.Model.GatherSpeed;

        public void Interact(PlayerContext p)
        {
            if (HasGreen)
            {
                bool mature = State.green >= NettleGrowth.MatureThreshold;
                int n = mature ? Random.Range(minGreen, maxGreen + 1) : 1;
                if (Random.value < p.Skills.Model.ExtraYieldChance) n++;
                int added = p.Bag.Give(greenItem, n);
                if (added <= 0) return;
                GameEvents.SkillPractice(Skill.Gathering, greenItem.id);
                PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.6f);
                float handDamage = NettleHandling.GatherDamage(greenItem, p.HeldItem);
                if (handDamage > 0f)
                {
                    p.Vitals.TakeDamage(handDamage, DamageType.Sting);
                    GameEvents.Message(Loc.Get("msg.nettle_sting"), MessageKind.Denied);
                }
                greenLeft--;
                if (greenLeft <= 0) emptySince = GameClock.TotalHours;
                Share();
                return;
            }
            if (!HasDry) return;
            int dry = Random.Range(2, 4);
            int given = p.Bag.Give(dryItem, dry);
            if (given <= 0) return;
            GameEvents.SkillPractice(Skill.Gathering, dryItem.id);
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Pickup, transform.position, 0.6f);
            dryLeft--;
            Share();
        }

        private void Share() => GameEvents.WorldChanged(new WorldChange { kind = "nettle", position = transform.position, a = greenLeft, b = dryLeft, hour = emptySince });

        /// <summary>Another player gathered here.</summary>
        public void ApplyRemote(int green, int dry, double emptyHour)
        {
            greenLeft = Mathf.Clamp(green, 0, greenPerPlant);
            dryLeft = Mathf.Clamp(dry, 0, dryPerPlant);
            emptySince = emptyHour;
        }
    }
}
