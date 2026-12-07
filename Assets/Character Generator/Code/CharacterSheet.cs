using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Animations of the character. Idle and Walk loop; Hurt, Happy and Angry play once and go back to Idle;
    /// Death plays once and stays on the last frame (the little ghost).
    /// (The numbers are kept stable for saved scenes - they are not the sheet order, see <see cref="CharacterSheet.Anims"/>.)
    /// </summary>
    public enum CharacterAnim
    {
        Idle = 0, Walk = 1, Death = 2, Hurt = 3, Happy = 7, Angry = 8,
    }

    /// <summary>Gameplay-level state of a character; see CharacterView.SetState / StateChanged.</summary>
    public enum CharacterState { Idle, Walk, Hurt, Happy, Angry, Death }

    public enum CharacterDirection { Down = 0, Up = 1, Left = 2, Right = 3 }

    /// <summary>
    /// Layout of the character sheet (Art/Character.png, built by the art builder, CharacterArtBuilder.BuildAll, from
    /// "NEW CHARACTER.png"): 6 columns x 24 rows of 48x32 cells,
    /// rows = [Idle, Walk, Hurt, Death, Happy, Angry] x [Down, Up, Left, Right]. The feet stand 6 px above the cell bottom.
    /// </summary>
    public static class CharacterSheet
    {
        public const int CellWidth = 48;
        public const int CellHeight = 32;
        public const int PixelsPerUnit = 32;
        public const int Columns = 6;
        /// <summary>Feet line inside a cell, pixels from the bottom (= sprite pivot).</summary>
        public const int GroundY = 6;

        /// <summary>Sheet order (row blocks of 4 directions).</summary>
        public static readonly CharacterAnim[] Anims =
        {
            CharacterAnim.Idle, CharacterAnim.Walk, CharacterAnim.Hurt,
            CharacterAnim.Death, CharacterAnim.Happy, CharacterAnim.Angry,
        };

        public static readonly CharacterDirection[] Directions =
            { CharacterDirection.Down, CharacterDirection.Up, CharacterDirection.Left, CharacterDirection.Right };

        public static int FrameCount(CharacterAnim anim) => anim switch
        {
            CharacterAnim.Idle => 6,
            CharacterAnim.Walk => 6,
            CharacterAnim.Hurt => 4,
            CharacterAnim.Death => 6,
            CharacterAnim.Happy => 6,
            CharacterAnim.Angry => 6,
            _ => 1,
        };

        public static float DefaultFps(CharacterAnim anim) => anim switch
        {
            CharacterAnim.Idle => 6f,
            CharacterAnim.Walk => 10f,
            CharacterAnim.Hurt => 10f,
            CharacterAnim.Death => 8f,
            CharacterAnim.Happy => 10f,
            CharacterAnim.Angry => 12f,
            _ => 8f,
        };

        /// <summary>Relative duration of a frame (1 = normal) - lets one-shot animations hold their key poses.</summary>
        public static float FrameWeight(CharacterAnim anim, int frame) => anim switch
        {
            CharacterAnim.Hurt => frame switch { 0 => 1.2f, 3 => 1.4f, _ => 0.8f },             // hit, red / white flash, recover
            CharacterAnim.Death => frame switch { 0 => 1.6f, 1 => 2.4f, _ => 1.2f },            // knees, kneel, the ghost rises
            CharacterAnim.Happy => frame switch { 0 => 1.3f, 2 => 1.6f, 4 => 1.2f, 5 => 1.6f, _ => 0.9f }, // squash, hop, land
            CharacterAnim.Angry => frame switch { 0 => 1.4f, 5 => 1.8f, _ => 1f },              // tense, shake, huff
            _ => 1f,
        };

        public static bool Loops(CharacterAnim anim) => anim == CharacterAnim.Idle || anim == CharacterAnim.Walk;

        /// <summary>One-shot actions that return to Idle when finished.</summary>
        public static bool IsAction(CharacterAnim anim) =>
            anim == CharacterAnim.Hurt || anim == CharacterAnim.Happy || anim == CharacterAnim.Angry;

        /// <summary>Position of an animation in <see cref="Anims"/> (its row block), -1 if it is not in the sheet.</summary>
        public static int AnimIndex(CharacterAnim anim) => System.Array.IndexOf(Anims, anim);

        public static int Row(CharacterAnim anim, CharacterDirection dir) => AnimIndex(anim) * 4 + (int)dir;

        public static int RowCount => Anims.Length * 4;

        public static int TotalSlots => RowCount * Columns;

        /// <summary>Every (animation, direction, frame) of the sheet - the cells that hold a frame.</summary>
        public static System.Collections.Generic.IEnumerable<(CharacterAnim anim, CharacterDirection dir, int frame)> AllFrames()
        {
            foreach (CharacterAnim anim in Anims)
            foreach (CharacterDirection dir in Directions)
            for (int f = 0; f < FrameCount(anim); f++)
                yield return (anim, dir, f);
        }

        /// <summary>Index into the frame sprite arrays (CharacterLibrary.bodySprites, CharacterPart.sprites); -1 if not in the sheet.</summary>
        public static int Index(CharacterAnim anim, CharacterDirection dir, int frame) =>
            AnimIndex(anim) < 0 || frame < 0 || frame >= Columns ? -1 : Row(anim, dir) * Columns + frame;

        public static string SpriteName(CharacterAnim anim, CharacterDirection dir, int frame) =>
            $"{anim.ToString().ToLowerInvariant()}_{dir.ToString().ToLowerInvariant()}_{frame}";

        /// <summary>Cell of a frame in texture pixels (texture origin is bottom-left).</summary>
        public static RectInt CellRect(CharacterAnim anim, CharacterDirection dir, int frame, int textureHeight) =>
            new RectInt(frame * CellWidth, textureHeight - (Row(anim, dir) + 1) * CellHeight, CellWidth, CellHeight);
    }
}
