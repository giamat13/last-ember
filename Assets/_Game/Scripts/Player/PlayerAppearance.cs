using System;
using System.Collections;
using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Player
{
    /// <summary>
    /// The local player's look in this world: a world without one takes the last look used on this computer, and only
    /// the very first time asks for one. Kept in the save and shown in third-person view.
    /// A guest does not save, so their look for a friend's world is kept on their own computer.
    /// </summary>
    public class PlayerAppearance : MonoBehaviour, ISaveParticipant
    {
        private const string GuestKey = "look.guest.";
        private const string LastKey = "look.last";

        /// <summary>Raised whenever the local look changes (online players send it to the others).</summary>
        public static event Action<CharacterLook> Changed;
        public static CharacterLook Current { get; private set; }

        [SerializeField] private CharacterModel model;

        private bool creating;
        private ThirdPersonView view;

        private void Awake()
        {
            Current = null; // a new world starts without a look until its save says otherwise
            SaveService.Register(this);
            view = GetComponent<ThirdPersonView>();
        }

        private void OnDestroy() => SaveService.Unregister(this);

        private IEnumerator Start()
        {
            while (SaveService.Pending != null) yield return null; // the save is restored first
            yield return null;
            if (Current == null && SaveService.SavingDisabled)
            {
                string kept = PlayerPrefs.GetString(GuestKey + GameSession.Seed, "");
                if (!string.IsNullOrEmpty(kept)) Set(JsonUtility.FromJson<CharacterLook>(kept));
            }
            string last = PlayerPrefs.GetString(LastKey, "");
            if (Current == null && !string.IsNullOrEmpty(last)) Set(JsonUtility.FromJson<CharacterLook>(last));
            if (Current == null) OpenCreator(new CharacterLook());
        }

        public void OpenCreator(CharacterLook start)
        {
            if (creating) return;
            creating = true;
            if (view != null) view.Portrait = true;
            Show(start);
            GameEvents.CharacterCreatorRequested(start.Clone(), Show, done =>
            {
                creating = false;
                if (view != null) view.Portrait = false;
                Set(done);
            });
        }

        private void Set(CharacterLook look)
        {
            Current = look.Clone();
            Show(Current);
            PlayerPrefs.SetString(LastKey, JsonUtility.ToJson(Current));
            if (SaveService.SavingDisabled) PlayerPrefs.SetString(GuestKey + GameSession.Seed, JsonUtility.ToJson(Current));
            Changed?.Invoke(Current);
        }

        private void Show(CharacterLook look)
        {
            if (model != null) model.Apply(look);
        }

        public void Capture(SaveData data) => data.look = Current?.Clone();

        public void Restore(SaveData data)
        {
            if (SaveService.SavingDisabled || data.look == null) return; // a guest gets the host's save: not their look
            Set(data.look);
        }
    }
}
