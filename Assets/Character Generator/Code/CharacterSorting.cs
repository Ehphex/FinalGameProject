using UnityEngine;
using UnityEngine.Rendering;

namespace PixelCharacterGenerator
{
    /// <summary>
    /// Automatic draw order of a top-down character: the lower it stands on the screen, the later it is drawn, so characters
    /// (and any object with this component) never overlap in the wrong order. Works on the SortingGroup of the character:
    /// it puts the group on a Sorting Layer and every frame sets its Order in Layer from the Y position of the sort point
    /// (the feet + <see cref="sortPointOffset"/>). Does not depend on the Transparency Sort Mode of the renderer.
    ///
    /// Put the ground and the shadows on a lower Sorting Layer than <see cref="sortingLayerName"/>; give props (trees, rocks)
    /// this component too, with the offset set to their base, and they interleave with the characters correctly.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SortingGroup))]
    public class CharacterSorting : MonoBehaviour
    {
        [Tooltip("Sorting Layer of the character (create it in Project Settings > Tags and Layers). Must be above the ground's.")]
        [SerializeField] string sortingLayerName = "Characters";
        [Tooltip("Order in Layer of an object at Y = 0. Raise it to draw this object over the others of the layer.")]
        [SerializeField] int baseOrder;
        [Tooltip("Order steps per world unit of Y. Higher = finer sorting, but a smaller range (the order is limited to ±32767).")]
        [SerializeField, Min(1)] int ordersPerUnit = 32;
        [Tooltip("Sort point relative to the pivot (the feet for characters). Y only: use a negative value to sort by a point below the pivot.")]
        [SerializeField] float sortPointOffset;
        [Tooltip("Static objects (props) are sorted once at start instead of every frame.")]
        [SerializeField] bool isStatic;

        SortingGroup _group;
        bool _layerWarned;

        public string SortingLayerName
        {
            get => sortingLayerName;
            set { sortingLayerName = value; Apply(); }
        }

        public int BaseOrder
        {
            get => baseOrder;
            set { baseOrder = value; Apply(); }
        }

        /// <summary>World position of the point the object is sorted by.</summary>
        public Vector3 SortPoint => transform.position + new Vector3(0f, sortPointOffset, 0f);

        SortingGroup Group => _group != null ? _group : _group = GetComponent<SortingGroup>();

        void OnEnable() => Apply();

        void LateUpdate()
        {
            if (isStatic && Application.isPlaying) return;
            Apply();
        }

        void OnValidate() => Apply();

        /// <summary>Recomputes the sorting layer and the order now (called automatically).</summary>
        public void Apply()
        {
            SortingGroup group = Group;
            if (group == null) return;

            if (!string.IsNullOrEmpty(sortingLayerName))
            {
                int id = SortingLayer.NameToID(sortingLayerName);
                if (SortingLayer.IsValid(id))
                {
                    if (group.sortingLayerID != id) group.sortingLayerID = id;
                }
                else if (!_layerWarned)
                {
                    _layerWarned = true;
                    Debug.LogWarning($"[Character] Sorting Layer \"{sortingLayerName}\" does not exist " +
                                     "(Project Settings > Tags and Layers).", this);
                }
            }

            // lower on the screen (smaller Y) = bigger order = drawn in front
            int order = baseOrder - Mathf.RoundToInt(SortPoint.y * ordersPerUnit);
            order = Mathf.Clamp(order, short.MinValue, short.MaxValue);
            if (group.sortingOrder != order) group.sortingOrder = order;
        }

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Vector3 p = SortPoint;
            Gizmos.DrawLine(p + Vector3.left * 0.5f, p + Vector3.right * 0.5f);
            Gizmos.DrawWireSphere(p, 0.05f);
        }
#endif
    }
}
