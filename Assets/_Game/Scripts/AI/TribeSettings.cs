using LastEmber.Core;
using UnityEngine;

namespace LastEmber.AI
{
    /// <summary>Tuning of the people you meet and live with (#70, #81). Loaded from Resources/TribeSettings.</summary>
    [CreateAssetMenu(menuName = "Last Ember/Tribe Settings", fileName = "TribeSettings")]
    public class TribeSettings : ScriptableObject
    {
        [Header("Meeting people")]
        [Tooltip("Most people in the world at once, the one you have not helped yet included.")]
        public int maxPeople = 8;
        [Tooltip("Game hours before the first person can turn up.")]
        public float firstMeetingHours = 20f;
        [Tooltip("Game hours between one person and the next.")]
        public Vector2 meetingHours = new Vector2(48f, 96f);
        [Tooltip("Sharp senses (Perception) find people this much more often (0.5 = half again).")]
        public float perceptionMeetingBonus = 0.5f;
        public Vector2 meetingDistance = new Vector2(45f, 80f);
        [Tooltip("Game hours a person in need waits for help before moving on.")]
        public float waitsForHelpHours = 24f;
        [Tooltip("Real seconds between calls for help, and how far they carry (m).")]
        public float callSeconds = 25f;
        public float callRange = 110f;
        [Tooltip("Sharp senses hear the call this much farther.")]
        public float perceptionCallBonus = 0.3f;
        [Range(0f, 1f)] public float hurtChance = 0.5f;
        [Range(0f, 100f)] public float hurtHealth = 40f;
        [Tooltip("How full (0-100) a hungry stranger must be to come with you, and how much less for someone who reads people well (Perception).")]
        public float fedToJoin = 50f;
        public float perceptionJoinBonus = 15f;

        [Header("Needs")]
        public float maxHealth = 100f;
        [Tooltip("Fullness lost each game hour (times the kind of person's hunger).")]
        public float hungerPerHour = 2f;
        [Tooltip("Fullness for each hunger point of a food.")]
        public float foodFactor = 1.5f;
        public float eatsBelow = 60f;
        public float hungryBelow = 30f;
        [Tooltip("Left alone far from you they find food for themselves: never emptier than this.")]
        public float ownForagingFed = 25f;
        public float healPerHour = 3f;
        [Tooltip("Air (C) at which they freeze, and how much lower it is for a body that loses no heat at all.")]
        public float coldBelowC = -8f;
        public float coldBodyC = 20f;
        [Tooltip("Game hours of starving or freezing after which they leave you.")]
        public float leaveAfterHours = 36f;
        [Tooltip("Game hours between complaints.")]
        public float complainHours = 4f;

        [Header("Moving")]
        public float walkSpeed = 1.5f;
        public float runSpeed = 5f;
        public float followDistance = 3.5f;
        public float catchUpDistance = 45f;
        [Tooltip("Living somewhere: how far from that spot they walk around, and for how long they stand (s).")]
        public float homeRadius = 10f;
        public Vector2 idleSeconds = new Vector2(8f, 25f);
        public float fireRange = 20f;
        [Tooltip("They take food out of a basket this close (m).")]
        public float basketRange = 12f;
        [Header("Tribe fire")]
        public float mealRange = 5f;
        public float tribeMealBonus = 1.3f;
        public int coldNightsToLeave = 3;
        public float coldHearthHour = 22f;
        [Tooltip("Farther than this from you they are put away; closer than the second they are back.")]
        public float storeDistance = 120f, wakeDistance = 85f; // stored beyond huntFollow

        [Header("Danger")]
        public float threatRange = 12f;
        public float hitReach = 2.2f;
        public float hitDamage = 9f;
        public float hitSeconds = 1.4f;
        [Tooltip("A person good at hunting hits this much harder.")]
        public float hunterDamage = 1.7f;
        [Range(0f, 1f)] public float fleeHealth = 0.35f;
        [Tooltip("Real seconds a body lies before it is gone.")]
        public float bodySeconds = 600f;

        [Header("What they carry (the kind of person and Strength change the weight)")]
        public int bagSlots = 12;
        public float carryKg = 22f;
        [Tooltip("What someone you meet may have on them to swap, and how many kinds.")]
        public string[] strangerItems = { "string", "rope", "feather", "flint", "sharp_stone", "bone", "sinew", "hide", "tinder_fungus", "birch_bark" };
        public int strangerCarries = 3;
        [Tooltip("A torch is lit from a fire or from your torch this close (m).")]
        public float lightsTorchWithin = 3f;
        public float swimSpeed = 1.6f;
        [Tooltip("How deep their feet hang while swimming (m).")]
        public float swimDepth = 1.35f;

        [Header("What they know")]
        public string[] everyoneKnows = { "sharp_stone", "campfire", "string" };
        public string[] hunterKnows = { "spear", "snare" }, woodKnows = { "digging_stick", "rope" }, fireKnows = { "fire_drill", "torch" }, cookKnows = { "cooking", "smoking_rack" };
        [Tooltip("Mushrooms they know by name, and how many more a cook does.")]
        public Vector2Int knownFoods = new Vector2Int(2, 6);
        public int cookKnowsMore = 5;
        [Tooltip("Skill levels their talent starts them with.")]
        public int talentLevels = 2;
        [Tooltip("Game hours between ideas (creative people sooner).")]
        public float ideaHours = 24f;

        [Header("Work (their skills and body change how fast and how much)")]
        [Tooltip("Living somewhere: how far from home they work (m). With you: how far from you.")]
        public float workRadius = 45f;
        public float helpRadius = 12f;
        [Tooltip("Real seconds between looks for something to do, the longest one chore may take, and how long a spot that failed is left alone.")]
        public float lookSeconds = 1.5f, choreSeconds = 60f, shunSeconds = 240f;
        public float strokeSeconds = 1.2f;
        [Tooltip("Pace on the way to work, times the walking speed.")]
        public float workPace = 1.4f;
        [Tooltip("How far they notice plants, sticks and stones (m); sharp senses see farther.")]
        public float seesThings = 18f;
        [Tooltip("Left to themselves: how often they do what they are good at, and what else they choose from.")]
        [Range(0f, 1f)] public float talentShare = 0.5f;
        public PersonJob[] anyJobs = { PersonJob.Wood, PersonJob.Gather, PersonJob.Hunt, PersonJob.Fish };
        [Tooltip("The fire gets more wood below this share of its fuel, and only from things that burn at least this long.")]
        [Range(0f, 1f)] public float feedBelow = 0.3f;
        public float goodFuelMinutes = 60f;
        [Tooltip("Share of what they can carry at which they put things away, and at which they stop gathering.")]
        [Range(0f, 1f)] public float unloadAt = 0.6f, fullBag = 0.85f;
        [Tooltip("What stays in their bag of each thing, and of food; how much of one thing they gather; most things on the pile at home.")]
        public int keepEach = 10, keepFood = 3, gatherEach = 20, pileMost = 12;

        [Header("Making and building")]
        [Tooltip("What they make for themselves when they know how, the first first; how many of a thing that is used up.")]
        public string[] makes = { "sharp_stone", "stone_spear", "spear", "string", "rope", "stone_knife", "torch", "bow", "arrow", "stone_axe", "digging_stick",
            "bone_awl", "bone_needle", "fur_coat", "hide_tunic", "hide_hat", "basket" };
        public int keepMade = 4;
        [Tooltip("Baskets they make and set down by their home.")]
        public int homeBaskets = 3;
        public float buildSeconds = 8f;
        [System.Serializable] public struct Plan { public string recipe; public int most; public Vector2 distance; }
        [Tooltip("What they build around their home when they know how, how many, and how far from its middle (m).")]
        public Plan[] builds =
        {
            new Plan { recipe = "campfire", most = 1, distance = new Vector2(3f, 7f) },
            new Plan { recipe = "lean_to", most = 1, distance = new Vector2(5f, 11f) },
            new Plan { recipe = "tribe_store", most = 1, distance = new Vector2(5f, 10f) },
            new Plan { recipe = "fur_bed", most = 0, distance = new Vector2(2f, 6f) }, // 0: one each, and a spare for you
            new Plan { recipe = "smoking_rack", most = 1, distance = new Vector2(4f, 9f) },
            new Plan { recipe = "snare", most = 2, distance = new Vector2(18f, 38f) },
        };

        [Header("Hunting and fishing")]
        [Tooltip("How far from home they hunt, and how far they see animals (m; sharp senses farther).")]
        public float huntRadius = 80f;
        public float seesPrey = 60f;
        [Tooltip("How far from home they follow what they hunt, and fetch it (m). Less than the ground that is ready to walk on.")]
        public float huntFollow = 118f;
        [Tooltip("Health of the strongest animal one hunter goes for; two hunters go for twice that.")]
        public float preyHealth = 95f;
        [Tooltip("Hunters this close to each other hunt together (m).")]
        public float togetherRange = 25f;
        [Tooltip("Your people hear your whistle this much further at full Perception (0.3 = +30%).")]
        public float whistleHearingBonus = 0.3f;
        [Tooltip("Game hours a given job holds before they go back to whatever is needed; longer for the work they are good at.")]
        public float jobHours = 24f, talentJobTime = 2f;
        [Tooltip("Game hours away from home (following or waiting) before they go back by themselves; longer the closer they are to you.")]
        public float followHours = 24f;
        [Header("Looking after you")]
        [Tooltip("This close (m) they see that you are hurt or hungry, and bring what they gathered.")]
        public float careRange = 15f;
        public float playerHungryBelow = 40f, careSeconds = 60f, handOverSeconds = 45f;
        [Tooltip("A predator this close to you (m) is met by those at your side.")]
        public float guardRange = 10f;
        [Tooltip("How often they notice what you pick up, and how long they go on looking for it (real seconds).")]
        public float watchSeconds = 3f, wantedSeconds = 120f;
        [Tooltip("Real seconds of rest between one piece of work and the next.")]
        public Vector2 busyRestSeconds = new Vector2(1f, 4f);
        [Tooltip("Left waiting and you are this far (m): they go home.")]
        public float leftBehindRange = 100f;
        public string[] campKnows = { "campfire", "lean_to", "tribe_store", "snare", "fur_bed" };
        [Tooltip("What they want in the store: food for each mouth at home, and pieces of fuel. Of each material they keep this much on them.")]
        public int storedFoodEach = 8, storedFuel = 30, keepAtHome = 4;
        [Tooltip("Store this many times more for autumn and winter.")]
        public float winterStock = 2f;
        [Tooltip("Choosing a trip: how much they want to go anyway, how much more when the store is empty, and the pull of their talent.")]
        public float idleWant = 0.3f, shortWant = 3f, talentWant = 1.3f;
        [Tooltip("Things off the land they like to have a few of spare, how many of each, and how often a trip is for that.")]
        public string[] spares = { "stick", "stone", "flint", "grass", "yarrow", "plantain", "birch_bark", "tinder_fungus", "willow_bark", "leaves" };
        public int spareEach = 8;
        public float spareTripShare = 0.4f;
        [Tooltip("What lies this close (m) as they walk past goes in the bag; keen eyes reach further.")]
        public float grabReach = 2f;

        [Tooltip("An animal this many times faster than they can sprint is not chased, only taken from within reach; one that got away is left alone this long (s).")]
        public float outrunsBy = 1.05f, outranSeconds = 120f;
        [Tooltip("A faster animal this close (m) is still worth a dash.")]
        public float closeChase = 7f;

        [Header("Asking for things")]
        [Tooltip("What you can ask them to bring (\"food\": anything good to eat).")]
        public string[] asks = { "food", "stick", "stone", "flint", "grass", "yarrow", "plantain", "birch_bark", "tinder_fungus", "willow_bark", "hide", "sinew", "bone" };
        [Tooltip("Of those, what only comes from a kill.")]
        public string[] huntAsks = { "hide", "sinew", "bone" };
        [Tooltip("How many they bring with no Strength (double at full), and game hours they try for.")]
        public int askAmount = 6, askFoods = 3;
        public float askHours = 6f;

        [Header("Living together")]
        [Tooltip("How far from the middle of the camp the one on watch walks (m), and how much further they see danger.")]
        public float watchRadius = 9f, watchWarnBonus = 1.5f;
        [Tooltip("Rain this heavy (0..1) sends the careful under a roof.")]
        public float shelterRain = 0.4f;
        [Tooltip("Share of health below which another of them brings a herb, and the share it heals at half Hands skill.")]
        public float tribeHurtBelow = 0.7f, tribeHerbHeals = 0.25f;

        [Header("Gestures")]
        [Tooltip("They answer a whistle from this far (m), after this long (s).")]
        public float whistleAnswerRange = 120f;
        public Vector2 answerSeconds = new Vector2(0.5f, 1.8f);
        [Tooltip("They wave when you come this close again after being this far (m).")]
        public float welcomeRange = 12f, welcomeAwayRange = 60f;
        [Tooltip("They warn of a predator this close (m); the careful and the keen-sensed from further.")]
        public float warnRange = 30f, carefulWarnRange = 1.3f, perceptionWarnBonus = 0.5f;
        [Tooltip("Real seconds between warnings, and between quiet points at game.")]
        public float warnSeconds = 30f, pointSeconds = 40f;

        [Header("Trust (0..100)")]
        public float friendAt = 35f;
        public float kinAt = 70f, trustJoin = 20f, trustPerFood = 0.2f, trustTreat = 10f, trustHunt = 4f, trustMeal = 1f, trustSwap = 3f;
        public float trustSwapHours = 12f, trustMiseryPerHour = 1f;
        [Tooltip("A keen eye for people: more trust from the same care.")]
        public float perceptionTrustBonus = 0.5f;
        [Tooltip("At full trust they stand hunger and cold this much longer (1 = twice).")]
        public float trustPatience = 1f;
        public float giftHours = 36f, giftRange = 6f;

        [Header("Passing tribe")]
        public Vector2 visitEveryHours = new Vector2(96f, 168f);
        public Vector2Int visitorCount = new Vector2Int(2, 4);
        public float visitHours = 24f, visitorFed = 70f, visitorStaysChance = 0.5f;
        public int visitorCarries = 4;
        [Tooltip("Asked to join your tribe: how often a passing tribe says yes (keen senses read them better; one you fed always does), and how long each talk among them takes (s).")]
        public float visitorJoinChance = 0.8f, councilSeconds = 3f;
        public string[] visitorGoods = { "flint_blade", "bone_needle", "bone_awl", "ivory", "antler", "bear_fur", "fat", "hide", "feather", "bone_hook" };
        [Tooltip("They join your hunt this long after your blow (s).")]
        public float joinsHuntSeconds = 15f;
        [Tooltip("Range (m) for a practised hand; beginners go closer.")]
        public float bowRange = 28f, throwRange = 14f;
        public float creepRange = 60f;
        public float aimSeconds = 1.2f, shotSeconds = 2.5f, chaseSeconds = 90f, huntRestSeconds = 40f;
        public float fishReach = 5f, spearFishSeconds = 5f, rodSeconds = 14f;
        [Tooltip("Chance of one try, for a middling hand.")]
        [Range(0f, 1f)] public float fishChance = 0.45f;

        [Header("While you are far away")]
        public float awayMostDays = 3f;
        [System.Serializable] public struct Find { public PersonJob job; public string item; public float perDay; }
        public Find[] awayFinds =
        {
            new Find { job = PersonJob.Wood, item = "stick", perDay = 14f }, new Find { job = PersonJob.Wood, item = "stone", perDay = 3f },
            new Find { job = PersonJob.Gather, item = "grass", perDay = 12f }, new Find { job = PersonJob.Cook, item = "grass", perDay = 6f },
            new Find { job = PersonJob.Hunt, item = "raw_meat", perDay = 2f }, new Find { job = PersonJob.Hunt, item = "hide", perDay = 0.4f },
            new Find { job = PersonJob.Make, item = "string", perDay = 6f }, new Find { job = PersonJob.Make, item = "stick", perDay = 5f },
        };

        [Header("Swapping with strangers")]
        [Tooltip("How much cheaper a master of Creativity gets things (0.2 = a fifth).")]
        [Range(0f, 0.9f)] public float bargain = 0.2f;
        [Tooltip("Worth by rarity: common, rare, very rare, legendary.")]
        public float[] rarityWorth = { 1f, 5f, 15f, 40f };
        [Tooltip("What a tame wolf is worth to a stranger, and how close (m) it has to be to go along with a swap.")]
        public float wolfWorth = 60f, wolfNear = 15f;
        [Tooltip("A stray wolf pup by a camp: chance a day (sharp senses add to it) and how far out it turns up (m). Someone with no wolf raises it.")]
        public float strayPupChance = 0.3f, strayPerceptionBonus = 1f, strayPupRange = 14f;
        [Tooltip("What knowing something is worth in a swap: an idea, and what a food or mushroom is.")]
        public float ideaWorth = 8f, foodWorth = 4f;
        [Tooltip("How much cheaper a stranger lets the one who fed them have things (stacks with Creativity).")]
        [Range(0f, 0.95f)] public float gratefulDiscount = 0.75f;
        [Tooltip("People of the tribe swap with each other: how far they look (m), game hours between looks and between swaps, and how long they walk to each other (s).")]
        public float barterRange = 12f, barterLookHours = 0.25f, barterHours = 8f, barterWalkSeconds = 20f;
        public float worthPerHunger = 0.1f, worthPerDamage = 0.2f, worthPerWarmth = 1.5f, skinWorth = 4f;

        /// <summary>How much a thing is worth to someone; no numbers are ever shown.</summary>
        public float Worth(Crafting.ItemDefinition i) =>
            rarityWorth[Mathf.Min((int)i.rarity, rarityWorth.Length - 1)] + (i.Poisonous ? 0f : i.hungerRestore * worthPerHunger)
            + i.ShownDamage * worthPerDamage + i.insulationC * worthPerWarmth + (i.isSkin ? skinWorth : 0f);

        public Skill[] TalentSkills(PersonTalent t) =>
            t == PersonTalent.Hunting ? new[] { Skill.Throwing, Skill.Running } : t == PersonTalent.Wood ? new[] { Skill.Gathering, Skill.Strength }
            : t == PersonTalent.Fire ? new[] { Skill.Hands, Skill.Strength } : new[] { Skill.Gathering, Skill.Hands };

        public string[] TalentKnows(PersonTalent t) =>
            t == PersonTalent.Hunting ? hunterKnows : t == PersonTalent.Wood ? woodKnows : t == PersonTalent.Fire ? fireKnows : cookKnows;

        [Header("The handshake and handing things over")]
        [Tooltip("How far apart they stand (m), how long they may take to come that close (s), and how close it must be for a handshake (m).")]
        public float meetDistance = 1.04f, meetSeconds = 2.5f, shakeWithin = 1.35f;
        [Tooltip("Seconds of the handshake, of one thing changing hands, of pointing the wolf to its new owner, and of the thanks.")]
        public float shakeSeconds = 1.67f, handSeconds = 2.2f, wolfSeconds = 1.9f, nodSeconds = 1f;
        [Tooltip("Things of each side that are shown, and how far away the show is still played (m).")]
        public int showsThings = 3;
        public float showWithin = 45f;

        [Header("Names")]
        public string[] maleNames = { "Aru", "Tomak", "Beru", "Oden", "Karu", "Dagan", "Rohu", "Hakan", "Uldo", "Tarek", "Moru", "Yaro" };
        public string[] femaleNames = { "Una", "Sela", "Mira", "Ayla", "Nari", "Isha", "Tuva", "Leha", "Runa", "Orna", "Keva", "Dima" };

        private static TribeSettings instance;
        public static TribeSettings Instance
        {
            get
            {
                if (instance == null) instance = Resources.Load<TribeSettings>("TribeSettings");
                return instance != null ? instance : instance = CreateInstance<TribeSettings>();
            }
        }
    }
}
