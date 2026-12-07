using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// A collapsible version of <see cref="BoxHeaderAttribute"/>: a coloured header row with a ▶/▼ toggle that
    /// shows or hides the fields under it.
    ///
    /// Put <c>[BoxFoldout("Title", SoftColor.X)]</c> on the first field of a group and a bare <c>[BoxFoldout]</c>
    /// on every other field of it; each bare one belongs to the nearest titled one above it. A field without the
    /// attribute is never hidden, so keep a group's fields together. Open/closed state is remembered per type
    /// and group.
    ///
    /// It is a property drawer, so it can't be combined with another drawer attribute on the same field
    /// (<c>[Range]</c>, <c>[ReadOnly]</c>...), and on an array or list it applies to the elements rather than the
    /// whole field - use it on plain fields.
    /// </summary>
    public class BoxFoldoutAttribute : PropertyAttribute
    {
        /// <summary>Header text, or null on a field that continues the group above.</summary>
        public readonly string Title;

        /// <summary>Accent colour of the header strip.</summary>
        public readonly SoftColor ColorKey;

        /// <summary>Whether the group starts open the first time it is seen.</summary>
        public readonly bool StartOpen;

        /// <summary>True on the field that opens a group (the one carrying the title).</summary>
        public bool StartsGroup => Title != null;

        /// <summary>Continues the group started by the nearest titled <see cref="BoxFoldoutAttribute"/> above.</summary>
        public BoxFoldoutAttribute()
        {
        }

        /// <summary>Starts a new group with a header row.</summary>
        public BoxFoldoutAttribute(string title, SoftColor colorKey = SoftColor.Mint, bool startOpen = true)
        {
            Title = title;
            ColorKey = colorKey;
            StartOpen = startOpen;
        }
    }
}
