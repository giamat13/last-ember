using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#endif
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
        private TechnologyTreePanel technologyTree;
        private PauseMenu pause;
        private DeathScreen death;
        private SkillsPanel skills;
        private PlayerContext ctx;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private RectTransform debugCommandPanel;
        private TMP_InputField debugCommandInput;
#endif

        private void Awake()
        {
            var canvas = UIFactory.CreateCanvas("GameUI", 10);
            canvas.transform.SetParent(transform, false);
            hud = HUD.Create(canvas.transform);
            inventory = InventoryPanel.Create(canvas.transform);
            crafting = CraftingPanel.Create(canvas.transform, CloseAll);
            technologyTree = TechnologyTreePanel.Create(canvas.transform);
            skills = SkillsPanel.Create(canvas.transform);
            death = DeathScreen.Create(canvas.transform);
            pause = PauseMenu.Create(canvas.transform, () => SetPause(false));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            CreateDebugCommandPanel(canvas.transform);
#endif
        }

        private void Start()
        {
            var q = QualityManager.Instance;
            if (q != null && q.AutoPickedThisRun)
                GameEvents.Message(Loc.Format("msg.quality", Loc.Get("quality." + QualityManager.LevelNames[q.Level])));
        }

        private bool AnyPanel => inventory.gameObject.activeSelf || crafting.gameObject.activeSelf ||
                                 technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf || pause.gameObject.activeSelf
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                                 || (debugCommandPanel != null && debugCommandPanel.gameObject.activeSelf)
#endif
                                 ;

        private void Update()
        {
            if (ctx == null) { ctx = PlayerContext.Local; if (ctx == null) return; }
            var c = ctx.Controls;
            bool dead = ctx.Vitals.IsDead;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            var keyboard = Keyboard.current;
            if (debugCommandPanel != null && debugCommandPanel.gameObject.activeSelf)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                {
                    CloseDebugCommand();
                    ctx.InputBlocked = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    return;
                }
                if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                {
                    SubmitDebugCommand();
                    ctx.InputBlocked = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                    return;
                }

                ctx.InputBlocked = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

            if (!dead && !AnyPanel && !death.Showing && keyboard != null && keyboard.slashKey.wasPressedThisFrame)
                OpenDebugCommand();
#endif

            if (c.Menu.WasPressedThisFrame())
            {
                var build = ctx.GetComponent<BuildMode>();
                if (pause.gameObject.activeSelf)
                {
                    if (pause.SettingsOpen) pause.HideSettings();
                    else SetPause(false);
                }
                else if (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf) CloseAll();
                else if (build != null && build.Active) build.Cancel();
                else SetPause(true);
            }
            else if (!dead && !pause.gameObject.activeSelf)
            {
                if (c.Inventory.WasPressedThisFrame()) Toggle(inventory.gameObject);
                if (c.Crafting.WasPressedThisFrame()) Toggle(crafting.gameObject);
                if (c.TechnologyTree.WasPressedThisFrame()) Toggle(technologyTree.gameObject);
                if (c.Skills.WasPressedThisFrame()) Toggle(skills.gameObject);
            }
            if (dead && (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf)) CloseAll();

            bool free = AnyPanel || death.Showing;
            ctx.InputBlocked = free;
            hud.ForceShowVitals(inventory.gameObject.activeSelf);
            Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private void CreateDebugCommandPanel(Transform parent)
        {
            var background = UIFactory.Image("DebugCommand", parent, Color.white, UIFactory.PanelFrame);
            debugCommandPanel = background.rectTransform;
            debugCommandPanel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(680f, 164f));

            var title = UIFactory.Text("Title", debugCommandPanel, "DEBUG COMMAND", 25f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(-56f, 34f));
            var help = UIFactory.Text("Help", debugCommandPanel, "Enter a command  ·  Enter to run  ·  Esc to close", 16f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            help.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -25f), new Vector2(-56f, 30f));

            debugCommandInput = UIFactory.InputField("CommandField", debugCommandPanel, "give hide", 624f, 52f, 22f);
            ((RectTransform)debugCommandInput.transform).Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(-56f, 52f));
            debugCommandInput.characterLimit = 160;
            debugCommandInput.targetGraphic = debugCommandInput.GetComponent<Image>();
            debugCommandPanel.gameObject.SetActive(false);
        }

        private void OpenDebugCommand()
        {
            CloseAll();
            debugCommandInput.text = "";
            debugCommandPanel.gameObject.SetActive(true);
            debugCommandInput.ActivateInputField();
            debugCommandInput.Select();
        }

        private void CloseDebugCommand()
        {
            debugCommandInput.DeactivateInputField();
            debugCommandPanel.gameObject.SetActive(false);
        }

        private void SubmitDebugCommand()
        {
            string command = debugCommandInput.text.Trim();
            CloseDebugCommand();
            if (string.IsNullOrEmpty(command)) return;
            string[] parts = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2 || !string.Equals(parts[0], "give", StringComparison.OrdinalIgnoreCase) || parts.Length > 3)
            {
                GameEvents.Message(Loc.Get("debug.command.usage"), MessageKind.Denied);
                return;
            }
            int count = 1;
            if (parts.Length == 3 && (!int.TryParse(parts[2], out count) || count < 1 || count > 999))
            {
                GameEvents.Message(Loc.Get("debug.command.usage"), MessageKind.Denied);
                return;
            }
            string itemId = parts[1].ToLowerInvariant();
            var item = ctx.Bag.Database != null ? ctx.Bag.Database.Get(itemId) : null;
            if (item == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown", itemId), MessageKind.Denied);
                return;
            }
            int given = ctx.Bag.Give(item, count);
            if (given > 0) GameEvents.Message(Loc.Format("debug.command.given", given, item.displayName));
        }
#endif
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
            technologyTree.gameObject.SetActive(false);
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
