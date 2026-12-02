using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Title screen: Start, Settings (graphics levels and options), Quit. A small fire burns behind it.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private string worldScene = "World";

        private RectTransform main;
        private SettingsPanel settings;
        private TextMeshProUGUI loading;
        private TMP_InputField seedField;
        private string confirming;
        private UnityEngine.UI.Button humanButton;
        private TextMeshProUGUI humanInfo;
        private int humanIndex;

        private void NextHuman()
        {
            humanIndex = (humanIndex + 1) % HumanTypes.All.Length;
            ShowHuman();
        }

        private void ShowHuman()
        {
            var type = HumanTypes.All[humanIndex];
            humanButton.GetComponentInChildren<TextMeshProUGUI>().text = Loc.Get(type.LocKey + ".name");
            humanInfo.text = Loc.Get(type.LocKey + ".desc");
        }

        private void Awake()
        {
            var canvas = UIFactory.CreateCanvas("MenuUI", 10);
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;

            main = UIFactory.Rect("Main", root);
            main.Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(160f, 0f), new Vector2(700f, 640f));
            UIFactory.VerticalList(main, 16f, TextAnchor.MiddleLeft);

            var title = UIFactory.Text("Title", main, Loc.Get("game.title"), 96f, UIFactory.Ink, TextAlignmentOptions.Left);
            title.characterSpacing = 18f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.rectTransform.sizeDelta = new Vector2(700f, 120f);
            var tag = UIFactory.Text("Tagline", main, Loc.Get("game.tagline"), 24f, UIFactory.InkDim, TextAlignmentOptions.Left);
            tag.rectTransform.sizeDelta = new Vector2(700f, 70f);

            if (SaveService.Store.HasSave) UIFactory.Button("Continue", main, Loc.Get("menu.load"), ContinueGame);
            var seedRow = UIFactory.Row(main, Loc.Get("menu.seed"), 700f, 48f);
            seedField = UIFactory.InputField("Seed", seedRow, Loc.Get("menu.seed.placeholder"), 340f);
            var humanRow = UIFactory.Row(main, Loc.Get("menu.human"), 700f, 48f);
            humanButton = UIFactory.Button("Human", humanRow, "", NextHuman, 340f, 48f, 24f);
            humanInfo = UIFactory.Text("HumanInfo", main, "", 20f, UIFactory.InkDim, TextAlignmentOptions.Left);
            humanInfo.rectTransform.sizeDelta = new Vector2(700f, 56f);
            ShowHuman();
            UIFactory.Button("Start", main, Loc.Get("menu.start"), StartGame);
            UIFactory.Button("Import", main, Loc.Get("menu.import"), ImportGame);
            UIFactory.Button("Settings", main, Loc.Get("menu.settings"), () => { main.gameObject.SetActive(false); settings.gameObject.SetActive(true); });
            UIFactory.Button("Quit", main, Loc.Get("menu.quit"), GameManager.QuitGame);

            loading = UIFactory.Text("Loading", root, "", 26f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            loading.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(160f, 60f), new Vector2(900f, 40f));

            settings = SettingsPanel.Create(root, () => { settings.gameObject.SetActive(false); main.gameObject.SetActive(true); });

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.volume = PlayerPrefs.GetFloat("le.volume", 0.9f);
        }

        /// <summary>The first press only warns, when there is a saved game to lose.</summary>
        private bool Confirmed(string choice)
        {
            if (!SaveService.Store.HasSave || confirming == choice) return true;
            confirming = choice;
            loading.text = Loc.Get("save.replace");
            return false;
        }

        private void StartGame()
        {
            if (!Confirmed("new")) return;
            GameSession.NewGame(GameSession.SeedFromText(seedField.text), HumanTypes.All[humanIndex].species); // empty = a random world
            LoadWorld();
        }

        private void ContinueGame()
        {
            var result = SaveService.Store.TryRead(out var data);
            if (result != SaveResult.Ok) { ShowError(result); return; }
            SaveService.BeginLoad(data);
            LoadWorld();
        }

        /// <summary>A file the player picks becomes the saved game and is played at once.</summary>
        private void ImportGame()
        {
            if (!Confirmed("import")) return;
            var path = FileDialog.Open(Loc.Get("save.dialog.import"), SaveStore.Extension);
            if (path == null) return;
            var result = SaveService.Store.Import(path);
            if (result != SaveResult.Ok) { ShowError(result); return; }
            ContinueGame();
        }

        private void ShowError(SaveResult result) => loading.text = Loc.Get("save.error." + result);

        private void LoadWorld()
        {
            loading.text = "...";
            main.gameObject.SetActive(false);
            GameEvents.ClearAll();
            SceneManager.LoadSceneAsync(worldScene);
        }
    }
}
