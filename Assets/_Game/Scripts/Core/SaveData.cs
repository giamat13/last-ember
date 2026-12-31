using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>
    /// Everything a save file holds. Plain serializable data: the world itself is rebuilt from the seed,
    /// so only the seed and what changed in it are stored.
    /// </summary>
    [Serializable]
    public class SaveData
    {
        public const string FormatId = "last-ember-save";
        public const int CurrentVersion = 1;

        // Set when written, never by default: an unrelated JSON file must not pass as a save.
        public string format;
        public int version;
        public string gameVersion;
        public string savedAtUtc;

        public int seed;
        public string species; // HumanSpecies name; empty in older saves = Homo sapiens
        public string difficulty; // Difficulty name; empty in older saves = Normal
        public double totalHours;
        public int startDay;
        public int christmasGiftYear; // real year of the last Christmas gifts in this world (0 in old saves)
        public bool giftPerPlayer; // every player has their own christmasGiftYear (old saves: only the runner of the world got one)
        public int christmasWinterYear; // real year Christmas Eve last brought winter here (0 in old saves)
        public int seasonShiftDays; // days the seasons were moved on by Christmas (0 in old saves)
        public RareSave rare = new RareSave(); // rare prizes (old saves: none given)
        public bool firstNightWarned;
        public bool packSentTonight;
        public List<string> legendsSlain = new List<string>(); // legendary animals killed in this world, by id (#79; old saves: empty)
        public List<string> emptyDens = new List<string>(); // cave dens whose bear was killed, "cx,cz:year" (old saves: empty)
        public List<string> areaKills = new List<string>(); // hares killed per area, "cx,cz,day" (old saves: empty)
        public bool cheatsUsed;
        public List<CheatHistoryEntrySave> cheatHistory = new List<CheatHistoryEntrySave>();

        public string ownerUid;  // account that created the world (empty = no account): has cheats, can op others
        public List<string> ops = new List<string>(); // lower-case user names the owner gave cheats
        public bool pvp; // players may hurt each other (old saves: off)
        public bool protectBuilds; // players may not take apart what others built (off: they may)
        public List<KnownPlayer> players = new List<KnownPlayer>(); // who joined, and bans (old saves: empty)
        public CharacterLook look; // null in saves from before looks: the creator asks once
        public PlayerSave player = new PlayerSave();
        public string hostId; // Unity player id of whose character "player" is (old saves: empty = the owner's)
        public WorldSave world = new WorldSave();
        // hidden valleys (#87): false = a save from before them, the cells under anything built are then blocked for good
        public int rhinoNextDay;
        public bool valleysChecked;
        public List<long> blockedValleys = new List<long>();
        public List<GuestSave> guests = new List<GuestSave>(); // co-op friends who played here (old saves: empty)
        public List<StructureSave> structures = new List<StructureSave>();
        public List<DroppedItemSave> droppedItems = new List<DroppedItemSave>();
        public List<BagSave> bags = new List<BagSave>();
        public List<AnimalSave> animals = new List<AnimalSave>();
        public List<AnimalSave> lostPup = new List<AnimalSave>(); // your pup whose body is gone, at most one: "revive pup" brings it back
        public List<PersonSave> people = new List<PersonSave>(); // the tribe, and someone in need (#70; old saves: empty)
        public double nextVisitHour; // game hour the next passing tribe may come (old saves: 0 = planned on loading)
        public double nextPersonHour; // game hour someone new may turn up (old saves: 0 = planned on loading)
        public List<ScratchSave> scratches = new List<ScratchSave>();
        public List<WornSave> worn = new List<WornSave>();
        public List<CarvingSave> carvings = new List<CarvingSave>();
        public List<HintSave> hints = new List<HintSave>(); // the player's world hints (old saves: empty)
        public List<HereSave> here = new List<HereSave>(); // only in the copy sent to a friend who joins: always empty in files
    }

    /// <summary>Someone who is in the world right now, for the loading screen of a friend who joins.</summary>
    [Serializable]
    public class HereSave
    {
        public string name;
        public string body, head; // item ids they wear
    }

    /// <summary>A co-op guest's character, kept in the host's world so it waits for them.</summary>
    [Serializable]
    public class GuestSave
    {
        public string id; // the guest's anonymous Unity player id: the same computer, no account needed
        public PlayerSave player;

        public static GuestSave Find(List<GuestSave> guests, string id) => guests.Find(g => g.id == id);

        public static void Put(List<GuestSave> guests, string id, PlayerSave player)
        {
            if (string.IsNullOrEmpty(id) || player == null) return;
            var guest = Find(guests, id);
            if (guest == null) guests.Add(new GuestSave { id = id, player = player });
            else guest.player = player;
        }

        // Saves from before hostId: their main character is the world owner's.
        private const string OwnerKey = "owner";

        /// <summary>
        /// Always-open worlds: someone new runs the world. The last runner's character joins the guests, and the
        /// new runner's own character (or none: a new person) becomes the main one.
        /// </summary>
        public static void TakeOver(SaveData data, string me, bool iAmOwner)
        {
            data.guests ??= new List<GuestSave>();
            string last = string.IsNullOrEmpty(data.hostId) ? OwnerKey : data.hostId;
            if (last == me) return;
            Put(data.guests, last, data.player);
            var mine = Find(data.guests, me) ?? (iAmOwner ? Find(data.guests, OwnerKey) : null);
            if (mine != null) data.guests.Remove(mine);
            data.player = mine?.player;
            data.hostId = me;
        }
    }

    /// <summary>A cheat command recorded for this world.</summary>
    [Serializable]
    public class CheatHistoryEntrySave
    {
        public string realDateTime;
        public int gameDay;
        public string gameTime;
        public string command;
    }

    [Serializable]
    public class PlayerSave
    {
        public Vector3 position;
        public float yaw, pitch;
        public float hunger, thirst, warmth, health, stamina, wetness, poisonHoursLeft, brokenLegHoursLeft;
        public bool brokenLegSplinted;
        public bool isCoveredWithHide;
        public string wornBody, wornHead; // clothes (#43); old saves: none
        public string wornNeck; // an amulet (rare prizes); old saves: none
        public int christmasGiftYear; // real year they last got their Christmas figurine
        public float woundHoursLeft, infectionHoursLeft; // (#113) old saves: not wounded
        // sleep (added with beds; old saves: rested, no sleep spot = wake at the world's start after death)
        public float rest = 100f;
        public bool hasSleepSpot;
        public Vector3 sleepSpot;
        public List<Vector3> sleepSpots = new List<Vector3>(); // beds slept in, newest last (old saves: empty)
        public int selectedSlot;
        public List<SlotSave> slots = new List<SlotSave>();
        public List<string> recipes = new List<string>();
        public List<SkillSave> skills = new List<SkillSave>();
        public List<Crafting.IdeaSave> ideas = new List<Crafting.IdeaSave>();
        // mushrooms (added with the many mushrooms; old saves: none known, no poisoning on the way)
        public List<string> tasted = new List<string>();
        public float poisonDelayHoursLeft, pendingPoisonStrength;
        public string pendingPoisonItem;
        public int tutorialStep = TutorialModel.Off; // in-game guide step (old saves: off; new worlds start it)
        public string tutorialStepId = ""; // that step's id (empty: a save from before it, read tutorialStep)
        public double tutorialStartHour = -1; // game hour the guide began: animals spare the player for a while (-1: from now)
        public bool tutorialTips; // one-time tips after the guide (old saves: off; new worlds and a restarted guide: on)
        public List<string> tutorialSeen = new List<string>(); // tips already shown
        public PlayerStats stats = new PlayerStats(); // old saves: all zero
    }

    [Serializable]
    public class StackSave
    {
        public string item;
        public int count;
        public int durabilityLeft;
        public double collectedAtHour;
        // torch (added with the torch; 0/false in old saves = a fresh torch, not burning)
        public float burnedMinutes;
        public bool lit;
        // cup (#28): water/tea, heat, ice, drying (old saves: an empty, dry cup)
        public CupState cup = new CupState();
        public int year; // Christmas figurine: real year it was given (0 in old saves)
    }

    [Serializable]
    public class SlotSave
    {
        public int slot;
        public StackSave stack = new StackSave();
    }

    /// <summary>A drawing carved into a tree's bark. pixels = CarvingPixels.Pack of a size x size grid.</summary>
    [Serializable]
    public class CarvingSave
    {
        public Vector3 position;
        public Vector3 normal;
        public int size;
        public string pixels;
        public float width;  // m along the bark; 0 = the default carving size
        public float radius; // trunk radius (m) it wraps around; 0 = flat
        public int columns, rows;
        public List<Vector3> patch = new List<Vector3>(); // world corners on the real bark; empty = bent by radius
    }

    /// <summary>A world hint: a scenery piece (old fire...) or the spot where a loose hint item was laid.</summary>
    [Serializable]
    public class HintSave
    {
        public int slot;      // index in WorldHints' scenery or loose list
        public bool loose;
        public Vector3 position;
        public float yaw;
        public bool noticed;
    }

    [Serializable]
    public class WornSave
    {
        public int x, z;
        public float wear;
    }

    [System.Serializable]
    public class ScratchSave
    {
        public Vector3 position;
        public Vector3 normal;
        public float roll;
    }

    [Serializable]
    public class WorldSave
    {
        /// <summary>World generator that made the land (0 = before biomes). Older land is rebuilt and things are put back on it.</summary>
        public int generator;
        public List<ChunkSave> chunks = new List<ChunkSave>();
    }

    /// <summary>What the player changed in one chunk of the world.</summary>
    [Serializable]
    public class ChunkSave
    {
        public int x, y;
        public List<int> taken = new List<int>();
        public List<CountSave> branches = new List<CountSave>();
        /// <summary>Trees cut down (their index among the chunk's generated trees). Empty in older saves.</summary>
        public List<int> felled = new List<int>();
        public List<PlantSave> plants = new List<PlantSave>();
    }

    [Serializable]
    public class CountSave
    {
        public int id, count;
    }

    [Serializable]
    public class PlantSave
    {
        public int id;
        public int harvestsLeft;
        public double emptySinceHour;
    }

    [Serializable]
    public class CookSave
    {
        public string item;
        public float left;
    }

    [Serializable]
    public class StructureSave
    {
        public string recipe;
        public Vector3 position;
        public float yaw;
        public string by; // the player who built it; empty = who runs the world (and everything in older saves)
        public bool moved; // only between players: the tribe store was carried here, home moves with it
        public bool lit;
        public float fuelMinutes;
        public float emberMinutesLeft;
        public float smokeMinutes; // fire: thick signal smoke left, game minutes (#97; 0 in old saves)
        // smoking rack: item ids hung on it and game hours each has smoked (added with the rack; empty in old saves)
        public List<string> hung = new List<string>();
        public List<float> hungHours = new List<float>();
        // placed basket: what is in it (added with the basket; empty in old saves)
        public List<SlotSave> contents = new List<SlotSave>();
        // stones laid in a shape: packed drawing and its grid size (added with stone shapes; empty = a plain pile)
        public string shape;
        public int shapeSize;
        // snare or pit (#69; no traps in older saves)
        public int trapState;
        public string trapDetail;
        public double trapSince, trapChecked;
        public float trapQuality, trapHealth;
        // fire: a clay cup being fired in it (#28; empty in old saves)
        // fire: raw food left over the flames and the game minutes it still needs (empty in old saves)
        public string cookingItem;
        public float cookingLeft;
        // fire: whatever else is over the flames beside that one (empty in old saves)
        public List<CookSave> alsoCooking = new List<CookSave>();
        public string firingItem;
        public float firingMinutes;
        // fire: game hours it has burned without going out, and how many hearth stones it has earned (rare prizes; 0 in old saves)
        public float hearthStreakHours;
        public int hearthLevel;
        // tribe fire: the players of its tribe (empty in old saves)
        public List<string> members = new List<string>();
    }

    /// <summary>Rare prizes given in this world (all empty in old saves).</summary>
    [Serializable]
    public class RareSave
    {
        public int midnightYear;     // real year whose New Year midnight dropped the meteorite here
        public string moonNight;     // "yyyy-MM-dd" of the last real full moon night the wolves brought the amulet
        public string eclipseNight;  // "yyyy-MM-dd" of the last real lunar eclipse night that left a handprint
        public List<RareMarkSave> marks = new List<RareMarkSave>(); // craters and handprints left in the world
    }

    /// <summary>A rare thing left at a place: kind ("crater", "hand", "hand2", or a legend id), where, facing, and the year.</summary>
    [Serializable]
    public class RareMarkSave
    {
        public string kind;
        public Vector3 position;
        public Vector3 normal;
        public int year;
        public double hours; // game hours when it happened (a legend's death)
        public float[] surface; // a handprint: the rock's height (m, along normal) under each point of its grid, so the paint follows the stone (null = flat)
    }

    [Serializable]
    public class DroppedItemSave
    {
        public StackSave stack = new StackSave();
        public Vector3 position;
        public Quaternion rotation;
        public bool stuckInGround;
        public string id; // same on every player's computer (online), empty in old saves
        public bool hasFoodScraps; // bones left after eating; false in saves made before #201
        public double foodScrapsRotAtHour; // absolute game hour; 0 in older saves
        public bool prize; // a rare prize not yet picked up: it keeps its glint; false in older saves
    }

    [Serializable]
    public class BagSave
    {
        public Vector3 position;
        public List<StackSave> stacks = new List<StackSave>();
        public string id; // the same bag on every player's computer (online); empty in old saves
    }

    [Serializable]
    public class AnimalSave
    {
        public string kind;
        public Vector3 position;
        public float yaw;
        public float health;
        public bool dead;
        public double diedAtHour;
        public bool skinned; // (#53) old saves: not skinned yet
        public float cut; // how far a stopped cut got, 0-1 (old saves: 0)
        public int arrows; // (#68) stuck in its body; old saves: none
        // the wolf pup (#78): days it was fed, the last of them, the day it was tamed, told to stay where it is
        public int fedDays, lastFedDay, tamedDay;
        public bool stay, sit, calm;
        public bool carried; // in the bag
        public double carriedAt;
        public float appetite; // 0 = full (old saves), 100 = starving
        public float runXp, huntXp, scentXp;
        public double nextHunt; // game hours
        public double birthHour; // the wolf's age is counted from here (valid when mode1 > 0)
        public int mode1; // the wolf's mode + 1; 0 = an old save: the mode and the age come from stay/sit/calm and tamedDay
        public bool hasHome; // the wolf knows the way home (old saves: not yet)
        public Vector3 homePos;
        public int homeNights, homeNightKey1; // nights slept by a fire next to it, and the last night counted + 1 (0 = none)
        // whose the wolf is: empty = the one who runs the world (old saves), a player id, or "person:" + id; and who raised it, once it was given away
        public string owner, firstOwner;
        public bool given;
        public double withFirstHour; // the last time it was near the one who raised it
        public List<WolfBond> fedBy; // everyone who feeds it (older saves: worked out from the owner)
        public string goesWith; // which of those it listens to it goes with now; empty with goesAlong false = its owner
        public bool goesAlong;
        public bool stray; // a pup by a camp, for the tribe to raise
    }

    /// <summary>What a wolf feels for one who feeds it.</summary>
    [Serializable]
    public class WolfBond
    {
        public string id; // empty = the one who runs the world, a player id, or "person:" + id
        public int meals, days, lastDay; // pieces of meat, on how many days, the last of them
        public bool trusts; // tame to them
        public bool heard; // its head lets it listen to them
        public double nearHour; // the last time it was near them
    }
}
