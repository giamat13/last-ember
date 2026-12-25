using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>
    /// The player's components in one place, handed to interactables so they can act on the player
    /// without searching the scene.
    /// </summary>
    public class PlayerContext : MonoBehaviour, ISaveParticipant
    {
        public static PlayerContext Local { get; private set; }

        public PlayerMotor Motor { get; private set; }
        public PlayerLook Look { get; private set; }
        public PlayerVitals Vitals { get; private set; }
        public PlayerInventory Bag { get; private set; }
        public PlayerEquipment Equipment { get; private set; }
        public PlayerInteractor Interactor { get; private set; }
        public PlayerControls Controls { get; private set; }
        public Camera Camera { get; private set; }
        public PlayerSkills Skills { get; private set; }
        public FishingSystem Fishing { get; private set; }
        public PlayerSleep Sleep { get; private set; }
        public PlayerSeat Seat { get; private set; }
        public ThirdPersonView View { get; private set; }
        /// <summary>Real year this player last got their Christmas figurine.</summary>
        public int ChristmasGiftYear { get; set; }
        private IdeaSystem ideas;

        /// <summary>True while a menu/panel owns the mouse, or while asleep.</summary>
        public bool InputBlocked { get => menuBlocked || Asleep || Brewing; set => menuBlocked = value; }
        /// <summary>Making tea (#28) or trading: the hands are busy, the view holds still (E skips).</summary>
        public bool Brewing { get; set; }
        private bool menuBlocked;
        /// <summary>Lying asleep: no moving, looking or using things (set by <see cref="PlayerSleep"/>).</summary>
        public bool Asleep { get; set; }

        private void Awake()
        {
            Local = this;
            Controls = new PlayerControls();
            Motor = GetComponent<PlayerMotor>();
            Look = GetComponent<PlayerLook>();
            Vitals = GetComponent<PlayerVitals>();
            Bag = GetComponent<PlayerInventory>();
            Equipment = GetComponent<PlayerEquipment>();
            Interactor = GetComponent<PlayerInteractor>();
            Camera = GetComponentInChildren<Camera>();
            // Added here, so the existing player prefab does not need to change.
            if (!TryGetComponent<UnderwaterView>(out _)) gameObject.AddComponent<UnderwaterView>();
            ItemKnowledge.Restore(null);  // a new game knows no mushrooms; a loaded one gets its list in Restore
            Skills = gameObject.AddComponent<PlayerSkills>();
            Fishing = gameObject.AddComponent<FishingSystem>();
            Sleep = gameObject.AddComponent<PlayerSleep>();
            Seat = gameObject.AddComponent<PlayerSeat>();
            gameObject.AddComponent<PlayerTorch>();
            gameObject.AddComponent<PlayerBreath>();
            gameObject.AddComponent<PlayerBurning>();
            gameObject.AddComponent<PlayerVision>();
            gameObject.AddComponent<PlayerCall>();
            gameObject.AddComponent<PlayerCups>();
            gameObject.AddComponent<TeaBrewing>();
            // Your own body, for V and the look window. Built here because rebuilding the prefab dropped it.
            var body = new GameObject("Character");
            body.transform.SetParent(transform, false);
            body.SetActive(false);
            body.AddComponent<CharacterModel>();
            View = gameObject.AddComponent<ThirdPersonView>();
            gameObject.AddComponent<PlayerAppearance>();
            if (TryGetComponent<CraftingSystem>(out _))
            {
                ideas = gameObject.AddComponent<IdeaSystem>();
                gameObject.AddComponent<PlayerExperiments>();
                gameObject.AddComponent<ScratchMarks>();
                gameObject.AddComponent<WornGround>();
                gameObject.AddComponent<TreeCarvings>();
                gameObject.AddComponent<LastEmber.Building.Dismantler>();
                gameObject.AddComponent<WorldHints>();
                gameObject.AddComponent<LastEmber.AI.Tribe>();
            }
        }

        private void OnEnable()
        {
            Controls.Enable();
            SaveService.Register(this);
        }

        private void OnDisable()
        {
            Controls.Disable();
            SaveService.Unregister(this);
        }

        public void Capture(SaveData data)
        {
            var s = data.player;
            s.position = transform.position;
            s.yaw = transform.eulerAngles.y;
            s.pitch = Look.Pitch;
            Vitals.Capture(s);
            s.christmasGiftYear = ChristmasGiftYear;
            s.selectedSlot = Equipment.SelectedSlot;
            var inventory = Bag.Inventory;
            for (int i = 0; i < inventory.SlotCount; i++)
                if (inventory[i] != null) s.slots.Add(new SlotSave { slot = i, stack = inventory[i].ToSave() });
            if (TryGetComponent<CraftingSystem>(out var crafting)) s.recipes.AddRange(crafting.KnownIds);
            Skills.Model.Capture(s.skills);
            if (ideas != null) ideas.Model.Capture(s.ideas);
            s.tasted.AddRange(ItemKnowledge.Known);
        }

        public void Restore(SaveData data)
        {
            var s = data.player;
            if (s == null) // joining someone else's world: a new person, not theirs
            {
                // not here at the world's last Christmas, so nothing is owed for it (unless it is Christmas now)
                if (!Christmas.IsGiftTime(Christmas.Today)) ChristmasGiftYear = data.christmasGiftYear;
                return;
            }
            ChristmasGiftYear = s.christmasGiftYear;
            // Recipes first, so putting the things back in the bag brings no "new idea" messages.
            Skills.Restore(s.skills);
            ItemKnowledge.Restore(s.tasted);
            if (ideas != null) ideas.Model.Restore(s.ideas);
            if (TryGetComponent<CraftingSystem>(out var crafting)) crafting.RestoreKnown(s.recipes);
            var inventory = Bag.Inventory;
            inventory.Clear();
            foreach (var slot in s.slots)
                if (slot.slot >= 0 && slot.slot < inventory.SlotCount) inventory.PutInSlot(slot.slot, slot.stack.ToStack(Bag.Database));
            Equipment.Select(s.selectedSlot);
            var world = LastEmber.World.WorldStreamer.Instance;
            Motor.Teleport(world != null ? world.OnNewGround(s.position, 0.2f) : s.position);
            transform.rotation = Quaternion.Euler(0f, s.yaw, 0f);
            Look.Pitch = s.pitch;
            Vitals.Restore(s);
        }
        private void OnDestroy() { if (Local == this) Local = null; }

        public ItemDefinition HeldItem => Equipment != null ? Equipment.HeldItem : null;
    }
}
