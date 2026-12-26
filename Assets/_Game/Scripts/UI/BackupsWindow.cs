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
        private readonly List<Texture2D> pictures = new List<Texture2D>();

        public static BackupsWindow Open(Transform parent, WorldRecord world, Func<SaveResult> backUp, Action<string> restore, string message = "", Action worldAdded = null)
        {
            var root = UIFactory.Rect("BackupsWindow", parent).Stretch();
            UIStyle.ShadeFull(root);
            var window = root.gameObject.AddComponent<BackupsWindow>();
            window.worldId = world.id;
            window.worldName = world.name;
            window.backUp = backUp;
            window.restore = restore;
            window.worldAdded = worldAdded;
            window.ShowList(message);
            return window;
        }

        private void ForgetPictures()
        {
            foreach (var picture in pictures) Destroy(picture);
            pictures.Clear();
        }

        private void OnDestroy() => ForgetPictures();

        private void Close() => Destroy(gameObject);

        private const int BagShown = 6; // kinds of items named
        private RectTransform stage;
        private string chosen;          // the backup on the skin, by its file
        private string asking;          // "restore" or "delete": the next press of that button does it
        private bool naming;

        private void ShowList(string message)
        {
            if (stage) { stage.gameObject.SetActive(false); Destroy(stage.gameObject); }
            ForgetPictures();
            stage = UIStyle.Stage(transform);
            UIStyle.Head(stage, Loc.Get("backup.button"), worldName + "  ·  " + Loc.Get("backup.help"));
            UIStyle.Plain(stage, "Back", Loc.Get("menu.back"), Close, 140f).At(1396f, 48f, 140f, 44f);

            var backups = WorldLibrary.Backups(worldId);
            if (backups.All(b => b.path != chosen)) chosen = backups.Count > 0 ? backups[0].path : null;
            var list = UIStyle.Scroll(stage, 64f, 160f, 830f, 500f, 8f);
            if (backups.Count == 0) UIStyle.Words(list, Loc.Get("backup.none"), 22f, UIStyle.Dim).Size(800f, 80f);
            foreach (var backup in backups) Row(list, backup);

            var foot = UIStyle.Stack(UIStyle.Box("Foot", stage, 64f, 675f, 830f, 200f), 6f);
            var now = UIStyle.Row(foot, 830f, 60f);
            UIStyle.BarkButton(now, "BackUpNow", Loc.Get("backup.now"), () =>
                ShowList(Loc.Get(backUp() == SaveResult.Ok ? "backup.done" : "backup.failed")), 260f);
            UIStyle.Words(now, message, 18f, UIStyle.Moss, TextAlignmentOptions.MidlineLeft).Size(550f, 60f);

            var keep = Setting(foot, "backup.keep");
            UIStyle.Choice(keep, "Keep", SaveBackups.KeepChoices.Select(n => n == int.MaxValue ? "∞" : n.ToString()).ToArray(),
                () => Array.IndexOf(SaveBackups.KeepChoices, SaveBackups.Kept), i => SaveBackups.Kept = SaveBackups.KeepChoices[i], 70f);
            UIStyle.Choice(Setting(foot, "backup.everysave"), "EverySave", new[] { Loc.Get("settings.off"), Loc.Get("settings.on") },
                () => SaveBackups.EverySave ? 1 : 0, i => SaveBackups.EverySave = i == 1, 90f);
            float megabytes = SaveBackups.Size(WorldLibrary.BackupFolder(worldId)) / 1048576f;
            UIStyle.Words(foot, Loc.Format("backup.size", megabytes.ToString("0.0", CultureInfo.InvariantCulture)) + "  ·  " + Loc.Get("backup.keep.help"), 16f, UIStyle.Dim).Size(830f, 44f);

            foreach (var backup in backups)
                if (backup.path == chosen) Detail(backup);
        }

        private static RectTransform Setting(RectTransform foot, string key)
        {
            var row = UIStyle.Row(foot, 830f, 46f, 6f);
            UIStyle.Words(row, Loc.Get(key), 19f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft).Size(430f, 46f);
            return row;
        }

        private static string When(SaveBackup backup) =>
            Loc.Format("backup.row", backup.atUtc.ToLocalTime().ToString("d MMM yyyy  HH:mm", CultureInfo.InvariantCulture), backup.day);

        private static string Title(SaveBackup backup) =>
            backup.name == "" ? When(backup) : $"<noparse>{backup.name.Replace("</noparse>", "")}</noparse>";

        private static string Details(SaveBackup backup)
        {
            string kind = Loc.Get(backup.kind == BackupKind.Restore ? "backup.undo" : "backup." + backup.kind.ToString().ToLowerInvariant());
            return Loc.Format("backup.details", Loc.Get("season." + backup.season.ToString().ToLowerInvariant()), Mathf.RoundToInt(backup.health), kind);
        }

        private void Row(RectTransform list, SaveBackup backup)
        {
            var button = UIStyle.Plain(list, "Backup", "", () => { chosen = backup.path; asking = null; naming = false; ShowList(""); }, 810f, 108f);
            if (backup.path == chosen) button.targetGraphic.color = new Color(UIStyle.Chosen.r, UIStyle.Chosen.g, UIStyle.Chosen.b, 0.45f);
            var picture = WorldPictures.LoadFile(backup.PicturePath);
            if (picture) pictures.Add(picture);
            UIStyle.Picture(button.transform, picture, 160f, 90f).transform.parent.GetComponent<RectTransform>().At(10f, 9f, 160f, 90f);
            var text = UIStyle.Words(button.transform, $"{Title(backup)}\n<size=80%><color=#b3a48c>{(backup.name == "" ? Details(backup) : When(backup))}</color></size>", 21f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft);
            text.At(190f, 10f, 600f, 88f);
            text.overflowMode = TextOverflowModes.Ellipsis;
        }

        // The skin on the right: the chosen backup and what can be done with it.
        private void Detail(SaveBackup backup)
        {
            var hide = UIStyle.Hide(stage, 950f, 140f, 600f, 720f, 8f);
            UIStyle.Picture(hide, WorldPictureOf(backup), 468f, 220f);
            if (naming)
            {
                var input = UIStyle.Input(hide, "Name", Loc.Get("backup.name.placeholder"), 468f);
                input.characterLimit = 60;
                input.text = backup.name;
                input.Size(468f, 52f);
                input.ActivateInputField();
                var buttons = UIStyle.Row(hide, 468f, 52f);
                UIStyle.Plain(buttons, "Yes", Loc.Get("menu.save"), () =>
                {
                    naming = false;
                    ShowList(SaveBackups.Rename(backup.path, input.text) ? "" : Loc.Get("backup.failed"));
                }, 200f);
                UIStyle.Plain(buttons, "No", Loc.Get("menu.back"), () => { naming = false; ShowList(""); }, 160f);
                return;
            }
            UIStyle.Heading(hide, Title(backup)).Size(468f, 36f);
            UIStyle.Words(hide, $"{When(backup)}\n{Details(backup)}\n{BagText(backup)}", 17f, UIStyle.Dim).Size(468f, 92f);
            UIStyle.Go(hide, "Restore", Loc.Get(asking == "restore" ? "backup.sure" : "backup.restore"), () =>
            {
                if (asking != "restore") { asking = "restore"; ShowList(Loc.Get("backup.confirm")); return; }
                Close();
                restore(backup.path);
            }, 340f, 60f);
            var row = UIStyle.Row(hide, 468f, 44f, 8f);
            UIStyle.Plain(row, "AsNew", Loc.Get("backup.asnew"), () => OpenAsNew(backup), 230f);
            UIStyle.Plain(row, "Export", Loc.Get("backup.export"), () => Export(backup), 230f);
            var other = UIStyle.Row(hide, 468f, 44f, 8f);
            UIStyle.Plain(other, "Name", Loc.Get("backup.name"), () => { naming = true; asking = null; ShowList(""); }, 230f);
            var delete = UIStyle.Plain(other, "Delete", Loc.Get(asking == "delete" ? "backup.sure" : "backup.delete"), () =>
            {
                if (asking != "delete") { asking = "delete"; ShowList(Loc.Get("backup.delete.confirm")); return; }
                asking = null;
                Delete(backup);
            }, 230f);
            delete.GetComponentInChildren<TextMeshProUGUI>().color = UIStyle.Blood;
        }

        private Texture2D WorldPictureOf(SaveBackup backup)
        {
            var picture = WorldPictures.LoadFile(backup.PicturePath);
            if (picture) pictures.Add(picture);
            return picture;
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
    }
}
