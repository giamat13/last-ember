using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;

namespace LastEmber.UI
{
    /// <summary>
    /// A world's backups, over the world list or the pause menu: make one now, go back to one, or delete one.
    /// Going back is left to the caller, as the world may be running or shared.
    /// </summary>
    public class BackupsWindow : MonoBehaviour
    {
        private string worldId, worldName;
        private Func<SaveResult> backUp;
        private Action<string> restore;
        private RectTransform panel;

        public static BackupsWindow Open(Transform parent, WorldRecord world, Func<SaveResult> backUp, Action<string> restore, string message = "")
        {
            var root = UIFactory.Rect("BackupsWindow", parent).Stretch();
            var shade = UIFactory.Image("Shade", root, new Color(0f, 0f, 0f, 0.72f));
            shade.rectTransform.Stretch();
            shade.raycastTarget = true;
            var window = root.gameObject.AddComponent<BackupsWindow>();
            window.worldId = world.id;
            window.worldName = world.name;
            window.backUp = backUp;
            window.restore = restore;
            window.ShowList(message);
            return window;
        }

        private void NewPanel(string title, Vector2 size)
        {
            if (panel) Destroy(panel.gameObject);
            panel = UIFactory.Panel("BackupsPanel", transform, size, title);
        }

        private void Close() => Destroy(gameObject);

        private void ShowList(string message)
        {
            NewPanel(Loc.Get("backup.title"), new Vector2(1000f, 800f));
            Line(worldName, 24f, UIFactory.Ink, -86f, 34f);
            Line(message != "" ? message : Loc.Get("backup.help"), 18f, message != "" ? UIFactory.Ember : UIFactory.InkDim, -122f, 48f);

            var now = UIFactory.Button("BackUpNow", panel, Loc.Get("backup.now"), () =>
                ShowList(Loc.Get(backUp() == SaveResult.Ok ? "backup.done" : "backup.failed")), 420f, 56f, 24f);
            now.GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -178f), new Vector2(420f, 56f));

            var image = UIFactory.Image("Viewport", panel, new Color(0f, 0f, 0f, 0.2f));
            image.raycastTarget = true; // catches the wheel
            var viewport = image.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 104f), new Vector2(920f, 446f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var list = UIFactory.Rect("List", viewport).Anchor(new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), Vector2.zero, Vector2.zero);
            UIFactory.VerticalList(list, 6f, TextAnchor.UpperCenter);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = list;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 45f;

            var backups = WorldLibrary.Backups(worldId);
            if (backups.Count == 0) Sized(UIFactory.Text("None", list, Loc.Get("backup.none"), 22f, UIFactory.InkDim).rectTransform, 80f);
            foreach (var backup in backups) Row(list, backup);

            WhatsNew.Place(UIFactory.Button("Back", panel, Loc.Get("menu.back"), Close, 240f, 56f, 22f), 0.5f, 0f, 30f, 240f);
        }

        private void Row(RectTransform list, SaveBackup backup)
        {
            string when = backup.atUtc.ToLocalTime().ToString("d MMM yyyy  HH:mm", CultureInfo.InvariantCulture);
            string label = Loc.Format("backup.row", when, backup.day);
            var row = Sized(UIFactory.Image("Backup", list, new Color(1f, 1f, 1f, 0.05f)).rectTransform, 62f);
            string kind = Loc.Get(backup.kind == BackupKind.Restore ? "backup.undo" : "backup." + backup.kind.ToString().ToLowerInvariant());
            var text = UIFactory.Text("When", row, label + "\n<size=75%><color=#EDE3D18C>" + kind + "</color></size>", 21f, UIFactory.Ink, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(-340f, 0f));
            RowButton(row, "Restore", "backup.restore", -140f, 170f, () => Confirm(label, "backup.confirm", "backup.restore", () => { Close(); restore(backup.path); }));
            RowButton(row, "Delete", "backup.delete", -10f, 120f, () => Confirm(label, "backup.delete.confirm", "backup.delete", () =>
                ShowList(Loc.Get(SaveBackups.Delete(backup.path) ? "backup.deleted" : "backup.failed"))));
        }

        private static void RowButton(RectTransform row, string name, string key, float x, float width, Action click) =>
            UIFactory.Button(name, row, Loc.Get(key), click, width, 44f, 19f).GetComponent<RectTransform>()
                .Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, 0f), new Vector2(width, 44f));

        private void Confirm(string label, string questionKey, string yesKey, Action yes)
        {
            NewPanel(Loc.Get(yesKey), new Vector2(820f, 380f));
            var text = UIFactory.Text("Question", panel, label + "\n\n" + Loc.Get(questionKey), 22f, UIFactory.Ink, TextAlignmentOptions.Center);
            text.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(740f, 160f));
            WhatsNew.Place(UIFactory.Button("Yes", panel, Loc.Get(yesKey), yes, 240f, 56f, 22f), 0.5f, -130f, 30f, 240f);
            WhatsNew.Place(UIFactory.Button("No", panel, Loc.Get("menu.back"), () => ShowList(""), 240f, 56f, 22f), 0.5f, 130f, 30f, 240f);
        }

        private void Line(string text, float size, Color color, float y, float height) =>
            UIFactory.Text("Line", panel, text, size, color, TextAlignmentOptions.Center).rectTransform
                .Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(900f, height));

        private static RectTransform Sized(RectTransform rect, float height)
        {
            rect.sizeDelta = new Vector2(900f, height);
            var size = rect.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = 900f;
            size.preferredHeight = height;
            return rect;
        }
    }
}
