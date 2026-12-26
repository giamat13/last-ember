using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;
using LastEmber.Player;

namespace LastEmber.Core
{
    /// <summary>
    /// Game flow in the world scene: pause, death (your bag stays where you fell), waking up again,
    /// day counter and the few story messages at nightfall and dawn.
    /// </summary>
    public class GameManager : MonoBehaviour, ISaveParticipant
    {
        public static GameManager Instance { get; private set; }

        [SerializeField] private string menuScene = "MainMenu";
        [Tooltip("Game hours that pass while you lie unconscious after dying.")]
        [SerializeField] private float hoursLostOnDeath = 4f;
        [Tooltip("After death you always wake up in the morning: this many hours after sunrise.")]
        [SerializeField] private float wakeHoursAfterSunrise = 1f;
        [SerializeField] private TimeOfDay timeOfDay;
        [Tooltip("Real minutes of play between automatic saves.")]
        [SerializeField] private float autosaveMinutes = 10f;

        public bool Paused { get; private set; }
        /// <summary>How fast the world runs when not paused: sleep speed x debug speed, at most Unity's limit.</summary>
        public float Speed => Mathf.Min(MaxSpeed, sleepSpeed * DebugSpeed);
        /// <summary>Set by the "speed" debug command; 1 = normal. Not saved.</summary>
        public float DebugSpeed { get; private set; } = 1f;
        public const float MinSpeed = 0.05f, MaxSpeed = 100f; // Unity does not run faster than 100x
        public int StartDay { get; private set; }
        public int DaysSurvived => GameClock.Day - StartDay;
        public float DeathTime { get; private set; } = -1f;

        /// <summary>Respawn hook so the AI layer can clear wolves without the core knowing about it.</summary>
        public static event System.Action BeforeRespawn;

        private bool firstNightWarned;
        private bool worldReady;

        /// <summary>The world is built and a loaded game has been put back.</summary>
        public bool WorldReady => worldReady;
        private float sinceSave;
        private float sinceHourly, sinceDanger = float.MaxValue; // real seconds since the last such backup
        [Tooltip("Real minutes of play between the hourly backups.")]
        [SerializeField] private float hourlyBackupMinutes = 60f;
        [Tooltip("Real minutes before another predator makes another backup.")]
        [SerializeField] private float dangerBackupMinutes = 10f;
        private bool cheatsUsed;
        private readonly List<CheatHistoryEntrySave> cheatHistory = new List<CheatHistoryEntrySave>();

        public bool CheatsUsed => cheatsUsed;
        public IReadOnlyList<CheatHistoryEntrySave> CheatHistory => cheatHistory;
        /// <summary>Host: the characters of friends who played in this world.</summary>
        public List<GuestSave> Guests { get; } = new List<GuestSave>();
        private string hostId; // whose character the main one is (always-open worlds change runners)
        public CheatHistoryEntrySave LastCheat => cheatHistory.Count > 0 ? cheatHistory[cheatHistory.Count - 1] : null;

        private void Awake()
        {
            Instance = this;
            StartDay = GameClock.Day;
            gameObject.AddComponent<StatsRecorder>();
            gameObject.AddComponent<ReplayRecorder>();
        }

        // Everything has had its Awake and Start by the second frame: now a loaded game can be put back.
        private System.Collections.IEnumerator Start()
        {
            yield return null;
            SaveService.ApplyPending();
            worldReady = true;
        }

        /// <summary>
        /// Saves without being asked, and backs the save up with a picture. Nothing happens while dead or before the world is in place.
        /// </summary>
        public bool Autosave(BackupKind kind = BackupKind.Save)
        {
            var player = PlayerContext.Local;
            if (!worldReady || player == null || player.Vitals.IsDead) return false;
            sinceSave = 0f;
            if (SaveService.SaveGame() != SaveResult.Ok) return false;
            var world = SaveService.SavingDisabled ? null : WorldLibrary.ActiveRecord; // a guest has nothing here to back up
            if (world == null) return true;
            if (kind == BackupKind.Save && sinceHourly > hourlyBackupMinutes * 60f) kind = BackupKind.Hourly;
            if (kind == BackupKind.Hourly) sinceHourly = 0f;
            WorldPictures.Take(WorldLibrary.FolderOf(world.id), player, kind == BackupKind.Danger);
            if (kind == BackupKind.Save && !SaveBackups.EverySave) return true; // the picture is still wanted by the world list
            var backup = WorldLibrary.BackUp(world.id, kind);
            return kind != BackupKind.Manual || backup == SaveResult.Ok;
        }

        /// <summary>A predator turns on the player: the world as it is before it gets there.</summary>
        private void OnDanger(Vector3 from)
        {
            if (sinceDanger < dangerBackupMinutes * 60f || SaveService.SavingDisabled) return;
            sinceDanger = 0f;
            Autosave(BackupKind.Danger);
        }

        /// <summary>The timer starts again after a save from the menu.</summary>
        public void NoteSaved() => sinceSave = 0f;

        private void OnApplicationQuit() => Autosave();

        /// <summary>A phone may close a game in the background without telling it.</summary>
        private void OnApplicationPause(bool paused) { if (paused && Application.isMobilePlatform) Autosave(); }

        private void TickAutosave()
        {
            if (Paused) return;
            sinceHourly += Time.unscaledDeltaTime;
            sinceDanger += Time.unscaledDeltaTime;
            sinceSave += Time.unscaledDeltaTime;
            if (sinceSave < autosaveMinutes * 60f) return;
            var player = PlayerContext.Local;
            if (!worldReady || player == null || player.Vitals.IsDead) return;
            bool saved = Autosave();
            GameEvents.Message(Loc.Get(saved ? "save.auto" : "save.error.Failed"));
        }

        public void Capture(SaveData data)
        {
            data.startDay = StartDay;
            data.guests = new List<GuestSave>(Guests);
            data.hostId = hostId;
            data.firstNightWarned = firstNightWarned;
            data.christmasGiftYear = christmasGiftYear;
            data.giftPerPlayer = true;
            data.christmasWinterYear = christmasWinterYear;
            data.seasonShiftDays = GameClock.SeasonShiftDays;
            data.cheatsUsed = cheatsUsed;
            data.cheatHistory = new List<CheatHistoryEntrySave>(cheatHistory);
        }

        public void Restore(SaveData data)
        {
            StartDay = data.startDay;
            Guests.Clear();
            if (data.guests != null) Guests.AddRange(data.guests);
            hostId = data.hostId;
            firstNightWarned = data.firstNightWarned;
            christmasGiftYear = data.christmasGiftYear;
            christmasWinterYear = data.christmasWinterYear;
            GameClock.SeasonShiftDays = data.seasonShiftDays;
            cheatHistory.Clear();
            if (data.cheatHistory != null) cheatHistory.AddRange(data.cheatHistory);
            cheatsUsed = data.cheatsUsed || cheatHistory.Count > 0;
        }

        /// <summary>Records each cheat command against this world, using local real time and game time.</summary>
        public void RecordCheat(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return;
            int gameHour = Mathf.FloorToInt(GameClock.Hour);
            int gameMinute = Mathf.Clamp(Mathf.FloorToInt((GameClock.Hour - gameHour) * 60f), 0, 59);
            cheatHistory.Add(new CheatHistoryEntrySave
            {
                realDateTime = DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture),
                gameDay = GameClock.Day + 1,
                gameTime = string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", gameHour, gameMinute),
                command = command.Trim()
            });
            cheatsUsed = true;
        }

        private void OnEnable()
        {
            GameClock.SeasonShiftDays = 0; // a loaded save sets its own
            SaveService.Register(this);
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnDayStarted += OnDawn;
            GameEvents.OnNightStarted += OnNightfall;
            GameEvents.OnDanger += OnDanger;
        }

        private void OnDisable()
        {
            SaveService.Unregister(this);
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnDayStarted -= OnDawn;
            GameEvents.OnNightStarted -= OnNightfall;
            GameEvents.OnDanger -= OnDanger;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (Speed != 1f) { sleepSpeed = 1f; DebugSpeed = 1f; ApplySpeed(); }
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void Update()
        {
            if (wantsPause) ApplyPause(); // a friend may join or leave behind the open menu
            TickAutosave();

            // An hour before sunset on the first day: a nudge, the only tutorial there is.
            if (!firstNightWarned && GameClock.Day == StartDay && GameClock.Hour > GameClock.SunsetHour - 1.5f)
            {
                firstNightWarned = true;
                GameEvents.Message(Loc.Get("msg.firstnight"), MessageKind.Ambient);
            }
        }

        private bool wantsPause;

        /// <summary>Stops the world, but not while other players are in it: there it goes on behind the menu.</summary>
        public void SetPaused(bool paused)
        {
            wantsPause = paused;
            ApplyPause();
        }

        private void ApplyPause()
        {
            bool paused = wantsPause && (!LastEmber.Net.CoopNet.Online || LastEmber.Net.CoopAvatar.AloneAsHost);
            if (Paused == paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : Speed;
            AudioListener.pause = paused;
            GameEvents.PauseChanged(paused);
        }

        // The bag drops itself (PlayerInventory listens to OnPlayerDied).
        private void OnDied()
        {
            DeathTime = Time.unscaledTime;
            // One life: the world ends with you. Autosave skips a dead player, so nothing writes it back.
            var world = GameSession.Level.oneLife ? WorldLibrary.ActiveRecord : null;
            if (world != null) WorldLibrary.DeleteWorld(world.id, true);
        }

        [Tooltip("Metres in front of the player the Christmas figurine is set down.")]
        [SerializeField] private float christmasGiftDistance = 1.3f;

        [Serializable] public struct GiftChoice { public string item; public int min, max; }
        [Tooltip("One of these is left beside the Christmas figurine, picked at random.")]
        [SerializeField] private GiftChoice[] christmasExtraGifts =
        {
            new GiftChoice { item = "fish_salmon_smoked", min = 2, max = 3 },   // keeps a month
            new GiftChoice { item = "fish_trout_smoked", min = 2, max = 3 },
            new GiftChoice { item = "fish_grayling_smoked", min = 2, max = 3 },
            new GiftChoice { item = "hazelnuts", min = 10, max = 16 },          // never spoil
            new GiftChoice { item = "fat", min = 2, max = 3 },
            new GiftChoice { item = "tinder_fungus", min = 2, max = 3 },
            new GiftChoice { item = "rope", min = 2, max = 3 },
            new GiftChoice { item = "sinew", min = 3, max = 4 },
            new GiftChoice { item = "bone_needle", min = 1, max = 1 },
        };

        private void OnNightfall()
        {
            GameEvents.Message(Loc.Get("msg.night"), MessageKind.Ambient);
            ChristmasWinterNight();
        }

        private void OnDawn()
        {
            var ctx = PlayerContext.Local;
            if (ctx != null && !ctx.Vitals.IsDead && GameClock.Day > StartDay) GameEvents.Message(Loc.Get("msg.dawn"), MessageKind.Ambient);
            if (ctx == null || ctx.Vitals.IsDead) return;
            // every player's own game gives them theirs, guests too
            int gift = Christmas.GiftYear(Christmas.Today, ctx.ChristmasGiftYear, christmasGiftYear, Christmas.Override);
            if (gift > 0) GiveChristmasFigurine(ctx, gift);
        }

        private int christmasGiftYear, christmasWinterYear;

        /// <summary>Christmas Eve night (or Christmas Day, if the Eve was missed), once a year: the world turns to winter
        /// by the morning, without time passing (the seasons move on). Host only; guests follow the host's clock.</summary>
        private void ChristmasWinterNight()
        {
            if (LastEmber.Net.CoopSession.IsGuest || !Christmas.WinterNightNow) return;
            int year = Christmas.Today.Year;
            if (christmasWinterYear == year) return;
            christmasWinterYear = year;
            // the first day of winter is tomorrow (dawn brings the gift)
            int k = GameClock.DaysToMakeWinter(GameClock.Day, GameClock.StartSeasonDayOffset, GameClock.DaysPerSeason);
            if (k > 0)
            {
                GameClock.SeasonShiftDays += k;
                GameEvents.Message(Loc.Get("msg.christmas.winter"), MessageKind.Ambient);
            }
        }

        /// <summary>A carved figurine set down beside the player, its base carved with the year (once a year per player).</summary>
        public bool GiveChristmasFigurine(PlayerContext ctx, int year)
        {
            var item = ctx.Bag.Database != null ? ctx.Bag.Database.Get(Christmas.FigurineId) : null;
            if (item == null) return false;
            var t = ctx.transform;
            Vector3 pos = t.position + t.forward * christmasGiftDistance + t.right * 0.35f + Vector3.up;
            if (Physics.Raycast(pos, Vector3.down, out var hit, 4f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point + Vector3.up * 0.01f;
            var wi = LastEmber.World.WorldItem.Spawn(new LastEmber.Crafting.ItemStack(item, 1, GameClock.TotalHours) { year = year },
                pos, Quaternion.Euler(0f, t.eulerAngles.y + 180f, 0f)); // its front (local +Z) faces the player
            if (wi == null) return false;
            wi.gameObject.AddComponent<LastEmber.World.PrizeGlint>();
            // and one useful thing beside it: good, never too good (#christmas)
            if (christmasExtraGifts.Length > 0)
            {
                var g = christmasExtraGifts[UnityEngine.Random.Range(0, christmasExtraGifts.Length)];
                var extra = ctx.Bag.Database.Get(g.item);
                if (extra != null)
                    LastEmber.World.WorldItem.Spawn(new LastEmber.Crafting.ItemStack(extra, UnityEngine.Random.Range(g.min, g.max + 1), GameClock.TotalHours),
                        pos + t.right * -0.4f + Vector3.up * 0.15f, Quaternion.Euler(0f, UnityEngine.Random.value * 360f, 0f));
            }
            christmasGiftYear = Mathf.Max(christmasGiftYear, year);
            ctx.ChristmasGiftYear = year;
            GameEvents.Message(Loc.Get("msg.christmas.gift"), MessageKind.Ambient);
            GameEvents.ChristmasMorning(pos);
            Autosave();
            return true;
        }

        /// <summary>The first time at or after <paramref name="totalHours"/> whose hour of day is <paramref name="wakeHour"/>.</summary>
        public static double NextMorning(double totalHours, float wakeHour)
        {
            double wake = System.Math.Floor(totalHours / 24.0) * 24.0 + wakeHour;
            return wake < totalHours ? wake + 24.0 : wake;
        }

        public void Respawn()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || !ctx.Vitals.IsDead) return;
            BeforeRespawn?.Invoke();
            if (timeOfDay != null) timeOfDay.SetTime(NextMorning(GameClock.TotalHours + hoursLostOnDeath, GameClock.SunriseHour + wakeHoursAfterSunrise));
            ctx.Vitals.Respawn();
            StartDay = GameClock.Day;
            firstNightWarned = GameClock.Hour > GameClock.SunsetHour - 1.5f;
            DeathTime = -1f;
            GameEvents.Message(Loc.Get(ctx.Vitals.HasSleepSpot ? "msg.respawn.bed" : "msg.respawn"), MessageKind.Ambient);
            Autosave(); // dying counts: quitting now does not undo it
        }

        /// <summary>
        /// Runs the whole world faster (sleep time-lapse). Physics steps get longer by physicsStepScale so the extra
        /// time does not cost many more physics steps per frame. 1 puts everything back.
        /// </summary>
        public void SetSpeed(float speed, float physicsStepScale = 1f)
        {
            sleepSpeed = Mathf.Max(1f, speed);
            sleepStepScale = Mathf.Max(1f, physicsStepScale);
            ApplySpeed();
        }

        /// <summary>Debug: the whole game runs this many times faster (or slower below 1), also while asleep.</summary>
        public void SetDebugSpeed(float speed)
        {
            DebugSpeed = Mathf.Clamp(speed, MinSpeed, MaxSpeed);
            ApplySpeed();
        }

        private void ApplySpeed()
        {
            if (defaultFixedStep <= 0f) defaultFixedStep = Time.fixedDeltaTime;
            float speed = Speed;
            // Fast: longer physics steps keep the step count per frame down (about 4x the speed costs one step's worth).
            // Slow: shorter steps keep physics smooth in slow motion.
            float step = speed < 1f ? speed : Mathf.Max(sleepSpeed > 1f ? sleepStepScale : 1f, speed / 4f);
            Time.fixedDeltaTime = defaultFixedStep * step;
            // the default cap (1/3 s per frame) would quietly undo most of a speed-up
            Time.maximumDeltaTime = defaultMaxDelta * Mathf.Max(1f, speed);
            if (!Paused) Time.timeScale = speed;
        }

        private float sleepSpeed = 1f, sleepStepScale = 1f;
        private float defaultFixedStep = -1f;
        private const float defaultMaxDelta = 1f / 3f;

        public void QuitToMenu()
        {
            Autosave();
            SetPaused(false);
            GameEvents.ClearAll();
            SceneManager.LoadScene(menuScene);
        }

        public static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
