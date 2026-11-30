using UnityEngine;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;

namespace LastEmber.UI
{
    /// <summary>
    /// Builds the in-game interface and owns the keys that open it: Tab (bag), C (ideas), Esc (close / pause).
    /// Locks the mouse while playing and frees it while a screen is open.
    /// </summary>
    public class UIRoot : MonoBehaviour
    {
        private HUD hud;
        private InventoryPanel inventory;
        private CraftingPanel crafting;
        private PauseMenu pause;
        private DeathScreen death;
        private SkillsPanel skills;
        private PlayerContext ctx;

        private void Awake()
        {
            var canvas = UIFactory.CreateCanvas("GameUI", 10);
            canvas.transform.SetParent(transform, false);
            hud = HUD.Create(canvas.transform);
            inventory = InventoryPanel.Create(canvas.transform);
            crafting = CraftingPanel.Create(canvas.transform, CloseAll);
            skills = SkillsPanel.Create(canvas.transform);
            death = DeathScreen.Create(canvas.transform);
            pause = PauseMenu.Create(canvas.transform, () => SetPause(false));
        }

        private void Start()
        {
            var q = QualityManager.Instance;
            if (q != null && q.AutoPickedThisRun)
                GameEvents.Message(Loc.Format("msg.quality", Loc.Get("quality." + QualityManager.LevelNames[q.Level])));
        }

        private bool AnyPanel => inventory.gameObject.activeSelf || crafting.gameObject.activeSelf ||
                                 skills.gameObject.activeSelf || pause.gameObject.activeSelf;

        private void Update()
        {
            if (ctx == null) { ctx = PlayerContext.Local; if (ctx == null) return; }
            var c = ctx.Controls;
            bool dead = ctx.Vitals.IsDead;

            if (c.Menu.WasPressedThisFrame())
            {
                var build = ctx.GetComponent<BuildMode>();
                if (pause.gameObject.activeSelf)
                {
                    if (pause.SettingsOpen) pause.HideSettings();
                    else SetPause(false);
                }
                else if (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || skills.gameObject.activeSelf) CloseAll();
                else if (build != null && build.Active) build.Cancel();
                else SetPause(true);
            }
            else if (!dead && !pause.gameObject.activeSelf)
            {
                if (c.Inventory.WasPressedThisFrame()) Toggle(inventory.gameObject);
                if (c.Crafting.WasPressedThisFrame()) Toggle(crafting.gameObject);
                if (c.Skills.WasPressedThisFrame()) Toggle(skills.gameObject);
            }
            if (dead && (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || skills.gameObject.activeSelf)) CloseAll();

            bool free = AnyPanel || death.Showing;
            ctx.InputBlocked = free;
            hud.ForceShowVitals(inventory.gameObject.activeSelf);
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        private void Toggle(GameObject panel)
        {
            bool open = !panel.activeSelf;
            CloseAll();
            if (open)
            {
                var build = ctx.GetComponent<BuildMode>();
                if (build != null && build.Active) build.Cancel();
                panel.SetActive(true);
            }
        }

        private void CloseAll()
        {
            inventory.gameObject.SetActive(false);
            crafting.gameObject.SetActive(false);
            skills.gameObject.SetActive(false);
        }

        private void SetPause(bool on)
        {
            pause.gameObject.SetActive(on);
            if (on) CloseAll();
            GameManager.Instance?.SetPaused(on);
        }

        private void OnDisable()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
