using System.Collections.Generic;
using System.Text;
using LastEmber.Core;
using LastEmber.Crafting;
using LastEmber.Player;
using Unity.Netcode;
using UnityEngine;

namespace LastEmber.Net
{
    /// <summary>
    /// Each player's knowledge is their own. Standing close to another player, hold E on them to tell them all
    /// you know: your ideas (recipes) and which foods you have learned (e.g. which mushroom is which).
    /// Lives next to CoopAvatar; only other players can be talked to.
    /// </summary>
    public class CoopTeaching : NetworkBehaviour, IInteractable
    {
        [Tooltip("Seconds E is held to tell everything; a Creativity master explains faster.")]
        [SerializeField, Min(0.5f)] private float tellSeconds = 4f;
        [SerializeField, Range(0f, 0.9f)] private float creativityFaster = 0.5f;
        [SerializeField] private Vector3 colliderCenter = new Vector3(0f, 0.9f, 0f);
        [SerializeField, Min(0.1f)] private float colliderRadius = 0.35f;
        [SerializeField, Min(0.5f)] private float colliderHeight = 1.75f;

        private CoopAvatar avatar;

        public override void OnNetworkSpawn()
        {
            avatar = GetComponent<CoopAvatar>();
            if (IsOwner) return;
            // Something to aim at and hit (players can't walk through each other).
            var c = gameObject.AddComponent<CapsuleCollider>();
            c.center = colliderCenter;
            c.radius = colliderRadius;
            c.height = colliderHeight;
        }

        public string GetDisplayName(PlayerContext player) => avatar != null ? avatar.PlayerName : "";
        public string GetActionLabel(PlayerContext player) => IsOwner ? null : Loc.Get("coop.tell");

        public float GetHoldSeconds(PlayerContext player)
        {
            var m = player.Skills != null ? player.Skills.Model : null;
            float creativity = m != null ? m.Level(Skill.Creativity) / (float)m.MaxLevel(Skill.Creativity) : 0f;
            return tellSeconds * (1f - creativityFaster * creativity);
        }

        public void Interact(PlayerContext player)
        {
            if (IsOwner) return;
            var text = new StringBuilder();
            if (player.TryGetComponent<CraftingSystem>(out var crafting))
                foreach (var id in crafting.KnownIds) text.Append('r').Append(id).Append('\n');
            foreach (var id in ItemKnowledge.Known) text.Append('i').Append(id).Append('\n');
            string from = string.IsNullOrEmpty(Cloud.UserName) ? Loc.Get("coop.noname") : Cloud.UserName;
            HearRpc(from, text.ToString());
            GameEvents.Message(Loc.Format("coop.told", avatar.PlayerName));
        }

        // Runs on the computer of the player being told.
        [Rpc(SendTo.Owner)]
        private void HearRpc(string from, string knowledge)
        {
            var me = PlayerContext.Local;
            if (me == null) return;
            var recipes = new List<string>();
            int learned = 0;
            foreach (var line in knowledge.Split('\n'))
            {
                if (line.Length < 2) continue;
                if (line[0] == 'i' && ItemKnowledge.Learn(line.Substring(1))) learned++;
                else if (line[0] == 'r') recipes.Add(line.Substring(1));
            }
            if (me.TryGetComponent<CraftingSystem>(out var crafting))
            {
                // An idea needs the ones before it: keep going while something new fits.
                for (bool more = true; more;)
                {
                    more = false;
                    for (int i = recipes.Count - 1; i >= 0; i--)
                    {
                        if (!crafting.Learn(recipes[i])) continue;
                        GameEvents.RecipeLearned(recipes[i]);
                        recipes.RemoveAt(i);
                        learned++;
                        more = true;
                    }
                }
            }
            GameEvents.Message(learned > 0 ? Loc.Format("coop.heard", from, learned) : Loc.Format("coop.heard.none", from));
        }
    }
}
