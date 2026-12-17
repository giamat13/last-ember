using System.Globalization;
using TMPro;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>The carved year on the Christmas figurine's base: shows the year the figurine was given.</summary>
    public class YearPlaque : MonoBehaviour
    {
        public TextMeshPro text;

        public void Show(int year)
        {
            if (text == null) return;
            text.text = year > 0 ? year.ToString(CultureInfo.InvariantCulture) : "";
        }
    }
}
