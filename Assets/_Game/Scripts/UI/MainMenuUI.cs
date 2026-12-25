using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Net;
using System.Threading.Tasks;

namespace LastEmber.UI
{
    /// <summary>Title, world list and world creation screens. Worlds are independent save slots.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private string worldScene = "World";
        [SerializeField] private LastEmber.Net.CoopSession coopPrefab;

        private RectTransform root;
        private RectTransform main;
        private RectTransform worldsScreen;
        private RectTransform createScreen;
        private RectTransform modal;
        private SettingsPanel settings;

        private TextMeshProUGUI loading;
        private MenuBackground background;
        private Button continueButton;
        private readonly List<Texture2D> rowPictures = new List<Texture2D>();
        private TextMeshProUGUI worldMessage;
        private TextMeshProUGUI createMessage;
        private TMP_InputField worldNameField;
        private Difficulty newDifficulty = Difficulty.Normal;
        private TextMeshProUGUI difficultyLabel, difficultyHint;
        private TMP_InputField seedField;
        private TMP_InputField modalInput;
        private string modalWorldId;
        private UnityEngine.UI.Button accountButton;

        private void Awake()
        {
            UIFactory.ResetTheme(); // the date may have changed (or been faked) since the last menu
            var canvas = UIFactory.CreateCanvas("MenuUI", 10);
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            background = MenuBackground.Create(root);
            BuildMainScreen();
            BuildWorldsScreen();
            BuildCreateScreen();

            loading = UIFactory.Text("Loading", root, "", 24f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            loading.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(72f, 34f), new Vector2(1100f, 80f));

            settings = SettingsPanel.Create(root, HideSettings);
            if (AutoUpdate.Supported) settings.AddUpdateRows(GameVersions.Pinned ? null : () => AutoUpdate.CheckNow(root), GameVersions.Pinned ? null : () => UpdateOptions.Open(root), () => AutoUpdate.ChooseVersion(root));
            MenuConsole.Add(root); // debug: the christmas command works here too
            ShowMain();

            // The menu has no sky of its own: unset, far things would fade into Unity's grey (or the last world's sky).
            Shader.SetGlobalTexture("_LE_SkyView", Texture2D.blackTexture);

            // Back in the menu means out of any online game.
            SaveService.SavingDisabled = false;
            if (LastEmber.Net.CoopSession.Instance != null) leaving = LastEmber.Net.CoopSession.Instance.Leave();
            if (LastEmber.Net.CoopSession.Notice != null)
            {
                loading.text = LastEmber.Net.CoopSession.Notice;
                LastEmber.Net.CoopSession.Notice = null;
            }
            if (CloudWorlds.Rejoin != null) RejoinShared(CloudWorlds.Rejoin);

            LastEmber.Net.Cloud.Changed += ShowAccountName;
            ResumeAccount();
            LastEmber.Core.Analytics.GameStarted();
            // the first start of a new version: every world is backed up before anything can change it
            if (PlayerPrefs.GetString("le.backup.version") != Application.version)
            {
                WorldLibrary.BackUpAll();
                PlayerPrefs.SetString("le.backup.version", Application.version);
                PlayerPrefs.Save();
            }
            AutoUpdate.Run(root);
            WhatsNew.Run(gameObject, root);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.volume = PlayerPrefs.GetFloat("le.volume", 0.9f);
        }

        private void BuildMainScreen()
        {
            main = UIFactory.Rect("MainScreen", root);
            main.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(115f, 0f), new Vector2(760f, 823f));
            UIFactory.VerticalList(main, 15f, TextAnchor.MiddleLeft);

            var title = UIFactory.Text("Title", main, Loc.Get("game.title"), 88f, UIFactory.Ink, TextAlignmentOptions.Left);
            title.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            title.characterSpacing = 16f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.sizeDelta = new Vector2(740f, 112f);

            string beta = Application.isMobilePlatform ? "\n" + Loc.Get("menu.android.beta") : ""; // taken out once it was tried on real phones
            var tagline = UIFactory.Text("Tagline", main, Loc.Get("game.tagline") + beta, 23f, UIFactory.InkDim, TextAlignmentOptions.Left);
            tagline.rectTransform.sizeDelta = new Vector2(730f, 72f);
            if (UIFactory.Festive)
            {
                var wish = UIFactory.Text("ChristmasWish", main, Loc.Get(UIFactory.FestiveEve && Christmas.Today.Day != Christmas.GiftLastDay ? "christmas.wish.eve" : "christmas.wish"),
                    UIFactory.FestiveEve ? 36f : 30f, UIFactory.Ember, TextAlignmentOptions.Left);
                wish.fontStyle = FontStyles.Italic;
                wish.rectTransform.sizeDelta = new Vector2(730f, 42f);
                UISnow.Add(root);
            }

            continueButton = UIFactory.Button("Continue", main, "", Continue, 390f, 78f, 30f);
            UIFactory.Button("Play", main, Loc.Get("world.menu.play"), ShowWorlds, 390f, 58f, 26f);
            UIFactory.Button("Online", main, Loc.Get("coop.join"), ShowOnline, 390f, 58f, 26f);
            accountButton = UIFactory.Button("Account", main, Loc.Get("account.button.out"), ShowAccount, 390f, 58f, 26f);
            UIFactory.Button("Settings", main, Loc.Get("menu.settings"), ShowSettings, 390f, 58f, 26f);
            UIFactory.Button("News", main, Loc.Get("news.button"), () => WhatsNew.Open(gameObject, root), 390f, 58f, 26f);
            UIFactory.Button("Quit", main, Loc.Get("menu.quit"), GameManager.QuitGame, 390f, 58f, 26f);
        }

        private void BuildWorldsScreen()
        {
            worldsScreen = UIFactory.Rect("WorldsScreen", root).Stretch();
            var panel = UIFactory.Panel("WorldsPanel", worldsScreen, new Vector2(1510f, 850f), Loc.Get("world.menu.title"));

            var subtitle = UIFactory.Text("Subtitle", panel, Loc.Get("world.menu.subtitle"), 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
            subtitle.rectTransform.Anchor(new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -82f), new Vector2(-100f, 34f));

            var viewportImage = UIFactory.Image("WorldViewport", panel, new Color(0f, 0f, 0f, 0.12f));
            var viewport = viewportImage.rectTransform;
            viewport.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f), new Vector2(1370f, 590f));
            viewportImage.raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();

            var content = UIFactory.Rect("WorldList", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(0f, 0f);
            var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(8, 8, 8, 8);
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = true;
            scroll.scrollSensitivity = 45f;
            worldListContent = content;

            var footer = UIFactory.Rect("WorldActions", panel);
            footer.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 55f), new Vector2(1000f, 62f));
            UIFactory.HorizontalList(footer, 12f, TextAnchor.MiddleCenter);
            UIFactory.Button("CreateWorld", footer, Loc.Get("world.create"), ShowCreate, 245f, 58f, 22f);
            UIFactory.Button("ImportWorld", footer, Loc.Get("world.import"), ImportWorld, 245f, 58f, 22f);
            UIFactory.Button("DeletedWorlds", footer, Loc.Get("world.deleted.button"), () => ShowDeleted(), 245f, 58f, 22f);
            UIFactory.Button("Back", footer, Loc.Get("menu.back"), ShowMain, 190f, 58f, 22f);

            worldMessage = UIFactory.Text("WorldMessage", panel, "", 18f, UIFactory.Ember, TextAlignmentOptions.Center);
            worldMessage.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 16f), new Vector2(900f, 30f));
        }

        private RectTransform worldListContent;

        private void BuildCreateScreen()
        {
            createScreen = UIFactory.Rect("CreateWorldScreen", root).Stretch();
            var panel = UIFactory.Panel("CreateWorldPanel", createScreen, new Vector2(1120f, 820f), Loc.Get("world.create.title"));

            var form = UIFactory.Rect("CreateWorldForm", panel);
            form.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -12f), new Vector2(900f, 640f));
            UIFactory.VerticalList(form, 20f, TextAnchor.MiddleCenter);

            var nameRow = UIFactory.Row(form, Loc.Get("world.name"), 860f, 58f);
            worldNameField = UIFactory.InputField("WorldName", nameRow, Loc.Get("world.name.placeholder"), 475f, 54f, 26f);
            worldNameField.characterLimit = 48;

            var seedRow = UIFactory.Row(form, Loc.Get("menu.seed"), 860f, 58f);
            seedField = UIFactory.InputField("WorldSeed", seedRow, Loc.Get("menu.seed.placeholder"), 475f, 54f, 26f);

            var difficultyRow = UIFactory.Row(form, Loc.Get("difficulty.title"), 860f, 58f);
            var difficultyButton = UIFactory.Button("Difficulty", difficultyRow, "", CycleDifficulty, 475f, 54f, 26f);
            difficultyLabel = difficultyButton.GetComponentInChildren<TextMeshProUGUI>();
            difficultyHint = UIFactory.Text("DifficultyHint", form, "", 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
            difficultyHint.rectTransform.sizeDelta = new Vector2(860f, 60f);
            difficultyHint.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
            ShowDifficulty();

            var actions = UIFactory.Rect("CreateActions", form);
            actions.sizeDelta = new Vector2(680f, 62f);
            var actionLayout = actions.gameObject.AddComponent<LayoutElement>();
            actionLayout.preferredWidth = 680f;
            actionLayout.preferredHeight = 62f;
            UIFactory.HorizontalList(actions, 14f, TextAnchor.MiddleCenter);
            UIFactory.Button("Create", actions, Loc.Get("world.create.action"), CreateWorld, 290f, 60f, 25f);
            UIFactory.Button("Cancel", actions, Loc.Get("menu.back"), ShowWorlds, 220f, 60f, 24f);

            createMessage = UIFactory.Text("CreateMessage", panel, "", 18f, UIFactory.Ember, TextAlignmentOptions.Center);
            createMessage.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 20f), new Vector2(900f, 32f));

        }

        private void ShowMain()
        {
            CloseModal();
            main.gameObject.SetActive(true);
            worldsScreen.gameObject.SetActive(false);
            createScreen.gameObject.SetActive(false);
            if (settings != null) settings.gameObject.SetActive(false);
            loading.text = "";

            var last = WorldLibrary.GetWorlds().FirstOrDefault(); // the last one played is first
            background.Show(last);
            continueButton.gameObject.SetActive(last != null);
            continueButton.GetComponentInChildren<TextMeshProUGUI>().textWrappingMode = TextWrappingModes.NoWrap;
            if (last != null) continueButton.SetLabel($"{Loc.Get("menu.last")}\n<size=60%><noparse>{Short(last.name)}</noparse>  ·  {DaysText(last)}</size>");
        }

        private static string Short(string name) => name.Length <= LongestName ? name : name.Substring(0, LongestName).TrimEnd() + "...";

        /// <summary>Straight into the world played last. Signed in: a newer copy from another computer comes down first.</summary>
        private async void Continue()
        {
            ShowWorlds(); // its messages are shown there
            float giveUp = Time.unscaledTime + ContinueWaitSeconds;
            while (downloading && Time.unscaledTime < giveUp) await Task.Yield();
            if (this == null || worldsScreen == null || !worldsScreen.gameObject.activeSelf || modal != null) return; // went elsewhere meanwhile
            var last = WorldLibrary.GetWorlds().FirstOrDefault();
            if (last != null) StartWorld(last);
        }

        private const int LongestName = 18; // on the Continue button
        private const float ContinueWaitSeconds = 6f;
        private bool downloading;

        private void ShowWorlds()
        {
            CloseModal();
            main.gameObject.SetActive(false);
            createScreen.gameObject.SetActive(false);
            worldsScreen.gameObject.SetActive(true);
            if (settings != null) settings.gameObject.SetActive(false);
            worldMessage.text = "";
            RefreshWorldList();
            SyncCloud();
        }

        private bool syncing;

        /// <summary>Worlds from other computers come down, worlds played here go up (signed in only).</summary>
        private async void SyncCloud()
        {
            if (syncing || !LastEmber.Net.Cloud.SignedIn) return;
            syncing = true;
            worldMessage.text = Loc.Get("cloud.syncing");
            try
            {
                downloading = true;
                int changed;
                try { changed = await LastEmber.Net.CloudWorlds.Sync(); }
                finally { downloading = false; }
                if (worldsScreen == null || !worldsScreen.gameObject.activeSelf) return;
                worldMessage.text = Loc.Get("cloud.synced");
                if (changed > 0 && modal == null) RefreshWorldList();
                await CloudBackups.Sync();
            }
            catch (LastEmber.Net.CloudException e)
            {
                if (worldMessage != null) worldMessage.text = Loc.Format("cloud.syncfailed", e.Message);
            }
            finally { syncing = false; }
        }

        private void ShowCreate()
        {
            CloseModal();
            main.gameObject.SetActive(false);
            worldsScreen.gameObject.SetActive(false);
            createScreen.gameObject.SetActive(true);
            if (settings != null) settings.gameObject.SetActive(false);
            worldNameField.text = Loc.Get("world.name.default");
            seedField.text = "";
            createMessage.text = "";
        }

        private void ShowSettings()
        {
            main.gameObject.SetActive(false);
            worldsScreen.gameObject.SetActive(false);
            createScreen.gameObject.SetActive(false);
            settings.gameObject.SetActive(true);
        }

        private void HideSettings()
        {
            if (settings != null) settings.gameObject.SetActive(false);
            ShowMain();
        }

        private void RefreshWorldList()
        {
            foreach (Transform child in worldListContent) Destroy(child.gameObject);
            ForgetRowPictures();

            var entries = WorldLibrary.GetWorlds();
            if (entries.Count == 0)
            {
                var empty = UIFactory.Text("NoWorlds", worldListContent, Loc.Get("world.empty"), 30f,
                    UIFactory.InkDim, TextAlignmentOptions.Center);
                empty.rectTransform.sizeDelta = new Vector2(1200f, 150f);
                var le = empty.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 1200f;
                le.preferredHeight = 150f;
                return;
            }

            foreach (var entry in entries) CreateWorldRow(entry);
        }

        private void ForgetRowPictures()
        {
            foreach (var picture in rowPictures) Destroy(picture);
            rowPictures.Clear();
        }

        private void CreateWorldRow(WorldRecord world)
        {
            var rowImage = UIFactory.Image("World_" + world.id, worldListContent,
                new Color(0.08f, 0.07f, 0.06f, 0.88f), UIFactory.SlotFrame);
            var row = rowImage.rectTransform;
            row.sizeDelta = new Vector2(1320f, 124f);
            var le = row.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = 1320f;
            le.preferredHeight = 124f;
            le.minHeight = 124f;

            var frame = UIFactory.Image("PictureFrame", row, new Color(0f, 0f, 0f, 0.5f));
            frame.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(178f, 100f));
            var picture = WorldPictures.Load(WorldLibrary.FolderOf(world.id), false);
            if (picture != null)
            {
                rowPictures.Add(picture);
                var raw = UIFactory.Rect("Picture", frame.transform).Stretch().gameObject.AddComponent<RawImage>();
                raw.texture = picture;
                raw.raycastTarget = false;
            }

            var name = UIFactory.Text("WorldName", row, world.alwaysOpen ? $"{world.name}   <size=65%><color=#7FD36B>{Loc.Get("world.online")}</color></size>" : world.name, 29f, UIFactory.Ink, TextAlignmentOptions.Left);
            name.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
            name.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0.48f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(208f, 20f), new Vector2(-250f, 42f));
            name.textWrappingMode = TextWrappingModes.NoWrap;
            name.overflowMode = TextOverflowModes.Ellipsis;

            var details = UIFactory.Text("WorldDetails", row, WorldDetails(world), 18f, UIFactory.InkDim, TextAlignmentOptions.Left);
            details.rectTransform.Anchor(new Vector2(0f, 0.5f), new Vector2(0.48f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(210f, -22f), new Vector2(-250f, 34f));
            details.textWrappingMode = TextWrappingModes.NoWrap;
            details.enableAutoSizing = true;
            details.fontSizeMax = 18f;
            details.fontSizeMin = 12f;

            var actions = UIFactory.Rect("WorldActions", row);
            actions.Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-14f, 0f), new Vector2(704f, 60f));
            UIFactory.HorizontalList(actions, 7f, TextAnchor.MiddleRight);
            var privacy = WorldLibrary.PrivacyOf(world);
            UIFactory.Button("Play", actions, Loc.Get("world.play"), () => StartWorld(world), 111f, 52f, 19f);
            UIFactory.Button("Backups", actions, Loc.Get("backup.button"), () => ShowBackups(world), 111f, 52f, 16f);
            UIFactory.Button("Privacy", actions, Loc.Get(PrivacyKey(privacy, world.alwaysOpen)), () => ShowPrivacy(world), 111f, 52f, 16f);
            UIFactory.Button("Rename", actions, Loc.Get("world.rename"), () => ShowRename(world), 111f, 52f, 18f);
            UIFactory.Button("Export", actions, Loc.Get("world.export"), () => ExportWorld(world), 111f, 52f, 18f);
            UIFactory.Button("Delete", actions, Loc.Get("world.delete"), () => ShowDelete(world), 111f, 52f, 18f);
        }

        private string warnedWorld; // the player knows this one was played in a newer version

        private void StartWorld(WorldRecord world)
        {
            var privacy = WorldLibrary.PrivacyOf(world);
            if (privacy == WorldPrivacy.Solo) PlayWorld(world);
            else if (world.alwaysOpen && !string.IsNullOrEmpty(world.cloudId)) WithName(() => OpenShared(world.cloudId));
            else WithName(() => HostWorld(world, privacy == WorldPrivacy.Public));
        }

        private static string DaysText(WorldRecord world) => string.IsNullOrEmpty(world.savedAtUtc)
            ? Loc.Get("world.notstarted")
            : Loc.Format("world.days", Math.Max(1, (int)Math.Floor(world.totalHours / 24.0) + 1));

        private static string WorldDetails(WorldRecord world)
        {
            string humanKey = "human." + HumanTypes.Parse(world.species).ToString().ToLowerInvariant() + ".name";
            return Loc.Format("world.details", world.seed, Loc.Get(humanKey), DaysText(world));
        }

        private void PlayWorld(WorldRecord world)
        {
            if (AutoUpdate.IsNewer("v" + world.gameVersion, Application.version) && warnedWorld != world.id)
            {
                warnedWorld = world.id; // once is enough
                AutoUpdate.Say(root, Loc.Format("world.newer", world.name, world.gameVersion, Application.version), ("world.newer.yes", () => { AutoUpdate.Close(); StartWorld(world); }));
                return;
            }
            if (!WorldLibrary.ActivateWorld(world.id))
            {
                worldMessage.text = Loc.Get("save.error.Missing");
                return;
            }

            var result = SaveService.Store.TryRead(out var data);
            if (result == SaveResult.Ok)
            {
                SaveService.BeginLoad(data);
                LoadWorld();
                return;
            }

            // A world created in the menu has metadata but no save until its first in-game save.
            if (result == SaveResult.Missing && !SaveService.Store.HasSave)
            {
                GameSession.NewGame(world.seed, HumanTypes.Parse(world.species), Difficulties.Parse(world.difficulty));
                SaveService.ForgetPending();
                LoadWorld();
                return;
            }

            worldMessage.text = Loc.Get("save.error." + result);
        }

        private void CycleDifficulty()
        {
            newDifficulty = (Difficulty)(((int)newDifficulty + 1) % Difficulties.All.Length);
            ShowDifficulty();
        }

        private void ShowDifficulty()
        {
            var level = Difficulties.Get(newDifficulty);
            difficultyLabel.text = Loc.Get(level.LocKey);
            difficultyHint.text = Loc.Get(level.LocKey + ".hint");
        }

        private void CreateWorld()
        {
            string name = worldNameField.text.Trim();
            if (string.IsNullOrWhiteSpace(name))
            {
                createMessage.text = Loc.Get("world.name.required");
                return;
            }

            var species = HumanSpecies.HomoSapiens; // the kind of person is chosen in the character creator, per player
            GameSession.NewGame(GameSession.SeedFromText(seedField.text), species, newDifficulty);
            WorldLibrary.CreateWorld(name, GameSession.Seed, species, newDifficulty);
            SaveService.ForgetPending();
            LoadWorld();
        }

        private async void ImportWorld()
        {
            WorldRecord world = null;
            var result = await FileDialog.Open(Loc.Get("save.dialog.import"), SaveStore.Extension, path => WorldLibrary.ImportWorld(path, out world));
            if (result == null) return;
            if (result != SaveResult.Ok)
            {
                worldMessage.text = Loc.Get("save.error." + result);
                return;
            }

            worldMessage.text = Loc.Format("world.imported", world.name);
            RefreshWorldList();
            worldMessage.text = Loc.Format("world.imported", world.name);
        }

        private async void ExportWorld(WorldRecord world)
        {
            string fileName = SafeFileName(world.name) + "." + SaveStore.Extension;
            var result = await FileDialog.Save(Loc.Get("world.export.title"), SaveStore.Extension, fileName, path => WorldLibrary.ExportWorld(world.id, path));
            if (result == null) return;
            worldMessage.text = Loc.Get(result == SaveResult.Ok ? "save.exported" : "save.error." + result);
        }

        private void ShowRename(WorldRecord world)
        {
            CloseModal();
            modalWorldId = world.id;
            modal = UIFactory.Rect("RenameModal", root).Stretch();
            var shade = UIFactory.Image("Shade", modal, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var panel = UIFactory.Panel("RenamePanel", modal, new Vector2(700f, 350f), Loc.Get("world.rename.title"));
            modalInput = UIFactory.InputField("RenameInput", panel, Loc.Get("world.name.placeholder"), 520f, 58f, 26f);
            modalInput.text = world.name;
            modalInput.characterLimit = 48;
            modalInput.GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(520f, 58f));

            var buttons = UIFactory.Rect("RenameButtons", panel);
            buttons.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(500f, 58f));
            UIFactory.HorizontalList(buttons, 12f, TextAnchor.MiddleCenter);
            UIFactory.Button("SaveRename", buttons, Loc.Get("menu.save"), () =>
            {
                if (!WorldLibrary.RenameWorld(modalWorldId, modalInput.text))
                {
                    worldMessage.text = Loc.Get("world.name.required");
                    return;
                }
                CloseModal();
                RefreshWorldList();
            }, 220f, 56f, 22f);
            UIFactory.Button("CancelRename", buttons, Loc.Get("menu.back"), CloseModal, 180f, 56f, 22f);
        }

        private LastEmber.Net.CoopSession Coop =>
            LastEmber.Net.CoopSession.Instance != null ? LastEmber.Net.CoopSession.Instance : Instantiate(coopPrefab);

        private bool coopBusy;

        /// <summary>Plays this world and opens it to friends, who join with the code shown in game.</summary>
        // Commands find players by name: without an account, one is chosen (or confirmed) before going online.
        private void WithName(Action then)
        {
            if (!string.IsNullOrEmpty(Cloud.UserName)) { then(); return; }
            var panel = OpenModal("NameModal", Loc.Get("coop.name.title"), 360f);
            var input = UIFactory.InputField("PlayerName", panel, Loc.Get("account.name.placeholder"), 520f, 58f, 26f);
            input.characterLimit = 16;
            input.text = LastEmber.Net.CoopModeration.ChosenName;
            input.GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 12f), new Vector2(520f, 58f));
            var hint = UIFactory.Text("Hint", panel, Loc.Get("coop.name.rule"), 18f, UIFactory.InkDim, TextAlignmentOptions.Center);
            hint.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -42f), new Vector2(660f, 30f));
            var buttons = UIFactory.Rect("NameButtons", panel);
            buttons.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 30f), new Vector2(500f, 58f));
            UIFactory.HorizontalList(buttons, 12f, TextAnchor.MiddleCenter);
            UIFactory.Button("ConfirmName", buttons, Loc.Get("coop.name.ok"), () =>
            {
                if (!Cloud.IsValidUserName(input.text)) { hint.color = Color.red; return; }
                LastEmber.Net.CoopModeration.ChosenName = input.text;
                CloseModal();
                then();
            }, 220f, 56f, 22f);
            UIFactory.Button("CancelName", buttons, Loc.Get("menu.back"), CloseModal, 180f, 56f, 22f);
            input.ActivateInputField();
        }

        private async void HostWorld(WorldRecord world, bool isPublic)
        {
            CloseModal();
            if (coopBusy) return;
            coopBusy = true;
            worldMessage.text = Loc.Get("coop.starting");
            try
            {
                await Coop.Host(world.seed, world.name, isPublic);
                worldMessage.text = "";
                PlayWorld(world); // writes worldMessage only when the world cannot be opened
                if (!string.IsNullOrEmpty(worldMessage.text)) await Coop.Leave();
            }
            catch (Exception e)
            {
                worldMessage.text = Loc.Format("coop.failed", e.Message);
                await Coop.Leave();
            }
            finally { coopBusy = false; }
        }

        private int joinRun; // the join on screen now; an older one was given up
        private bool joinEnding; // given up, and not finished closing

        /// <summary>Joining, on the loading screen until the world opens, it fails or the player goes back.
        /// "still" throws when they did.</summary>
        private async void StartJoin(Func<Action, Task> join)
        {
            if (coopBusy && !joinEnding) return;
            CloseModal();
            loading.text = "";
            int run = ++joinRun;
            LoadingScreen.Join(Loc.Get("coop.joining"), () =>
            {
                joinRun++;
                joinEnding = coopBusy;
                LoadingScreen.StopJoining();
            });
            while (coopBusy) await Task.Delay(100);
            if (run != joinRun) return;
            coopBusy = true;
            try { await join(() => { if (run != joinRun) throw new OperationCanceledException(); }); }
            catch (Exception e)
            {
                Debug.LogWarning("Joining failed or was given up: " + e);
                if (run == joinRun)
                {
                    LoadingScreen.StopJoining();
                    ShowJoinFailed(e);
                }
                await Coop.Leave();
            }
            finally { coopBusy = joinEnding = false; }
        }

        private void ShowJoinFailed(Exception e)
        {
            if (e is LastEmber.Net.DifferentVersionException other) { AutoUpdate.OtherVersion(root, other.Theirs); return; }
            var panel = OpenModal("JoinFailed", Loc.Get("coop.joinfailed"), 360f);
            // Offline it may not be played at all: a copy played alone would split from everyone else's.
            // The online service's own words are technical, and most say only "Unknown": they stay in the log.
            string reason = e is CloudException c && c.Code == "offline" ? Loc.Get("coop.shared.offline")
                : e is Unity.Services.Multiplayer.SessionException ? Loc.Get("coop.notfound") : e.Message;
            var why = UIFactory.Text("Why", panel, reason, 22f, UIFactory.Ink, TextAlignmentOptions.Center);
            why.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(660f, 130f));
            WhatsNew.Place(UIFactory.Button("Back", panel, Loc.Get("menu.back"), CloseModal, 240f, 56f, 22f), 0.5f, 0f, 30f, 240f);
        }

        private void JoinFriend(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return;
            code = code.Trim().ToUpperInvariant();
            StartJoin(async still =>
            {
                bool shared = await IsSharedWorld(code);
                still();
                if (shared) { await EnterShared(code, still); return; }
                var data = await Coop.JoinByCode(code);
                still();
                // A temporary code into an always-open world: keep it in our list, as joining by its own code does.
                if (Coop.CloudCode != null)
                    try { await CloudWorlds.Entered(await Cloud.Get("worlds/" + Coop.CloudCode)); }
                    catch (Exception e) { Debug.LogWarning("Could not keep the always-open world: " + e.Message); }
                still();
                EnterAsGuest(data);
            });
        }

        // The code of an always-open world (in the cloud), or else of a game running now.
        private static async Task<bool> IsSharedWorld(string code)
        {
            if (!code.All(char.IsLetterOrDigit)) return false; // it becomes part of a cloud path
            try
            {
                await Cloud.SignInQuietly();
                return CloudWorlds.IsShared(await Cloud.Get("worlds/" + code));
            }
            catch (CloudException e)
            {
                Debug.LogWarning("Cloud world lookup failed, trying it as a game code: " + e.Message);
                return false;
            }
        }

        private void RejoinShared(string code)
        {
            CloudWorlds.Rejoin = null;
            StartJoin(async still =>
            {
                // Friends dropped together should not all try to run the world at the same moment: the strongest computer goes first.
                await Task.Delay(CloudWorlds.TakeoverDelayMs(CloudWorlds.PerformanceScore) + UnityEngine.Random.Range(0, 300));
                still();
                await EnterShared(code, still);
            });
        }

        /// <summary>An always-open world: join whoever runs it, or run it here when nobody does. No setup.</summary>
        private void OpenShared(string code) => StartJoin(still => EnterShared(code, still));

        private async Task EnterShared(string code, Action still)
        {
            var settings = CloudSettings.Instance;
            await Cloud.SignInQuietly();
            for (int attempt = 0; ; attempt++)
            {
                var doc = await Cloud.Get("worlds/" + code);
                still();
                if (!CloudWorlds.IsShared(doc)) throw new Exception(Loc.Get("coop.shared.closed"));
                if (CloudWorlds.NeedsUpdate(doc)) throw new LastEmber.Net.DifferentVersionException(Cloud.Str(doc, "minVersion"));
                string session = Cloud.Str(doc, "hostSession");
                if (!CloudWorlds.RunByOther(doc))
                {
                    var (world, data) = await CloudWorlds.Claim(doc, await CoopSession.PlayerId());
                    if (world != null)
                    {
                        string gameCode = await Coop.Host(world.seed, world.name, CloudWorlds.PrivacyOf(doc) == WorldPrivacy.Public, code);
                        await CloudWorlds.Announce(gameCode);
                        still();
                        if (!WorldLibrary.ActivateWorld(world.id)) throw new Exception(Loc.Get("save.error.Missing"));
                        SaveService.BeginLoad(data);
                        LoadWorld();
                        return;
                    }
                }
                else if (!string.IsNullOrEmpty(session)) // empty: someone is starting it right now
                {
                    try
                    {
                        var data = await Coop.JoinByCode(session);
                        still();
                        await CloudWorlds.Entered(doc);
                        still();
                        EnterAsGuest(data);
                        return;
                    }
                    // the runner may have just crashed: its heartbeat runs out soon, then we run it
                    catch (Exception e) when (!(e is OperationCanceledException) && !(e is LastEmber.Net.RefusedException) && !(e is LastEmber.Net.DifferentVersionException) && attempt < settings.joinRetries)
                    {
                        Debug.LogWarning("Joining the always-open world failed, trying again: " + e.Message);
                    }
                }
                if (attempt >= settings.joinRetries) throw new TimeoutException(Loc.Get("coop.shared.busy"));
                LoadingScreen.Say(Loc.Get("coop.shared.waiting"));
                await Task.Delay(TimeSpan.FromSeconds(settings.joinRetrySeconds));
                still();
            }
        }

        /// <summary>What to say when going online failed; another version also offers the update.</summary>
        private string Failed(Exception e)
        {
            if (e is LastEmber.Net.DifferentVersionException other) AutoUpdate.OtherVersion(root, other.Theirs);
            return Loc.Format("coop.failed", e.Message);
        }

        private void EnterAsGuest(SaveData world)
        {
            SaveService.BeginLoad(world);
            GameSession.Species = HumanSpecies.HomoSapiens; // until the guest picks theirs in the character creator
            WorldLibrary.ClearActiveWorld();
            SaveService.SavingDisabled = true;
            LoadWorld();
        }

        private RectTransform OpenModal(string name, string title, float height)
        {
            CloseModal();
            modal = UIFactory.Rect(name, root).Stretch();
            var shade = UIFactory.Image("Shade", modal, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            return UIFactory.Panel(name + "Panel", modal, new Vector2(760f, height), title);
        }

        private static RectTransform ModalList(RectTransform panel, float top)
        {
            var list = UIFactory.Rect("List", panel);
            list.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -top), new Vector2(680f, 10f));
            UIFactory.VerticalList(list, 10f, TextAnchor.UpperCenter);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return list;
        }

        /// <summary>A backup chosen in the pause menu: the menu goes back to it once the world is closed.</summary>
        public static (string worldId, string path) PendingRestore;
        private Task leaving = Task.CompletedTask;

        private void Start()
        {
            var (id, path) = PendingRestore;
            PendingRestore = default;
            var world = id == null ? null : WorldLibrary.GetWorlds().FirstOrDefault(w => w.id == id);
            if (world == null) return;
            ShowWorlds();
            RestoreBackup(world, path, true);
        }

        private void ShowBackups(WorldRecord world, string message = "")
        {
            CloseModal();
            modal = (RectTransform)BackupsWindow.Open(root, world, () => WorldLibrary.BackUp(world.id), path => RestoreBackup(world, path, false), message, RefreshWorldList).transform;
        }

        private bool restoring;

        /// <summary>
        /// Goes back to a backup, here and in the cloud. An always-open world is played from its cloud copy, so it needs the
        /// network, its owner, and nobody playing in it now.
        /// </summary>
        private async void RestoreBackup(WorldRecord world, string path, bool play)
        {
            if (restoring) return;
            restoring = true;
            CloseModal();
            var wait = UIFactory.Text("Wait", OpenModal("RestoreModal", Loc.Get("backup.title"), 300f), Loc.Get("backup.restoring"), 24f, UIFactory.Ink, TextAlignmentOptions.Center);
            wait.rectTransform.Stretch();
            string message;
            bool done = false;
            try
            {
                await leaving; // the world just closed goes up first, not on top of the old one
                while (syncing) await Task.Yield();
                bool shared = world.alwaysOpen && !string.IsNullOrEmpty(world.cloudId);
                Newtonsoft.Json.Linq.JObject doc = null;
                if (shared)
                {
                    await Cloud.SignInQuietly();
                    doc = await Cloud.Get("worlds/" + world.cloudId);
                }
                if (doc != null && Cloud.Str(doc, "owner") != Cloud.Uid) message = Loc.Get("backup.notowner");
                else if (doc != null && CloudWorlds.RunByOther(doc)) message = Loc.Get("backup.inuse");
                else
                {
                    done = WorldLibrary.Restore(world.id, path) == SaveResult.Ok;
                    message = Loc.Get(done ? "backup.restored" : "backup.failed");
                    if (done && shared) await CloudWorlds.Upload(WorldLibrary.GetWorlds().First(w => w.id == world.id));
                }
            }
            catch (CloudException e) { message = Loc.Format("cloud.syncfailed", e.Message); }
            finally { restoring = false; }
            if (this == null) return; // the menu was left meanwhile
            RefreshWorldList();
            if (done && play && WorldLibrary.PrivacyOf(world) == WorldPrivacy.Solo) { CloseModal(); PlayWorld(world); }
            else ShowBackups(world, message);
            if (done) SyncCloud();
        }

        private static string PrivacyKey(WorldPrivacy privacy, bool alwaysOpen) =>
            "world.privacy." + privacy.ToString().ToLowerInvariant() + (alwaysOpen && privacy != WorldPrivacy.Solo ? ".always" : "");

        /// <summary>Any world can be changed to any kind: only me, friends with the code, or everyone; always open or not.</summary>
        private void ShowPrivacy(WorldRecord world)
        {
            var list = ModalList(OpenModal("PrivacyModal", Loc.Get("world.privacy.title"), 740f), 100f);
            var status = UIFactory.Text("Status", list, Loc.Get("world.privacy.help"), 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
            status.rectTransform.sizeDelta = new Vector2(660f, 50f);
            void Option(WorldPrivacy privacy, bool always)
            {
                string key = PrivacyKey(privacy, always);
                UIFactory.Button(key, list, Loc.Get(key + ".long"), () => SetPrivacy(world, privacy, always, status), 640f, 54f, 20f);
            }
            Option(WorldPrivacy.Solo, false);
            Option(WorldPrivacy.Private, false);
            Option(WorldPrivacy.Private, true);
            Option(WorldPrivacy.Public, false);
            Option(WorldPrivacy.Public, true);
            Button pvp = null;
            pvp = UIFactory.Button("Pvp", list, Loc.Get(world.pvp ? "world.pvp.on" : "world.pvp.off"), () =>
            {
                WorldLibrary.SetPvp(world.id, !world.pvp);
                world.pvp = !world.pvp;
                pvp.SetLabel(Loc.Get(world.pvp ? "world.pvp.on" : "world.pvp.off"));
            }, 640f, 54f, 20f);
            Button protect = null;
            protect = UIFactory.Button("Protect", list, Loc.Get(world.protectBuilds ? "world.protect.on" : "world.protect.off"), () =>
            {
                world.protectBuilds = !world.protectBuilds;
                WorldLibrary.SetProtectBuilds(world.id, world.protectBuilds);
                protect.SetLabel(Loc.Get(world.protectBuilds ? "world.protect.on" : "world.protect.off"));
            }, 640f, 54f, 20f);
            UIFactory.Button("Back", list, Loc.Get("menu.back"), CloseModal, 640f, 54f, 20f);
        }

        private async void SetPrivacy(WorldRecord world, WorldPrivacy privacy, bool always, TextMeshProUGUI status)
        {
            CloseModal();
            try
            {
                if (always) await Cloud.SignInQuietly(); // the world lives in the cloud; no account needed
                await LastEmber.Net.CloudWorlds.SetSharing(world, privacy, always);
                if (always) await LastEmber.Net.CloudWorlds.Upload(WorldLibrary.GetWorlds().First(w => w.id == world.id));
            }
            catch (LastEmber.Net.CloudException e) { worldMessage.text = Loc.Format("cloud.syncfailed", e.Message); }
            if (modal == null) RefreshWorldList();
        }

        /// <summary>One screen to join: type a friend's code, or pick an open public world.</summary>
        private async void ShowOnline()
        {
            if (coopBusy) return;
            var list = ModalList(OpenModal("OnlineModal", Loc.Get("coop.join.title"), 860f), 100f);

            var codeRow = UIFactory.Rect("CodeRow", list);
            codeRow.sizeDelta = new Vector2(660f, 58f);
            UIFactory.HorizontalList(codeRow, 12f, TextAnchor.MiddleCenter);
            modalInput = UIFactory.InputField("JoinCode", codeRow, Loc.Get("coop.join.placeholder"), 440f, 56f, 24f);
            modalInput.characterLimit = 12;
            UIFactory.Button("ConfirmJoin", codeRow, Loc.Get("coop.join.action"), () => { string typed = modalInput.text; WithName(() => JoinFriend(typed)); }, 200f, 56f, 22f);

            var heading = UIFactory.Text("PublicHeading", list, Loc.Get("coop.public.title"), 24f, UIFactory.Ink, TextAlignmentOptions.Center);
            heading.rectTransform.sizeDelta = new Vector2(660f, 44f);
            var status = UIFactory.Text("Status", list, Loc.Get("coop.public.searching"), 22f, UIFactory.InkDim, TextAlignmentOptions.Center);
            status.rectTransform.sizeDelta = new Vector2(660f, 40f);
            var shownIn = modal;
            coopBusy = true;
            try
            {
                var found = await Coop.FindPublic();
                var shared = await PublicSharedWorlds();
                if (modal != shownIn) return; // closed while searching
                status.text = found.Count + shared.Count == 0 ? Loc.Get("coop.public.none") : "";
                foreach (var doc in shared)
                {
                    string code = Cloud.IdOf(doc);
                    UIFactory.Button("World_" + code, list, Loc.Format("coop.public.always", Cloud.Str(doc, "name")), () => WithName(() => OpenShared(code)), 660f, 54f, 20f);
                }
                foreach (var game in found)
                {
                    string id = game.Id;
                    string label = Loc.Format("coop.public.row", game.Name, game.MaxPlayers - game.AvailableSlots, game.MaxPlayers);
                    var b = UIFactory.Button("Game_" + id, list, label, () => WithName(() => JoinPublic(id)), 660f, 54f, 20f);
                    b.interactable = game.AvailableSlots > 0;
                }
            }
            catch (Exception e)
            {
                if (modal == shownIn) status.text = Failed(e);
            }
            finally { coopBusy = false; }
            if (modal == shownIn)
            {
                UIFactory.Button("Refresh", list, Loc.Get("coop.public.refresh"), ShowOnline, 660f, 54f, 20f);
                UIFactory.Button("Back", list, Loc.Get("menu.back"), CloseModal, 660f, 54f, 20f);
            }
        }

        private static async Task<List<Newtonsoft.Json.Linq.JObject>> PublicSharedWorlds()
        {
            try
            {
                await Cloud.SignInQuietly();
                // shortcut: lists every public cloud world then keeps the always-open ones; add a 2-field query when there are many
                return (await Cloud.Query("worlds", "privacy", "public")).Where(CloudWorlds.IsShared).ToList();
            }
            catch (CloudException e)
            {
                Debug.LogWarning("Listing always-open worlds failed: " + e.Message);
                return new List<Newtonsoft.Json.Linq.JObject>();
            }
        }

        private void JoinPublic(string id) => StartJoin(async still =>
        {
            var data = await Coop.JoinById(id);
            still();
            EnterAsGuest(data);
        });

        private void ShowDelete(WorldRecord world)
        {
            CloseModal();
            modalWorldId = world.id;
            modal = UIFactory.Rect("DeleteModal", root).Stretch();
            var shade = UIFactory.Image("Shade", modal, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;

            var panel = UIFactory.Panel("DeletePanel", modal, new Vector2(720f, 340f), Loc.Get("world.delete.title"));
            var warning = UIFactory.Text("DeleteWarning", panel, Loc.Format("world.delete.warning", world.name),
                22f, UIFactory.Ink, TextAlignmentOptions.Center);
            warning.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 18f), new Vector2(620f, 78f));

            var buttons = UIFactory.Rect("DeleteButtons", panel);
            buttons.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 42f), new Vector2(520f, 58f));
            UIFactory.HorizontalList(buttons, 12f, TextAnchor.MiddleCenter);
            UIFactory.Button("ConfirmDelete", buttons, Loc.Get("world.delete.confirm"), async () =>
            {
                try { await LastEmber.Net.CloudWorlds.Delete(world); }
                catch (LastEmber.Net.CloudException e) { worldMessage.text = Loc.Format("cloud.syncfailed", e.Message); }
                if (!WorldLibrary.DeleteWorld(world.id))
                {
                    worldMessage.text = Loc.Get("save.error.Failed");
                    CloseModal();
                    return;
                }
                CloseModal();
                RefreshWorldList();
            }, 250f, 56f, 21f);
            UIFactory.Button("CancelDelete", buttons, Loc.Get("menu.back"), CloseModal, 190f, 56f, 22f);
        }

        /// <summary>Deleted worlds that can still be brought back.</summary>
        private void ShowDeleted()
        {
            var worlds = WorldLibrary.DeletedWorlds();
            var panel = OpenModal("DeletedModal", Loc.Get("world.deleted.title"), 780f);
            var help = UIFactory.Text("Help", panel, Loc.Get(worlds.Count == 0 ? "world.deleted.none" : "world.deleted.help"), 20f, UIFactory.InkDim, TextAlignmentOptions.Center);
            help.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -90f), new Vector2(680f, 50f));
            var list = ModalList(panel, 160f);
            // shortcut: shows the newest that fit, the rest appear as these go; a scroll list if people delete more than that in a month
            foreach (var world in worlds.Take(7))
            {
                var row = UIFactory.Rect("Deleted", list);
                row.sizeDelta = new Vector2(680f, 58f);
                UIFactory.HorizontalList(row, 8f, TextAnchor.MiddleRight);
                var name = UIFactory.Text("Name", row, "", 21f, UIFactory.Ink, TextAlignmentOptions.Left);
                name.text = $"{world.name}\n<size=75%><color=#EDE3D18C>{Loc.Format("world.deleted.left", WorldLibrary.DaysUntilGone(world))}</color></size>";
                name.rectTransform.sizeDelta = new Vector2(330f, 56f);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
                UIFactory.Button("BringBack", row, Loc.Get("world.deleted.back"), () =>
                {
                    WorldLibrary.RestoreDeleted(world.id);
                    RefreshWorldList();
                    ShowDeleted();
                }, 170f, 50f, 19f);
                Button forget = null;
                bool sure = false;
                forget = UIFactory.Button("Forget", row, Loc.Get("world.deleted.forget"), () =>
                {
                    if (!sure) { sure = true; forget.SetLabel(Loc.Get("world.deleted.sure")); return; }
                    WorldLibrary.Forget(world.id);
                    ShowDeleted();
                }, 160f, 50f, 17f);
            }
            WhatsNew.Place(UIFactory.Button("Back", panel, Loc.Get("menu.back"), CloseModal, 240f, 56f, 22f), 0.5f, 0f, 30f, 240f);
        }

        private void OnDestroy()
        {
            LastEmber.Net.Cloud.Changed -= ShowAccountName;
            ForgetRowPictures();
        }

        private async void ResumeAccount()
        {
            try { await LastEmber.Net.Cloud.Resume(); }
            catch (LastEmber.Net.CloudException e) { loading.text = e.Message; }
            ShowAccountName();
        }

        private void ShowAccountName()
        {
            if (accountButton == null) return;
            string label = !LastEmber.Net.Cloud.SignedIn || Cloud.IsAnonymous ? Loc.Get("account.button.out")
                : Loc.Format("account.button.in", string.IsNullOrEmpty(LastEmber.Net.Cloud.UserName) ? LastEmber.Net.Cloud.Email : LastEmber.Net.Cloud.UserName);
            accountButton.GetComponentInChildren<TextMeshProUGUI>().text = label;
        }

        /// <summary>Sign in or create an account (email + password), and choose a user name others see.</summary>
        private void ShowAccount()
        {
            if (coopBusy) return;
            bool signedIn = LastEmber.Net.Cloud.SignedIn && !Cloud.IsAnonymous;
            var list = ModalList(OpenModal("AccountModal", Loc.Get("account.title"), signedIn ? 560f : 640f), 100f);
            var status = UIFactory.Text("Status", list, "", 21f, UIFactory.InkDim, TextAlignmentOptions.Center);
            status.rectTransform.sizeDelta = new Vector2(660f, 64f);

            if (!signedIn)
            {
                status.text = Loc.Get("account.why");
                var email = UIFactory.InputField("Email", list, Loc.Get("account.email"), 560f, 56f, 24f);
                email.contentType = TMP_InputField.ContentType.EmailAddress;
                email.characterLimit = 254; // the field default (16) cut emails short
                var password = UIFactory.InputField("Password", list, Loc.Get("account.password"), 560f, 56f, 24f);
                password.contentType = TMP_InputField.ContentType.Password;
                password.characterLimit = 128;
                var row = UIFactory.Rect("AccountActions", list);
                row.sizeDelta = new Vector2(660f, 58f);
                UIFactory.HorizontalList(row, 12f, TextAnchor.MiddleCenter);
                UIFactory.Button("SignIn", row, Loc.Get("account.signin"),
                    () => RunAccount(status, () => LastEmber.Net.Cloud.SignIn(email.text, password.text), true), 270f, 56f, 22f);
                UIFactory.Button("SignUp", row, Loc.Get("account.signup"),
                    () => RunAccount(status, () => LastEmber.Net.Cloud.SignUp(email.text, password.text), true), 270f, 56f, 22f);
                UIFactory.Button("Forgot", list, Loc.Get("account.forgot"), () => RunAccount(status, async () =>
                {
                    await LastEmber.Net.Cloud.SendPasswordReset(email.text);
                    status.text = Loc.Get("account.forgot.sent");
                }, false), 560f, 50f, 20f);
            }
            else
            {
                status.text = string.IsNullOrEmpty(LastEmber.Net.Cloud.UserName)
                    ? Loc.Get("account.name.choose")
                    : Loc.Format("account.signedin", LastEmber.Net.Cloud.UserName, LastEmber.Net.Cloud.Email);
                var row = UIFactory.Rect("NameRow", list);
                row.sizeDelta = new Vector2(660f, 58f);
                UIFactory.HorizontalList(row, 12f, TextAnchor.MiddleCenter);
                var name = UIFactory.InputField("UserName", row, Loc.Get("account.name.placeholder"), 400f, 56f, 24f);
                name.characterLimit = 16;
                name.text = LastEmber.Net.Cloud.UserName;
                UIFactory.Button("SaveName", row, Loc.Get("account.name.save"),
                    () => RunAccount(status, () => LastEmber.Net.Cloud.SetUserName(name.text), true), 220f, 56f, 22f);
                UIFactory.Button("SignOut", list, Loc.Get("account.signout"), () =>
                {
                    LastEmber.Net.Cloud.SignOut();
                    ShowAccount();
                }, 560f, 54f, 22f);
            }
            UIFactory.Button("Back", list, Loc.Get("menu.back"), CloseModal, 560f, 54f, 22f);
        }

        private async void RunAccount(TextMeshProUGUI status, Func<System.Threading.Tasks.Task> action, bool reopen)
        {
            if (coopBusy) return;
            coopBusy = true;
            status.text = Loc.Get("account.working");
            var shownIn = modal;
            try
            {
                await action();
                if (reopen && modal == shownIn) { coopBusy = false; ShowAccount(); }
            }
            catch (LastEmber.Net.CloudException e)
            {
                if (modal == shownIn) status.text = e.Message;
            }
            finally { coopBusy = false; }
        }

        private void CloseModal()
        {
            if (modal != null) Destroy(modal.gameObject);
            modal = null;
            modalInput = null;
            modalWorldId = null;
        }

        internal static string SafeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            name = name.Replace('/', '_').Replace('\\', '_');
            return string.IsNullOrWhiteSpace(name) ? "last-ember-world" : name;
        }

        private void ShowError(SaveResult result) => loading.text = Loc.Get("save.error." + result);

        private void LoadWorld()
        {
            loading.text = "";
            main.gameObject.SetActive(false);
            worldsScreen.gameObject.SetActive(false);
            createScreen.gameObject.SetActive(false);
            if (settings != null) settings.gameObject.SetActive(false);
            CloseModal();
            GameEvents.ClearAll();
            LoadingScreen.Show(SaveService.Pending, worldScene);
        }
    }
}