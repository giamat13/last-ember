using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Net;

namespace LastEmber.UI
{
    /// <summary>
    /// A world's backups, over the world list or the pause menu: make one now, go back to one, open one as a
    /// new world, name, export or delete one.
    /// Going back is left to the caller, as the world may be running or shared.
    /// </summary>
    public class BackupsWindow : MonoBehaviour
    {
        private string worldId, worldName;
        private Func<SaveResult> backUp;
        private Action<string> restore;
        private Action worldAdded;
        private RectTransform panel;
        private readonly List<Texture2D> pictures = new List<Texture2D>();

        public static BackupsWindow Open(Transform parent, WorldRecord world, Func<SaveResult> backUp, Action<string> restore, string message = "", Action worldAdded = null)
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
            window.worldAdded = worldAdded;
            window.ShowList(message);
            return window;
        }

        private void NewPanel(string title, Vector2 size)
        {
            if (panel) Destroy(panel.gameObject);
            ForgetPictures();
            panel = UIFactory.Panel("BackupsPanel", transform, size, title);
        }

        private void ForgetPictures()
        {
            foreach (var picture in pictures) Destroy(picture);
            pictures.Clear();
        }

        private void OnDestroy() => ForgetPictures();

        private void Close() => Destroy(gameObject);

        private const float ListWidth = 1420f, RowHeight = 118f;
        private const int BagShown = 6; // kinds of items named in a row

        private void ShowList(string message)
        {
            NewPanel(Loc.Get("backup.title"), new Vector2(1500f, 940f));
            Line(worldName, 24f, UIFactory.Ink, -86f, 34f);
            Line(message != "" ? message : Loc.Get("backup.help"), 18f, message != "" ? UIFactory.Ember : UIFactory.InkDim, -120f, 48f);

            var image = UIFactory.Image("Viewport", panel, new Color(0f, 0f, 0f, 0.2f));
            image.raycastTarget = true; // catches the wheel
            var viewport = image.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 108f), new Vector2(ListWidth + 20f, 654f));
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

            var footer = UIFactory.Rect("Footer", panel).Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(ListWidth, 58f));
            UIFactory.HorizontalList(footer, 14f, TextAnchor.MiddleCenter);
            UIFactory.Button("BackUpNow", footer, Loc.Get("backup.now"), () =>
                ShowList(Loc.Get(backUp() == SaveResult.Ok ? "backup.done" : "backup.failed")), 300f, 56f, 22f);
            UIFactory.Button("Keep", footer, Loc.Format("backup.keep", SaveBackups.Kept), CycleKept, 420f, 56f, 20f);
            UIFactory.Button("Back", footer, Loc.Get("menu.back"), Close, 220f, 56f, 22f);
            float megabytes = SaveBackups.Size(WorldLibrary.BackupFolder(worldId)) / 1048576f;
            var size = UIFactory.Text("Size", footer, Loc.Format("backup.size", megabytes.ToString("0.0", CultureInfo.InvariantCulture)), 19f, UIFactory.InkDim, TextAlignmentOptions.Center);
            size.rectTransform.sizeDelta = new Vector2(300f, 56f);
        }

        /// <summary>The next choice of how many to keep. Fewer only takes effect (throws old ones away) at the next backup.</summary>
        private void CycleKept()
        {
            int next = Array.FindIndex(SaveBackups.KeepChoices, n => n > SaveBackups.Kept);
            SaveBackups.Kept = SaveBackups.KeepChoices[Mathf.Max(0, next)];
            ShowList(Loc.Get("backup.keep.help"));
        }

        private void Row(RectTransform list, SaveBackup backup)
        {
            string when = backup.atUtc.ToLocalTime().ToString("d MMM yyyy  HH:mm", CultureInfo.InvariantCulture);
            string label = Loc.Format("backup.row", when, backup.day);
            string title = backup.name == "" ? label : $"<noparse>{backup.name.Replace("</noparse>", "")}</noparse>  <size=80%><color=#EDE3D18C>{label}</color></size>";
            var row = Sized(UIFactory.Image("Backup", list, new Color(1f, 1f, 1f, 0.05f)).rectTransform, RowHeight);

            var frame = UIFactory.Image("PictureFrame", row, new Color(0f, 0f, 0f, 0.35f)).rectTransform
                .Anchor(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(181f, 102f));
            var picture = WorldPictures.LoadFile(backup.PicturePath);
            if (picture)
            {
                pictures.Add(picture);
                var shown = UIFactory.Rect("Picture", frame).Stretch().gameObject.AddComponent<RawImage>();
                shown.texture = picture;
                shown.raycastTarget = false;
            }

            string kind = Loc.Get(backup.kind == BackupKind.Restore ? "backup.undo" : "backup." + backup.kind.ToString().ToLowerInvariant());
            string details = Loc.Format("backup.details", Loc.Get("season." + backup.season.ToString().ToLowerInvariant()), Mathf.RoundToInt(backup.health), kind);
            var text = UIFactory.Text("Details", row, $"{title}\n<size=80%>{details}\n<color=#EDE3D18C>{BagText(backup)}</color></size>", 21f, UIFactory.Ink, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Anchor(Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), new Vector2(206f, 0f), new Vector2(-206f - 590f, 0f));
            text.overflowMode = TextOverflowModes.Ellipsis;

            RowButton(row, "Restore", "backup.restore", -396f, 26f, () => Confirm(label, "backup.confirm", "backup.restore", () => { Close(); restore(backup.path); }));
            RowButton(row, "AsNew", "backup.asnew", -396f, -26f, () => OpenAsNew(backup));
            RowButton(row, "Name", "backup.name", -202f, 26f, () => AskName(backup, label));
            RowButton(row, "Export", "backup.export", -202f, -26f, () => Export(backup));
            RowButton(row, "Delete", "backup.delete", -8f, 0f, () => Confirm(label, "backup.delete.confirm", "backup.delete", () => Delete(backup)));
        }

        private static string BagText(SaveBackup backup)
        {
            if (backup.bag.Count == 0) return Loc.Get("backup.bag.empty");
            // the items themselves are not loaded in the menu; their ids read well enough in English
            var names = backup.bag.OrderByDescending(i => i.count).Take(BagShown).Select(i => $"{Loc.Name("item", i.item, i.item.Replace('_', ' '))} {i.count}");
            string text = string.Join(", ", names);
            return backup.bag.Count > BagShown ? Loc.Format("backup.bag.more", text, backup.bag.Count - BagShown) : text;
        }

        private void OpenAsNew(SaveBackup backup)
        {
            string name = backup.name != "" ? backup.name : Loc.Format("backup.asnew.name", worldName, backup.day);
            bool made = WorldLibrary.ImportWorld(backup.path, out _, name) == SaveResult.Ok;
            if (made) worldAdded?.Invoke();
            ShowList(made ? Loc.Format("backup.asnew.done", name) : Loc.Get("backup.failed"));
        }

        private async void Export(SaveBackup backup)
        {
            string file = MainMenuUI.SafeFileName($"{worldName} - {backup.day}") + "." + SaveStore.Extension;
            var result = await FileDialog.Save(Loc.Get("backup.export.title"), SaveStore.Extension, file, path =>
            {
                try { File.Copy(backup.path, path, true); return SaveResult.Ok; }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return SaveResult.Failed; }
            });
            if (this && result != null) ShowList(Loc.Get(result == SaveResult.Ok ? "backup.exported" : "save.error." + result));
        }

        private async void Delete(SaveBackup backup)
        {
            bool gone = SaveBackups.Delete(backup.path);
            ShowList(Loc.Get(gone ? "backup.deleted" : "backup.failed"));
            var world = WorldLibrary.GetWorlds().FirstOrDefault(w => w.id == worldId);
            if (!gone || world == null) return;
            try { await CloudBackups.Delete(world, backup.path); }
            catch (CloudException e) { Debug.LogWarning("The cloud keeps the deleted backup: " + e.Message); }
        }

        private void AskName(SaveBackup backup, string label)
        {
            NewPanel(Loc.Get("backup.name.title"), new Vector2(820f, 380f));
            Line(label, 20f, UIFactory.InkDim, -90f, 34f);
            var input = UIFactory.InputField("Name", panel, Loc.Get("backup.name.placeholder"), 640f, 58f, 24f);
            input.characterLimit = 60;
            input.text = backup.name;
            input.GetComponent<RectTransform>().Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 4f), new Vector2(640f, 58f));
            WhatsNew.Place(UIFactory.Button("Yes", panel, Loc.Get("menu.save"), () =>
                ShowList(SaveBackups.Rename(backup.path, input.text) ? "" : Loc.Get("backup.failed")), 240f, 56f, 22f), 0.5f, -130f, 30f, 240f);
            WhatsNew.Place(UIFactory.Button("No", panel, Loc.Get("menu.back"), () => ShowList(""), 240f, 56f, 22f), 0.5f, 130f, 30f, 240f);
            input.ActivateInputField();
        }

        private static void RowButton(RectTransform row, string name, string key, float x, float y, Action click) =>
            UIFactory.Button(name, row, Loc.Get(key), click, 186f, 46f, 18f).GetComponent<RectTransform>()
                .Anchor(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(x, y), new Vector2(186f, 46f));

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
                .Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(1300f, height));

        private static RectTransform Sized(RectTransform rect, float height)
        {
            rect.sizeDelta = new Vector2(ListWidth, height);
            var size = rect.gameObject.AddComponent<LayoutElement>();
            size.preferredWidth = ListWidth;
            size.preferredHeight = height;
            return rect;
        }
    }
}
