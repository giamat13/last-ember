using LastEmber.Core;
using UnityEngine;

namespace LastEmber.Crafting
{
    /// <summary>How a rarity is named and coloured on screen.</summary>
    public static class RarityText
    {
        public static Color Colour(Rarity r) => r switch
        {
            Rarity.Rare => new Color(0.38f, 0.62f, 1f),
            Rarity.VeryRare => new Color(0.74f, 0.45f, 1f),
            Rarity.Legendary => new Color(1f, 0.78f, 0.25f),
            _ => new Color(0.68f, 0.68f, 0.66f),
        };

        public static string Name(Rarity r) => Loc.Get("rarity." + r.ToString().ToLowerInvariant());

        /// <summary>"Rarity: Rare" in its colour (rich text).</summary>
        public static string Line(Rarity r) =>
            $"<color=#{ColorUtility.ToHtmlStringRGB(Colour(r))}>{Loc.Format("rarity.line", Name(r))}</color>";

        /// <summary>A name followed by its rarity in colour, for things looked at in the world.</summary>
        public static string Tagged(string name, Rarity r) =>
            $"{name} <color=#{ColorUtility.ToHtmlStringRGB(Colour(r))}>({Name(r)})</color>";
    }
}
