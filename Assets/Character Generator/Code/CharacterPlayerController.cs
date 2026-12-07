using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Simple top-down player control (keyboard and gamepad). Defaults:
    ///   move    WASD / arrows / left stick        run     hold Shift / left stick pressed / gamepad East
    ///   happy   1 / D-pad up                      angry   2 / D-pad down
    ///   hurt    H / gamepad South (to test the hit animation)
    ///
    /// What to edit:
    ///   speeds ......... <see cref="moveSpeed"/>, <see cref="runMultiplier"/>
    ///   action keys .... the <see cref="actions"/> list in the inspector (any <see cref="CharacterState"/> on any key)
    ///   move / run keys  the "Input" region at the bottom (one small method each)
    ///   from code ...... <see cref="Perform"/>, <see cref="InputEnabled"/>
    ///
    /// Uses a Rigidbody2D when present (gravity should be 0), otherwise moves the transform.
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public class CharacterPlayerController : MonoBehaviour
    {
        /// <summary>Binds a state (Happy, Angry, Hurt... Death also works) to keys and a gamepad button.</summary>
        [System.Serializable]
        public struct ActionBinding
        {
            public CharacterState state;
            public Key key;
            [Tooltip("Second key for the same action (None = unused).")]
            public Key altKey;
            public GamepadButton padButton;

            public ActionBinding(CharacterState state, Key key, Key altKey, GamepadButton padButton)
            {
                this.state = state;
                this.key = key;
                this.altKey = altKey;
                this.padButton = padButton;
            }
        }

        // ================================================================= settings

        [BoxFoldout("Movement", SoftColor.Sky)]
        [Tooltip("Walk speed in units per second.")]
        [SerializeField, Min(0f)] float moveSpeed = 1.2f;
        [Tooltip("Speed multiplier while running.")]
        [BoxFoldout] [SerializeField, Min(1f)] float runMultiplier = 1.8f;
        [Tooltip("Stand still while an action (hurt, emote) plays.")]
        [BoxFoldout] [SerializeField] bool lockMovementWhileActing = true;

        [BoxFoldout("Input", SoftColor.Mint)]
        [Tooltip("Turn off to ignore the keyboard / gamepad (cutscenes, menus); the character can still be driven by code.")]
        [SerializeField] bool inputEnabled = true;
        // no BoxFoldout here: a PropertyAttribute on an array would be applied to every element
        [Tooltip("Animations played on a key / gamepad button. Add any state; set a key to None to skip it.")]
        [SerializeField] ActionBinding[] actions = DefaultActions();

        static ActionBinding[] DefaultActions() => new[]
        {
            new ActionBinding(CharacterState.Happy, Key.Digit1, Key.Numpad1, GamepadButton.DpadUp),
            new ActionBinding(CharacterState.Angry, Key.Digit2, Key.Numpad2, GamepadButton.DpadDown),
            new ActionBinding(CharacterState.Hurt, Key.H, Key.Digit3, GamepadButton.South),
        };

        // ================================================================= state and public API

        CharacterView _view;
        Rigidbody2D _body;
        Vector2 _input;
        bool _running;

        /// <summary>Movement input of this frame (length 0 - 1).</summary>
        public Vector2 Input => _input;
        public bool Running => _running;

        /// <summary>The character this controller drives.</summary>
        public CharacterView View => _view != null ? _view : _view = GetComponent<CharacterView>();

        /// <summary>Enables / disables reading the keyboard and gamepad (the character stops while disabled).</summary>
        public bool InputEnabled
        {
            get => inputEnabled;
            set => inputEnabled = value;
        }

        /// <summary>Plays a state from code (e.g. <c>controller.Perform(CharacterState.Happy)</c>). False if the view refused it.</summary>
        public bool Perform(CharacterState state) => View.SetState(state);

        // ================================================================= lifecycle

        void Awake() => _body = GetComponent<Rigidbody2D>();

        void Update()
        {
            ReadInput();
            if (View.IsDead) return;

            PlayPressedAction();

            Vector2 move = CanMove ? _input : Vector2.zero;
            View.SetMovement(move, _running);

            if (_body == null) transform.position += (Vector3)(Velocity(move) * Time.deltaTime);
        }

        void FixedUpdate()
        {                       
            if (_body == null) return;
            _body.linearVelocity = CanMove ? Velocity(_input) : Vector2.zero;
        }

        // ================================================================= logic

        bool CanMove => !View.IsDead && !(lockMovementWhileActing && View.IsBusy);

        Vector2 Velocity(Vector2 direction) => direction * (moveSpeed * (_running ? runMultiplier : 1f));

        /// <summary>Reads move / run for this frame (zero while the input is off or the character is dead).</summary>
        void ReadInput()
        {
            bool active = inputEnabled && !View.IsDead;
            _input = active ? ReadMove() : Vector2.zero;
            _running = active && ReadRun();
        }

        /// <summary>Plays the first action whose key / button went down this frame.</summary>
        void PlayPressedAction()
        {
            if (!inputEnabled) return;
            foreach (ActionBinding binding in actions)
            {
                if (!WasPressed(binding)) continue;
                View.SetState(binding.state);
                return;
            }
        }

        // ================================================================= input (edit the keys here)

        static Vector2 ReadMove()
        {
            Vector2 v = Vector2.zero;
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v.y -= 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) v.x -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) v.x += 1f;
            }

            Gamepad pad = Gamepad.current;
            if (pad != null && v == Vector2.zero) v = pad.leftStick.ReadValue();

            return v.sqrMagnitude > 1f ? v.normalized : v;
        }

        static bool ReadRun()
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed)) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && (pad.leftStickButton.isPressed || pad.buttonEast.isPressed);
        }

        static bool WasPressed(ActionBinding binding)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && (KeyPressed(kb, binding.key) || KeyPressed(kb, binding.altKey))) return true;

            Gamepad pad = Gamepad.current;
            return pad != null && pad[binding.padButton].wasPressedThisFrame;
        }

        static bool KeyPressed(Keyboard kb, Key key) => key != Key.None && kb[key].wasPressedThisFrame;
    }
}
