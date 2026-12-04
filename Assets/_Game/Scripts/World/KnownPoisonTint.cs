using LastEmber.Crafting;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>
    /// A mushroom you have learned is poisonous looks a little greener to you: the memory colours how you see it.
    /// Only a property block on its own renderers; nothing changes until the player learns something.
    /// </summary>
    public class KnownPoisonTint : MonoBehaviour
    {
        public ItemDefinition item;
        [Tooltip("Renderers under this are tinted (the mushrooms, not the litter). Empty = this object.")]
        public Transform target;
        public Color tint = new Color(0.8f, 1f, 0.72f, 1f);

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock block;
        private bool tinted;

        private void OnEnable() { ItemKnowledge.Changed += Apply; Apply(); }
        private void OnDisable() => ItemKnowledge.Changed -= Apply;

        private void Apply()
        {
            bool want = ItemKnowledge.KnownPoisonous(item);
            if (want == tinted) return;
            tinted = want;
            if (want) { block ??= new MaterialPropertyBlock(); block.SetColor(BaseColor, tint); }
            foreach (var r in (target != null ? target : transform).GetComponentsInChildren<Renderer>(true))
                r.SetPropertyBlock(want ? block : null);
        }
    }
}
