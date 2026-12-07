using System;
using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Frame timing of the animation a <see cref="CharacterView"/> plays: which frame is shown and when the next one comes
    /// (per-frame weights from <see cref="CharacterSheet.FrameWeight"/>). Loops Idle / Walk, ends actions, holds the last
    /// frame of Death. Knows nothing about rendering or events - <see cref="Advance"/> says what happened.
    /// </summary>
    public sealed class CharacterAnimationClock
    {
        [Flags]
        public enum Step
        {
            None = 0,
            /// <summary>Another frame is shown.</summary>
            FrameChanged = 1,
            /// <summary>A one-shot action (Hurt, Happy, Angry) played its last frame.</summary>
            ActionFinished = 2,
            /// <summary>A hold-at-the-end animation (Death) reached its last frame (reported once).</summary>
            ReachedEnd = 4,
        }

        float _time;

        public int Frame { get; private set; }

        /// <summary>True once a hold-at-the-end animation reached its last frame.</summary>
        public bool ReachedEnd { get; private set; }

        public void Restart()
        {
            _time = 0f;
            Frame = 0;
            ReachedEnd = false;
        }

        /// <summary>Jumps to a frame (inspector scrubbing); the timer restarts at the start of that frame.</summary>
        public void SetFrame(CharacterAnim anim, int frame)
        {
            Frame = Mathf.Clamp(frame, 0, CharacterSheet.FrameCount(anim) - 1);
            _time = 0f;
            ReachedEnd = false;
        }

        /// <summary>Keeps <see cref="Frame"/> inside the animation (after the animation changed by other means).</summary>
        public void Clamp(CharacterAnim anim) => Frame = Mathf.Clamp(Frame, 0, CharacterSheet.FrameCount(anim) - 1);

        /// <summary>Moves the time on by <paramref name="dt"/> seconds at <paramref name="fps"/> frames per second.</summary>
        public Step Advance(CharacterAnim anim, float fps, float dt)
        {
            int count = CharacterSheet.FrameCount(anim);
            int frame = Frame;
            _time += dt * fps / CharacterSheet.FrameWeight(anim, frame);
            if (_time >= 1f)
            {
                _time -= Mathf.Floor(_time);
                frame++;
            }

            var step = Step.None;
            if (CharacterSheet.Loops(anim))
            {
                frame %= count;
            }
            else if (CharacterSheet.IsAction(anim))
            {
                if (frame >= count) return Step.ActionFinished;
            }
            else if (frame >= count - 1)
            {
                frame = count - 1;
                _time = 0f;
                if (!ReachedEnd)
                {
                    ReachedEnd = true;
                    step |= Step.ReachedEnd;
                }
            }

            if (frame != Frame)
            {
                Frame = frame;
                step |= Step.FrameChanged;
            }
            return step;
        }
    }
}
