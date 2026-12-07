using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Keeps the camera on the character. Put it on the Main Camera: with no target it picks the player
    /// (<see cref="CharacterPlayerController"/>), or the first <see cref="CharacterView"/> in the scene.
    /// Without something like this the camera stays where it was placed and the player walks out of the picture.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("Character Generator/Camera Follow")]
    public class CharacterCameraFollow : MonoBehaviour
    {
        [Tooltip("What to follow. Empty = the player, or the first character in the scene.")]
        [SerializeField] Transform target;
        [Tooltip("Seconds the camera takes to catch up (0 = glued to the character).")]
        [SerializeField, Min(0f)] float smoothTime = 0.15f;
        [Tooltip("Offset from the character (the feet are the pivot, so a little up centres the body).")]
        [SerializeField] Vector2 offset = new Vector2(0f, 0.4f);

        Vector3 _velocity;

        public Transform Target
        {
            get => target;
            set => target = value;
        }

        void OnEnable() => Snap();

        void LateUpdate()
        {
            if (target == null && !FindTarget()) return;
            Vector3 goal = GoalPosition();
            transform.position = smoothTime <= 0f
                ? goal
                : Vector3.SmoothDamp(transform.position, goal, ref _velocity, smoothTime);
        }

        /// <summary>Jumps to the character at once (no smoothing).</summary>
        public void Snap()
        {
            if (target == null && !FindTarget()) return;
            transform.position = GoalPosition();
            _velocity = Vector3.zero;
        }

        Vector3 GoalPosition() =>
            new Vector3(target.position.x + offset.x, target.position.y + offset.y, transform.position.z);

        bool FindTarget()
        {
            var player = FindAnyObjectByType<CharacterPlayerController>();
            if (player != null) target = player.transform;
            else
            {
                var view = FindAnyObjectByType<CharacterView>();
                if (view != null) target = view.transform;
            }
            return target != null;
        }
    }
}
