using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.World;
using LastEmber.AI;
using LastEmber.Survival;

namespace LastEmber.Player
{
    /// <summary>
    /// The item held in the hand (hotbar slots 0-5): shows it in first person, eats food on LMB,
    /// stabs with a spear, throws it (hold RMB to aim, LMB to throw), and wears tools down.
    /// </summary>
    public class PlayerEquipment : MonoBehaviour
    {
        [SerializeField] private Transform handAnchor;
        [SerializeField] private FirstPersonHands hands;
        [SerializeField] private float bareHandDamage = 4f;
        [SerializeField] private float attackCooldown = 0.7f;
        [Tooltip("Seconds the arm stops where a heavy blow lands (scaled by how hard it bit).")]
        [SerializeField] private float impactPause = 0.07f;
        [Tooltip("How far (m) the view drops when an axe bites into a trunk.")]
        [SerializeField] private float chopJolt = 0.025f;
        [SerializeField] private LayerMask hitMask = ~0;

        private PlayerContext ctx;
        private int selected;
        private GameObject heldVisual;
        /// <summary>The model in the hand (null when empty).</summary>
        public Transform HeldVisual => heldVisual != null ? heldVisual.transform : null;
        private ItemDefinition visualItem;
        private float cooldown;
        private WorkDust chips;
        /// <summary>Seconds until the swing in progress lands (-1 = none), and with what.</summary>
        private float strikeIn = -1f;
        private ItemDefinition strikeItem;
        private bool strikeHeavy;

        public int SelectedSlot => selected;
        public ItemStack HeldStack => ctx.Bag.Inventory[selected];
        public ItemDefinition HeldItem => HeldStack?.item;
        public bool IsAiming { get; private set; }
        /// <summary>A swing that touched something solid, or nothing (collider null).</summary>
        public event System.Action<ItemDefinition, RaycastHit> Struck;

        /// <summary>Draws and shoots when a bow is in the hand.</summary>
        public PlayerBow Bow { get; private set; }

        private void Awake()
        {
            ctx = GetComponent<PlayerContext>();
            Bow = gameObject.AddComponent<PlayerBow>();
            Bow.Init(ctx, hands);
        }
        private void OnEnable() => GameEvents.OnInventoryChanged += RefreshVisual;
        private void OnDisable() => GameEvents.OnInventoryChanged -= RefreshVisual;

        private void Update()
        {
            cooldown -= Time.deltaTime;
            if (strikeIn >= 0f)
            {
                strikeIn -= Time.deltaTime;
                // dead, or the tool put away mid-swing: the blow never lands
                if (ctx.Vitals.IsDead || HeldItem != strikeItem) strikeIn = -1f;
                else if (strikeIn < 0f) Strike(strikeItem, strikeHeavy);
            }
            var c = ctx.Controls;
            if (ctx.InputBlocked || ctx.Vitals.IsDead) { IsAiming = false; hands.SetAiming(false); Bow.Tick(null, null, selected); return; }

            if (c.Slot1.WasPressedThisFrame()) Select(0);
            if (c.Slot2.WasPressedThisFrame()) Select(1);
            if (c.Slot3.WasPressedThisFrame()) Select(2);
            if (c.Slot4.WasPressedThisFrame()) Select(3);
            if (c.Slot5.WasPressedThisFrame()) Select(4);
            if (c.Slot6.WasPressedThisFrame()) Select(5);
            if (!BuildModeActive)
            {
                float scroll = c.Scroll.WasPerformedThisFrame() ? c.Scroll.ReadValue<float>() : 0f; // once per bumper press
                if (scroll > 0.1f) Select((selected + Inventory.HotbarSize - 1) % Inventory.HotbarSize);
                else if (scroll < -0.1f) Select((selected + 1) % Inventory.HotbarSize);
            }

            var item = HeldItem;
            IsAiming = item != null && item.CanThrow(ctx.Skills.Model.Level01(Skill.Throwing)) && c.Aim.IsPressed();
            hands.SetAiming(IsAiming);

            Bow.Tick(BuildModeActive ? null : item, HeldVisual, selected);
            if (BuildModeActive || (item != null && item.shoots != null)) return;
            if (c.Use.WasPressedThisFrame() && cooldown <= 0f) Use(item);
        }

        /// <summary>Set by build mode so LMB places instead of attacking.</summary>
        public static bool BuildModeActive { get; set; }

        public void Select(int slot)
        {
            selected = Mathf.Clamp(slot, 0, Inventory.HotbarSize - 1);
            RefreshVisual();
            GameEvents.InventoryChanged();
        }

        private void Use(ItemDefinition item)
        {
            // a keepsake is set down where you look, not swung
            if (item != null && item.standsUpright && TryGetComponent<UprightPlacer>(out var placer)) { placer.TryPlace(); cooldown = 0.3f; return; }
            if (item != null && item.isCup)
            {
                // a cup is drunk from, never swung (#28)
                GetComponent<PlayerCups>().Drink(selected);
                cooldown = 0.5f;
                return;
            }
            if (item != null && item.splint)
            {
                ctx.Bag.UseFromSlot(selected);
                cooldown = 1f;
                return;
            }
            if (item != null && item.IsFood)
            {
                ctx.Bag.EatFromSlot(selected);
                hands.PlayEat();
                cooldown = 1f;
                return;
            }
            if (FishingSystem.IsRod(item)) return; // a rod is for fishing (E at the water), not for hitting
            if (item != null && IsAiming)
            {
                Throw(item);
                return;
            }
            Melee(item);
        }

        private void Melee(ItemDefinition item)
        {
            if (!ctx.Vitals.Model.TrySpendStamina(ctx.Vitals.Settings.attackStaminaCost * (item != null ? item.staminaFactor : 1f))) return;
            bool heavy = item != null && item.swingSeconds > 0f;
            // a strong arm brings a heavy head round a little faster
            cooldown = heavy ? item.swingSeconds / ctx.Skills.Model.SwingSpeed : attackCooldown;
            bool spear = item != null && item.toolType == ToolType.Spear;
            float slow = heavy ? cooldown / attackCooldown : 1f;
            float seconds = hands.PlaySwing(spear, slow);
            GameEvents.ArmSwung(spear, seconds);
            PlayerAudio.Play(PlayerAudio.Sfx.Swing);
            GameEvents.SkillPractice(Skill.Strength, "swing", 0.5f);
            // the blow lands when the arm gets there, not when it starts (#112)
            strikeItem = item;
            strikeHeavy = heavy;
            strikeIn = seconds * FirstPersonHands.HitMoment(spear);
        }

        private void Strike(ItemDefinition item, bool heavy)
        {
            float reach = item != null ? item.reach : 1.6f;
            float dmg = item != null && item.damage > 0f ? item.damage : bareHandDamage;
            // a basket hits as hard as it is heavy, with what is in it
            if (item != null && item.damagePerKg > 0f)
                dmg = item.damagePerKg * (item.weightKg + ctx.Bag.Inventory.ContentsWeight(selected));
            var cam = ctx.Camera.transform;
            bool touched = Physics.SphereCast(cam.position, 0.15f, cam.forward, out var hit, reach, hitMask, QueryTriggerInteraction.Ignore);
            if (!touched || hit.collider.GetComponentInParent<IDamageable>() == null) Struck?.Invoke(item, hit);
            if (touched && LastEmber.AI.CompanionBrain.Spared(hit.collider.GetComponentInParent<IDamageable>())) return;
            if (touched)
            {
                var target = hit.collider.GetComponentInParent<IDamageable>();
                if (target != null)
                {
                    bool vital = hit.collider.CompareTag("VitalSpot");
                    if (target is LastEmber.World.IceSheet && item != null) dmg *= item.iceDamageFactor;
                    target.TakeHit(new HitInfo { Damage = vital ? dmg * 2f : dmg, Point = hit.point, Direction = cam.forward, Source = gameObject,
                        Fire = HeldStack != null && HeldStack.lit && !HeldStack.item.smoulders });
                    PlayerAudio.PlayAt(target is LastEmber.World.IceSheet ? PlayerAudio.Sfx.HitHard : PlayerAudio.Sfx.HitFlesh, hit.point);
                    ctx.Look.Shake(heavy ? 0.16f : 0.08f);
                    if (heavy) hands.HitStop(impactPause);
                    if (item != null && ctx.Bag.Inventory.WearSlot(selected)) GameEvents.Message(Loc.Format("msg.toolbroke", item.Title.ToLowerInvariant()));
                }
                else
                {
                    var trees = item != null && item.toolType == ToolType.Axe ? hit.collider.GetComponent<TreeBranches>() : null;
                    // body type (how much one can carry) and Strength: how deep each blow bites
                    float power = GameSession.Human.carryMultiplier * ctx.Skills.Model.ChopPower;
                    if (trees != null && trees.Chop(Taker.Of(ctx), hit.point, power))
                    {
                        // #112: a heavy bite - the wood knocks, chips fly back at you, the arm stops and the view jolts
                        float blow = Mathf.Clamp(power, 0.6f, 1.6f);
                        PlayerAudio.PlayAt(PlayerAudio.Sfx.Chop, hit.point);
                        chips ??= gameObject.AddComponent<WorkDust>().AsWoodChips();
                        chips.Puff(hit.point, (hit.normal - cam.forward).normalized, blow);
                        ctx.Look.Shake(0.12f + 0.05f * blow);
                        ctx.Look.Jolt(chopJolt * blow);
                        hands.HitStop(impactPause * blow);
                        GameEvents.SkillPractice(Skill.Strength, "chop");
                        if (ctx.Bag.Inventory.WearSlot(selected)) GameEvents.Message(Loc.Format("msg.toolbroke", item.Title.ToLowerInvariant()));
                    }
                    else
                    {
                        PlayerAudio.PlayAt(PlayerAudio.Sfx.HitHard, hit.point);
                        ctx.Look.Shake(0.05f);
                    }
                }
            }
        }

        private void Throw(ItemDefinition item)
        {
            if (!ctx.Vitals.Model.TrySpendStamina(ctx.Vitals.Settings.attackStaminaCost * 1.5f * item.staminaFactor)) return;
            cooldown = 0.8f;
            var cam = ctx.Camera.transform;
            var stack = ctx.Bag.Inventory.TakeSlot(selected, 1);
            if (stack == null) return;
            // Cold makes the throw less accurate.
            float shake = Mathf.InverseLerp(ctx.Vitals.Settings.lowThreshold, 0f, ctx.Vitals.Model.Warmth) * 4f;
            shake += ctx.Skills.Model.ThrowSpread;
            Vector3 dir = Quaternion.Euler(Random.Range(-shake, shake), Random.Range(-shake, shake), 0f) * cam.forward;
            ThrownProjectile.Launch(stack, cam.position + cam.forward * 0.6f + cam.right * 0.15f, dir * item.throwSpeed, gameObject);
            PlayerAudio.Play(PlayerAudio.Sfx.Throw);
            hands.PlayThrow();
            GameEvents.ArmSwung(false, 0.5f);
        }

        private void RefreshVisual()
        {
            var item = HeldItem;
            if (item == visualItem && (heldVisual != null || item == null)) return;
            if (heldVisual != null) Destroy(heldVisual);
            heldVisual = null;
            visualItem = item;
            hands.SetGrip(item != null ? item.grip : HandGrip.Fist);
            if (item == null || item.worldPrefab == null) { hands.SetHolding(false); return; }
            heldVisual = Instantiate(item.worldPrefab, handAnchor);
            heldVisual.name = "Held_" + item.id;
            HeldItemPose.Apply(heldVisual.transform, item);
            if (heldVisual.TryGetComponent<YearPlaque>(out var plaque)) plaque.Show(HeldStack != null ? HeldStack.year : 0);
            foreach (var col in heldVisual.GetComponentsInChildren<Collider>()) Destroy(col);
            foreach (var rb in heldVisual.GetComponentsInChildren<Rigidbody>()) Destroy(rb);
            // a torch keeps its flame (light, heat, fear) in the hand
            foreach (var mb in heldVisual.GetComponentsInChildren<MonoBehaviour>())
                if (!(mb is TorchFlame) && !(mb is HeatSource) && !(mb is CupVisual) && !(mb is TMPro.TMP_Text)) Destroy(mb);
            // a cup shows what is in it, from the slot it is in (#28)
            if (item.isCup) CupVisual.Attach(heldVisual, item, () => HeldStack != null && HeldStack.item == item ? HeldStack.cup : null);
            SetLayerRecursive(heldVisual, LayerMask.NameToLayer("FirstPerson"));
            hands.SetHolding(true);
        }

        private static void SetLayerRecursive(GameObject go, int layer)
        {
            if (layer < 0) return;
            go.layer = layer;
            foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
        }
    }
}
