using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using LastEmber.AI;
using LastEmber.Building;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using LastEmber.Survival;

namespace LastEmber.UI
{
    /// <summary>
    /// Builds the in-game interface and owns the keys that open it: Tab (bag), C (ideas), Esc (close / pause).
    /// Locks the mouse while playing and frees it while a screen is open.
    /// </summary>
    public class UIRoot : MonoBehaviour
    {
        private HUD hud;
        private TouchControls touch;
        private InventoryPanel inventory;
        private CraftingPanel crafting;
        private TechnologyTreePanel technologyTree;
        private PauseMenu pause;
        private DeathScreen death;
        private SkillsPanel skills;
        private LearnEmberPanel learn;
        private CharacterCreator creator;
        private CarvingPanel carving;
        private StorePanel store;
        private BrewPanel brew;
        private PersonPanel person;
        private Image steamFog;
        private TutorialPanel tutorial;
        private PlayerContext ctx;
        private RectTransform debugCommandPanel;
        private TMP_InputField debugCommandInput;
        private TextMeshProUGUI debugSuggestionText;
        private bool applyingAutocomplete;
        private bool autocompleteActive;
        private string autocompleteBaseText;
        private string[] autocompleteMatches;
        private int autocompleteTokenStart, autocompleteTokenEnd, autocompleteIndex = -1;
        private RectTransform cheatHistoryPanel;
        private RectTransform cheatHistoryContent;
        private TextMeshProUGUI cheatHistoryBody;
        private ScrollRect cheatHistoryScroll;

        private void Awake()
        {
            var canvas = UIFactory.CreateCanvas("GameUI", 10);
            canvas.transform.SetParent(transform, false);
            hud = HUD.Create(canvas.transform);
            touch = TouchControls.Create(canvas.transform);
            inventory = InventoryPanel.Create(canvas.transform);
            crafting = CraftingPanel.Create(canvas.transform, CloseAll);
            technologyTree = TechnologyTreePanel.Create(canvas.transform, CloseAll);
            skills = SkillsPanel.Create(canvas.transform);
            learn = LearnEmberPanel.Create(canvas.transform, CloseLearnEmber);
            carving = CarvingPanel.Create(canvas.transform);
            store = StorePanel.Create(canvas.transform);
            GameEvents.OnCarvingRequested += OpenCarving;
            brew = BrewPanel.Create(canvas.transform);
            GameEvents.OnTeaRequested += OpenBrew;
            GameEvents.OnStoreRequested += OpenStore;
            person = PersonPanel.Create(canvas.transform);
            LastEmber.AI.PersonBrain.OnTalk += OpenPerson;
            LastEmber.Net.CoopTrade.OnOpen += OpenFriend;
            // steam over the eyes after a hot drink (#28)
            steamFog = UIFactory.Image("SteamFog", canvas.transform, new Color(1f, 1f, 1f, 0f));
            steamFog.rectTransform.Stretch();
            steamFog.transform.SetAsFirstSibling();
            GameEvents.OnCommandFromPlayer += RunCommandFrom;
            GameEvents.OnStoneShapeRequested += OpenStoneShape;
            tutorial = TutorialPanel.Create(canvas.transform); // over the bag and crafting, under the menus
            TradePopup.Create(canvas.transform);
            death = DeathScreen.Create(canvas.transform);
            creator = CharacterCreator.Create(canvas.transform);
            pause = PauseMenu.Create(canvas.transform, () => SetPause(false), tutorial);
            CreateDebugCommandPanel(canvas.transform);
            CreateCheatHistoryPanel(canvas.transform);
            touch.CreateClose(canvas.transform);
        }

        private void OnEnable()
        {
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnCue += OnLearnCue;
            GameEvents.OnFireLit += OnLearnFireLit;
            GameEvents.OnItemCrafted += OnLearnItemCrafted;
            GameEvents.OnItemCollected += OnLearnItemCollected;
            GameEvents.OnInventoryChanged += OnLearnInventoryChanged;
            GameEvents.OnRecipeLearned += OnLearnRecipe;
            GameEvents.OnNewDay += OnLearnNewDay;
            GameEvents.OnNightStarted += OnLearnNight;
            GameEvents.OnSkillPractice += OnLearnSkill;
            GameEvents.OnStructureBuilt += OnLearnStructure;
            GameEvents.OnStructureChanged += OnLearnStructure;
        }

        private void OnDestroy()
        {
            GameEvents.OnCarvingRequested -= OpenCarving;
            GameEvents.OnTeaRequested -= OpenBrew;
            GameEvents.OnStoreRequested -= OpenStore;
            LastEmber.AI.PersonBrain.OnTalk -= OpenPerson;
            LastEmber.Net.CoopTrade.OnOpen -= OpenFriend;
            GameEvents.OnCommandFromPlayer -= RunCommandFrom;
            GameEvents.OnStoneShapeRequested -= OpenStoneShape;
        }

        private void OpenStoneShape(int size, int have, Action<bool[]> done)
        {
            if (death.Showing) return;
            CloseAll(); // the stone pile is started from the craft panel
            carving.Open(size, done, have);
        }

        private void OpenBrew(List<string> available, int max, Action<List<string>> done)
        {
            if (AnyPanel || death.Showing) return;
            brew.Open(available, max, done);
        }

        private void OpenStore(object contents)
        {
            if (AnyPanel || death.Showing) return;
            store.Open((LastEmber.Crafting.Inventory)contents);
        }

        private void OpenPerson(LastEmber.AI.PersonBrain who)
        {
            if (AnyPanel || death.Showing) return;
            person.Open(who);
        }

        private void OpenFriend(LastEmber.Net.CoopAvatar friend)
        {
            if (AnyPanel || death.Showing) return;
            person.Open(friend);
        }

        private void OpenCarving(int size, Action<bool[]> done)
        {
            if (AnyPanel || death.Showing) return;
            carving.Open(size, done);
        }

        private void Start()
        {
            var q = QualityManager.Instance;
            if (q != null && q.AutoPickedThisRun)
                GameEvents.Message(Loc.Format("msg.quality", Loc.Get("quality." + QualityManager.LevelNames[q.Level])));
        }

        /// <summary>The player's screen that is open now, or "" (the replay recording notes it).</summary>
        public string OpenScreen => inventory.gameObject.activeSelf ? "inventory" : crafting.gameObject.activeSelf ? "crafting"
            : technologyTree.gameObject.activeSelf ? "technology" : skills.gameObject.activeSelf ? "skills" : "";

        private bool AnyPanel => inventory.gameObject.activeSelf || crafting.gameObject.activeSelf ||
                                 technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf || learn.Showing || pause.gameObject.activeSelf ||
                                 carving.Showing || brew.Showing || store.Showing || person.Showing || creator.Showing ||
                                 (debugCommandPanel != null && debugCommandPanel.gameObject.activeSelf) ||
                                 (cheatHistoryPanel != null && cheatHistoryPanel.gameObject.activeSelf);

        private void Update()
        {
            if (ctx == null) { ctx = PlayerContext.Local; if (ctx == null) return; }
            var c = ctx.Controls;
            bool dead = ctx.Vitals.IsDead;
            var keyboard = Keyboard.current;
            bool console = (debugCommandPanel != null && debugCommandPanel.gameObject.activeSelf)
                           || (cheatHistoryPanel != null && cheatHistoryPanel.gameObject.activeSelf);
            tutorial.Tick(ctx, console || pause.gameObject.activeSelf || death.Showing || creator.Showing || learn.Showing || carving.Showing || brew.Showing || store.Showing ||
                person.Showing || (ctx.View != null && ctx.View.Filming),
                inventory.gameObject.activeSelf, technologyTree.gameObject.activeSelf, skills.gameObject.activeSelf);
            if (cheatHistoryPanel != null && cheatHistoryPanel.gameObject.activeSelf)
            {
                if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                    CloseCheatHistory();

                ctx.InputBlocked = true;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                return;
            }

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
                if (keyboard != null && keyboard.tabKey.wasPressedThisFrame)
                {
                    CompleteDebugCommand();
                    ctx.InputBlocked = true;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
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

            if (learn.Showing)
            {
                // The learning question must be solved before the world can resume.
                // Esc is intentionally ignored while this mandatory exercise is open.
            }
            else if (creator.Showing) { } // must finish: the world needs a look
            else if (c.Menu.WasPressedThisFrame() || (AnyPanel && Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
            {
                var build = ctx.GetComponent<BuildMode>();
                if (pause.gameObject.activeSelf)
                {
                    if (pause.SettingsOpen) pause.HideSettings();
                    else SetPause(false);
                }
                else if (carving.Showing) carving.Close(false);
                else if (brew.Showing) brew.Close(false);
                else if (store.Showing) store.Close();
                else if (person.Showing) person.Close();
                else if (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf) CloseAll();
                else if (build != null && build.Active) build.Cancel();
                else SetPause(true);
            }
            else if (!dead && !pause.gameObject.activeSelf && !crafting.Typing && !technologyTree.Typing)
            {
                if (c.Inventory.WasPressedThisFrame()) Toggle(inventory.gameObject);
                else if (c.Crafting.WasPressedThisFrame()) Toggle(crafting.gameObject);
                else if (AnyPanel && Gamepad.current != null && Gamepad.current.dpad.ReadValue() != Vector2.zero) { } // the d-pad moves between the buttons
                else if (c.TechnologyTree.WasPressedThisFrame()) Toggle(technologyTree.gameObject);
                else if (c.Skills.WasPressedThisFrame()) Toggle(skills.gameObject);
            }
            if (dead && carving.Showing) carving.Close(false);
            if (dead && brew.Showing) brew.Close(false);
            if (dead && person.Showing) person.Close();
            steamFog.color = new Color(0.92f, 0.93f, 0.94f, PlayerCups.SteamFog * 0.45f);

            if (dead && (inventory.gameObject.activeSelf || crafting.gameObject.activeSelf || technologyTree.gameObject.activeSelf || skills.gameObject.activeSelf)) CloseAll();

            if (!dead && !AnyPanel && !death.Showing)
                learn.TryOpenPending();

            GameSession.LocalAnswering = learn.Showing && LastEmber.Net.CoopNet.Online;
            bool free = AnyPanel || death.Showing;
            ctx.InputBlocked = free;
            hud.ForceShowVitals(inventory.gameObject.activeSelf);
            if (hud.gameObject.activeSelf == creator.Showing) hud.gameObject.SetActive(!creator.Showing); // a clear view of yourself
            touch.Tick(ctx, !free && !dead, AnyPanel && !creator.Showing && !learn.Showing && !death.Showing);
            // A locked pointer would take the touch buttons with it.
            Cursor.lockState = free || Loc.UsingTouch ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = free;
        }

        private void CreateDebugCommandPanel(Transform parent)
        {
            var background = UIFactory.Image("DebugCommand", parent, Color.white, UIFactory.PanelFrame);
            debugCommandPanel = background.rectTransform;
            debugCommandPanel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 208f));

            var title = UIFactory.Text("Title", debugCommandPanel, Loc.Get("debug.command.title"), 25f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(28f, -20f), new Vector2(-56f, 34f));
            var help = UIFactory.Text("Help", debugCommandPanel, "give · unlock · spawn · place · skill · time · biome · tp · health · warmth · hunger · thirst · rest · speed · burn · kick · ban · unban · tutorial · cheats  |  give <player> …  |  TAB", 13f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            help.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -25f), new Vector2(-56f, 28f));

            debugCommandInput = UIFactory.InputField("CommandField", debugCommandPanel, "give hide", 664f, 52f, 22f);
            ((RectTransform)debugCommandInput.transform).Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, 54f), new Vector2(-56f, 52f));
            debugCommandInput.characterLimit = 160;
            debugCommandInput.targetGraphic = debugCommandInput.GetComponent<Image>();
            debugCommandInput.onValueChanged.AddListener(OnDebugCommandChanged);

            debugSuggestionText = UIFactory.Text("Suggestions", debugCommandPanel, "", 14f, UIFactory.InkDim, TextAlignmentOptions.TopLeft);
            debugSuggestionText.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0f, 0f), new Vector2(28f, 14f), new Vector2(-56f, 30f));
            debugCommandPanel.gameObject.SetActive(false);
        }

        private void CreateCheatHistoryPanel(Transform parent)
        {
            var background = UIFactory.Image("CheatHistory", parent, new Color(0.96f, 0.94f, 0.88f, 1f), UIFactory.PanelFrame);
            cheatHistoryPanel = background.rectTransform;
            cheatHistoryPanel.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1040f, 760f));

            var title = UIFactory.Text("Title", cheatHistoryPanel, Loc.Get("debug.command.cheat.history.title"),
                27f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 3f;
            title.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, 1f), new Vector2(30f, -24f), new Vector2(-60f, 38f));

            var hint = UIFactory.Text("Hint", cheatHistoryPanel, Loc.Get("debug.command.cheat.history.hint"),
                15f, UIFactory.InkDim, TextAlignmentOptions.TopRight);
            hint.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(-60f, 30f));

            var viewport = UIFactory.Rect("HistoryViewport", cheatHistoryPanel);
            viewport.Anchor(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                new Vector2(0f, -18f), new Vector2(-64f, -132f));
            viewport.gameObject.AddComponent<RectMask2D>();

            cheatHistoryContent = UIFactory.Rect("HistoryContent", viewport);
            cheatHistoryContent.anchorMin = new Vector2(0f, 1f);
            cheatHistoryContent.anchorMax = new Vector2(1f, 1f);
            cheatHistoryContent.pivot = new Vector2(0.5f, 1f);
            cheatHistoryContent.anchoredPosition = Vector2.zero;
            cheatHistoryContent.sizeDelta = new Vector2(0f, 600f);

            cheatHistoryBody = UIFactory.Text("HistoryText", cheatHistoryContent, "", 18f, UIFactory.Ink, TextAlignmentOptions.TopLeft);
            cheatHistoryBody.rectTransform.anchorMin = new Vector2(0f, 1f);
            cheatHistoryBody.rectTransform.anchorMax = new Vector2(1f, 1f);
            cheatHistoryBody.rectTransform.pivot = new Vector2(0f, 1f);
            cheatHistoryBody.rectTransform.anchoredPosition = new Vector2(16f, -12f);
            cheatHistoryBody.rectTransform.sizeDelta = new Vector2(-32f, 570f);
            cheatHistoryBody.textWrappingMode = TextWrappingModes.Normal;
            cheatHistoryBody.lineSpacing = 5f;

            cheatHistoryScroll = viewport.gameObject.AddComponent<ScrollRect>();
            cheatHistoryScroll.viewport = viewport;
            cheatHistoryScroll.content = cheatHistoryContent;
            cheatHistoryScroll.horizontal = false;
            cheatHistoryScroll.vertical = true;
            cheatHistoryScroll.movementType = ScrollRect.MovementType.Clamped;
            cheatHistoryScroll.scrollSensitivity = 36f;
            cheatHistoryScroll.verticalNormalizedPosition = 1f;
            cheatHistoryPanel.gameObject.SetActive(false);
        }

        private void OpenDebugCommand()
        {
            CloseAll();
            autocompleteActive = false;
            autocompleteMatches = null;
            autocompleteIndex = -1;
            debugCommandInput.SetTextWithoutNotify("");
            debugCommandPanel.gameObject.SetActive(true);
            RefreshDebugSuggestions();
            debugCommandInput.ActivateInputField();
            debugCommandInput.Select();
        }

        private void CloseDebugCommand()
        {
            debugCommandInput.DeactivateInputField();
            debugCommandPanel.gameObject.SetActive(false);
            autocompleteActive = false;
            autocompleteMatches = null;
            debugSuggestionText.text = "";
        }

        private void OnDebugCommandChanged(string value)
        {
            if (applyingAutocomplete) return;
            autocompleteActive = false;
            autocompleteMatches = null;
            autocompleteIndex = -1;
            RefreshDebugSuggestions();
        }

        private void RefreshDebugSuggestions()
        {
            if (debugSuggestionText == null || debugCommandInput == null) return;
            if (autocompleteActive)
            {
                RenderAutocompleteMatches();
                return;
            }

            GetDebugCompletions(debugCommandInput.text, out _, out _, out _, out string[] matches);
            if (matches.Length == 0)
            {
                debugSuggestionText.text = "";
                return;
            }

            var preview = new List<string>();
            for (int i = 0; i < Mathf.Min(matches.Length, 6); i++) preview.Add(matches[i]);
            debugSuggestionText.text = "TAB: " + string.Join("   ·   ", preview);
        }

        private void RenderAutocompleteMatches()
        {
            if (autocompleteMatches == null || autocompleteMatches.Length == 0)
            {
                debugSuggestionText.text = "";
                return;
            }

            var shown = new List<string>();
            int count = Mathf.Min(autocompleteMatches.Length, 6);
            for (int i = 0; i < count; i++)
            {
                int index = (autocompleteIndex + i) % autocompleteMatches.Length;
                string value = autocompleteMatches[index];
                shown.Add(index == autocompleteIndex ? "<color=#E58A43><b>" + value + "</b></color>" : value);
            }
            debugSuggestionText.text = "TAB: " + string.Join("   ·   ", shown);
        }

        private void CompleteDebugCommand()
        {
            if (debugCommandInput.caretPosition != debugCommandInput.text.Length) return;

            if (!autocompleteActive)
            {
                autocompleteBaseText = debugCommandInput.text;
                GetDebugCompletions(autocompleteBaseText, out autocompleteTokenStart,
                    out autocompleteTokenEnd, out _, out autocompleteMatches);
                autocompleteIndex = -1;
                autocompleteActive = autocompleteMatches.Length > 0;
                if (!autocompleteActive) return;
            }

            autocompleteIndex = (autocompleteIndex + 1) % autocompleteMatches.Length;
            string completed = autocompleteBaseText.Substring(0, autocompleteTokenStart) +
                               autocompleteMatches[autocompleteIndex] +
                               autocompleteBaseText.Substring(autocompleteTokenEnd);
            if (completed.Length == 0 || !char.IsWhiteSpace(completed[completed.Length - 1]))
                completed += " ";

            applyingAutocomplete = true;
            debugCommandInput.SetTextWithoutNotify(completed);
            debugCommandInput.caretPosition = completed.Length;
            applyingAutocomplete = false;
            RenderAutocompleteMatches();
        }

        private void GetDebugCompletions(string input, out int tokenStart, out int tokenEnd,
            out string prefix, out string[] matches)
        {
            input = input ?? "";
            bool trailingSpace = input.Length > 0 && char.IsWhiteSpace(input[input.Length - 1]);
            tokenEnd = input.Length;
            tokenStart = trailingSpace ? input.Length : input.LastIndexOfAny(new[] { ' ', '\t', '\r', '\n' }) + 1;
            prefix = input.Substring(tokenStart, tokenEnd - tokenStart);
            if (tokenStart == 0 && prefix.StartsWith("/")) { tokenStart = 1; prefix = prefix.Substring(1); } // "/afk" completes like "afk"

            string prior = input.Substring(0, tokenStart).TrimStart('/');
            string[] tokens = prior.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var options = new List<string>();

            var names = new List<string>(LastEmber.Net.CoopAvatar.Names());
            if (tokens.Length >= 2 && !NoTargetCommands.Contains(tokens[0].ToLowerInvariant()) &&
                names.Exists(n => n.Equals(tokens[1], StringComparison.OrdinalIgnoreCase)))
            {
                var without = new List<string>(tokens);
                without.RemoveAt(1);
                tokens = without.ToArray();
            }
            else if (tokens.Length == 1 && !NoTargetCommands.Contains(tokens[0].ToLowerInvariant()))
                options.AddRange(names);

            if (tokens.Length == 0)
                options.AddRange(new[] { "give", "unlock", "spawn", "place", "skill", "time", "cheats", "cheat", "biome", "find", "season", "freeze", "tp", "health", "warmth", "hunger", "thirst", "rest", "human", "speed", "burn", "fog", "weather", "snow", "call", "smoke", "vision", "aim", "afk", "pvp", "op", "deop", "kick", "ban", "unban", "tutorial", "wolf", "person", "wound", "leg", "tea", "immortal", "area", "difficulty", "christmas", "rare", "revive", "painting" });
            else if (tokens.Length == 1)
            {
                string command = tokens[0].ToLowerInvariant();
                if (command == "painting")
                    options.Add("add");
                else if (command == "revive")
                    options.Add("pup");
                else if (command == "wolf")
                    options.AddRange(LastEmber.AI.CompanionOrders.Words);
                else if (command == "person")
                    options.AddRange(LastEmber.AI.Tribe.Words);
                else if (command == "time")
                    options.AddRange(new[] { "morning", "day", "evening", "night" });
                else if (command == "speed")
                    options.AddRange(new[] { "0.25", "0.5", "1", "2", "5", "10", "50", "100" });
                else if (command == "give" && ctx != null && ctx.Bag.Database != null)
                {
                    options.Add("ingredients");
                    options.Add("tea");
                    foreach (var item in ctx.Bag.Database.items)
                        if (item != null && !string.IsNullOrWhiteSpace(item.id))
                        {
                            // the id only: the shown name still works when typed, but listing both looked like two items
                            options.Add(item.id);
                        }
                }
                else if (command == "unlock" && ctx != null && ctx.Bag.Database != null)
                {
                    options.Add("all");
                    foreach (var recipe in ctx.Bag.Database.recipes)
                        if (recipe != null && !string.IsNullOrWhiteSpace(recipe.id)) options.Add(recipe.id);
                }
                else if (command == "place")
                    options.AddRange(PlaceableThings().Keys);
                else if (command == "spawn")
                {
                    var animals = FindObjectOfType<AnimalSpawner>();
                    if (animals != null) options.AddRange(animals.DebugIds);
                    var fish = FindObjectOfType<FishSpawner>();
                    if (fish != null) options.AddRange(fish.DebugIds);
                    options.Add("bird");
                    options.Add("person");
                }
                else if (command == "skill")
                    options.AddRange(new[] { "xp", "level" });
                else if (command == "biome")
                    { options.AddRange(Enum.GetNames(typeof(LastEmber.World.Biome))); options.Add("visual"); }
                else if (command == "tp")
                    options.AddRange(new[] { "10", "100", "1000" });
                else if (command == "find")
                    options.AddRange(FindPlaces);
                else if (command == "season")
                    options.AddRange(new[] { "spring", "summer", "autumn", "winter" });
                else if (command == "freeze")
                    options.AddRange(new[] { "on", "off", "auto" });
                else if (IsNeedCommand(command))
                    options.AddRange(new[] { "add", "set" });
                else if (command == "cheat")
                    options.AddRange(new[] { "hist", "history" });
                else if (command == "human")
                    options.AddRange(Enum.GetNames(typeof(HumanSpecies)));
                else if (command == "difficulty")
                    options.AddRange(Enum.GetNames(typeof(Difficulty)));
                else if (command == "christmas")
                    options.AddRange(new[] { "status", "on", "off", "auto", "gift", "date", "reset" });
                else if (command == "rare")
                    options.AddRange(new[] { "status", "midnight", "moon", "eclipse", "eclipse+", "ember" });
                else if (command == "fog")
                    options.AddRange(new[] { "set", "reset" });
                else if (command == "weather")
                    options.AddRange(new[] { "auto", "clear", "snow", "blizzard", "storm", "wind", "cloudy", "rain", "fog", "thunder", "flood" });
                else if (command == "snow")
                    options.AddRange(new[] { "set", "add", "reset" });
                else if (command == "call")
                    options.AddRange(new[] { "shout", "whistle", "hear" });
                else if (command == "afk" || command == "pvp" || command == "aim")
                    options.AddRange(new[] { "on", "off" });
                else if (command == "leg")
                    options.AddRange(new[] { "break", "splint", "heal" });
                else if (command == "tea")
                    options.AddRange(new[] { "heat", "ice" });
                else if (command == "immortal")
                    options.AddRange(new[] { "on", "off" });
                else if (command == "wound")
                    options.AddRange(new[] { "infect", "clear" });
                else if (command == "tutorial")
                    options.AddRange(new[] { "start", "next", "end" });
                else if (command == "kick" || command == "ban" || command == "unban")
                {
                    if (command == "ban") options.Add("list");
                    foreach (var p in LastEmber.Net.CoopPermissions.Players)
                        if (command != "unban" || p.banned) options.Add(p.name);
                }
            }
            else if (tokens.Length >= 2 && tokens.Length <= 4 && tokens[0].Equals("give", StringComparison.OrdinalIgnoreCase)
                     && tokens[1].Equals("tea", StringComparison.OrdinalIgnoreCase) && TeaSettings.Current != null)
            {
                foreach (var ing in TeaSettings.Current.ingredients) if (ing.item != null) options.Add(ing.item.id);
            }
            else if (tokens.Length == 2 && tokens[0].Equals("tea", StringComparison.OrdinalIgnoreCase))
                options.AddRange(new[] { "set", "add" });
            else if (tokens.Length == 2)
            {
                string command = tokens[0].ToLowerInvariant();
                if (command == "spawn")
                    options.AddRange(new[] { "distance", "at" });
                else if (command == "christmas" && tokens[1].Equals("date", StringComparison.OrdinalIgnoreCase))
                    options.AddRange(new[] { "real", DateTime.Now.Year + "-12-20", DateTime.Now.Year + "-12-24 18:00", DateTime.Now.Year + "-12-25", DateTime.Now.Year + "-12-31 23:55" });
                else if (command == "rare" && tokens[1].Equals("ember", StringComparison.OrdinalIgnoreCase))
                    options.AddRange(new[] { "100", "500" });
                else if (command == "skill")
                    options.AddRange(new[] { "add", "set" });
                else if (command == "biome" && tokens[1].Equals("visual", StringComparison.OrdinalIgnoreCase))
                    options.AddRange(new[] { "on", "off" });
                else if (command == "biome" || command == "find")
                    options.Add("tp");
                else if (command == "tp")
                    options.AddRange(new[] { "n", "ne", "e", "se", "s", "sw", "w", "nw", "0", "90", "180", "270" });
                else if (command == "give" && tokens[1].ToLowerInvariant() == "ingredients" && ctx != null && ctx.Bag.Database != null)
                    foreach (var recipe in ctx.Bag.Database.recipes)
                        if (recipe != null && !string.IsNullOrWhiteSpace(recipe.id)) options.Add(recipe.id);
            }
            else if (tokens.Length == 3 && tokens[0].Equals("skill", StringComparison.OrdinalIgnoreCase) &&
                     (tokens[1].Equals("xp", StringComparison.OrdinalIgnoreCase) ||
                      tokens[1].Equals("level", StringComparison.OrdinalIgnoreCase)) &&
                     (tokens[2].Equals("add", StringComparison.OrdinalIgnoreCase) ||
                      tokens[2].Equals("set", StringComparison.OrdinalIgnoreCase)))
                options.AddRange(Enum.GetNames(typeof(Skill)));

            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var filtered = new List<string>();
            foreach (string option in options)
                if (!string.IsNullOrWhiteSpace(option) && option.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && unique.Add(option))
                    filtered.Add(option);
            filtered.Sort(StringComparer.OrdinalIgnoreCase);
            // then anything containing what was typed ("salmon" finds fish_salmon, raw_salmon, smoked_salmon...)
            var inside = new List<string>();
            if (prefix.Length > 0)
                foreach (string option in options)
                    if (!string.IsNullOrWhiteSpace(option) && option.IndexOf(prefix, StringComparison.OrdinalIgnoreCase) > 0 && unique.Add(option))
                        inside.Add(option);
            inside.Sort(StringComparer.OrdinalIgnoreCase);
            filtered.AddRange(inside);
            matches = filtered.ToArray();
        }

        private void CreateCheatHistoryText()
        {
            var manager = GameManager.Instance;
            var entries = manager != null ? manager.CheatHistory : null;
            if (entries == null || entries.Count == 0)
            {
                cheatHistoryBody.text = Loc.Get("debug.command.cheat.history.none");
                cheatHistoryContent.sizeDelta = new Vector2(0f, 120f);
                cheatHistoryBody.rectTransform.sizeDelta = new Vector2(-32f, 96f);
                return;
            }

            var text = new StringBuilder();
            for (int i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry == null) continue;
                text.Append('#').Append(i + 1).Append("  ")
                    .Append(entry.realDateTime).Append("  ·  DAY ").Append(entry.gameDay)
                    .Append(" (").Append(entry.gameTime).AppendLine(")");
                text.Append("    ").AppendLine(entry.command);
                text.AppendLine();
            }

            float height = Mathf.Max(620f, entries.Count * 80f + 24f);
            cheatHistoryBody.text = text.ToString();
            cheatHistoryContent.sizeDelta = new Vector2(0f, height);
            cheatHistoryBody.rectTransform.sizeDelta = new Vector2(-32f, height - 24f);
        }

        private void OpenCheatHistory()
        {
            CloseAll();
            CreateCheatHistoryText();
            cheatHistoryPanel.gameObject.SetActive(true);
            cheatHistoryScroll.verticalNormalizedPosition = 1f;
        }

        private void CloseCheatHistory()
        {
            cheatHistoryPanel.gameObject.SetActive(false);
        }

        private void SubmitDebugCommand()
        {
            string command = debugCommandInput.text.Trim();
            CloseDebugCommand();
            RunCommand(command, false);
        }

        // Commands about the whole world, or that already take a name of their own.
        private static readonly HashSet<string> NoTargetCommands = new HashSet<string>
            { "wolf", "person", "cheats", "cheat", "afk", "pvp", "op", "deop", "kick", "ban", "unban" };

        private void RunCommandFrom(string who, string line)
        {
            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0 || NoTargetCommands.Contains(parts[0].TrimStart('/').ToLowerInvariant())) return;
            GameEvents.Message(Loc.Format("command.from", who, line));
            RunCommand(line, true);
        }

        /// <summary>forced: another player with cheats sent it, so this player needs none of their own.</summary>
        private void RunCommand(string command, bool forced)
        {
            if (string.IsNullOrEmpty(command)) return;

            string[] parts = command.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;

            string commandName = parts[0].TrimStart('/').ToLowerInvariant();
            var target = parts.Length >= 2 && !NoTargetCommands.Contains(commandName) ? LastEmber.Net.CoopAvatar.Named(parts[1]) : null;
            if (target != null)
            {
                var rest = new List<string>(parts);
                rest.RemoveAt(1);
                string line = string.Join(" ", rest);
                if (target.IsOwner) RunCommand(line, forced);
                else if (!GameSession.CheatsAllowed()) GameEvents.Message(Loc.Get("cheat.denied"), MessageKind.Denied);
                else
                {
                    LastEmber.Net.CoopAvatar.RunOn(target, line);
                    GameEvents.Message(Loc.Format("command.sent", target.PlayerName));
                }
                return;
            }

            if (commandName == "cheats")
            {
                RunCheatsStatus(parts);
                return;
            }
            if (commandName == "cheat")
            {
                if (parts.Length == 2 &&
                    (parts[1].Equals("hist", StringComparison.OrdinalIgnoreCase) ||
                     parts[1].Equals("history", StringComparison.OrdinalIgnoreCase)))
                    OpenCheatHistory();
                else
                    GameEvents.Message(Loc.Get("debug.command.cheat.usage"), MessageKind.Denied);
                return;
            }

            if (commandName == "tutorial")
            {
                // not a cheat: anyone may replay or leave the guide
                string arg = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
                if (arg == "start") tutorial.Begin();
                else if (arg == "next") tutorial.SkipStep();
                else if (arg == "end") tutorial.End();
                else GameEvents.Message(Loc.Get("tutorial.usage"), MessageKind.Denied);
                return;
            }

            if (commandName == "wolf")
            {
                LastEmber.AI.CompanionOrders.Run(parts); // an order to your wolf, not a cheat
                return;
            }

            if (commandName == "person")
            {
                LastEmber.AI.Tribe.Run(parts); // orders are free; it checks its own cheats
                return;
            }

            if (commandName == "afk")
            {
                if (!LastEmber.Net.CoopNet.IsHost) GameEvents.Message(Loc.Get("afk.nothost"), MessageKind.Denied);
                else if (parts.Length == 1 || parts[1] == "on" || parts[1] == "off") GameEvents.AfkRequested(parts.Length == 1 || parts[1] == "on");
                else GameEvents.Message(Loc.Get("afk.usage"), MessageKind.Denied);
                return;
            }
            if (commandName == "pvp")
            {
                if (parts.Length == 2 && (parts[1] == "on" || parts[1] == "off")) GameEvents.PvpRequested(parts[1] == "on");
                else GameEvents.Message(Loc.Get("pvp.usage"), MessageKind.Denied);
                return;
            }
            if (commandName == "kick" || commandName == "ban" || commandName == "unban")
            {
                if (commandName == "ban" && parts.Length == 2 && parts[1] == "list") GameEvents.ModerationRequested("list", "", "");
                else if (parts.Length >= 2) GameEvents.ModerationRequested(commandName, parts[1], string.Join(" ", parts, 2, parts.Length - 2));
                else GameEvents.Message(Loc.Get("mod.usage"), MessageKind.Denied);
                return;
            }
            if (commandName == "op" || commandName == "deop")
            {
                if (parts.Length == 2) GameEvents.OpRequested(parts[1], commandName == "op");
                else GameEvents.Message(Loc.Get("op.usage"), MessageKind.Denied);
                return;
            }
            if (!forced && !GameSession.CheatsAllowed())
            {
                GameEvents.Message(Loc.Get("cheat.denied"), MessageKind.Denied);
                return;
            }

            Action<string[]> run;
            switch (commandName)
            {
                case "give": run = RunGiveCommand; break;
                case "unlock": run = RunUnlockCommand; break;
                case "spawn": run = RunSpawnCommand; break;
                case "area": run = _ => GameEvents.Message(FindObjectOfType<AnimalSpawner>()?.DescribeArea() ?? "no spawner"); break;
                case "place": run = RunPlaceCommand; break;
                case "skill": run = RunSkillCommand; break;
                case "time": run = RunTimeCommand; break;
                case "fog": run = RunFogCommand; break;
                case "weather": run = RunWeatherCommand; break;
                case "snow": run = RunSnowCommand; break;
                case "call": run = RunCallCommand; break;
                case "smoke": run = RunSmokeCommand; break;
                case "biome": run = RunBiomeCommand; break;
                case "tp": run = RunTeleportCommand; break;
                case "season": run = RunSeasonCommand; break;
                case "find": run = RunFindCommand; break;
                case "freeze": run = RunFreezeCommand; break;
                case "health": case "warmth": case "hunger": case "thirst": case "rest": run = RunNeedCommand; break;
                case "speed": run = RunSpeedCommand; break;
                case "wound": run = RunWoundCommand; break;
                case "immortal": run = RunImmortalCommand; break;
                case "revive": run = RunReviveCommand; break;
                case "leg": run = RunLegCommand; break;
                case "tea": run = RunTeaCommand; break;
                case "painting": run = RunPaintingCommand; break;
                case "human": run = RunHumanCommand; break;
                case "difficulty": run = RunDifficultyCommand; break;
                case "christmas": run = RunChristmasCommand; break;
                case "rare": run = RunRareCommand; break;
                case "burn": run = RunBurnCommand; break;
                case "aim": run = RunAimCommand; break;
                case "vision": run = _ => { if (ctx != null && ctx.TryGetComponent<PlayerVision>(out var v)) v.Begin(); }; break;
                default: GameEvents.Message(Loc.Get("debug.command.usage"), MessageKind.Denied); return;
            }

            // Every command except "cheats" / "cheat history" turns CHEATS ON, so a new command counts too.
            GameManager.Instance?.RecordCheat(command);
            run(parts);
            // Persist the CHEATS ON flag and history immediately after the command has run.
            GameManager.Instance?.Autosave();
        }

        private void RunCheatsStatus(string[] parts)
        {
            if (parts.Length != 1)
            {
                GameEvents.Message(Loc.Get("debug.command.usage"), MessageKind.Denied);
                return;
            }

            var manager = GameManager.Instance;
            var last = manager != null ? manager.LastCheat : null;
            if (last == null)
            {
                GameEvents.Message(Loc.Get("debug.command.cheats.none"), MessageKind.Ambient);
                return;
            }

            GameEvents.Message(Loc.Format("debug.command.cheats.last",
                last.realDateTime, last.gameDay, last.gameTime, last.command), MessageKind.Ambient);
        }

        private void RunGiveCommand(string[] parts)
        {
            // before the count check: the third word is a recipe here, not a number
            if (parts.Length >= 2 && parts[1].ToLowerInvariant() == "ingredients") { GiveIngredients(parts); return; }
            if (parts.Length >= 2 && parts[1].ToLowerInvariant() == "tea") { GiveTea(parts); return; }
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
            // also by the name shown in game, spaces as underscores ("raw_salmon" = "Raw salmon")
            if (item == null && ctx.Bag.Database != null)
                foreach (var it in ctx.Bag.Database.items)
                    if (it != null && it.displayName != null && it.displayName.ToLowerInvariant().Replace(' ', '_') == itemId) item = it;
            if (item == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown.item", itemId), MessageKind.Denied);
                return;
            }

            int given = ctx.Bag.Give(item, count);
            if (given > 0) GameEvents.Message(Loc.Format("debug.command.given", given, item.Title));
            else GameEvents.Message(Loc.Get("debug.command.give.failed"), MessageKind.Denied);
        }

        /// <summary>give tea [herb] [herb] [herb]: a fired clay cup of fresh, steeped tea (no herbs: hot water).</summary>
        private void GiveTea(string[] parts)
        {
            var db = ctx.Bag.Database;
            var tea = db != null ? db.Tea : null;
            var cup = db != null ? db.Get("clay_cup") : null;
            var herbs = new List<string>();
            for (int i = 2; i < parts.Length; i++)
            {
                string id = parts[i].ToLowerInvariant();
                if (tea == null || tea.Find(id) == null) { GameEvents.Message(Loc.Format("debug.command.unknown.item", id), MessageKind.Denied); return; }
                herbs.Add(id);
            }
            if (cup == null || herbs.Count > tea.maxIngredients || ctx.Bag.Give(cup, 1) <= 0)
            {
                GameEvents.Message(Loc.Get("debug.command.tea.usage"), MessageKind.Denied);
                return;
            }
            var inv = ctx.Bag.Inventory;
            for (int i = inv.SlotCount - 1; i >= 0; i--)
            {
                var st = inv[i];
                if (st == null || st.item != cup || st.cup.filled) continue;
                st.cup = new CupState { filled = true, heatC = tea.brewHeatC, boiled = true, contents = TeaModel.Join(herbs),
                    brewedAtHour = GameClock.TotalHours - tea.steepMinutes / 60.0 };
                break;
            }
            GameEvents.InventoryChanged();
            GameEvents.Message(Loc.Format("debug.command.given", 1, TeaModel.Name(new ItemStack(cup, 1, 0) { cup = new CupState { filled = true, contents = TeaModel.Join(herbs) } })));
        }

        /// <summary>tea heat|ice set|add &lt;n&gt;: the held cup's heat (°C) or ice (0-1).</summary>
        private void RunPaintingCommand(string[] parts)
        {
            var stats = Paintings.Current;
            var painting = parts.Length == 3 && parts[1] == "add" ? System.Array.Find(Paintings.All, p => p.Id == parts[2].ToLowerInvariant()) : null;
            if (painting == null || stats == null) { GameEvents.Message(Loc.Get("debug.command.painting.usage"), MessageKind.Denied); return; }
            if (!stats.painted.Contains(painting.Id)) stats.painted.Add(painting.Id);
        }

        private void RunTeaCommand(string[] parts)
        {
            var held = ctx.Equipment.HeldStack;
            if (parts.Length != 4 || !float.TryParse(parts[3], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float n)
                || (parts[1] != "heat" && parts[1] != "ice") || (parts[2] != "set" && parts[2] != "add"))
            {
                GameEvents.Message(Loc.Get("debug.command.tea.usage"), MessageKind.Denied);
                return;
            }
            if (held == null || !held.item.isCup || !held.cup.filled) { GameEvents.Message(Loc.Get("msg.cup.empty"), MessageKind.Denied); return; }
            var c = held.cup;
            if (parts[1] == "heat") c.heatC = parts[2] == "set" ? n : c.heatC + n;
            else c.ice01 = Mathf.Clamp01(parts[2] == "set" ? n : c.ice01 + n);
            GameEvents.Message($"{TeaModel.Name(held)}: {c.heatC:0.#}°C, ice {c.ice01:0.##}");
        }

        /// <summary>give ingredients &lt;recipe&gt; [times]: everything a recipe uses, tools included.</summary>
        private void GiveIngredients(string[] parts)
        {
            var recipe = parts.Length >= 3 && ctx.Bag.Database != null
                ? ctx.Bag.Database.recipes.Find(r => r != null && r.id == parts[2].ToLowerInvariant()) : null;
            if (recipe == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown.item", parts.Length >= 3 ? parts[2] : ""), MessageKind.Denied);
                return;
            }
            foreach (var i in recipe.ingredients) if (i.item != null) ctx.Bag.Give(i.item, i.count);
            foreach (var t in recipe.tools) if (t != null && !ctx.Bag.Inventory.Has(t)) ctx.Bag.Give(t, 1);
            GameEvents.Message(Loc.Format("debug.command.given", 1, recipe.Title));
        }

        private void RunUnlockCommand(string[] parts)
        {
            if (parts.Length != 2)
            {
                GameEvents.Message(Loc.Get("debug.command.unlock.usage"), MessageKind.Denied);
                return;
            }

            var craftingSystem = ctx.GetComponent<CraftingSystem>();
            if (parts[1].ToLowerInvariant() == "all" && craftingSystem != null && craftingSystem.Book != null)
            {
                int added = 0;
                foreach (var r in ctx.Bag.Database.recipes)
                    if (r != null && !craftingSystem.Book.IsKnown(r)) added += craftingSystem.UnlockWithPrerequisites(r.id).Count;
                GameEvents.Message(Loc.Format("debug.command.unlocked.all", added));
                return;
            }
            var recipe = craftingSystem != null && craftingSystem.Book != null
                ? craftingSystem.Book.FindRecipe(parts[1].ToLowerInvariant()) : null;
            if (recipe == null)
            {
                GameEvents.Message(Loc.Format("debug.command.unknown.technology", parts[1]), MessageKind.Denied);
                return;
            }

            if (craftingSystem.Book.IsKnown(recipe))
            {
                GameEvents.Message(Loc.Format("debug.command.already.unlocked", recipe.Title), MessageKind.Ambient);
                return;
            }

            var unlocked = craftingSystem.UnlockWithPrerequisites(recipe.id);
            if (unlocked.Count == 0)
            {
                GameEvents.Message(Loc.Get("debug.command.unlock.failed"), MessageKind.Denied);
                return;
            }

            GameEvents.Message(Loc.Format("debug.command.unlocked", recipe.Title, unlocked.Count));
        }

        /// <summary>time morning|day|evening|night jumps forward to that hour; time N moves the clock N game minutes ahead.</summary>
        private void RunTimeCommand(string[] parts)
        {
            var clock = FindAnyObjectByType<TimeOfDay>();
            if (parts.Length != 2 || clock == null) { GameEvents.Message(Loc.Get("debug.command.time.usage"), MessageKind.Denied); return; }
            double now = GameClock.TotalHours, target;
            float hour = parts[1].ToLowerInvariant() switch { "morning" => 7f, "day" => 12f, "evening" => 19f, "night" => 23f, _ => -1f };
            if (hour >= 0f)
            {
                // Always forward, so food spoils and fires burn as if the time really passed.
                target = System.Math.Floor(now / 24.0) * 24.0 + hour;
                if (target <= now) target += 24.0;
            }
            else if (float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float minutes) && minutes > 0f && minutes <= 60f * 24f * 30f)
                target = now + minutes / 60.0;
            else { GameEvents.Message(Loc.Get("debug.command.time.usage"), MessageKind.Denied); return; }
            clock.SetTime(target);
            GameEvents.Message(Loc.Format("debug.command.time.done", Mathf.FloorToInt((float)(target % 24.0)), Mathf.FloorToInt((float)(target % 1.0 * 60.0))), MessageKind.Ambient);
        }

        /// <summary>season &lt;spring|summer|autumn|winter&gt;: forward to 08:00 on the first day of that season.</summary>
        private void RunSeasonCommand(string[] parts)
        {
            var clock = FindAnyObjectByType<TimeOfDay>();
            if (parts.Length != 2 || clock == null || !Enum.TryParse(parts[1], true, out Season want) || !Enum.IsDefined(typeof(Season), want))
            { GameEvents.Message(Loc.Get("debug.command.season.usage"), MessageKind.Denied); return; }
            if (GameClock.Season == want) { GameEvents.Message(Loc.Format("debug.command.season.already", Loc.Get("season." + want.ToString().ToLowerInvariant())), MessageKind.Ambient); return; }
            int per = Math.Max(1, GameClock.DaysPerSeason);
            int day = GameClock.Day + 1;
            // always forward, like "time": food spoils and fires burn on the way
            while ((day + GameClock.StartSeasonDayOffset) / per % 4 != (int)want || (day + GameClock.StartSeasonDayOffset) % per != 0) day++;
            clock.SetTime(day * 24.0 + 8.0);
            GameEvents.Message(Loc.Format("debug.command.season.done", Loc.Get("season." + want.ToString().ToLowerInvariant()), day), MessageKind.Ambient);
        }

        /// <summary>Special places in the world that "find" can look for (more places and ruins go here).</summary>
        private static readonly string[] FindPlaces = { "hotspring", "cave", "cavepaint", "reindeer", "antler", "legend", "crater", "handprint", "person", "valley" };

        private static bool TryFindPlace(string place, Vector3 from, out Vector3 at)
        {
            at = default;
            var streamer = LastEmber.World.WorldStreamer.Instance;
            if (streamer == null || streamer.Noise == null) return false;
            switch (place)
            {
                case "hotspring": return LastEmber.World.HotSprings.TryFindNearest(streamer.Noise, streamer.Settings, from, 60, out at);
                case "cave":
                    // where you stand to walk in: a few metres in front of the entrance
                    if (!LastEmber.World.Caves.TryFindNearest(streamer.Noise, streamer.Settings, from, 60, out var entrance, out var yaw)) return false;
                    at = entrance - Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 4f;
                    return true;
                case "valley":
                    var valleys = streamer.Noise.Valleys;
                    if (!valleys.TryFindNearest(from, out var v)) return false;
                    // outside the pass, looking in
                    float outX = v.centre.x + Mathf.Cos(v.passAngle) * (valleys.Reach + 20f), outZ = v.centre.y + Mathf.Sin(v.passAngle) * (valleys.Reach + 20f);
                    at = new Vector3(outX, streamer.Noise.Height(outX, outZ), outZ);
                    return true;
                case "cavepaint":
                    if (!LastEmber.World.Caves.TryFindNearestArt(streamer.Noise, streamer.Settings, from, 60, out var artMouth, out var artYaw)) return false;
                    at = artMouth - Quaternion.Euler(0f, artYaw, 0f) * Vector3.forward * 4f;
                    return true;
                case "reindeer":
                    // only the herd around now (animals far away do not exist yet)
                    return Nearest(LastEmber.AI.ReindeerBrain.All, r => !r.IsDead ? r.transform.position : (Vector3?)null, from, out at);
                case "antler":
                    return Nearest(LastEmber.World.WorldItem.Dropped, w => w != null && w.item != null && w.item.id == "antler" ? w.transform.position : (Vector3?)null, from, out at);
                case "person":
                    return Nearest(LastEmber.AI.PersonBrain.All, p => !p.IsDead ? p.transform.position : (Vector3?)null, from, out at);
                case "legend":
                    // the home of the nearest legendary animal still alive (#79)
                    var animals = UnityEngine.Object.FindFirstObjectByType<LastEmber.AI.AnimalSpawner>();
                    return animals != null && Nearest(animals.LivingLegendHomes(), l => (Vector3?)l.home, from, out at);
                case "crater":
                case "handprint":
                    // the rare marks: the New Year meteor crater, the eclipse handprints
                    var rare = RarePrizes.Instance;
                    return rare != null && Nearest(rare.Marks, m => (place == "crater" ? m.kind == "crater" : m.kind.StartsWith("hand")) ? m.position : (Vector3?)null, from, out at);
                default: return false;
            }
        }

        private static bool Nearest<T>(System.Collections.Generic.IEnumerable<T> things, Func<T, Vector3?> where, Vector3 from, out Vector3 at)
        {
            at = default;
            float best = float.MaxValue;
            foreach (var t in things)
            {
                var p = where(t);
                if (p == null) continue;
                float d = (p.Value - from).sqrMagnitude;
                if (d < best) { best = d; at = p.Value; }
            }
            return best < float.MaxValue;
        }

        /// <summary>find &lt;place&gt; [tp]: distance and bearing to the nearest such place, or go there (like "biome").</summary>
        private void RunFindCommand(string[] parts)
        {
            if (ctx == null) return;
            string place = parts.Length >= 2 ? parts[1].ToLowerInvariant() : "";
            bool teleport = parts.Length == 3 && parts[2].Equals("tp", StringComparison.OrdinalIgnoreCase);
            if ((parts.Length != 2 && !teleport) || Array.IndexOf(FindPlaces, place) < 0)
            {
                GameEvents.Message(Loc.Format("debug.command.find.usage", string.Join(", ", FindPlaces)), MessageKind.Denied);
                return;
            }
            Vector3 here = ctx.transform.position;
            if (!TryFindPlace(place, here, out var at))
            {
                // animals and dropped antlers exist only near you, unlike places the world generator can search far away
                GameEvents.Message(place == "reindeer" || place == "antler" || place == "person" ? Loc.Format("debug.command.find.nonenear", place)
                    : Loc.Format("debug.command.biome.none", place, 7), MessageKind.Denied);
                return;
            }
            var offset = new Vector3(at.x - here.x, 0f, at.z - here.z);
            if (teleport)
            {
                // stand just outside it, on the side you came from
                var back = offset.sqrMagnitude < 0.01f ? Vector3.forward : offset.normalized;
                float keep = place == "hotspring" ? LastEmber.World.WorldStreamer.Instance.Settings.hotSpringRadius + 3f : 0f;
                TeleportTo(offset - back * keep, at.y);
                return;
            }
            float compass = Mathf.Repeat(Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg, 360f);
            Vector3 view = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
            view.y = 0f;
            float turn = offset.sqrMagnitude < 1f ? 0f : Vector3.SignedAngle(view, offset, Vector3.up);
            GameEvents.Message(Loc.Format("debug.command.biome.found", place, offset.magnitude, compass, Mathf.Abs(turn),
                Loc.Get(turn >= 0f ? "debug.command.right" : "debug.command.left")), MessageKind.Ambient);
        }

        /// <summary>freeze on|off|auto: force the river ice for testing (auto = by season).</summary>
        private void RunFreezeCommand(string[] parts)
        {
            string a = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (a != "on" && a != "off" && a != "auto") { GameEvents.Message(Loc.Get("debug.command.freeze.usage"), MessageKind.Denied); return; }
            LastEmber.World.RiverWater.FreezeOverride = a == "auto" ? (bool?)null : a == "on";
            GameEvents.Message(Loc.Format("debug.command.freeze.done", a), MessageKind.Ambient);
        }

        private void RunFogCommand(string[] parts)
        {
            var clock = FindAnyObjectByType<TimeOfDay>();
            float density = 0f;
            bool reset = parts.Length == 2 && parts[1].Equals("reset", StringComparison.OrdinalIgnoreCase);
            bool set = parts.Length == 3 && parts[1].Equals("set", StringComparison.OrdinalIgnoreCase) &&
                       float.TryParse(parts[2], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out density) &&
                       density >= 0f && density <= 1f;
            if (clock == null || (!reset && !set)) { GameEvents.Message(Loc.Get("debug.command.fog.usage"), MessageKind.Denied); return; }
            clock.DebugFogDensity = reset ? -1f : density;
            GameEvents.Message(reset ? Loc.Get("debug.command.fog.reset") : Loc.Format("debug.command.fog.done", density), MessageKind.Ambient);
        }

        /// <summary>weather: what the sky does and when the next long storm comes. weather auto|clear|snow|blizzard|storm forces it (here only).</summary>
        private void RunWeatherCommand(string[] parts)
        {
            if (parts.Length == 1)
            {
                var model = FindAnyObjectByType<LastEmber.World.WeatherSystem>()?.Model;
                string storm = Loc.Get("debug.command.weather.nostorm");
                if (model != null)
                {
                    double now = GameClock.TotalHours;
                    for (int y = model.YearOf(now); y <= model.YearOf(now) + 2; y++)
                        if (model.StormIn(y, out double start, out double end) && end > now)
                        {
                            storm = start <= now ? Loc.Get("debug.command.weather.stormnow")
                                : Loc.Format("debug.command.weather.storm", (int)(start / 24.0) + 1, (start - now) / 24.0);
                            break;
                        }
                }
                GameEvents.Message(Loc.Format("debug.command.weather.state", Weather.Snowfall * 100f, Weather.Blizzard * 100f,
                    Weather.SnowDepth * 100f, Weather.Override.ToString().ToLowerInvariant(), storm, LastEmber.Core.WindSystem.Strength * 100f, Weather.Rain * 100f), MessageKind.Ambient);
                return;
            }
            if (parts.Length != 2 || !Enum.TryParse(parts[1], true, out WeatherOverride o))
            {
                GameEvents.Message(Loc.Get("debug.command.weather.usage"), MessageKind.Denied);
                return;
            }
            Weather.Override = o;
            GameEvents.Message(Loc.Format("debug.command.weather.done", o.ToString().ToLowerInvariant()), MessageKind.Ambient);
        }

        /// <summary>snow set|add &lt;cm&gt; forces the snow on the ground; snow reset gives it back to the weather.</summary>
        private void RunSnowCommand(string[] parts)
        {
            if (parts.Length == 2 && parts[1].Equals("reset", StringComparison.OrdinalIgnoreCase))
            {
                Weather.ForcedDepth = null;
                GameEvents.Message(Loc.Get("debug.command.snow.reset"), MessageKind.Ambient);
                return;
            }
            float cm = 0f;
            string op = parts.Length == 3 ? parts[1].ToLowerInvariant() : "";
            if ((op != "set" && op != "add") || !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out cm))
            {
                GameEvents.Message(Loc.Get("debug.command.snow.usage"), MessageKind.Denied);
                return;
            }
            float max = Weather.Settings != null ? Weather.Settings.maxDepth : 1f;
            float depth = Mathf.Clamp((op == "add" ? Weather.SnowDepth : 0f) + cm / 100f, 0f, max);
            Weather.ForcedDepth = depth;
            GameEvents.Message(Loc.Format("debug.command.snow.done", depth * 100f), MessageKind.Ambient);
        }

        // #97: call out, or hear a call from a random side (to see the arrow alone)
        private void RunCallCommand(string[] parts)
        {
            var ctx = PlayerContext.Local;
            var call = ctx != null ? ctx.GetComponent<PlayerCall>() : null;
            string op = parts.Length >= 2 ? parts[1].ToLowerInvariant() : "";
            if (call == null || (op != "shout" && op != "whistle" && op != "hear"))
            {
                GameEvents.Message(Loc.Get("debug.command.call.usage"), MessageKind.Denied);
                return;
            }
            if (op == "hear")
            {
                Vector2 side = UnityEngine.Random.insideUnitCircle.normalized * (call.Range(PlayerCall.Shout) * 0.3f);
                GameEvents.CallHeard(ctx.transform.position + new Vector3(side.x, 1.6f, side.y), PlayerCall.Shout);
            }
            else call.Make(op == "whistle" ? PlayerCall.Whistle : PlayerCall.Shout);
            GameEvents.Message(Loc.Get("debug.command.call.done"), MessageKind.Ambient);
        }

        // #97: thick signal smoke on the nearest burning fire
        private void RunSmokeCommand(string[] parts)
        {
            float minutes = 15f;
            if (parts.Length > 2 || (parts.Length == 2 && !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out minutes)))
            {
                GameEvents.Message(Loc.Get("debug.command.smoke.usage"), MessageKind.Denied);
                return;
            }
            var ctx = PlayerContext.Local;
            Campfire best = null;
            float bestSq = float.MaxValue;
            if (ctx != null)
                foreach (var f in UnityEngine.Object.FindObjectsByType<Campfire>(FindObjectsSortMode.None))
                {
                    float sq = (f.transform.position - ctx.transform.position).sqrMagnitude;
                    if (f.IsLit && sq < bestSq) { best = f; bestSq = sq; }
                }
            if (best == null)
            {
                GameEvents.Message(Loc.Get("debug.command.smoke.nofire"), MessageKind.Denied);
                return;
            }
            best.SetSmokeMinutes(minutes);
            GameEvents.Message(Loc.Format("debug.command.smoke.done", Mathf.Max(0f, minutes)), MessageKind.Ambient);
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

        /// <summary>Everything `place` can put down: world plants and rocks, and every buildable structure.</summary>
        private Dictionary<string, (GameObject prefab, string recipeId)> PlaceableThings()
        {
            var all = new Dictionary<string, (GameObject, string)>();
            var streamer = FindObjectOfType<LastEmber.World.WorldStreamer>();
            var s = streamer != null ? streamer.Settings : null;
            if (s != null)
            {
                for (int i = 0; i < s.treePrefabs.Length; i++) if (s.treePrefabs[i] != null) all["tree" + (i + 1)] = (s.treePrefabs[i], null);
                for (int i = 0; i < s.rockPrefabs.Length; i++) if (s.rockPrefabs[i] != null) all["rock" + (i + 1)] = (s.rockPrefabs[i], null);
                void Add(string id, GameObject p) { if (p != null) all[id] = (p, null); }
                Add("bush", s.bushPrefab); Add("hazelnut", s.hazelnutPrefab); Add("tallgrass", s.tallGrassPrefab);
                Add("mud", s.mudPrefab); Add("nettle", s.nettlePrefab); Add("deadwood", s.deadwoodPrefab);
                for (int i = 0; i < s.fruitPrefabs.Length && i < LastEmber.World.FruitKinds.Count; i++)
                    Add("fruit_" + LastEmber.World.FruitKinds.Keys[i].ToLowerInvariant(), s.fruitPrefabs[i]);
            }
            if (ctx != null && ctx.Bag.Database != null)
                foreach (var r in ctx.Bag.Database.recipes)
                    if (r != null && r.buildPrefab != null && !string.IsNullOrWhiteSpace(r.id)) all[r.id] = (r.buildPrefab, r.id);
            return all;
        }

        /// <summary>place &lt;thing&gt;: puts it on the ground 4 m in front of the player.</summary>
        private void RunPlaceCommand(string[] parts)
        {
            var things = PlaceableThings();
            if (parts.Length != 2 || !things.TryGetValue(parts[1].ToLowerInvariant(), out var thing))
            {
                GameEvents.Message(Loc.Format("debug.command.place.usage", string.Join(", ", things.Keys)), MessageKind.Denied);
                return;
            }
            Vector3 forward = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
            Vector3 p = ctx.transform.position + forward.normalized * 4f;
            if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out var hit, 100f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
            var go = Instantiate(thing.prefab, p, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f));
            // structures are saved with the world; plants and rocks placed this way are not (the world regrows its own)
            if (thing.recipeId != null)
            {
                PlacedStructures.Register(go, thing.recipeId);
                GameEvents.StructureBuilt(new StructureSave { recipe = thing.recipeId, position = p, yaw = go.transform.eulerAngles.y }); // the others get it too
            }
            GameEvents.Message(Loc.Format("debug.command.placed", parts[1], p.x, p.y, p.z));
        }

        /// <summary>biome: where am I. biome &lt;name&gt;: angle and distance to the nearest one. biome &lt;name&gt; tp: go there.</summary>
        private void RunBiomeCommand(string[] parts)
        {
            var streamer = LastEmber.World.WorldStreamer.Instance;
            if (streamer == null || streamer.Noise == null || ctx == null) return;
            var noise = streamer.Noise;
            Vector3 here = ctx.transform.position;
            if (parts.Length == 1)
            {
                GameEvents.Message(Loc.Format("debug.command.biome.here", noise.BiomeAt(here.x, here.z)), MessageKind.Ambient);
                return;
            }
            if (parts.Length >= 2 && parts.Length <= 3 && parts[1].Equals("visual", StringComparison.OrdinalIgnoreCase))
            {
                bool want = !LastEmber.World.BiomeBorders.IsOn;
                if (parts.Length == 3)
                {
                    if (parts[2].Equals("on", StringComparison.OrdinalIgnoreCase)) want = true;
                    else if (parts[2].Equals("off", StringComparison.OrdinalIgnoreCase)) want = false;
                    else { GameEvents.Message(Loc.Format("debug.command.biome.usage", string.Join(", ", Enum.GetNames(typeof(LastEmber.World.Biome)))), MessageKind.Denied); return; }
                }
                bool on = LastEmber.World.BiomeBorders.Show(want);
                GameEvents.Message(Loc.Format("debug.command.biome.visual", on ? "ON" : "OFF"), MessageKind.Ambient);
                return;
            }
            bool teleport = parts.Length == 3 && parts[2].Equals("tp", StringComparison.OrdinalIgnoreCase);
            if ((parts.Length != 2 && !teleport) ||
                !Enum.TryParse(parts[1], true, out LastEmber.World.Biome biome) || !Enum.IsDefined(typeof(LastEmber.World.Biome), biome))
            {
                GameEvents.Message(Loc.Format("debug.command.biome.usage", string.Join(", ", Enum.GetNames(typeof(LastEmber.World.Biome)))), MessageKind.Denied);
                return;
            }
            if (!noise.FindNearestBiome(here.x, here.z, biome, 12000f, out Vector2 at))
            {
                GameEvents.Message(Loc.Format("debug.command.biome.none", biome, 12), MessageKind.Denied);
                return;
            }
            var offset = new Vector3(at.x - here.x, 0f, at.y - here.z);
            if (teleport) { TeleportTo(offset); return; }
            float compass = Mathf.Repeat(Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg, 360f);
            Vector3 view = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
            view.y = 0f;
            float turn = offset.sqrMagnitude < 1f ? 0f : Vector3.SignedAngle(view, offset, Vector3.up);
            GameEvents.Message(Loc.Format("debug.command.biome.found", biome, offset.magnitude, compass, Mathf.Abs(turn),
                Loc.Get(turn >= 0f ? "debug.command.right" : "debug.command.left")), MessageKind.Ambient);
        }

        private static bool IsNeedCommand(string c) => c == "health" || c == "warmth" || c == "hunger" || c == "thirst";

        /// <summary>
        /// health|warmth|hunger|thirst [add|set] &lt;value&gt;: add (default, may be negative) or set. Going above the
        /// normal maximum (100) is allowed; the value then only falls from there.
        /// </summary>
        private void RunNeedCommand(string[] parts)
        {
            string need = parts[0].ToLowerInvariant();
            bool set = parts.Length == 3 && parts[1].Equals("set", StringComparison.OrdinalIgnoreCase);
            bool add = parts.Length == 3 && parts[1].Equals("add", StringComparison.OrdinalIgnoreCase);
            if (ctx == null || ctx.Vitals == null || (parts.Length != 2 && !set && !add) ||
                !TryParseDebugNumber(parts[parts.Length - 1], out float value))
            {
                GameEvents.Message(Loc.Format("debug.command.need.usage", need), MessageKind.Denied);
                return;
            }
            var m = ctx.Vitals.Model;
            float current = need == "health" ? m.Health : need == "warmth" ? m.Warmth : need == "hunger" ? m.Hunger : need == "rest" ? m.Rest : m.Thirst;
            float next = Mathf.Clamp(set ? value : current + value, 0f, VitalsModel.DebugLimit);
            if (need == "health") m.Health = next;
            else if (need == "warmth") m.Warmth = next;
            else if (need == "hunger") m.Hunger = next;
            else if (need == "rest") m.Rest = next;
            else m.Thirst = next;
            GameEvents.Message(Loc.Format("debug.command.need.done", need, current, next, VitalsModel.Max), MessageKind.Ambient);
        }

        /// <summary>wound: an open wound; wound infect: an infected one; wound clear: healed.</summary>
        /// <summary>immortal [on|off]: health never drops below 1 (no argument toggles).</summary>
        private void RunReviveCommand(string[] parts)
        {
            var spawner = FindAnyObjectByType<LastEmber.AI.AnimalSpawner>();
            if (ctx == null || spawner == null || parts.Length != 2 || !parts[1].Equals("pup", StringComparison.OrdinalIgnoreCase))
                GameEvents.Message(Loc.Get("debug.command.revive.usage"), MessageKind.Denied);
            else
                GameEvents.Message(Loc.Get(spawner.RevivePup(ctx)), MessageKind.Ambient);
        }

        private void RunImmortalCommand(string[] parts)
        {
            if (ctx == null || ctx.Vitals == null) return;
            string a = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (parts.Length > 2 || (a != "" && a != "on" && a != "off"))
            {
                GameEvents.Message(Loc.Get("debug.command.immortal.usage"), MessageKind.Denied);
                return;
            }
            ctx.Vitals.Immortal = a == "" ? !ctx.Vitals.Immortal : a == "on";
            GameEvents.Message(Loc.Get(ctx.Vitals.Immortal ? "debug.command.immortal.on" : "debug.command.immortal.off"), MessageKind.Ambient);
        }

        private void RunWoundCommand(string[] parts)
        {
            if (ctx == null || ctx.Vitals == null) return;
            var m = ctx.Vitals.Model;
            string a = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (parts.Length > 2 || (a != "" && a != "infect" && a != "clear"))
            {
                GameEvents.Message(Loc.Get("debug.command.wound.usage"), MessageKind.Denied);
                return;
            }
            m.Treat(true, true);
            if (a == "") m.WoundHoursLeft = 24f;
            else if (a == "infect") m.InfectionHoursLeft = 72f;
            GameEvents.Message(Loc.Get(a == "clear" ? "debug.command.wound.clear" : a == "infect" ? "msg.infected" : "msg.wounded"), MessageKind.Ambient);
        }

        private void RunLegCommand(string[] parts)
        {
            if (ctx == null || ctx.Vitals == null) return;
            string a = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (a == "break") ctx.Vitals.BreakLeg();
            else if (a == "splint") ctx.Vitals.ApplySplint();
            else if (a == "heal") ctx.Vitals.HealLeg();
            else GameEvents.Message(Loc.Get("debug.command.leg.usage"), MessageKind.Denied);
        }

        /// <summary>speed: show the game speed; speed &lt;x&gt;: run everything x times faster (below 1: slower).</summary>
        private void RunSpeedCommand(string[] parts)
        {
            var gm = GameManager.Instance;
            if (gm == null) return;
            if (parts.Length == 1) { GameEvents.Message(Loc.Format("debug.command.speed.now", gm.DebugSpeed), MessageKind.Ambient); return; }
            if (parts.Length != 2 || !TryParseDebugNumber(parts[1].TrimEnd('x', 'X'), out float x) || x <= 0f)
            {
                GameEvents.Message(Loc.Format("debug.command.speed.usage", GameManager.MinSpeed, GameManager.MaxSpeed), MessageKind.Denied);
                return;
            }
            gm.SetDebugSpeed(x);
            GameEvents.Message(Loc.Format("debug.command.speed.now", gm.DebugSpeed), MessageKind.Ambient);
        }

        /// <summary>burn: set the player alight for the normal time; burn &lt;seconds&gt;: for that long; burn off (or 0): put it out.</summary>
        /// <summary>aim on|off: show where a throw will hit.</summary>
        private void RunAimCommand(string[] parts)
        {
            string a = parts.Length == 2 ? parts[1].ToLowerInvariant() : "";
            if (ctx == null || (a != "on" && a != "off")) { GameEvents.Message(Loc.Get("debug.command.aim.usage"), MessageKind.Denied); return; }
            ThrowPreview.On = a == "on";
            if (!ctx.TryGetComponent<ThrowPreview>(out _)) ctx.gameObject.AddComponent<ThrowPreview>();
            GameEvents.Message(Loc.Get("debug.command.aim." + a), MessageKind.Ambient);
        }

        private void RunBurnCommand(string[] parts)
        {
            if (ctx == null || ctx.Vitals == null) return;
            var v = ctx.Vitals;
            float seconds = v.DefaultOnFireSeconds;
            bool off = parts.Length == 2 && parts[1].Equals("off", StringComparison.OrdinalIgnoreCase);
            if (parts.Length > 2 || (parts.Length == 2 && !off && (!TryParseDebugNumber(parts[1], out seconds) || seconds < 0f)))
            {
                GameEvents.Message(Loc.Format("debug.command.burn.usage", v.DefaultOnFireSeconds), MessageKind.Denied);
                return;
            }
            v.SetOnFire(off ? 0f : seconds);
            GameEvents.Message(v.IsOnFire ? Loc.Format("debug.command.burn.on", v.OnFireSecondsLeft) : Loc.Get("debug.command.burn.off"), MessageKind.Ambient);
        }

        /// <summary>human: which kind of person you are; human &lt;kind&gt;: become that kind now (body, carry and learning speed change, XP stays).</summary>
        private void RunHumanCommand(string[] parts)
        {
            string Name(HumanSpecies s) => Loc.Get(HumanTypes.Get(s).LocKey + ".name");
            if (parts.Length == 1)
            {
                GameEvents.Message(Loc.Format("debug.command.human.now", Name(GameSession.Species)), MessageKind.Ambient);
                return;
            }
            HumanSpecies? found = null;
            foreach (HumanSpecies s in Enum.GetValues(typeof(HumanSpecies)))
                if (s.ToString().Equals(parts[1], StringComparison.OrdinalIgnoreCase) ||
                    s.ToString().IndexOf(parts[1], StringComparison.OrdinalIgnoreCase) >= 0 && parts[1].Length >= 4)
                    found = s;
            if (parts.Length != 2 || found == null || ctx == null)
            {
                GameEvents.Message(Loc.Format("debug.command.human.usage", string.Join(", ", Enum.GetNames(typeof(HumanSpecies)))), MessageKind.Denied);
                return;
            }
            GameSession.Species = found.Value;
            ctx.Vitals.ApplyHumanType();
            ctx.Skills.ApplyHumanType();
            GameEvents.Message(Loc.Format("debug.command.human.done", Name(found.Value)), MessageKind.Ambient);
        }

        /// <summary>difficulty: the level now; difficulty &lt;level&gt;: change it (the body takes it at once).</summary>
        /// <summary>christmas [status|on|off|auto|gift|date yyyy-mm-dd [hh:mm]|date real|reset]: test Christmas without changing the computer's date.</summary>
        private void RunChristmasCommand(string[] parts)
        {
            string msg = Christmas.RunCommand(parts, () => ctx != null && GameManager.Instance != null && GameManager.Instance.GiveChristmasFigurine(ctx, Christmas.Today.Year), out bool ok);
            GameEvents.Message(msg, ok ? MessageKind.Ambient : MessageKind.Denied);
        }

        private void RunRareCommand(string[] parts)
        {
            var rare = RarePrizes.Instance;
            string msg = rare == null ? "No rare prizes in this scene." :
                rare.RunDebug(parts.Length > 1 ? parts[1].ToLowerInvariant() : "", parts.Length > 2 ? parts[2].ToLowerInvariant() : "");
            GameEvents.Message(msg, rare != null && !msg.StartsWith("Use:") ? MessageKind.Ambient : MessageKind.Denied);
        }

        private void RunDifficultyCommand(string[] parts)
        {
            string Name(Difficulty d) => Loc.Get(Difficulties.Get(d).LocKey);
            if (parts.Length == 1)
            {
                GameEvents.Message(Loc.Format("debug.command.difficulty.now", Name(GameSession.Difficulty)), MessageKind.Ambient);
                return;
            }
            if (parts.Length != 2 || !Enum.TryParse(parts[1], true, out Difficulty found) || !Enum.IsDefined(typeof(Difficulty), found) || ctx == null)
            {
                GameEvents.Message(Loc.Format("debug.command.difficulty.usage", string.Join(", ", Enum.GetNames(typeof(Difficulty)))), MessageKind.Denied);
                return;
            }
            GameSession.Difficulty = found;
            ctx.Vitals.ApplyHumanType();
            GameEvents.Message(Loc.Format("debug.command.difficulty.done", Name(found)), MessageKind.Ambient);
        }

        /// <summary>tp &lt;metres&gt; [direction]: direction is degrees from where you look (90 = right) or n/ne/e/se/s/sw/w/nw.</summary>
        private void RunTeleportCommand(string[] parts)
        {
            if (parts.Length < 2 || parts.Length > 3 || !TryParseDebugNumber(parts[1], out float distance) || distance <= 0f || distance > 100000f)
            {
                GameEvents.Message(Loc.Get("debug.command.tp.usage"), MessageKind.Denied);
                return;
            }
            Vector3 view = ctx.Camera != null ? ctx.Camera.transform.forward : ctx.transform.forward;
            view.y = 0f;
            if (view.sqrMagnitude < 0.001f) view = Vector3.forward;
            Vector3 dir = view.normalized;
            if (parts.Length == 3)
            {
                int compass = Array.IndexOf(new[] { "n", "ne", "e", "se", "s", "sw", "w", "nw" }, parts[2].ToLowerInvariant());
                if (compass >= 0) dir = Quaternion.Euler(0f, compass * 45f, 0f) * Vector3.forward;
                else if (TryParseDebugNumber(parts[2], out float angle)) dir = Quaternion.AngleAxis(angle, Vector3.up) * dir;
                else
                {
                    GameEvents.Message(Loc.Get("debug.command.tp.usage"), MessageKind.Denied);
                    return;
                }
            }
            TeleportTo(dir * distance);
        }

        /// <summary>Moves the player by an offset in the same world, standing on the ground (or on the water).</summary>
        private void TeleportTo(Vector3 offset, float minGround = float.MinValue)
        {
            var streamer = LastEmber.World.WorldStreamer.Instance;
            if (streamer == null || streamer.Noise == null) return;
            Vector3 p = ctx.transform.position + new Vector3(offset.x, 0f, offset.z);
            // the noise gives the height before the chunk exists; the streamer builds the ground there next frame
            // minGround: a place that levels the land (a cave porch) stands higher than the raw noise
            p.y = Mathf.Max(Mathf.Max(streamer.Noise.Height(p.x, p.z), streamer.Settings.waterLevel), minGround) + 1.2f;
            ctx.Motor.Teleport(p);
            GameEvents.Message(Loc.Format("debug.command.tp.done", offset.magnitude, streamer.Noise.BiomeAt(p.x, p.z), p.x, p.z));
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

            string kind = parts[1].ToLowerInvariant();
            if (kind == "bird")
            {
                var flocks = FindObjectOfType<LastEmber.World.BirdFlocks>();
                string birdError = null;
                if (flocks == null || !flocks.TrySpawnDebug(target, out birdError))
                    GameEvents.Message(Loc.Format("debug.command.spawn.failed", birdError ?? "no bird flocks"), MessageKind.Denied);
                else GameEvents.Message(Loc.Format("debug.command.spawned", "bird", target.x, target.y, target.z));
                return;
            }
            if (kind == "person")
            {
                bool came = LastEmber.AI.Tribe.Instance != null && LastEmber.AI.Tribe.Instance.SpawnDebug(target);
                GameEvents.Message(came ? Loc.Format("debug.command.spawned", kind, target.x, target.y, target.z)
                    : Loc.Format("debug.command.spawn.failed", "no walkable ground there, or you are a guest"), came ? MessageKind.Event : MessageKind.Denied);
                return;
            }
            var fishSpawner = FindObjectOfType<FishSpawner>();
            if (fishSpawner != null && System.Linq.Enumerable.Contains(fishSpawner.DebugIds, kind))
            {
                if (!fishSpawner.TrySpawnDebug(kind, target, 40f, out string fishError))
                    GameEvents.Message(Loc.Format("debug.command.spawn.failed", fishError), MessageKind.Denied);
                else GameEvents.Message(Loc.Format("debug.command.spawned", kind, target.x, target.y, target.z));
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
                animal.Definition.Title, position.x, position.y, position.z));
        }

        private static bool TryParseDebugNumber(string value, out float number) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number) &&
            !float.IsNaN(number) && !float.IsInfinity(number);
        private void OnLearnCue(CueType cue) => learn?.QueueTrigger(cue.ToString());
        private void OnLearnFireLit(Vector3 position) => learn?.QueueTrigger("FireLit");
        private void OnLearnItemCrafted(string itemId) => learn?.QueueTrigger("ItemCrafted");
        private void OnLearnItemCollected(string itemId) => learn?.QueueTrigger("ItemCollected");
        private void OnLearnInventoryChanged() => learn?.QueueTrigger("InventoryChanged");
        private void OnLearnRecipe(string recipeId) => learn?.QueueTrigger("RecipeLearned");
        private void OnLearnNewDay(int day) => learn?.QueueTrigger("NewDay");
        private void OnLearnNight() => learn?.QueueTrigger("NightStarted");
        private void OnLearnSkill(Skill skill, string action, float amount, bool failed) =>
            learn?.QueueTrigger("Skill:" + skill);
        private void OnLearnStructure(StructureSave structure) => learn?.QueueTrigger("StructureBuilt");

        private void CloseLearnEmber()
        {
            if (learn.Showing && !learn.CanReturnToGame) return;
            learn.Hide();
            GameManager.Instance?.SetPaused(false);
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
            technologyTree.gameObject.SetActive(false);
            skills.gameObject.SetActive(false);
            person.Close();
            if (!learn.Showing || learn.CanReturnToGame)
                learn.gameObject.SetActive(false);
        }

        private void SetPause(bool on)
        {
            pause.gameObject.SetActive(on);
            if (on) CloseAll();
            GameManager.Instance?.SetPaused(on);
            GameEvents.MenuAway(on);
        }

        // the world of an online game goes on behind the menu: the death screen must not be under it
        private void OnDied() => SetPause(false);

        private void OnDisable()
        {
            GameSession.LocalAnswering = false;
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnCue -= OnLearnCue;
            GameEvents.OnFireLit -= OnLearnFireLit;
            GameEvents.OnItemCrafted -= OnLearnItemCrafted;
            GameEvents.OnItemCollected -= OnLearnItemCollected;
            GameEvents.OnInventoryChanged -= OnLearnInventoryChanged;
            GameEvents.OnRecipeLearned -= OnLearnRecipe;
            GameEvents.OnNewDay -= OnLearnNewDay;
            GameEvents.OnNightStarted -= OnLearnNight;
            GameEvents.OnSkillPractice -= OnLearnSkill;
            GameEvents.OnStructureBuilt -= OnLearnStructure;
            GameEvents.OnStructureChanged -= OnLearnStructure;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }
}
