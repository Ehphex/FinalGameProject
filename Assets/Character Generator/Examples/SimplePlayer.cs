using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelCharacterGenerator.Examples
{
    /// <summary>
    /// Minimal player example: walk with WASD / arrows, play Angry on Space. Uses only the public API of
    /// <see cref="CharacterView"/>. Do not combine it with CharacterPlayerController (both read the input and move the character).
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public class SimplePlayer : MonoBehaviour
    {
        [SerializeField] float moveSpeed = 1.5f;

        CharacterView _view;

        void Awake() => _view = GetComponent<CharacterView>();

        void Update()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // 1. Angry on Space (an action restarts if pressed again)
            if (kb.spaceKey.wasPressedThisFrame)
                _view.SetState(CharacterState.Angry);

            // 2. Read movement
            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed)    move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed)  move.y -= 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)  move.x -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            move = Vector2.ClampMagnitude(move, 1f);

            // 3. While an action plays (Angry / Hurt / Happy) or the character is dead, stand still
            if (_view.IsBusy || _view.IsDead) move = Vector2.zero;

            // 4. Animate (Idle / Walk + direction) and move
            _view.SetMovement(move);
            transform.position += (Vector3)(move * moveSpeed * Time.deltaTime);
        }
    }
}
