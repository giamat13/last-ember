using System;
using System.Collections.Generic;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>A system that has something to put in a save and take back out of it.</summary>
    public interface ISaveParticipant
    {
        void Capture(SaveData data);
        void Restore(SaveData data);
    }

    /// <summary>
    /// Saving and loading without systems knowing each other: each registers itself and handles its own part.
    /// The world reads <see cref="Pending"/> while it builds; everything else is restored one frame later.
    /// </summary>
    public static class SaveService
    {
        private static readonly List<ISaveParticipant> participants = new List<ISaveParticipant>();

        // The active slot is selected by the world list; no selected world falls back to the legacy slot.
        public static SaveStore Store => WorldLibrary.ActiveStore;

        /// <summary>The save being loaded, until the world scene has taken it all in.</summary>
        public static SaveData Pending { get; private set; }

        public static void Register(ISaveParticipant p) { if (!participants.Contains(p)) participants.Add(p); }
        public static void Unregister(ISaveParticipant p) => participants.Remove(p);

        public static SaveData Capture()
        {
            var data = new SaveData { seed = GameSession.Seed, species = GameSession.Species.ToString(), difficulty = GameSession.Difficulty.ToString(), totalHours = GameClock.TotalHours };
            foreach (var p in participants) p.Capture(data);
            return data;
        }

        /// <summary>Set while playing in someone else's online world: their world is not ours to save.</summary>
        public static bool SavingDisabled { get; set; }

        /// <summary>After the world was written to disk (the cloud copy listens).</summary>
        public static event Action<SaveData> Saved;

        /// <summary>A guest reached a save point: nothing is written here, their character goes to the host.</summary>
        public static event Action GuestSaving;

        public static SaveResult SaveGame()
        {
            if (SavingDisabled)
            {
                GuestSaving?.Invoke();
                return SaveResult.Ok;
            }
            var data = Capture();
            var result = Store.Write(data);
            if (result == SaveResult.Ok)
            {
                WorldLibrary.UpdateActiveFrom(data);
                Saved?.Invoke(data);
            }
            return result;
        }

        /// <summary>Call before loading the world scene.</summary>
        public static void BeginLoad(SaveData data)
        {
            Pending = data;
            GameSession.Seed = data.seed;
            GameSession.Species = HumanTypes.Parse(data.species);
            GameSession.Difficulty = Difficulties.Parse(data.difficulty);
            GameClock.TotalHours = data.totalHours;
        }

        public static void ApplyPending()
        {
            if (Pending == null) return;
            foreach (var p in participants.ToArray()) p.Restore(Pending);
            Pending = null;
        }

        public static void ForgetPending() => Pending = null;
    }
}