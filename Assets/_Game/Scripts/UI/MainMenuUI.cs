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
            title.rectTransform.sizeDelta = new Vector2(700f, 120f);
            var tag = UIFactory.Text("Tagline", main, Loc.Get("game.tagline"), 24f, UIFactory.InkDim, TextAlignmentOptions.Left);
            tag.rectTransform.sizeDelta = new Vector2(700f, 70f);

            UIFactory.Button("Start", main, Loc.Get("menu.start"), StartGame);
            UIFactory.Button("Settings", main, Loc.Get("menu.settings"), () => { main.gameObject.SetActive(false); settings.gameObject.SetActive(true); });
            UIFactory.Button("Quit", main, Loc.Get("menu.quit"), GameManager.QuitGame);

            loading = UIFactory.Text("Loading", root, "", 26f, UIFactory.InkDim, TextAlignmentOptions.BottomLeft);
            loading.rectTransform.Anchor(Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(160f, 60f), new Vector2(600f, 40f));

            settings = SettingsPanel.Create(root, () => { settings.gameObject.SetActive(false); main.gameObject.SetActive(true); });

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Time.timeScale = 1f;
            AudioListener.volume = PlayerPrefs.GetFloat("le.volume", 0.9f);
        }

        private void StartGame()
        {
            loading.text = "...";
            main.gameObject.SetActive(false);
            GameEvents.ClearAll();
            GameSession.NewGame(); // a new seed: every new game is a new world
            SceneManager.LoadSceneAsync(worldScene);
        }
    }
}
