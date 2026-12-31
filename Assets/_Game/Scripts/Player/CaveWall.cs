using UnityEngine;
using LastEmber.Core;
using LastEmber.World;

namespace LastEmber.Player
{
    /// <summary>The hall wall of a cave: hold E to make it your cave, where your story is painted (#77).</summary>
    public class CaveWall : MonoBehaviour, IInteractable
    {
        [SerializeField] private WorldGenSettings settings;

        private Cave cave;
        private Cave Cave => cave != null ? cave : cave = GetComponentInParent<Cave>();

        public void Init(WorldGenSettings s) => settings = s;

        public string GetDisplayName(PlayerContext player) => Loc.Get(Cave.IsMine ? "cave.wall.mine" : "cave.wall");

        public string GetActionLabel(PlayerContext player) => Cave.IsMine ? null : Loc.Get("cave.wall.mark");

        public float GetHoldSeconds(PlayerContext player) => settings.caveMarkHoldSeconds;

        public void Interact(PlayerContext player)
        {
            if (Paintings.Current == null || Cave.IsMine) return;
            Paintings.Current.myCave = Cave.Key;
            GameEvents.Message(Loc.Get("msg.cave_mine"), MessageKind.Ambient);
        }
    }
}
