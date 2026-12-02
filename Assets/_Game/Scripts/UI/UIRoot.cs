using UnityEngine;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Globalization;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#endif
using LastEmber.AI;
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
            technologyTree = TechnologyTreePanel.Create(canvas.transform, CloseAll);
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
            var help = UIFactory.Text("Help", debugCommandPanel, "give  ·  unlock  ·  spawn  ·  skill    |    Enter to run  ·  Esc to close", 15f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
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
            if (parts.Length == 0) return;

            switch (parts[0].ToLowerInvariant())
            {
                case "give":
                    RunGiveCommand(parts);
                    break;
                case "unlock":
                    RunUnlockCommand(parts);
                    break;
                case "spawn":
                    RunSpawnCommand(parts);
                    break;
                case "skill":
                    RunSkillCommand(parts);
                    break;
                default:
                    GameEvents.Message(Loc.Get("debug.command.usage"), MessageKind.Denied);
                    break;
            }
        }

        private void RunGiveCommand(string[] parts)
        {
            if (parts.Length < 2 || parts.Length > 3)
            {
                GameEvents.Message(Loc.Get("debug.command.give.usage"), MessageKind.Denied);
                return;
            }

            int count = 1;
            if (parts.Length == 3 && (!int.TryParse(parts[2], out count) || count < 1 || count > 999))
            {
                GameEvents.Message(Loc.Get("debug.command.give.usage"), MessageKind.Denied);
                return;
            }

            string itemId = parts[1].ToLowerInvariant();
            var item = ctx.Bag.Database != null ? ctx.Bag.Database.Get(itemId) : null;
            if (item == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown.item", itemId), MessageKind.Denied);
                return;
            }

            int given = ctx.Bag.Give(item, count);
            if (given > 0) GameEvents.Message(Loc.Format("debug.command.given", given, item.displayName));
            else GameEvents.Message(Loc.Get("debug.command.give.failed"), MessageKind.Denied);
        }

        private void RunUnlockCommand(string[] parts)
        {
            if (parts.Length != 2)
            {
                GameEvents.Message(Loc.Get("debug.command.unlock.usage"), MessageKind.Denied);
                return;
            }

            var craftingSystem = ctx.GetComponent<CraftingSystem>();
            var recipe = craftingSystem != null && craftingSystem.Book != null
                ? craftingSystem.Book.FindRecipe(parts[1].ToLowerInvariant()) : null;
            if (recipe == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown.technology", parts[1]), MessageKind.Denied);
                return;
            }

            if (craftingSystem.Book.IsKnown(recipe))
            {
                GameEvents.Message(Loc.Format("debug.command.already.unlocked", recipe.displayName), MessageKind.Ambient);
                return;
            }

            var unlocked = craftingSystem.UnlockWithPrerequisites(recipe.id);
            if (unlocked.Count == 0)
            {
                GameEvents.Message(Loc.Get("debug.command.unlock.failed"), MessageKind.Denied);
                return;
            }

            GameEvents.Message(Loc.Format("debug.command.unlocked", recipe.displayName, unlocked.Count));
        }

        private void RunSkillCommand(string[] parts)
        {
            if (parts.Length != 5)
            {
                GameEvents.Message(Loc.Get("debug.command.skill.usage"), MessageKind.Denied);
                return;
            }

            string type = parts[1].ToLowerInvariant();
            string operation = parts[2].ToLowerInvariant();
            if ((type != "xp" && type != "level") || (operation != "add" && operation != "set"))
            {
                GameEvents.Message(Loc.Get("debug.command.skill.usage"), MessageKind.Denied);
                return;
            }

            if (!Enum.TryParse(parts[3], true, out Skill skill) ||
                !Enum.IsDefined(typeof(Skill), skill) ||
                !string.Equals(skill.ToString(), parts[3], StringComparison.OrdinalIgnoreCase))
            {
                GameEvents.Message(Loc.Format("debug.command.skill.unknown", parts[3]), MessageKind.Denied);
                return;
            }

            var model = ctx.Skills != null ? ctx.Skills.Model : null;
            if (model == null)
            {
                GameEvents.Message(Loc.Get("debug.command.skill.unavailable"), MessageKind.Denied);
                return;
            }

            string skillName = Loc.Get("skill." + skill);
            if (type == "xp")
            {
                if (!TryParseDebugNumber(parts[4], out float amount) ||
                    amount < -1000000f || amount > 1000000f ||
                    (operation == "add" && amount == 0f) ||
                    (operation == "set" && amount < 0f))
                {
                    GameEvents.Message(Loc.Get("debug.command.skill.xp.invalid"), MessageKind.Denied);
                    return;
                }

                if (operation == "add")
                {
                    model.AddXp(skill, amount);
                    GameEvents.Message(Loc.Format("debug.command.skill.xp.added",
                        amount, skillName, model.Xp(skill), model.Level(skill), model.MaxLevel(skill)));
                }
                else
                {
                    model.SetXp(skill, amount);
                    GameEvents.Message(Loc.Format("debug.command.skill.xp.set",
                        skillName, model.Xp(skill), model.Level(skill), model.MaxLevel(skill)));
                }
                return;
            }

            if (!int.TryParse(parts[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out int levelValue) ||
                (operation == "add" && levelValue == 0))
            {
                GameEvents.Message(Loc.Format("debug.command.skill.level.invalid", model.MaxLevel(skill)), MessageKind.Denied);
                return;
            }

            if (operation == "add")
            {
                if (!model.AddLevels(skill, levelValue))
                {
                    GameEvents.Message(Loc.Format("debug.command.skill.level.add.invalid",
                        levelValue, model.Level(skill), model.MaxLevel(skill)), MessageKind.Denied);
                    return;
                }

                GameEvents.Message(Loc.Format("debug.command.skill.level.added",
                    levelValue, skillName, model.Level(skill), model.MaxLevel(skill)));
            }
            else
            {
                if (levelValue < 0 || levelValue > model.MaxLevel(skill))
                {
                    GameEvents.Message(Loc.Format("debug.command.skill.level.invalid", model.MaxLevel(skill)), MessageKind.Denied);
                    return;
                }

                model.SetLevel(skill, levelValue);
                GameEvents.Message(Loc.Format("debug.command.skill.level.set",
                    skillName, model.Level(skill), model.MaxLevel(skill)));
            }
        }

        private void RunSpawnCommand(string[] parts)
        {
            if (parts.Length < 2)
            {
                GameEvents.Message(Loc.Get("debug.command.spawn.usage"), MessageKind.Denied);
                return;
            }

            Vector3 target;
            if (parts.Length == 2)
            {
                Vector3 forward = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                target = ctx.transform.position + forward.normalized * 5f;
            }
            else if (string.Equals(parts[2], "distance", StringComparison.OrdinalIgnoreCase))
            {
                if ((parts.Length != 4 && parts.Length != 6) ||
                    !TryParseDebugNumber(parts[3], out float distance) || distance < 1f || distance > 100f)
                {
                    GameEvents.Message(Loc.Get("debug.command.spawn.distance.usage"), MessageKind.Denied);
                    return;
                }

                float directionAngle = UnityEngine.Random.Range(0f, 360f);
                if (parts.Length == 6)
                {
                    if (!string.Equals(parts[4], "direction", StringComparison.OrdinalIgnoreCase) ||
                        !TryParseDebugNumber(parts[5], out directionAngle))
                    {
                        GameEvents.Message(Loc.Get("debug.command.spawn.distance.usage"), MessageKind.Denied);
                        return;
                    }
                }

                Vector3 forward = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                forward.Normalize();
                Vector3 direction = Quaternion.AngleAxis(directionAngle, Vector3.up) * forward;
                target = ctx.transform.position + direction * distance;
            }
            else if (string.Equals(parts[2], "at", StringComparison.OrdinalIgnoreCase))
            {
                if (parts.Length != 6 ||
                    !TryParseDebugNumber(parts[3], out float x) ||
                    !TryParseDebugNumber(parts[4], out float y) ||
                    !TryParseDebugNumber(parts[5], out float z))
                {
                    GameEvents.Message(Loc.Get("debug.command.spawn.position.usage"), MessageKind.Denied);
                    return;
                }
                target = new Vector3(x, y, z);
            }
            else
            {
                GameEvents.Message(Loc.Get("debug.command.spawn.usage"), MessageKind.Denied);
                return;
            }

            var spawner = FindObjectOfType<AnimalSpawner>();
            if (spawner == null)
            {
                GameEvents.Message(Loc.Get("debug.command.spawn.unavailable"), MessageKind.Denied);
                return;
            }

            if (!spawner.TrySpawnDebug(parts[1], target, out var animal, out string error))
            {
                GameEvents.Message(Loc.Format("debug.command.spawn.failed", error), MessageKind.Denied);
                return;
            }

            Vector3 position = animal.transform.position;
            GameEvents.Message(Loc.Format("debug.command.spawned",
                animal.Definition.displayName, position.x, position.y, position.z));
        }

        private static bool TryParseDebugNumber(string value, out float number) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            !float.IsNaN(number) && !float.IsInfinity(number);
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
