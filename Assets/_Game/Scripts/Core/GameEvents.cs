using System;
using UnityEngine;

namespace LastEmber.Core
{
    /// <summary>How a message is shown. Nothing is a plain line of text in a corner.</summary>
    public enum MessageKind
    {
        Event,      // something you did: short caption above the hotbar
        Denied,     // you can't do that: red words under the crosshair, the crosshair shakes
        Ambient,    // night, dawn, a howl: a quiet title in the upper third
        WarnCold, WarnHunger, WarnThirst, WarnSick   // no words: that meter shakes and changes colour
    }

    public enum DamageType { Generic, Animal, Fall, Starvation, Dehydration, Cold, Poison, Burn, Drowning, Human, Sting }

    /// <summary>
    /// Global event hub. Systems never reference each other directly; they publish and listen here.
    /// </summary>
    public static class GameEvents
    {
        public static event Action<float, int> OnTimeOfDayChanged;      // hour (0-24), day index
        public static event Action<int> OnNewDay;
        public static event Action OnNightStarted;
        public static event Action OnDayStarted;
        /// <summary>The Christmas gift was set down: where (reindeer and their trail come near).</summary>
        public static event Action<Vector3> OnChristmasMorning;
        /// <summary>A fresh trail of prints from a point to another (kind = TrackKind).</summary>
        public static event Action<Vector3, Vector3, TrackKind> OnTrailLaid;
        /// <summary>A legendary animal was killed: its id and where it fell.</summary>

        public static event Action<float, DamageType> OnPlayerDamaged;
        public static event Action OnPlayerDied;
        public static event Action OnPlayerRespawned;

        public static event Action OnInventoryChanged;
        public static event Action<string> OnItemCollected;            // item id
        public static event Action<string> OnRecipeLearned;            // recipe id
        public static event Action<string> OnItemCrafted;              // item id
        public static event Action<Vector3> OnFireLit;
        public static event Action OnPlayerAte, OnPlayerDrank;
        public static event Action OnPlayerIll, OnTeaDrunk, OnPersonJoined, OnTraded; // this player, for the statistics
        /// <summary>Someone here changed a built thing (fire lit, basket filled, meat hung): its state, for the other players.</summary>
        public static event Action<StructureSave> OnStructureChanged;
        /// <summary>An item was dropped / thrown here (for the other players).</summary>
        public static event Action<DroppedItemSave> OnItemDropped;
        /// <summary>Someone here picked up a dropped item: its id and how many are left.</summary>
        public static event Action<string, int> OnItemTaken;
        /// <summary>This player changed the generated world (for the others) / another player did (to apply here).</summary>
        /// <summary>A dropped bag appeared here or someone here took from it (for the other players).</summary>
        public static event Action<BagSave> OnBagChanged;
        public static event Action<WorldChange> OnWorldChanged, OnRemoteWorldChanged;
        public static event Action<string, MessageKind> OnMessage;     // text and how to show it
        public static event Action<Vector3, float> OnNoise;           // position, loudness radius (m)
        public static event Action<bool> OnPauseChanged;
        public static event Action<string, int> OnItemGained;         // item id, how many went into the bag
        public static event Action<float> OnDamageDealt;              // by this player to an animal
        public static event Action<string> OnAnimalKilled;            // animal id, killed by this player
        public static event Action<Vector3> OnDanger;                 // a predator turns on the player, from here
        public static event Action OnQualityChanged;
        public static event Action OnWorldAreaChanged;               // terrain chunks appeared or went away

        public static event Action<CueType> OnCue;
        public static event Action<int, Action<bool[]>> OnCarvingRequested; // grid size, called with the drawing (not on cancel)
        public static event Action<Skill, string, float, bool> OnSkillPractice;   // skill, action, XP, failed

        public static void CarvingRequested(int size, Action<bool[]> done) => OnCarvingRequested?.Invoke(size, done);
        /// <summary>Tea (#28): pick up to max ingredients from these item ids; called with the chosen ids in order (not on cancel).</summary>
        /// <summary>A tribe store was opened; the object is its inventory.</summary>
        public static event Action<object> OnStoreRequested;
        public static void StoreRequested(object contents) => OnStoreRequested?.Invoke(contents);

        public static event Action<System.Collections.Generic.List<string>, int, Action<System.Collections.Generic.List<string>>> OnTeaRequested;
        public static void TeaRequested(System.Collections.Generic.List<string> available, int max, Action<System.Collections.Generic.List<string>> done) =>
            OnTeaRequested?.Invoke(available, max, done);
        public static event Action<int, int, Action<bool[]>> OnStoneShapeRequested; // grid size, stones in the bag, called with the drawing (not on cancel)
        public static event Action<StructureSave> OnStructureBuilt;          // this player placed something
        public static void StructureBuilt(StructureSave s) => OnStructureBuilt?.Invoke(s);
        public static event Action<string, Vector3> OnStructureRemoved;      // this player took apart (recipe, where)
        public static void StructureRemoved(string recipe, Vector3 at) => OnStructureRemoved?.Invoke(recipe, at);
        public static event Action<StructureSave> OnRemoteStructureBuilt;    // another player placed something
        public static void RemoteStructureBuilt(StructureSave s) => OnRemoteStructureBuilt?.Invoke(s);
        public static event Action<Vector3> OnHomeMoved;                     // the tribe store was set down somewhere new
        public static void HomeMoved(Vector3 at) => OnHomeMoved?.Invoke(at);
        public static event Action<bool> OnAfkRequested;                    // host hides / shows their body
        public static void AfkRequested(bool on) => OnAfkRequested?.Invoke(on);
        public static event Action<bool> OnMenuAway;                        // the pause menu opened / closed (online: away as /afk)
        public static void MenuAway(bool on) => OnMenuAway?.Invoke(on);
        public static event Action<bool> OnPvpRequested; // owner turns fighting between players on/off
        public static void PvpRequested(bool on) => OnPvpRequested?.Invoke(on);
        public static event Action<int> OnCallMade; // the own player shouted (0) or whistled (1) to find the others (#97)
        public static void CallMade(int kind) => OnCallMade?.Invoke(kind);
        public static event Action<Vector3, int> OnCallHeard; // another player's call reached this computer: from where, kind
        public static void CallHeard(Vector3 at, int kind) => OnCallHeard?.Invoke(at, kind);
        public static event Action<Vector3> OnCallDirection; // a call was heard here: where from, for the brief arrow
        public static void CallDirection(Vector3 from) => OnCallDirection?.Invoke(from);
        public static event Action<string, string> OnCommandFromPlayer; // a player with cheats ran a command on this one: who, line
        public static void CommandFromPlayer(string who, string line) => OnCommandFromPlayer?.Invoke(who, line);

        public static event Action<bool, float> OnArmSwung; // the own player struck or threw: thrust, seconds
        public static void ArmSwung(bool thrust, float seconds) => OnArmSwung?.Invoke(thrust, seconds);
        public static event Action<int, bool, float> OnOtherSwung; // a friend struck or threw, as seen here: avatar id, thrust, seconds
        public static void OtherSwung(int id, bool thrust, float seconds) => OnOtherSwung?.Invoke(id, thrust, seconds);

        public static event Action<string, string, string> OnModerationRequested; // kick / ban / unban / list, name, message
        public static void ModerationRequested(string verb, string name, string message) => OnModerationRequested?.Invoke(verb, name, message);
        public static event Action<string, bool> OnOpRequested; // user name, give (true) or take (false) cheats
        public static void OpRequested(string name, bool grant) => OnOpRequested?.Invoke(name, grant);
        // The look now, called on every change (preview), called with the final look when done.
        public static event Action<CharacterLook, Action<CharacterLook>, Action<CharacterLook>> OnCharacterCreatorRequested;
        public static void CharacterCreatorRequested(CharacterLook look, Action<CharacterLook> preview, Action<CharacterLook> done) =>
            OnCharacterCreatorRequested?.Invoke(look, preview, done);
        public static event Action<float, float> OnCreatorView; // turn of the character (degrees), how close to the face 0..1
        public static void CreatorView(float turn, float close) => OnCreatorView?.Invoke(turn, close);
        public static void StoneShapeRequested(int size, int have, Action<bool[]> done) => OnStoneShapeRequested?.Invoke(size, have, done);
        public static void Cue(CueType cue) => OnCue?.Invoke(cue);
        public static void SkillPractice(Skill skill, string action, float amount = 1f, bool failed = false) =>
            OnSkillPractice?.Invoke(skill, action, amount, failed);

        public static void QualityChanged() => OnQualityChanged?.Invoke();
        public static void WorldAreaChanged() => OnWorldAreaChanged?.Invoke();

        public static void TimeOfDayChanged(float hour, int day) => OnTimeOfDayChanged?.Invoke(hour, day);
        public static void NewDay(int day) => OnNewDay?.Invoke(day);
        public static void NightStarted() => OnNightStarted?.Invoke();
        public static void DayStarted() => OnDayStarted?.Invoke();
        public static void ChristmasMorning(Vector3 at) => OnChristmasMorning?.Invoke(at);
        public static void TrailLaid(Vector3 from, Vector3 to, TrackKind kind) => OnTrailLaid?.Invoke(from, to, kind);
        public static void PlayerDamaged(float amount, DamageType type) => OnPlayerDamaged?.Invoke(amount, type);
        public static void PlayerDied() => OnPlayerDied?.Invoke();
        public static void PlayerRespawned() => OnPlayerRespawned?.Invoke();
        public static void InventoryChanged() => OnInventoryChanged?.Invoke();
        public static void ItemCollected(string itemId) => OnItemCollected?.Invoke(itemId);
        public static void RecipeLearned(string recipeId) => OnRecipeLearned?.Invoke(recipeId);
        public static void ItemCrafted(string itemId) => OnItemCrafted?.Invoke(itemId);
        public static void FireLit(Vector3 position) => OnFireLit?.Invoke(position);
        public static void PlayerIll() => OnPlayerIll?.Invoke();
        public static void TeaDrunk() => OnTeaDrunk?.Invoke();
        public static void PersonJoined() => OnPersonJoined?.Invoke();
        public static void Traded() => OnTraded?.Invoke();
        public static void PlayerAte() => OnPlayerAte?.Invoke();
        public static void PlayerDrank() => OnPlayerDrank?.Invoke();
        public static void StructureChanged(StructureSave s) => OnStructureChanged?.Invoke(s);
        public static void ItemDropped(DroppedItemSave s) => OnItemDropped?.Invoke(s);
        public static void ItemTaken(string id, int left) => OnItemTaken?.Invoke(id, left);
        public static void BagChanged(BagSave s) => OnBagChanged?.Invoke(s);
        public static void WorldChanged(WorldChange c) => OnWorldChanged?.Invoke(c);
        public static void RemoteWorldChanged(WorldChange c) => OnRemoteWorldChanged?.Invoke(c);
        public static void Message(string text, MessageKind kind = MessageKind.Event) => OnMessage?.Invoke(text, kind);

        /// <summary>Another player wants to swap with this one.</summary>
        public static event Action<string> OnTradeAsked;
        public static void TradeAsked(string who) => OnTradeAsked?.Invoke(who);
        public static void Noise(Vector3 position, float radius) => OnNoise?.Invoke(position, radius);
        public static void ItemGained(string itemId, int count) => OnItemGained?.Invoke(itemId, count);
        public static void DamageDealt(float amount) => OnDamageDealt?.Invoke(amount);
        public static void AnimalKilled(string animalId) => OnAnimalKilled?.Invoke(animalId);
        public static void PauseChanged(bool paused) => OnPauseChanged?.Invoke(paused);
        public static void Danger(Vector3 from) => OnDanger?.Invoke(from);

        /// <summary>Clears all listeners (called when a scene unloads so stale objects don't receive events).</summary>
        public static void ClearAll()
        {
            OnTimeOfDayChanged = null; OnNewDay = null; OnNightStarted = null; OnDayStarted = null; OnChristmasMorning = null; OnTrailLaid = null;
            OnPlayerDamaged = null; OnPlayerDied = null; OnPlayerRespawned = null;
            OnInventoryChanged = null; OnItemCollected = null; OnRecipeLearned = null; OnItemCrafted = null;
            OnFireLit = null; OnPlayerIll = null; OnTeaDrunk = null; OnPersonJoined = null; OnTraded = null; // the online events (OnStructureChanged, OnItemDropped...) are not cleared: the network part listens to them for good
            OnMessage = null; OnNoise = null; OnPauseChanged = null; OnDanger = null; OnQualityChanged = null; OnWorldAreaChanged = null;
            OnItemGained = null; OnDamageDealt = null; OnAnimalKilled = null;
            OnCue = null; OnSkillPractice = null; OnCarvingRequested = null; OnTeaRequested = null; OnStoreRequested = null; OnStoneShapeRequested = null;
        }
    }
}
