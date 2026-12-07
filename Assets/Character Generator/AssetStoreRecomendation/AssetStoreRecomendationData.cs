using System;
using System.Collections.Generic;
using UnityEngine;

namespace AssetStoreRecomendation
{
    [Serializable]
    public class RecommendedProduct
    {
        public string title;
        [TextArea(2, 5)] public string description;
        public string assetStoreUrl;
        public string youtubeUrl;
        [Tooltip("Optional direct link to an .mp4/.webm file. If set, the video plays inside the window.")]
        public string videoFileUrl;
    }

    /// <summary>Stores the list of recommended products shown by the Asset Store Recommendation window.</summary>
    [CreateAssetMenu(fileName = "AssetStoreRecomendationData", menuName = "Character Generator/Asset Store Recommendations")]
    public class AssetStoreRecomendationData : ScriptableObject
    {
        [Tooltip("Open the window every time Unity starts.")]
        public bool showOnStartup = true;

        [Tooltip("Seconds between automatic slide changes. 0 = auto-advance off.")]
        [Min(0f)] public float autoAdvanceSeconds = 6f;

        public List<RecommendedProduct> products = new List<RecommendedProduct>();

        /// <summary>Extracts the video id from watch?v=, youtu.be/ and embed/ links.</summary>
        public static string GetYoutubeId(string url)
        {
            if (string.IsNullOrEmpty(url)) return null;
            int i = url.IndexOf("v=", StringComparison.Ordinal);
            string id = null;
            if (i >= 0) id = url.Substring(i + 2);
            else
            {
                foreach (string marker in new[] { "youtu.be/", "/embed/" })
                {
                    i = url.IndexOf(marker, StringComparison.Ordinal);
                    if (i >= 0) { id = url.Substring(i + marker.Length); break; }
                }
            }
            if (id == null) return null;
            int end = id.IndexOfAny(new[] { '&', '?', '/' });
            return end >= 0 ? id.Substring(0, end) : id;
        }

        public void ResetToDefaults()
        {
            products = new List<RecommendedProduct>
            {
                new RecommendedProduct
                {
                    title = "PixelFolk Hairstyles Vol. 1 (20 hairs)",
                    description = "20 pixel-art hairstyles for PixelFolk characters. Drop-in add-on for the character generator.",
                    assetStoreUrl = "https://assetstore.unity.com/packages/2d/characters/pixelfolk-hairstyles-vol-1-20-hairs-432396",
                    youtubeUrl = "https://www.youtube.com/watch?v=9CNcBFKytFE"
                },
                new RecommendedProduct
                {
                    title = "PixelFolk Hats Vol. 1 (20 hats)",
                    description = "20 pixel-art hats for PixelFolk characters. Mix and match with hairstyles and outfits.",
                    assetStoreUrl = "https://assetstore.unity.com/packages/2d/characters/pixelfolk-hats-vol-1-20-hats-431978",
                    youtubeUrl = "https://www.youtube.com/watch?v=oW5UYeXviY4"
                },
                new RecommendedProduct
                {
                    title = "Top-Down Rogue-Like Engine",
                    description = "A ready-made engine for top-down rogue-like games: rooms, enemies, loot and more.",
                    assetStoreUrl = "https://assetstore.unity.com/packages/templates/systems/top-down-rogue-like-engine-350944",
                    youtubeUrl = "https://www.youtube.com/watch?v=-F3ceibf2Ms"
                },
                new RecommendedProduct
                {
                    title = "Mesh Animation for Unity",
                    description = "Animate meshes directly in Unity with a simple, lightweight workflow.",
                    assetStoreUrl = "https://assetstore.unity.com/packages/tools/modeling/mesh-animation-for-unity-378222",
                    youtubeUrl = "https://www.youtube.com/watch?v=vv1uVXKXTOM"
                }
            };
        }
    }
}
