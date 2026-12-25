using UnityEngine;

namespace LastEmber.UI
{
    /// <summary>One picture of the news; with a video, the picture stands in until the video plays.</summary>
    public struct NewsPicture
    {
        public Texture2D picture;
        public string caption;
        public string video; // where to get it, or null
    }
}
