using UnityEngine;

namespace PixelCharacterGenerator
{
    public enum SoftColor
    {
        Sky,
        Azure,
        Mint,
        Seafoam,
        Emerald,
        Lime,
        Lemon,
        Amber,
        Peach,
        Coral,
        Rose,
        Pink,
        Lavender,
        Violet,
        Purple,
        Slate,
        Steel,
        Sand,
        Cocoa,
        Smoke
    }

    public class BoxHeaderAttribute : PropertyAttribute
    {
        public readonly string Title;
        public readonly SoftColor ColorKey;

        public BoxHeaderAttribute(string title, SoftColor colorKey = SoftColor.Mint)
        {
            Title = title;
            ColorKey = colorKey;
        }
    }
}