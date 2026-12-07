using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Draws and animates a character from <see cref="CharacterData"/>: the body on this SpriteRenderer, every part and the
    /// fixed-colour extras on child layers, all painted by the palette shader - nothing is baked, colour changes are instant.
    ///
    /// Usage: <c>view.SetMovement(velocity, running)</c> (picks Idle / Walk + direction; running plays the walk faster),
    /// <c>view.Hurt()</c>, <c>view.Happy()</c> / <c>view.Angry()</c> (emotes), <c>view.Die()</c>, <c>view.Revive()</c>;
    /// or drive everything through <see cref="SetState(CharacterState)"/> and listen to <see cref="StateChanged"/>.
    /// After Death the little ghost floats up and the character can fade out.
    ///
    /// The work is split: this component = state machine, public API and events; <see cref="CharacterAnimationClock"/> =
    /// frame timing; <see cref="CharacterLayers"/> = renderers and palette; <c>CharacterViewEditorTicker</c> = edit-mode preview.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    [RequireComponent(typeof(SortingGroup))]
    [RequireComponent(typeof(CharacterSorting))]
    public class CharacterView : MonoBehaviour
    {
        [SerializeField] CharacterData data;

        [BoxFoldout("Animation", SoftColor.Sky)]
        [SerializeField] CharacterAnim currentAnimation = CharacterAnim.Idle;
        [BoxFoldout] [SerializeField] CharacterDirection direction = CharacterDirection.Down;
        [Tooltip("Multiplies the default frame rate of every animation (0.1 - 3).")]
        [BoxFoldout] [SerializeField] float speed = 1f;
        [Tooltip("Walk animation speed while running.")]
        [BoxFoldout] [SerializeField] float runAnimationSpeed = 1.6f;
        [Tooltip("Animate in edit mode too (scene view preview).")]
        [BoxFoldout] [SerializeField] bool animateInEditor = true;

        [BoxFoldout("Appearance", SoftColor.Mint)]
        [Tooltip("Draw the ground shadow under the character (off for a flying or floating character, or when the ground draws its own).")]
        [SerializeField] bool showShadow = true;

        [BoxFoldout("Death", SoftColor.Rose)]
        [Tooltip("Seconds after the death animation before fading out (negative = never fade).")]
        [SerializeField] float fadeOutDelay = 1.5f;
        [BoxFoldout] [SerializeField] float fadeOutDuration = 0.8f;

        /// <summary>Raised whenever the state changes (also on restart): (previous, new). Hook sounds, particles, etc. here.</summary>
        public event Action<CharacterState, CharacterState> StateChanged;
        /// <summary>Raised when a one-shot action (Hurt, Happy, Angry) is over (the view is back to Idle).</summary>
        public event Action<CharacterAnim> ActionFinished;
        /// <summary>Raised once when the death animation reached its last frame.</summary>
        public event Action DeathFinished;
        /// <summary>Raised once when the character has completely faded out after death.</summary>
        public event Action FadedOut;

        readonly CharacterAnimationClock _clock = new CharacterAnimationClock();
        CharacterLayers _layers;
        CharacterData _subscribed;
        bool _running;
        bool _paused;
        bool _fadeNotified;
        float _deadTime;
        float _alpha = 1f;

        CharacterLayers Layers => _layers ??= new CharacterLayers(GetComponent<SpriteRenderer>());
        CharacterLibrary Library => data != null ? data.library : null;
        CharacterLook Look => data != null ? data.look : null;

        // ================================================================= public API

        public CharacterData Data
        {
            get => data;
            set
            {
                data = value;
                Resubscribe();
                ApplyPalette();
                Refresh();
            }
        }

        /// <summary>High-level state of the character.</summary>
        public CharacterState State => StateOf(currentAnimation);
        public CharacterAnim Animation => currentAnimation;
        public int Frame => _clock.Frame;
        /// <summary>Number of frames of the current animation.</summary>
        public int FrameCount => CharacterSheet.FrameCount(currentAnimation);
        public bool IsMoving => currentAnimation == CharacterAnim.Walk;
        public bool IsRunning => IsMoving && _running;
        public bool IsDead => currentAnimation == CharacterAnim.Death;
        /// <summary>True while a one-shot action (Hurt, Happy, Angry) is playing (movement should wait).</summary>
        public bool IsBusy => CharacterSheet.IsAction(currentAnimation);
        public bool DeathComplete => IsDead && _clock.Frame >= CharacterSheet.FrameCount(CharacterAnim.Death) - 1;

        public CharacterDirection Direction
        {
            get => direction;
            set
            {
                if (direction == value) return;
                direction = value;
                Refresh();
            }
        }

        public float Speed
        {
            get => speed;
            set => speed = Mathf.Max(0f, value);
        }

        /// <summary>The ground shadow under the character (the "Show Shadow" checkbox).</summary>
        public bool ShowShadow
        {
            get => showShadow;
            set
            {
                if (showShadow == value) return;
                showShadow = value;
                Refresh();
            }
        }

        /// <summary>Freezes the animation on the current frame (frame-by-frame inspection, cutscenes).</summary>
        public bool Paused
        {
            get => _paused;
            set => _paused = value;
        }

        /// <summary>Animates in edit mode (scene view preview).</summary>
        public bool AnimateInEditor
        {
            get => animateInEditor;
            set => animateInEditor = value;
        }

        /// <summary>Shows a frame of the current animation (clamped). Combine with <see cref="Paused"/> to hold it.</summary>
        public void SetFrame(int frame)
        {
            _clock.SetFrame(currentAnimation, frame);
            Refresh();
        }

        /// <summary>
        /// Requests a state. Idle / Walk are ignored while an action plays or while dead (use <see cref="Revive"/>
        /// to leave Death). Actions (Hurt, Happy, Angry) restart. Returns false when the request was ignored.
        /// </summary>
        public bool SetState(CharacterState state)
        {
            if (!CanSetState(state)) return false;
            if (state == CharacterState.Death)
            {
                Die();
                return true;
            }
            CharacterAnim anim = AnimOf(state);
            Play(anim, CharacterSheet.IsAction(anim));
            return true;
        }

        /// <summary>Same as <see cref="SetState(CharacterState)"/> but also turns to <paramref name="dir"/> first.</summary>
        public bool SetState(CharacterState state, CharacterDirection dir)
        {
            if (!CanSetState(state)) return false;
            Direction = dir;
            return SetState(state);
        }

        /// <summary>
        /// True if <see cref="SetState(CharacterState)"/> would be accepted right now: Death always, actions
        /// (Hurt, Happy, Angry) unless dead, Idle / Walk unless dead or busy with an action.
        /// </summary>
        public bool CanSetState(CharacterState state)
        {
            if (state == CharacterState.Death) return true;
            if (IsDead) return false;
            return IsAction(state) || !IsBusy;
        }

        /// <summary>True for the one-shot states (Hurt, Happy, Angry) that return to Idle by themselves.</summary>
        public static bool IsAction(CharacterState state) => CharacterSheet.IsAction(AnimOf(state));
        public static CharacterState StateOf(CharacterAnim anim) => anim switch
        {
            CharacterAnim.Walk => CharacterState.Walk,
            CharacterAnim.Hurt => CharacterState.Hurt,
            CharacterAnim.Happy => CharacterState.Happy,
            CharacterAnim.Angry => CharacterState.Angry,
            CharacterAnim.Death => CharacterState.Death,
            _ => CharacterState.Idle,
        };

        public static CharacterAnim AnimOf(CharacterState state) => state switch
        {
            CharacterState.Walk => CharacterAnim.Walk,
            CharacterState.Hurt => CharacterAnim.Hurt,
            CharacterState.Happy => CharacterAnim.Happy,
            CharacterState.Angry => CharacterAnim.Angry,
            CharacterState.Death => CharacterAnim.Death,
            _ => CharacterAnim.Idle,
        };

        /// <summary>Starts an animation. Does nothing if it is already playing (unless <paramref name="restart"/>).</summary>
        public void Play(CharacterAnim anim, bool restart = false)
        {
            if (CharacterSheet.AnimIndex(anim) < 0) anim = CharacterAnim.Idle;
            if (currentAnimation == anim && !restart) return;
            bool wasDead = IsDead;
            CharacterState previous = State;
            currentAnimation = anim;
            _clock.Restart();
            _fadeNotified = false;
            _deadTime = 0f;
            if (wasDead && anim != CharacterAnim.Death) SetAlpha(1f);
            Refresh();
            if (Application.isPlaying && (previous != State || restart))
                StateChanged?.Invoke(previous, State);
        }

        public void Play(CharacterAnim anim, CharacterDirection dir, bool restart = false)
        {
            direction = dir;
            Play(anim, restart);
            Refresh();
        }

        /// <summary>Gets hit: flinch with a red / white flash, then back to Idle. Ignored while dead.</summary>
        public void Hurt() => PlayAction(CharacterAnim.Hurt);

        /// <summary>Happy emote: a little hop, ^ ^ eyes, blush and hearts.</summary>
        public void Happy() => PlayAction(CharacterAnim.Happy);

        /// <summary>Angry emote: tense up and shake, frowning red face, anger mark and steam.</summary>
        public void Angry() => PlayAction(CharacterAnim.Angry);

        void PlayAction(CharacterAnim anim)
        {
            if (IsDead) return;
            Play(anim, true);
        }

        /// <summary>Plays the death animation once (kneels, the ghost floats up, optional fade).</summary>
        public void Die() => Play(CharacterAnim.Death);

        /// <summary>Back to life (Idle, fully visible).</summary>
        public void Revive()
        {
            Play(CharacterAnim.Idle, true);
            SetAlpha(1f);
        }

        /// <summary>
        /// Picks Idle / Walk and the facing direction from a movement vector (running plays the walk faster).
        /// Ignored while dead or while an action plays.
        /// </summary>
        public void SetMovement(Vector2 velocity, bool running = false)
        {
            if (IsDead || IsBusy) return;
            if (velocity.sqrMagnitude < 0.0001f)
            {
                _running = false;
                Play(CharacterAnim.Idle);
                return;
            }
            _running = running;
            Direction = DirectionFrom(velocity, direction);
            Play(CharacterAnim.Walk);
        }

        public static CharacterDirection DirectionFrom(Vector2 v, CharacterDirection fallback = CharacterDirection.Down)
        {
            if (v.sqrMagnitude < 0.0001f) return fallback;
            if (Mathf.Abs(v.x) >= Mathf.Abs(v.y))
                return v.x < 0f ? CharacterDirection.Left : CharacterDirection.Right;
            return v.y < 0f ? CharacterDirection.Down : CharacterDirection.Up;
        }

        /// <summary>Sends the palette of the character to every mask layer (call after changing colours by code).</summary>
        public void ApplyPalette()
        {
            if (this == null) return;
            Layers.Ensure(Library);
            Layers.ApplyPalette(Look);
        }

        /// <summary>Shows the sprites of the current animation frame on all layers.</summary>
        public void Refresh()
        {
            if (this == null) return;
            if (!Layers.IsReady) Layers.Ensure(Library);
            _clock.Clamp(currentAnimation);
            Layers.ShowFrame(Library, Look, currentAnimation, direction, _clock.Frame, showShadow);
        }

        // ================================================================= lifecycle

        void OnEnable()
        {
            Layers.Ensure(Library);
            Resubscribe();
            ApplyPalette();
            Refresh();
#if UNITY_EDITOR
            CharacterViewEditorTicker.Register(this);
#endif
        }

        void OnDisable()
        {
            if (_subscribed != null) _subscribed.Changed -= OnDataChanged;
            _subscribed = null;
#if UNITY_EDITOR
            CharacterViewEditorTicker.Unregister(this);
#endif
        }

        void OnValidate()
        {
            speed = Mathf.Clamp(speed, 0.1f, 3f);
            runAnimationSpeed = Mathf.Clamp(runAnimationSpeed, 1f, 3f);
            fadeOutDuration = Mathf.Max(0.01f, fadeOutDuration);
            if (CharacterSheet.AnimIndex(currentAnimation) < 0) currentAnimation = CharacterAnim.Idle; // removed animations
            if (!isActiveAndEnabled) return;
            Resubscribe();
            // Showing / hiding a layer only swaps sprites on renderers that exist: allowed here, so a checkbox (the
            // shadow, the direction...) acts in the very same repaint, in edit mode and in play mode.
            if (_layers != null && _layers.IsReady) Refresh();
#if UNITY_EDITOR
            // Destroying old children / changing materials is not allowed inside OnValidate.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null) return;
                ApplyPalette();
                Refresh();
            };
#endif
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            SyncWithLook();
            if (!_paused) Advance(Time.deltaTime);
        }

#if UNITY_EDITOR
        /// <summary>One edit-mode tick (see CharacterViewEditorTicker). Returns true if the Scene view needs a repaint.</summary>
        internal bool EditorTick(float dt)
        {
            bool changed = SyncWithLook();
            if (!animateInEditor || _paused) return changed;
            int before = _clock.Frame;
            CharacterAnim anim = currentAnimation;
            Advance(dt);
            return changed || before != _clock.Frame || anim != currentAnimation;
        }

        void Reset() => Layers.Ensure(Library);
#endif

        /// <summary>Picks up changes made to the look by code (no event needed): one int comparison per frame.</summary>
        bool SyncWithLook()
        {
            if (!Layers.IsPaletteStale(Look)) return false;
            ApplyPalette();
            Refresh();
            return true;
        }

        void Advance(float dt)
        {
            float fps = CharacterSheet.DefaultFps(currentAnimation) * speed;
            if (currentAnimation == CharacterAnim.Walk && _running) fps *= runAnimationSpeed;
            CharacterAnimationClock.Step step = _clock.Advance(currentAnimation, fps, dt);

            if ((step & CharacterAnimationClock.Step.ActionFinished) != 0)
            {
                CharacterAnim finished = currentAnimation;
                Play(CharacterAnim.Idle);
                if (Application.isPlaying) ActionFinished?.Invoke(finished);
                return;
            }
            if ((step & CharacterAnimationClock.Step.ReachedEnd) != 0 && Application.isPlaying) DeathFinished?.Invoke();

            UpdateDeathFade(dt);
            if ((step & CharacterAnimationClock.Step.FrameChanged) != 0) Refresh();
        }

        /// <summary>Fades the character out after the death animation (play mode only).</summary>
        void UpdateDeathFade(float dt)
        {
            if (!IsDead || !_clock.ReachedEnd || fadeOutDelay < 0f || !Application.isPlaying) return;
            _deadTime += dt;
            float a = 1f - Mathf.Clamp01((_deadTime - fadeOutDelay) / fadeOutDuration);
            if (!Mathf.Approximately(a, _alpha)) SetAlpha(a);
            if (a <= 0f && !_fadeNotified)
            {
                _fadeNotified = true;
                FadedOut?.Invoke();
            }
        }

        void SetAlpha(float a)
        {
            _alpha = a;
            Layers.SetAlpha(a);
        }

        void OnDataChanged()
        {
            Layers.InvalidatePalette(); // the look may have been replaced / edited outside the revision (e.g. inspector undo)
            ApplyPalette();
            Refresh();
        }

        void Resubscribe()
        {
            if (_subscribed == data) return;
            if (_subscribed != null) _subscribed.Changed -= OnDataChanged;
            _subscribed = data;
            if (_subscribed != null) _subscribed.Changed += OnDataChanged;
        }
    }
}
