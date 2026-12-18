using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.Building
{
    /// <summary>
    /// The fire that never went out: every 100 game days in a row a fire stays lit, one polished black stone
    /// appears in its ring (up to five) and the flame itself changes. When the fire dies the stones stay but go dull
    /// until a new unbroken streak brings their gloss back.
    /// </summary>
    [RequireComponent(typeof(Campfire))]
    public class HearthStones : MonoBehaviour
    {
        [SerializeField] private Renderer[] stones;
        [SerializeField] private Material glossy;
        [SerializeField] private Material dull;
        [Tooltip("Game days a fire must burn without going out for each stone.")]
        [SerializeField] private float daysPerStone = 100f;
        [SerializeField] private int maxStones = 5;
        [Tooltip("Flame colour of a fire whose stones shine (golden).")]
        [SerializeField] private Color goldFlame = new Color(1f, 0.88f, 0.5f);
        [Tooltip("How far the flame turns golden at five stones (one stone = a fifth of it).")]
        [SerializeField] private float goldAtFull = 0.75f;
        [Tooltip("Extra sparks per stone (x the fire's normal amount).")]
        [SerializeField] private float sparksPerStone = 0.35f;
        [Tooltip("Crackle pitch per stone (a deeper, richer crackle).")]
        [SerializeField] private float pitchPerStone = -0.04f;
        [Tooltip("The night a new stone comes, the flame burns this much taller, for these real seconds.")]
        [SerializeField] private float tallFlame = 1.9f;
        [SerializeField] private float tallSeconds = 40f;

        private Campfire fire;
        private double streakHours;
        private int level;
        private bool wasLit;
        private int shownLevel = -1;
        private bool shownGloss;
        private float tallUntil;
        private bool baseRead;
        private ParticleSystem.MinMaxGradient baseFlameColor;
        private Gradient baseFlameLife; // colour over the flame's life (its red-orange tip turns gold too)
        private float baseFlameSize, baseSparkRate, basePitch;

        public int Level => level;
        public bool Shining => level > 0 && streakHours >= daysPerStone * 24.0;
        public double StreakDays => streakHours / 24.0;
        public Rarity Rarity => level >= maxStones ? Rarity.Legendary : Rarity.VeryRare;

        private void Awake() => fire = GetComponent<Campfire>();

        private void Update()
        {
            if (fire.Eternal) return;
            bool lit = fire.IsLit;
            if (lit) Add(GameClock.ToGameHours(Time.deltaTime));
            else if (wasLit) streakHours = 0; // the fire went out: the stones lose their gloss
            wasLit = lit;
            Show();
        }

        /// <summary>Unbroken burning hours (also the debug command). A new 100-day mark lays a new stone.</summary>
        public void Add(double hours)
        {
            streakHours += hours;
            int earned = Mathf.Min(maxStones, (int)(streakHours / (daysPerStone * 24.0)));
            if (earned <= level) return;
            level = earned;
            tallUntil = Time.time + tallSeconds;
            PlayerAudio.PlayAt(PlayerAudio.Sfx.Ignite, transform.position, 1f);
            GameEvents.Message(Loc.Format("msg.hearth.stone", level), MessageKind.Ambient);
        }

        private void Show()
        {
            bool gloss = Shining;
            if (level != shownLevel || gloss != shownGloss)
            {
                shownLevel = level; shownGloss = gloss;
                for (int i = 0; i < stones.Length; i++)
                {
                    if (stones[i] == null) continue;
                    stones[i].enabled = i < level;
                    stones[i].sharedMaterial = gloss ? glossy : dull;
                }
            }
            if (fire.Flames == null || fire.Embers == null) return;
            if (!baseRead)
            {
                baseRead = true;
                baseFlameColor = fire.Flames.main.startColor;
                var life = fire.Flames.colorOverLifetime;
                if (life.enabled && life.color.mode == ParticleSystemGradientMode.Gradient) baseFlameLife = life.color.gradient;
                baseFlameSize = fire.Flames.main.startSizeMultiplier;
                baseSparkRate = fire.Embers.emission.rateOverTimeMultiplier;
                var c = fire.GetComponentInChildren<AudioSource>();
                basePitch = c != null ? c.pitch : 1f;
            }
            float k = gloss ? (float)level / maxStones : 0f;
            var main = fire.Flames.main;
            // blend toward gold, not multiply: the flame is already orange and a multiply only reddens it
            float t = goldAtFull * k;
            Color Gold(Color c) => Color.Lerp(c, new Color(goldFlame.r, goldFlame.g, goldFlame.b, c.a), t);
            main.startColor = new ParticleSystem.MinMaxGradient(Gold(baseFlameColor.colorMin), Gold(baseFlameColor.colorMax))
                { mode = baseFlameColor.mode, color = Gold(baseFlameColor.color), gradient = baseFlameColor.gradient };
            if (baseFlameLife != null)
            {
                var g = new Gradient { mode = baseFlameLife.mode, alphaKeys = baseFlameLife.alphaKeys };
                g.colorKeys = System.Array.ConvertAll(baseFlameLife.colorKeys, key => new GradientColorKey(Gold(key.color), key.time));
                var life = fire.Flames.colorOverLifetime;
                life.color = new ParticleSystem.MinMaxGradient(g);
            }
            main.startSizeMultiplier = baseFlameSize * (Time.time < tallUntil ? tallFlame : 1f);
            var em = fire.Embers.emission;
            em.rateOverTimeMultiplier = baseSparkRate * (1f + sparksPerStone * (gloss ? level : 0));
            var crackle = fire.GetComponentInChildren<AudioSource>();
            if (crackle != null) crackle.pitch = basePitch + pitchPerStone * (gloss ? level : 0);
        }

        public void Capture(StructureSave s) { s.hearthStreakHours = (float)streakHours; s.hearthLevel = level; }

        public void Restore(StructureSave s)
        {
            streakHours = Mathf.Max(0f, s.hearthStreakHours);
            level = Mathf.Clamp(s.hearthLevel, 0, maxStones);
            wasLit = s.lit;
        }
    }
}
