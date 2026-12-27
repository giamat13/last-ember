using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LastEmber.Core;
using LastEmber.Net;

namespace LastEmber.UI
{
    /// <summary>The pages of the main menu in the camp look (docs/mockups/menus.html).</summary>
    public partial class MainMenuUI
    {
        private RectTransform worldList, worldDetail, underPage;
        private string pickedWorld;
        private bool renaming, sureDelete;
        private string newWorldName, newSeed;

        // ---------- title ----------

        private void BuildMainScreen()
        {
            main = UIFactory.Rect("MainScreen", root).Stretch();
            UIStyle.ShadeLeft(main);
            var stage = UIStyle.Stage(main);

            var title = UIStyle.Heading(stage, Loc.Get("game.title"), 92f).At(64f, 80f, 900f, 116f);
            title.characterSpacing = 6f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            string beta = Application.isMobilePlatform ? "\n" + Loc.Get("menu.android.beta") : ""; // taken out once it was tried on real phones
            UIStyle.Words(stage, Loc.Get("game.tagline") + beta, 19f, UIStyle.Dim).At(64f, 200f, 640f, 56f);
            if (UIFactory.Festive)
            {
                var wish = UIStyle.Words(stage, Loc.Get(UIFactory.FestiveEve && Christmas.Today.Day != Christmas.GiftLastDay ? "christmas.wish.eve" : "christmas.wish"),
                    UIFactory.FestiveEve ? 30f : 25f, UIFactory.Ember).At(64f, 250f, 640f, 40f);
                wish.fontStyle = FontStyles.Italic;
                UISnow.Add(root);
            }

            var menu = UIStyle.Stack(UIStyle.Box("Menu", stage, 64f, 300f, 520f, 530f), 4f);
            continueButton = UIStyle.MenuLine(menu, "Continue", "", Continue, 520f, 82f);
            UIStyle.MenuLine(menu, "Play", Loc.Get("world.menu.play"), ShowWorlds);
            UIStyle.MenuLine(menu, "Online", Loc.Get("coop.join"), ShowOnline);
            UIStyle.MenuLine(menu, "Settings", Loc.Get("menu.settings"), ShowSettings);
            UIStyle.MenuLine(menu, "News", Loc.Get("news.button"), () => WhatsNew.Open(gameObject, root));
            UIStyle.MenuLine(menu, "Quit", Loc.Get("menu.quit"), GameManager.QuitGame);

            accountButton = UIStyle.Plain(stage, "Account", Loc.Get("account.button.out"), ShowAccount, 300f);
            accountButton.At(1236f, 52f, 300f, 44f);
            UIStyle.Words(stage, Loc.Format("menu.version", Application.version), 17f, UIStyle.Dim).At(64f, 850f, 400f, 30f);
        }

        // ---------- worlds ----------

        private void BuildWorldsScreen()
        {
            worldsScreen = UIFactory.Rect("WorldsScreen", root).Stretch();
            UIStyle.ShadeFull(worldsScreen);
            var stage = UIStyle.Stage(worldsScreen);
            UIStyle.Head(stage, Loc.Get("world.menu.title"), Loc.Get("world.menu.subtitle"));
            UIStyle.Plain(stage, "Back", Loc.Get("menu.back"), ShowMain, 120f).At(1424f, 52f, 120f, 44f);

            worldList = UIStyle.Scroll(stage, 64f, 160f, 820f, 560f, 10f);
            var actions = UIStyle.Row(stage, 820f, 52f);
            actions.At(64f, 740f, 820f, 52f);
            UIStyle.BarkButton(actions, "CreateWorld", Loc.Get("world.create"), ShowCreate, 220f);
            UIStyle.Plain(actions, "ImportWorld", Loc.Get("world.import"), ImportWorld, 200f);
            UIStyle.Plain(actions, "DeletedWorlds", "", ShowDeleted, 240f);
            worldMessage = UIStyle.Words(stage, "", 18f, UIFactory.Ember).At(64f, 806f, 820f, 60f);
            worldDetail = UIStyle.Box("Detail", stage, 0f, 0f, 1600f, 900f);
        }

        private void RefreshWorldList()
        {
            foreach (Transform child in worldList) Destroy(child.gameObject);
            ForgetRowPictures();
            var entries = WorldLibrary.GetWorlds();
            if (entries.Count == 0) UIStyle.Words(worldList, Loc.Get("world.empty"), 24f, UIStyle.Dim).Size(820f, 80f);
            if (entries.All(w => w.id != pickedWorld)) pickedWorld = entries.FirstOrDefault()?.id;
            var pictures = new Dictionary<string, Texture2D>();
            foreach (var world in entries)
            {
                var picture = WorldPictures.Load(WorldLibrary.FolderOf(world.id), false);
                if (picture != null) rowPictures.Add(picture);
                pictures[world.id] = picture;
                var online = world.alwaysOpen ? $"   <size=65%><color=#9dbb6a>{Loc.Get("world.online")}</color></size>" : "";
                WorldRow(worldList, world.id, $"<noparse>{world.name}</noparse>{online}", WorldDetails(world), picture, 820f, world.id == pickedWorld, () =>
                {
                    pickedWorld = world.id;
                    renaming = sureDelete = false;
                    RefreshWorldList();
                });
            }
            var deleted = worldsScreen.GetComponentsInChildren<Button>(true).First(b => b.name == "DeletedWorlds");
            deleted.SetLabel($"{Loc.Get("world.deleted.button")} ({WorldLibrary.DeletedWorlds().Count})");
            ShowWorldDetail(entries.FirstOrDefault(w => w.id == pickedWorld), pickedWorld != null ? pictures[pickedWorld] : null);
        }

        // A world in a list: its picture, name and a line about it.
        private static Button WorldRow(Transform parent, string key, string name, string sub, Texture picture, float width, bool chosen, Action onClick)
        {
            var img = UIFactory.Image("World_" + key, parent, chosen ? new Color(0.91f, 0.46f, 0.18f, 0.2f) : new Color(1f, 1f, 1f, 0.06f)).Size(width, 120f);
            img.raycastTarget = true;
            var button = img.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(1f, 1f, 1f, 2.6f);
            colors.colorMultiplier = 1f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            if (chosen) UIFactory.Image("Mark", img.transform, UIFactory.Ember).At(0f, 0f, 4f, 120f);
            UIStyle.Picture(img.transform, picture, 170f, 96f).transform.parent.GetComponent<RectTransform>().At(14f, 12f, 170f, 96f);
            var title = UIStyle.Heading(img.transform, name).At(204f, 28f, width - 220f, 36f);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            title.overflowMode = TextOverflowModes.Ellipsis;
            UIStyle.Words(img.transform, sub, 17f, UIStyle.Dim).At(204f, 68f, width - 220f, 26f);
            return button;
        }

        private void ShowWorldDetail(WorldRecord world, Texture picture)
        {
            foreach (Transform child in worldDetail) Destroy(child.gameObject);
            if (world == null) return;
            var hide = UIStyle.Hide(worldDetail, 930f, 130f, 610f, 740f);
            const float w = 470f;
            UIStyle.Picture(hide, picture, w, 170f);
            if (renaming)
            {
                modalInput = UIStyle.Input(hide, "RenameInput", Loc.Get("world.name.placeholder"), w, 46f);
                modalInput.characterLimit = 48;
                modalInput.text = world.name;
            }
            else
            {
                var name = UIStyle.Heading(hide, $"<noparse>{world.name}</noparse>").Size(w, 36f);
                name.textWrappingMode = TextWrappingModes.NoWrap;
                name.overflowMode = TextOverflowModes.Ellipsis;
            }
            UIStyle.Words(hide, WorldDetails(world), 17f, UIStyle.Dim).Size(w, 30f);

            var first = UIStyle.Row(hide, w, 68f);
            UIStyle.Go(first, "Play", Loc.Get("world.play"), () => StartWorld(world), 180f);
            // an always-open world goes online by Play itself
            if (!world.alwaysOpen) UIStyle.Plain(first, "PlayOnline", Loc.Get("world.online"), () => WithName(() => HostWorld(world, WorldLibrary.PrivacyOf(world) == WorldPrivacy.Public)), 140f);

            var two = UIStyle.Row(hide, w, 44f);
            UIStyle.Plain(two, "Privacy", Loc.Get("who.button"), () => ShowPrivacy(world), 229f);
            UIStyle.Plain(two, "Backups", Loc.Get("backup.button"), () => ShowBackups(world), 229f);
            var three = UIStyle.Row(hide, w, 44f);
            UIStyle.Plain(three, "Rename", Loc.Get(renaming ? "world.rename.save" : "world.rename"), () =>
            {
                if (!renaming) { renaming = true; RefreshWorldList(); return; }
                if (!WorldLibrary.RenameWorld(world.id, modalInput.text)) { worldMessage.text = Loc.Get("world.name.required"); return; }
                renaming = false;
                RefreshWorldList();
            }, 229f);
            UIStyle.Plain(three, "Export", Loc.Get("world.export"), () => ExportWorld(world), 229f);
            var four = UIStyle.Row(hide, w, 44f);
            var delete = UIStyle.Plain(four, "Delete", Loc.Get(sureDelete ? "world.delete.sure" : "world.delete"), () =>
            {
                if (!sureDelete) { sureDelete = true; RefreshWorldList(); worldMessage.text = Loc.Format("world.delete.warning", world.name); return; }
                sureDelete = false;
                DeleteWorld(world);
            }, 229f);
            delete.GetComponentInChildren<TextMeshProUGUI>().color = UIStyle.Blood;
        }

        private async void DeleteWorld(WorldRecord world)
        {
            worldMessage.text = "";
            try { await CloudWorlds.Trash(world); }
            catch (CloudException e) { worldMessage.text = Loc.Format("cloud.syncfailed", e.Message); }
            if (!WorldLibrary.DeleteWorld(world.id)) { worldMessage.text = Loc.Get("save.error.Failed"); return; }
            RefreshWorldList();
        }

        // ---------- pages over a screen ----------

        /// <summary>A full page in place of the screen under it; CloseModal brings that screen back.</summary>
        private RectTransform Page(string name, string title, string sub, Action back)
        {
            CloseModal();
            underPage = new[] { main, worldsScreen, createScreen }.FirstOrDefault(s => s.gameObject.activeSelf);
            if (underPage != null) underPage.gameObject.SetActive(false);
            modal = UIFactory.Rect(name, root).Stretch();
            UIStyle.ShadeFull(modal);
            var stage = UIStyle.Stage(modal);
            UIStyle.Head(stage, title, sub);
            UIStyle.Plain(stage, "Back", Loc.Get("menu.back"), back, 120f).At(1424f, 52f, 120f, 44f);
            return stage;
        }

        private void CloseModal()
        {
            if (modal == null) return;
            Destroy(modal.gameObject);
            modal = null;
            if (underPage != null) underPage.gameObject.SetActive(true);
            underPage = null;
        }

        /// <summary>Deleted worlds that can still be brought back.</summary>
        private void ShowDeleted()
        {
            var stage = Page("DeletedPage", Loc.Get("world.deleted.title"), Loc.Get("world.deleted.help"), () => { CloseModal(); RefreshWorldList(); });
            var worlds = WorldLibrary.DeletedWorlds();
            if (worlds.Count == 0) UIStyle.Words(stage, Loc.Get("world.deleted.none"), 22f, UIStyle.Dim, TextAlignmentOptions.Top).At(360f, 300f, 880f, 40f);
            var list = UIStyle.Scroll(stage, 360f, 170f, 880f, 660f, 10f);
            foreach (var world in worlds)
            {
                var picture = WorldPictures.Load(WorldLibrary.FolderOf(world.id), false);
                if (picture != null) rowPictures.Add(picture);
                var row = WorldRow(list, world.id, $"<noparse>{world.name}</noparse>", Loc.Format("world.deleted.left", WorldLibrary.DaysUntilGone(world)), picture, 880f, false, null);
                row.transition = Selectable.Transition.None;
                UIStyle.Plain(row.transform, "BringBack", Loc.Get("world.deleted.back"), () =>
                {
                    WorldLibrary.RestoreDeleted(world.id);
                    ShowDeleted();
                }, 150f).At(530f, 38f, 150f, 44f);
                Button forget = null;
                bool sure = false;
                forget = UIStyle.Plain(row.transform, "Forget", Loc.Get("world.deleted.forget"), () =>
                {
                    if (!sure) { sure = true; forget.SetLabel(Loc.Get("world.deleted.sure")); return; }
                    ForgetWorld(world);
                }, 180f);
                forget.At(690f, 38f, 180f, 44f);
                forget.GetComponentInChildren<TextMeshProUGUI>().color = UIStyle.Blood;
            }
        }

        private async void ForgetWorld(WorldRecord world)
        {
            try { await CloudWorlds.Purge(world.cloudId); }
            catch (CloudException e) { worldMessage.text = Loc.Format("cloud.syncfailed", e.Message); }
            WorldLibrary.Forget(world.id);
            if (modal != null && modal.name == "DeletedPage") ShowDeleted();
        }

        // ---------- new world ----------

        private RectTransform createStage;

        private void BuildCreateScreen()
        {
            createScreen = UIFactory.Rect("CreateWorldScreen", root).Stretch();
            UIStyle.ShadeLeft(createScreen);
            createStage = UIFactory.Rect("Holder", createScreen).Stretch();
        }

        private void DrawCreate()
        {
            foreach (Transform child in createStage) Destroy(child.gameObject);
            var stage = UIStyle.Stage(createStage);
            UIStyle.Head(stage, Loc.Get("world.create.title"), Loc.Get("world.create.sub"));
            UIStyle.Plain(stage, "Cancel", Loc.Get("menu.back"), ShowWorlds, 120f).At(1424f, 52f, 120f, 44f);

            var form = UIStyle.Stack(UIStyle.Box("Form", stage, 64f, 170f, 760f, 690f), 10f);
            UIStyle.Words(form, Loc.Get("world.name"), 19f, UIStyle.Dim).Size(640f, 26f);
            worldNameField = UIStyle.Input(form, "WorldName", Loc.Get("world.name.placeholder"), 640f);
            worldNameField.characterLimit = 48;
            worldNameField.text = newWorldName;
            UIStyle.Words(form, "", 19f, UIStyle.Dim).Size(10f, 10f);
            UIStyle.Words(form, Loc.Get("menu.seed"), 19f, UIStyle.Dim).Size(640f, 26f);
            var seedRow = UIStyle.Row(form, 640f, 52f);
            seedField = UIStyle.Input(seedRow, "WorldSeed", Loc.Get("menu.seed.placeholder"), 508f);
            seedField.text = newSeed;
            UIStyle.Plain(seedRow, "Roll", Loc.Get("world.seed.roll"), () => seedField.text = UnityEngine.Random.Range(1, int.MaxValue).ToString(), 120f);
            UIStyle.Words(form, "", 19f, UIStyle.Dim).Size(10f, 10f);
            UIStyle.Words(form, Loc.Get("difficulty.title"), 19f, UIStyle.Dim).Size(640f, 26f);
            var levels = UIStyle.Row(form, 760f, 52f, 10f);
            foreach (var level in Difficulties.All)
            {
                var d = level.difficulty;
                UIStyle.BarkButton(levels, "Difficulty_" + d, Loc.Get(Difficulties.Get(d).LocKey), () =>
                {
                    newDifficulty = d;
                    KeepTyped();
                    DrawCreate();
                }, 160f, 52f, d == newDifficulty);
            }
            UIStyle.Words(form, Loc.Get(Difficulties.Get(newDifficulty).LocKey + ".hint"), 19f, UIStyle.Dim).Size(680f, 60f);
            UIStyle.Go(form, "Create", Loc.Get("world.create.action"), CreateWorld, 280f);
            createMessage = UIStyle.Words(form, "", 18f, UIFactory.Ember).Size(640f, 40f).GetComponent<TextMeshProUGUI>();

            var hide = UIStyle.Hide(stage, 930f, 140f, 610f, 720f);
            var mood = Mood((int)newDifficulty);
            if (mood != null) rowPictures.Add(mood);
            UIStyle.Picture(hide, mood, 470f, 320f);
            var land = UIStyle.Heading(hide, "").Size(470f, 36f).GetComponent<TextMeshProUGUI>();
            var about = UIStyle.Words(hide, "", 19f, UIStyle.Dim).Size(470f, 60f).GetComponent<TextMeshProUGUI>();
            void Name(string _)
            {
                land.text = string.IsNullOrWhiteSpace(worldNameField.text) ? Loc.Get("world.create.land") : $"<noparse>{worldNameField.text}</noparse>";
                about.text = Loc.Format("world.create.about", string.IsNullOrWhiteSpace(seedField.text) ? Loc.Get("menu.seed.placeholder") : seedField.text,
                    Loc.Get(Difficulties.Get(newDifficulty).LocKey));
            }
            worldNameField.onValueChanged.AddListener(Name);
            seedField.onValueChanged.AddListener(Name);
            Name("");
        }

        private void KeepTyped() { newWorldName = worldNameField.text; newSeed = seedField.text; }

        // The harder the game, the harsher the land in the picture.
        private static Texture2D Mood(int harshness)
        {
            var (season, hour) = harshness switch
            {
                0 => (Season.Summer, 10f),
                1 => (Season.Autumn, 18f),
                2 => (Season.Winter, 9f),
                _ => (Season.Winter, 23f),
            };
            return LoadingInfo.LoadPicture(season, hour);
        }

        // ---------- who may play ----------

        /// <summary>Any world can be changed to any kind: only me, friends with the code, or everyone; always open or not.</summary>
        private void ShowPrivacy(WorldRecord world, string message = "")
        {
            var stage = Page("PrivacyPage", Loc.Get("world.privacy.title"), Loc.Format("who.sub", world.name), () => { CloseModal(); RefreshWorldList(); });
            var privacy = WorldLibrary.PrivacyOf(world);
            var left = UIStyle.Stack(UIStyle.Box("Choices", stage, 64f, 170f, 800f, 680f), 14f);

            var kinds = UIStyle.Row(left, 800f, 90f, 16f);
            foreach (WorldPrivacy kind in new[] { WorldPrivacy.Solo, WorldPrivacy.Private, WorldPrivacy.Public })
            {
                var k = kind;
                string key = "who." + k.ToString().ToLowerInvariant();
                UIStyle.BarkButton(kinds, k.ToString(), Loc.Get(PrivacyKey(k, false)), () =>
                    SetPrivacy(world, k, k != WorldPrivacy.Solo && world.alwaysOpen), 230f, 90f, k == privacy, Loc.Get(key + ".short"));
            }
            UIStyle.Words(left, Loc.Get("who." + privacy.ToString().ToLowerInvariant() + ".long"), 19f, UIStyle.Dim).Size(800f, 50f);

            if (privacy != WorldPrivacy.Solo)
            {
                Choice(left, "Away", Loc.Get("who.away"), Loc.Get("who.away.sub"), new[] { Loc.Get("who.no"), Loc.Get("who.yes") },
                    world.alwaysOpen ? 1 : 0, i => SetPrivacy(world, privacy, i == 1));
                Choice(left, "Pvp", Loc.Get("who.pvp"), null, new[] { Loc.Get("who.off"), Loc.Get("who.on") }, world.pvp ? 1 : 0, i =>
                {
                    world.pvp = i == 1;
                    WorldLibrary.SetPvp(world.id, world.pvp);
                    ShowPrivacy(world);
                });
                Choice(left, "Protect", Loc.Get("who.apart"), null, new[] { Loc.Get("who.no"), Loc.Get("who.yes") }, world.protectBuilds ? 0 : 1, i =>
                {
                    world.protectBuilds = i == 0;
                    WorldLibrary.SetProtectBuilds(world.id, world.protectBuilds);
                    ShowPrivacy(world);
                });
            }

            var hide = UIStyle.Hide(stage, 950f, 140f, 600f, 720f);
            const float w = 468f;
            var picture = WorldPictures.Load(WorldLibrary.FolderOf(world.id), false);
            if (picture != null) rowPictures.Add(picture);
            UIStyle.Picture(hide, picture, w, 220f);
            UIStyle.Heading(hide, Loc.Get("who." + privacy.ToString().ToLowerInvariant() + ".title")).Size(w, 36f);
            // only an always-open world keeps one code; otherwise the game shows one while it runs
            if (privacy == WorldPrivacy.Private && world.alwaysOpen && !string.IsNullOrEmpty(world.cloudId))
            {
                UIStyle.Words(hide, world.cloudId, 40f, UIStyle.Ink).Size(w, 56f);
                Button copy = null;
                copy = UIStyle.Go(hide, "Copy", Loc.Get("who.copy"), () =>
                {
                    GUIUtility.systemCopyBuffer = world.cloudId;
                    copy.SetLabel(Loc.Get("who.copied"));
                }, 200f, 60f);
            }
            else UIStyle.Words(hide, Loc.Get("who." + privacy.ToString().ToLowerInvariant() + ".about"), 19f, UIStyle.Dim).Size(w, 90f);
            if (privacy != WorldPrivacy.Solo)
            {
                int most = WorldLibrary.MaxPlayersOf(world);
                Choice(hide, "Most", Loc.Get("who.most"), null, new[] { "2", "4", "8" }, most <= 2 ? 0 : most <= 4 ? 1 : 2, i =>
                {
                    world.maxPlayers = i == 0 ? 2 : i == 1 ? 4 : 8;
                    WorldLibrary.SetMaxPlayers(world.id, world.maxPlayers);
                    ShowPrivacy(world);
                }, w);
            }
            UIStyle.Words(stage, message, 18f, UIFactory.Ember).At(64f, 850f, 800f, 30f);
        }

        // A named choice between a few words, the chosen one in ember.
        private static void Choice(Transform parent, string name, string label, string sub, string[] options, int chosen, Action<int> pick, float width = 800f)
        {
            var row = UIFactory.Rect(name, parent).Size(width, 62f);
            var title = UIStyle.Words(row, sub == null ? label : $"{label}\n<size=80%><color=#b3a48c>{sub}</color></size>", 19f, UIStyle.Ink, TextAlignmentOptions.MidlineLeft);
            title.At(0f, 0f, width - options.Length * 80f - 10f, 58f);
            for (int i = 0; i < options.Length; i++)
            {
                int index = i;
                var b = UIStyle.Plain(row, name + i, options[i], () => pick(index), 74f, 40f, 17f);
                b.At(width - (options.Length - i) * 80f, 9f, 74f, 40f);
                if (i != chosen) continue;
                b.image.color = UIFactory.Ember;
                var colors = b.colors;
                colors.normalColor = new Color(1f, 1f, 1f, 0.9f);
                b.colors = colors;
                b.GetComponentInChildren<TextMeshProUGUI>().color = UIStyle.BarkInk;
            }
            UIFactory.Image("Dashes", row, new Color(0.79f, 0.66f, 0.47f, 0.2f)).At(0f, 60f, width, 2f);
        }

        private async void SetPrivacy(WorldRecord world, WorldPrivacy privacy, bool always)
        {
            string problem = "";
            try
            {
                if (always) await Cloud.SignInQuietly(); // the world lives in the cloud; no account needed
                await CloudWorlds.SetSharing(world, privacy, always);
                if (always) await CloudWorlds.Upload(WorldLibrary.GetWorlds().First(w => w.id == world.id));
            }
            catch (CloudException e) { problem = Loc.Format("cloud.syncfailed", e.Message); }
            if (this == null || modal == null || modal.name != "PrivacyPage") return; // left the page meanwhile
            var now = WorldLibrary.GetWorlds().FirstOrDefault(w => w.id == world.id);
            if (now != null) ShowPrivacy(now, problem);
        }

        // ---------- join ----------

        /// <summary>One page to join: type a friend's code, or pick an open public world.</summary>
        private async void ShowOnline()
        {
            if (coopBusy) return;
            var stage = Page("OnlinePage", Loc.Get("coop.join.title"), Loc.Get("coop.join.sub"), CloseModal);
            var codeRow = UIStyle.Row(stage, 820f, 56f);
            codeRow.At(64f, 170f, 820f, 56f);
            modalInput = UIStyle.Input(codeRow, "JoinCode", Loc.Get("coop.join.placeholder"), 560f, 56f);
            modalInput.characterLimit = 12;
            UIStyle.Go(codeRow, "ConfirmJoin", Loc.Get("coop.join.action"), () => { string typed = modalInput.text; WithName(() => JoinFriend(typed)); }, 240f, 56f);

            UIStyle.Heading(stage, Loc.Get("coop.public.title")).At(64f, 260f, 500f, 36f);
            UIStyle.Plain(stage, "Refresh", Loc.Get("coop.public.refresh"), ShowOnline, 130f).At(754f, 256f, 130f, 44f);
            var status = UIStyle.Words(stage, Loc.Get("coop.public.searching"), 20f, UIStyle.Dim).At(64f, 320f, 820f, 90f);
            var list = UIStyle.Scroll(stage, 64f, 320f, 820f, 530f, 10f);
            var detail = UIStyle.Box("Detail", stage, 0f, 0f, 1600f, 900f);
            var page = modal;
            coopBusy = true;
            try
            {
                var found = await Coop.FindPublic();
                var shared = await PublicSharedWorlds();
                if (modal != page) return; // closed while searching
                status.text = found.Count + shared.Count == 0 ? Loc.Get("coop.public.none") : "";

                var games = new List<(string key, string name, string sub, bool full, Action join)>();
                foreach (var doc in shared)
                {
                    string code = Cloud.IdOf(doc);
                    games.Add((code, Cloud.Str(doc, "name"), Loc.Get("coop.public.always"), false, () => WithName(() => OpenShared(code))));
                }
                foreach (var game in found)
                {
                    string id = game.Id;
                    games.Add((id, game.Name, Loc.Format("coop.public.row", game.MaxPlayers - game.AvailableSlots, game.MaxPlayers), game.AvailableSlots <= 0,
                        () => WithName(() => JoinPublic(id))));
                }

                var art = Mood(1);
                if (art != null) rowPictures.Add(art);
                void Pick(int at)
                {
                    foreach (Transform child in list) Destroy(child.gameObject);
                    for (int i = 0; i < games.Count; i++)
                    {
                        int index = i;
                        WorldRow(list, games[i].key, $"<noparse>{games[i].name}</noparse>", games[i].sub, art, 820f, i == at, () => Pick(index));
                    }
                    foreach (Transform child in detail) Destroy(child.gameObject);
                    if (games.Count == 0) return;
                    var (_, name, sub, full, join) = games[at];
                    var hide = UIStyle.Hide(detail, 950f, 140f, 600f, 720f);
                    UIStyle.Picture(hide, art, 468f, 280f);
                    UIStyle.Heading(hide, $"<noparse>{name}</noparse>").Size(468f, 36f);
                    UIStyle.Words(hide, sub, 19f, UIStyle.Dim).Size(468f, 40f);
                    if (full) UIStyle.Words(hide, Loc.Get("coop.public.full"), 19f, UIStyle.Blood).Size(468f, 40f);
                    else UIStyle.Go(hide, "Join", Loc.Get("coop.public.join"), join, 280f);
                }
                Pick(0);
            }
            catch (Exception e)
            {
                if (modal == page) status.text = Failed(e);
            }
            finally { coopBusy = false; }
        }
    }
}
