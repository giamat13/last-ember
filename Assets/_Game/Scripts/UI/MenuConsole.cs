using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>Debug console in the main menu (/ opens it): runs the christmas command, so the festive menus can be
    /// tried with a pretend date without changing the computer's clock. Other commands need a world.</summary>
    public class MenuConsole : MonoBehaviour
    {
        private TMP_InputField input;
        private TextMeshProUGUI reply;
        private RectTransform box;

        public static void Add(RectTransform root)
        {
            var c = root.gameObject.AddComponent<MenuConsole>();
            c.box = UIFactory.Rect("MenuConsole", root);
            c.box.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(980f, 110f));
            c.input = UIFactory.InputField("Command", c.box, "christmas date " + System.DateTime.Now.Year + "-12-24 18:00", 980f, 52f, 24f);
            c.input.characterLimit = 80;
            ((RectTransform)c.input.transform).Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 52f));
            c.input.onSubmit.AddListener(c.Run);
            c.reply = UIFactory.Text("Reply", c.box, "", 20f, UIFactory.Ink, TextAlignmentOptions.BottomLeft);
            c.reply.rectTransform.Anchor(new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 58f), new Vector2(0f, 52f));
            c.box.gameObject.SetActive(false);
        }

        private void Update()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (!box.gameObject.activeSelf && kb.slashKey.wasPressedThisFrame)
            {
                box.gameObject.SetActive(true);
                input.SetTextWithoutNotify("");
                input.ActivateInputField();
            }
            else if (box.gameObject.activeSelf && kb.escapeKey.wasPressedThisFrame) box.gameObject.SetActive(false);
        }

        private void Run(string line)
        {
            string[] parts = line.Trim().TrimStart('/').Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return;
            if (parts[0].ToLowerInvariant() != "christmas")
            {
                reply.text = Loc.Get("menu.console.only");
                input.ActivateInputField();
                return;
            }
            bool wasNow = Christmas.Now, wasEve = Christmas.EveNow;
            reply.text = Christmas.RunCommand(parts, null, out bool ok);
            input.SetTextWithoutNotify("");
            input.ActivateInputField();
            // the look changed: build the menu again so it shows at once
            if (ok && (wasNow != Christmas.Now || wasEve != Christmas.EveNow))
            {
                UIFactory.ResetTheme();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            }
        }
    }
}
