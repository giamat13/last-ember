using System.Globalization;
using TMPro;
using UnityEngine;

namespace LastEmber.World
{
    /// <summary>The carved year on the Christmas figurine's base: shows the year the figurine was given.</summary>
    public class YearPlaque : MonoBehaviour
    {
        public TextMeshPro text;
        [Tooltip("How the year is carved: {0} = the year, {1} = the year before (the meteorite scratches the old year out).")]
        public string format = "{0}";

        public void Show(int year)
        {
            if (text == null) return;
            text.text = year > 0 ? string.Format(CultureInfo.InvariantCulture, format, year, year - 1) : "";
        }
    }
}
