using UnityEngine;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.World;

namespace LastEmber.Building
{
    /// <summary>Hold X while looking at a stone pile or a cold fire pit to take it apart and get its materials back; at a pit with a live animal in it, X lets the animal go.</summary>
    public class Dismantler : MonoBehaviour
    {
        private PlayerContext ctx;
        private float held;
        private readonly System.Collections.Generic.Dictionary<GameObject, float> stopped = new System.Collections.Generic.Dictionary<GameObject, float>();
        private GameObject holding;

        /// <summary>HUD line while looking at something that can be taken apart, else null.</summary>
        public string Prompt { get; private set; }
        /// <summary>0-1 while X is held, else -1.</summary>
        public float Progress { get; private set; } = -1f;

        private void Awake() => ctx = GetComponent<PlayerContext>();

        private void Update()
        {
            Prompt = null; Progress = -1f;
            if (ctx.InputBlocked || ctx.Vitals.IsDead || !Target(out var target, out var recipe)) { Stop(); return; }
            Prompt = Loc.Get(target.TryGetComponent<Trap>(out var pit) && pit.HoldsLiving ? "hud.letgo" : "hud.takeapart");
            if (!ctx.Controls.Dismantle.IsPressed()) { Stop(); return; }
            if (holding != target) { Stop(); holding = target; stopped.TryGetValue(target, out held); }
            held += Time.deltaTime;
            float need = ctx.Bag.Database.Progress.dismantleSeconds;
            Progress = Mathf.Clamp01(held / need);
            if (held < need) return;
            stopped.Remove(target);
            held = 0f; holding = null;
            TakeApart(target, recipe);
        }

        // let go or looked away: what was done stays
        private void Stop()
        {
            if (holding != null) stopped[holding] = held;
            holding = null; held = 0f;
        }

        private int mask;

        private bool Target(out GameObject target, out RecipeDefinition recipe)
        {
            target = null; recipe = null;
            var cam = ctx.Camera.transform;
            if (mask == 0) mask = ~LayerMask.GetMask("Player", "FirstPerson"); // GetMask allocates every call
            if (!Physics.Raycast(cam.position, cam.forward, out var hit, 3f, mask, QueryTriggerInteraction.Ignore)) return false;
            var root = hit.collider.transform.root.gameObject;
            foreach (var e in PlacedStructures.All)
                if (e.Instance == root)
                {
                    recipe = ctx.Bag.Database.recipes.Find(r => r != null && r.id == e.RecipeId);
                    target = root;
                    return recipe != null && recipe.canTakeApart;
                }
            return false;
        }

        private void TakeApart(GameObject target, RecipeDefinition recipe)
        {
            var fire = target.GetComponent<Campfire>();
            if (fire != null && fire.IsHot) { GameEvents.Message(Loc.Get("msg.toohot"), MessageKind.Denied); return; }

            if (target.TryGetComponent<Trap>(out var trap) && trap.Occupied)
            {
                if (trap.HoldsLiving) { trap.ReleaseHeld(); GameEvents.Message(Loc.Get("msg.letgo")); }
                else GameEvents.Message(Loc.Get("msg.trapfull"), MessageKind.Denied);
                return;
            }

            foreach (var e in PlacedStructures.All)
                if (e.Instance == target && !PlacedStructures.MayTakeApart(GameSession.BuildsProtected(), e.By, GameSession.MyKey(), GameSession.CheatsAllowed()))
                {
                    GameEvents.Message(Loc.Get("msg.notyours"), MessageKind.Denied);
                    return;
                }

            // a tribe's fire and store are its own; what the store holds is set down beside it
            if ((fire is TribeFire || target.GetComponent<TribeStore>() != null) && !TribeFire.Allows(target.transform.position, GameSession.MyKey()))
            {
                GameEvents.Message(Loc.Get("msg.store.notyours"), MessageKind.Denied);
                return;
            }
            if (target.TryGetComponent<TribeStore>(out var store))
                for (int i = 0; i < store.Contents.SlotCount; i++)
                    if (store.Contents[i] != null) WorldItem.Spawn(store.Contents.TakeSlot(i, store.Contents[i].count), target.transform.position + Vector3.up, Random.rotation);

            var shape = target.GetComponent<StoneShape>();
            if (shape != null) Refund(recipe.ingredients[0].item, shape.Count, target.transform.position);
            else
                foreach (var ing in recipe.ingredients)
                {
                    int n = ing.count;
                    // Fuel that was put in a fire pit is only partly left once it has burned.
                    if (fire != null && ing.item.fuelMinutes > 0f) n = Mathf.Min(n, Mathf.FloorToInt(fire.FuelMinutes / ing.item.fuelMinutes));
                    Refund(ing.item, n, target.transform.position);
                }

            PlayerAudio.PlayAt(PlayerAudio.Sfx.Craft, target.transform.position);
            GameEvents.Message(Loc.Format("msg.takenapart", recipe.Title));
            GameEvents.StructureRemoved(recipe.id, target.transform.position);
            Destroy(target);
        }

        private void Refund(ItemDefinition item, int count, Vector3 at)
        {
            if (count <= 0) return;
            int rest = count - ctx.Bag.Give(item, count);
            if (rest > 0) WorldItem.Spawn(new ItemStack(item, rest, GameClock.TotalHours), at + Vector3.up * 0.4f, Quaternion.identity);
            GameEvents.InventoryChanged();
        }
    }
}
