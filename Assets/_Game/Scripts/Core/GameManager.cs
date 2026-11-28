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
        [SerializeField] private TimeOfDay timeOfDay;
        [Tooltip("Real minutes of play between automatic saves.")]
        [SerializeField] private float autosaveMinutes = 10f;

        public bool Paused { get; private set; }
        public int StartDay { get; private set; }
        public int DaysSurvived => GameClock.Day - StartDay;
        public float DeathTime { get; private set; } = -1f;

        /// <summary>Respawn hook so the AI layer can clear wolves without the core knowing about it.</summary>
        public static event System.Action BeforeRespawn;

        private bool firstNightWarned;
        private bool worldReady;
        private float sinceSave;

        private void Awake()
        {
            Instance = this;
            StartDay = GameClock.Day;
        }

        // Everything has had its Awake and Start by the second frame: now a loaded game can be put back.
        private System.Collections.IEnumerator Start()
        {
            yield return null;
            SaveService.ApplyPending();
            worldReady = true;
        }

        /// <summary>Saves without being asked. Nothing happens while dead or before the world is in place.</summary>
        public bool Autosave()
        {
            var player = PlayerContext.Local;
            if (!worldReady || player == null || player.Vitals.IsDead) return false;
            sinceSave = 0f;
            return SaveService.SaveGame() == SaveResult.Ok;
        }

        /// <summary>The timer starts again after a save from the menu.</summary>
        public void NoteSaved() => sinceSave = 0f;

        private void OnApplicationQuit() => Autosave();

        private void TickAutosave()
        {
            if (Paused) return;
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
            data.firstNightWarned = firstNightWarned;
        }

        public void Restore(SaveData data)
        {
            StartDay = data.startDay;
            firstNightWarned = data.firstNightWarned;
        }

        private void OnEnable()
        {
            SaveService.Register(this);
            GameEvents.OnPlayerDied += OnDied;
            GameEvents.OnDayStarted += OnDawn;
            GameEvents.OnNightStarted += OnNightfall;
        }

        private void OnDisable()
        {
            SaveService.Unregister(this);
            GameEvents.OnPlayerDied -= OnDied;
            GameEvents.OnDayStarted -= OnDawn;
            GameEvents.OnNightStarted -= OnNightfall;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        private void Update()
        {
            TickAutosave();

            // An hour before sunset on the first day: a nudge, the only tutorial there is.
            if (!firstNightWarned && GameClock.Day == StartDay && GameClock.Hour > GameClock.SunsetHour - 1.5f)
            {
                firstNightWarned = true;
                GameEvents.Message(Loc.Get("msg.firstnight"), MessageKind.Ambient);
            }
        }

        public void SetPaused(bool paused)
        {
            if (Paused == paused) return;
            Paused = paused;
            Time.timeScale = paused ? 0f : 1f;
            AudioListener.pause = paused;
            GameEvents.PauseChanged(paused);
        }

        // The bag drops itself (PlayerInventory listens to OnPlayerDied).
        private void OnDied() => DeathTime = Time.unscaledTime;

        private void OnNightfall() => GameEvents.Message(Loc.Get("msg.night"), MessageKind.Ambient);

        private void OnDawn()
        {
            var ctx = PlayerContext.Local;
            if (ctx != null && !ctx.Vitals.IsDead && GameClock.Day > StartDay) GameEvents.Message(Loc.Get("msg.dawn"), MessageKind.Ambient);
        }

        public void Respawn()
        {
            var ctx = PlayerContext.Local;
            if (ctx == null || !ctx.Vitals.IsDead) return;
            BeforeRespawn?.Invoke();
            if (timeOfDay != null) timeOfDay.SetTime(GameClock.TotalHours + hoursLostOnDeath);
            ctx.Vitals.Respawn();
            StartDay = GameClock.Day;
            firstNightWarned = GameClock.Hour > GameClock.SunsetHour - 1.5f;
            DeathTime = -1f;
            GameEvents.Message(Loc.Get("msg.respawn"), MessageKind.Ambient);
            Autosave(); // dying counts: quitting now does not undo it
        }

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
