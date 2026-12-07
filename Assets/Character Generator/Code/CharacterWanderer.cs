using UnityEngine;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Demo behaviour: wanders inside a rectangular walk zone (Idle / Walk / Run in 4 directions), emotes and gets hurt
    /// now and then. The zone is drawn as a gizmo in the Scene view (drag its handles to resize it) and is placed
    /// relative to the point where the character starts.
    /// Right-click the component header -> "Kill" / "Revive", or set <see cref="dieAfterSeconds"/>.
    /// </summary>
    [RequireComponent(typeof(CharacterView))]
    public class CharacterWanderer : MonoBehaviour
    {
        [Tooltip("Walk speed in units per second.")]
        [SerializeField] float moveSpeed = 1.2f;
        [SerializeField] Vector2 idleTime = new Vector2(0.8f, 2.5f);
        [SerializeField] Vector2 walkTime = new Vector2(0.6f, 1.8f);
        [Tooltip("0 = never. Otherwise the character dies after this many seconds (to see the Death animation).")]
        public float dieAfterSeconds;
        [Tooltip("Revive this many seconds after dying (0 = stay dead).")]
        [SerializeField] float reviveAfterSeconds = 3.5f;
        [Tooltip("Chance to emote (happy / angry) or get hurt when an idle pause ends.")]
        [SerializeField, Range(0f, 1f)] float emoteChance = 0.2f;
        /// <summary>One animation the wanderer may play on its own, with its relative chance.</summary>
        [System.Serializable]
        public struct RandomAction
        {
            public CharacterState state;
            [Min(0f)] public float weight;
        }

        [Tooltip("Animations picked at random when an emote happens (relative weights). Any state works, e.g. add Death.")]
        [SerializeField] RandomAction[] randomActions =
        {
            new RandomAction { state = CharacterState.Happy, weight = 0.45f },
            new RandomAction { state = CharacterState.Angry, weight = 0.30f },
            new RandomAction { state = CharacterState.Hurt, weight = 0.25f },
        };
        [Tooltip("Chance to run instead of walk.")]
        [SerializeField, Range(0f, 1f)] float runChance = 0.25f;

        [Tooltip("Centre of the walk zone, relative to the point where the character starts.")]
        [BoxFoldout("Walk zone", SoftColor.Mint)] [SerializeField] Vector2 zoneCenter = Vector2.zero;
        [Tooltip("Width and height of the walk zone in units.")]
        [BoxFoldout] [SerializeField] Vector2 zoneSize = new Vector2(3f, 3f);
        [Tooltip("Draw the walk zone in the Scene view.")]
        [BoxFoldout] [SerializeField] bool showZone = true;

        CharacterView _view;
        Vector3 _home;
        Vector2 _move;
        bool _running;
        float _timer;
        float _life;
        float _deadFor;

        const float MinRoom = 0.5f; // a walk needs at least this much space ahead

        /// <summary>Where the zone is measured from: the start point while playing, the object itself in the editor.</summary>
        public Vector3 Origin => Application.isPlaying ? _home : transform.position;

        public Vector2 ZoneCenter => zoneCenter;
        public Vector2 ZoneSize => zoneSize;

        /// <summary>The walk zone in world space.</summary>
        public Rect WalkZone
        {
            get
            {
                Vector2 c = (Vector2)Origin + zoneCenter;
                return new Rect(c - zoneSize * 0.5f, zoneSize);
            }
        }

        /// <summary>Sets the zone (relative to the start point); used by the scene handles.</summary>
        public void SetZone(Vector2 center, Vector2 size)
        {
            zoneCenter = center;
            zoneSize = new Vector2(Mathf.Max(MinRoom, size.x), Mathf.Max(MinRoom, size.y));
        }

        void OnValidate() => zoneSize = new Vector2(Mathf.Max(MinRoom, zoneSize.x), Mathf.Max(MinRoom, zoneSize.y));

        void Awake()
        {
            _view = GetComponent<CharacterView>();
            _home = transform.position;
        }

        void Start() => PickIdle();

        void Update()
        {
            if (_view.IsDead)
            {
                _deadFor += Time.deltaTime;
                if (reviveAfterSeconds > 0f && _deadFor >= reviveAfterSeconds) Revive();
                return;
            }

            _life += Time.deltaTime;
            if (dieAfterSeconds > 0f && _life >= dieAfterSeconds)
            {
                Kill();
                return;
            }

            if (_view.IsBusy) return; // hurt / emoting

            _timer -= Time.deltaTime;
            if (_timer <= 0f)
            {
                if (_move == Vector2.zero)
                {
                    if (Random.value < emoteChance && PickRandomAction(out CharacterState action))
                    {
                        Perform(action);
                        return;
                    }
                    PickWalk();
                }
                else PickIdle();
            }

            float speed = moveSpeed * (_running ? 1.8f : 1f);
            transform.position = Step(transform.position, _move * speed * Time.deltaTime);
            _view.SetMovement(_move, _running);
        }

        /// <summary>The character this wanderer drives.</summary>
        public CharacterView View => _view != null ? _view : _view = GetComponent<CharacterView>();

        /// <summary>
        /// Stops walking and plays a state from code (e.g. <c>wanderer.Perform(CharacterState.Happy)</c>); the wandering
        /// goes on after it. Death is handled like <see cref="Kill"/>. False if the view refused it.
        /// </summary>
        public bool Perform(CharacterState state)
        {
            if (state == CharacterState.Death)
            {
                Kill();
                return true;
            }
            if (!View.SetState(state)) return false;
            PickIdle();
            return true;
        }

        bool PickRandomAction(out CharacterState state)
        {
            state = CharacterState.Idle;
            float total = 0f;
            foreach (RandomAction a in randomActions) total += a.weight;
            if (total <= 0f) return false;
            float r = Random.value * total;
            foreach (RandomAction a in randomActions)
            {
                r -= a.weight;
                if (r > 0f) continue;
                state = a.state;
                return true;
            }
            state = randomActions[randomActions.Length - 1].state;
            return true;
        }

        void PickIdle()
        {
            _move = Vector2.zero;
            _timer = Random.Range(idleTime.x, idleTime.y);
        }

        /// <summary>
        /// A step of the walk. A character inside the zone never leaves it; one that starts outside (it was dragged
        /// there, or the zone was moved) walks back in without being snapped to the edge.
        /// </summary>
        Vector3 Step(Vector3 position, Vector2 delta)
        {
            Rect zone = WalkZone;
            bool wasInside = zone.Contains(position);
            Vector3 next = position + (Vector3)delta;
            if (wasInside)
            {
                next.x = Mathf.Clamp(next.x, zone.xMin, zone.xMax);
                next.y = Mathf.Clamp(next.y, zone.yMin, zone.yMax);
            }
            return next;
        }

        /// <summary>Space ahead (in units) before <paramref name="dir"/> would leave the zone.</summary>
        static float RoomAhead(Rect zone, Vector2 p, Vector2 dir) =>
            dir.x > 0f ? zone.xMax - p.x : dir.x < 0f ? p.x - zone.xMin : dir.y > 0f ? zone.yMax - p.y : p.y - zone.yMin;

        void PickWalk()
        {
            // 4-directional walk: only directions with room ahead; from outside the zone, head back towards it
            Rect zone = WalkZone;
            Vector2 p = transform.position;
            Vector2 dir;
            float room;
            if (!zone.Contains(p))
            {
                Vector2 toZone = zone.center - p;
                dir = Mathf.Abs(toZone.x) > Mathf.Abs(toZone.y) ? new Vector2(Mathf.Sign(toZone.x), 0f) : new Vector2(0f, Mathf.Sign(toZone.y));
                room = float.MaxValue;
            }
            else
            {
                Vector2[] dirs = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };
                var open = new System.Collections.Generic.List<Vector2>(4);
                foreach (Vector2 d in dirs)
                    if (RoomAhead(zone, p, d) >= MinRoom) open.Add(d);
                if (open.Count == 0)
                {
                    PickIdle(); // a zone too small to walk in
                    return;
                }
                dir = open[Random.Range(0, open.Count)];
                room = RoomAhead(zone, p, dir);
            }

            _move = dir;
            _running = Random.value < runChance;
            float speed = moveSpeed * (_running ? 1.8f : 1f);
            float wanted = Random.Range(walkTime.x, walkTime.y) * (_running ? 0.6f : 1f);
            _timer = Mathf.Min(wanted, room / speed); // stop at the edge instead of pushing against it
        }

        void OnDrawGizmos()
        {
            if (!showZone) return;
            Rect zone = WalkZone;
            var centre = new Vector3(zone.center.x, zone.center.y, transform.position.z);
            var size = new Vector3(zone.width, zone.height, 0f);
            Gizmos.color = new Color(0.35f, 0.9f, 0.55f, 0.12f);
            Gizmos.DrawCube(centre, size);
            Gizmos.color = new Color(0.35f, 0.9f, 0.55f, 0.95f);
            Gizmos.DrawWireCube(centre, size);
        }

        [ContextMenu("Kill")]
        public void Kill()
        {
            if (_view == null) _view = GetComponent<CharacterView>();
            _move = Vector2.zero;
            _deadFor = 0f;
            _view.Die();
        }

        [ContextMenu("Revive")]
        public void Revive()
        {
            if (_view == null) _view = GetComponent<CharacterView>();
            _life = 0f;
            _view.Revive();
            PickIdle();
        }
    }
}
