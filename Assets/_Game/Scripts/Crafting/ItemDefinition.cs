using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Crafting
{
    public enum ItemCategory { Material, Food, Tool, Weapon, Clothing }
    /// <summary>Where on the body a piece of clothing is worn; one piece per place.</summary>
    public enum ClothingSlot { None, Body, Head, Neck }
    /// <summary>How the first-person hand holds the item (the arm pose; the item sits in the fist either way).</summary>
    public enum HandGrip { Fist, Torch, Bow }
    public enum ToolType { None, SharpStone, Spear, Axe, Knife, FishingRod }
    /// <summary>How hard a thing is to come by; shown in the item details. Saved by name order: add new ones at the end.</summary>
    public enum Rarity { Common, Rare, VeryRare, Legendary }

    [CreateAssetMenu(menuName = "Last Ember/Item", fileName = "Item_")]
    public class ItemDefinition : ScriptableObject
    {
        [Tooltip("Stable id used in saves and recipes.")]
        public string id;
        public string displayName;
        [TextArea] public string description;
        public ItemCategory category;
        public float weightKg = 0.2f;
        public int maxStack = 10;
        [Tooltip("Picture shown in the hotbar and bag (rendered from the world model).")]
        public Sprite icon;
        [Tooltip("Colour used for the slot swatch when there is no icon.")]
        public Color iconColor = Color.gray;
        [Tooltip("Prefab dropped in the world / shown in hand.")]
        public GameObject worldPrefab;
        [Tooltip("Held in the first-person fist: offset of the mesh's middle from the hollow of the fingers, rotation and scale.")]
        public Vector3 heldPosition = Vector3.zero;
        public Vector3 heldEuler = Vector3.zero;
        public float heldScale = 1f;

        [Header("Food")]
        public float hungerRestore;
        public float thirstRestore;
        [Tooltip("Health gained when eaten; use a negative value for damage.")]
        public float healthChange;
        [Tooltip("Healing plants (#113): eating one cleans an open wound / ends an infection.")]
        public bool treatsWounds, curesInfection;
        [Tooltip("Tied round a broken leg so it heals properly.")]
        public bool splint;
        [Range(0, 1)] public float poisonChance;
        [Tooltip("Eating it starts a vision (fly agaric): the world shifts, you may faint, you may wake with an idea.")]
        public bool vision;
        [Tooltip("Shown instead of the name until you have eaten one (mushrooms: \"red mushroom\"). Empty: always known.")]
        public string unknownName;
        [Tooltip("Deadly mushrooms: game hours of nothing before the poisoning starts (0: none).")]
        public float poisonDelayHours;
        [Tooltip("How bad that delayed poisoning is, times a normal food poisoning.")]
        public float poisonStrength = 1f;
        [Tooltip("Game days until it spoils. 0 = never.")]
        public float spoilDays;
        [Tooltip("What this becomes when cooked at a fire (optional).")]
        public ItemDefinition cookedResult;
        [Tooltip("What this becomes when hung over a fire's smoke on a rack (optional).")]
        public ItemDefinition smokedResult;
        [Tooltip("Left on the ground after eating it, e.g. a bone (optional, #191).")]
        public ItemDefinition leftover;
        [Range(0, 1)] public float leftoverChance;

        [Header("Tool / weapon")]
        public ToolType toolType;
        public float damage;
        public float reach = 2f;
        [Tooltip("Seconds between blows. 0 = the usual pace.")]
        public float swingSeconds;
        [Tooltip("Stamina a blow costs, times the usual.")]
        public float staminaFactor = 1f;
        public bool throwable;
        public float throwSpeed = 22f;
        [Tooltip("Too heavy to throw, except by someone whose Throwing skill is at its maximum.")]
        public bool throwableWhenMastered;

        /// <param name="throwing01">The Throwing skill, 0..1.</param>
        public bool CanThrow(float throwing01) => throwable || (throwableWhenMastered && throwing01 >= 1f);
        [Tooltip("Uses before it breaks. 0 = unbreakable.")]
        public int durability;
        [Tooltip("Knapped by hand: practised hands get the full durability, clumsy ones less.")]
        public bool knapped;
        [Tooltip("Blows on ice count this many times (an antler pick bites into it).")]
        public float iceDamageFactor = 1f;

        [Header("Bow and arrow (#68)")]
        [Tooltip("Bow: what it shoots. The arrow's throwSpeed is its speed from a full draw.")]
        public ItemDefinition shoots;
        [Tooltip("Bow: seconds to a full draw, and seconds it can be held there before the arms tire.")]
        public float drawSeconds = 1f, steadySeconds = 3f;
        [Tooltip("Bow: degrees the aim wanders with tired arms.")]
        public float tiredSpread = 3f;
        [Tooltip("Bow: share of the full speed at the start of the draw, and share lost in heavy rain (a wet string is slack).")]
        [Range(0f, 1f)] public float weakestShot = 0.3f, rainSlack = 0.3f;
        [Tooltip("Bow: the middle of the string in the model, at rest and fully drawn.")]
        public Vector3 stringRest, stringDrawn;
        [Tooltip("Arrow: damage from a full draw. 0 = not an arrow.")]
        public float arrowDamage;
        [Tooltip("Arrow: chance that it breaks when it lands in earth or wood, on stone, in an animal.")]
        [Range(0f, 1f)] public float breakInGround, breakOnStone, breakInAnimal;
        public bool IsArrow => arrowDamage > 0f;
        /// <summary>The damage to tell the player: a bow hits as hard as its arrow.</summary>
        public float ShownDamage => shoots != null ? shoots.arrowDamage : IsArrow ? arrowDamage : damage;

        [Header("Fire")]
        [Tooltip("Game minutes of burning added when used as fuel. 0 = not fuel.")]
        public float fuelMinutes;
        [Tooltip("Game minutes of thick, dark smoke it makes on a burning fire, a signal seen from afar (#97). 0 = none.")]
        public float smokeMinutes;
        [Tooltip("Stone, bone and the like: lies in a fire without burning up.")]
        public bool flameproof;
        [Header("Keepsake")]
        [Tooltip("How hard it is to come by (shown in the item details).")]
        public Rarity rarity;
        [Tooltip("Dropped, it is set down standing on its base (a figurine), not thrown.")]
        public bool standsUpright;
        [Header("Container")]
        [Tooltip("Bag slots added while this is in the bag (a basket). 0 = none.")]
        public int extraSlots;
        [Tooltip("Dropped from the bag, it stands on the ground as this prefab and keeps what was in the added slots.")]
        public GameObject placedPrefab;
        [Tooltip("Share of the container's weight (with what is in it) that counts against carrying.")]
        [Range(0f, 1f)] public float carryFactor = 1f;
        [Tooltip("Extra hit damage per kg of the held container with what is in it.")]
        public float damagePerKg;
        [Tooltip("Arm pose while held. Torch: fist turned so the hole points up, the item standing upright in it.")]
        public HandGrip grip;
        [Header("Torch")]
        [Tooltip("Game minutes it burns in all, held or lying on the ground. 0 = cannot burn.")]
        public float burnMinutes;
        [Tooltip("What is left when it has burnt down (null = nothing).")]
        public ItemDefinition burntResult;
        [Tooltip("Smoulders inside (ember carrier): stays alive in the bag, no flame, sets nothing alight; when it dies the item stays, empty.")]
        public bool smoulders;
        [Tooltip("Used up each time it is filled at a fire (the fungus that holds the ember).")]
        public ItemDefinition refuelItem;
        [Tooltip("Share of burnMinutes after which it says it is getting weak (0 = never).")]
        [Range(0f, 1f)] public float weakAt;
        [Header("Clothing (#43, #110)")]
        [Tooltip("Where it is worn. None = not clothing.")]
        public ClothingSlot clothingSlot;
        [Tooltip("Jewellery (#84): trust a tribe person gains when given this to wear. 0 = not a gift.")]
        public float giftTrust;
        [Tooltip("Degrees C of cold it keeps off while worn (hide 6, fur 12, double fur 16, hat 4: top 20). A soaked piece keeps only part.")]
        public float insulationC;
        [Tooltip("Skinned off a carcass first (#53): hide and fur. The rest of the drops come with the butchering.")]
        public bool isSkin;
        [Header("Hands")]
        [Tooltip("Damage dealt when gathering a nettle patch bare-handed.")]
        public float handDamageOnGather;
        [Tooltip("Protects bare hands when this item is held while gathering.")]
        public bool protectsHands;

        [Header("Cup (#28)")]
        [Tooltip("Holds water and tea.")]
        public bool isCup;
        [Tooltip("Game minutes for a hot drink in it to lose about two thirds of its heat to the air (bigger keeps heat longer).")]
        public float cupCoolMinutes = 300f;
        [Tooltip("Fired clay: heated straight on the fire. Otherwise hot stones go in.")]
        public bool cupOnFire;
        [Tooltip("Unfired clay: game minutes it holds water before it softens and falls apart (0 = never).")]
        public float cupSoftensMinutes;
        [Tooltip("Inside of the cup model: liquid radius, bottom and brim height from the pivot (m).")]
        public float cupInnerRadius = 0.035f;
        public float cupInnerBottom = 0.01f, cupInnerTop = 0.07f;
        [Header("Wet clay (#28)")]
        [Tooltip("What it becomes once dry (a wet clay cup dries into a dry one).")]
        public ItemDefinition driesInto;
        [Tooltip("Game minutes to dry in the bag (faster by a fire, slower in rain).")]
        public float dryMinutes;
        [Tooltip("Still wet: put in a fire, it bursts.")]
        public bool burstsInFire;
        [Tooltip("What it becomes after firing in a fire (a dry clay cup becomes fired clay).")]
        public ItemDefinition firesInto;
        [Tooltip("Game minutes in a burning fire to fire it.")]
        public float fireMinutes;
        [Range(0, 1)] public float fireCrackChance;

        public bool IsFood => category == ItemCategory.Food &&
                              (hungerRestore != 0f || thirstRestore != 0f || healthChange != 0f);

        /// <summary>Eating it can hurt you: health loss, a chance of food poisoning, or a delayed deadly poisoning.</summary>
        public bool Poisonous => healthChange < 0f || poisonChance > 0f || poisonDelayHours > 0f;
        /// <summary>The texts to show, in the player's language.</summary>
        public string Title => Loc.Name("item", id, displayName);
        public string Details => Loc.Name("item.text", id, description);
        public string UnknownTitle => Loc.Name("item.unknown", id, unknownName);
        /// <summary>What eating it does to you, in a word.</summary>
        public string PoisonKind => poisonDelayHours > 0f ? Loc.Get("poison.deadly") : vision ? Loc.Get("poison.visions") : poisonChance > 0f ? Loc.Get("poison.sickness") : healthChange < 0f ? Loc.Get("poison.stings") : Loc.Get("poison.no");
    }
}
