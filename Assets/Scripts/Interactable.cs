using UnityEngine;
using UnityEngine.Events;

namespace VikramAndBetaal
{
    /// <summary>
    /// Attach to any cube with a Trigger Box Collider.
    /// Works as both an area trigger (OnTriggerEnter/Exit)
    /// and a hoverable/clickable button (OnHoverEnter/Exit, OnClick).
    /// Wire up responses in the Inspector via UnityEvents, or override in a subclass.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class Interactable : MonoBehaviour
    {
        // ─────────────────────────────────────────────
        // Inspector — Events
        // ─────────────────────────────────────────────
        [Header("Area Trigger Events")]
        public UnityEvent<GameObject> onTriggerEnter;
        public UnityEvent<GameObject> onTriggerExit;

        [Header("Button Events")]
        public UnityEvent onHoverEnter;
        public UnityEvent onHoverExit;
        public UnityEvent onClick;

        [Header("Scale Animation")]
        [Tooltip("Scale multiplier applied on hover.")]
        public float hoverScaleMultiplier = 1.1f;

        [Tooltip("Speed of the scale lerp.")]
        public float scaleSpeed = 8f;

        [Tooltip("Tag that can interact with this object (leave empty to allow any tag).")]
        public string interactorTag = "Player";

        // ─────────────────────────────────────────────
        // Private state
        // ─────────────────────────────────────────────
        private Vector3 _originalScale;
        private Vector3 _targetScale;
        private bool _isHovered;

        // ─────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────
        private void Awake()
        {
            _originalScale = transform.localScale;
            _targetScale = _originalScale;

            // Make sure the collider is a trigger
            GetComponent<Collider>().isTrigger = true;
        }

        private void Update()
        {
            // Smooth scale toward target every frame
            if (transform.localScale != _targetScale)
                transform.localScale = Vector3.Lerp(transform.localScale, _targetScale, Time.deltaTime * scaleSpeed);
        }

        // ─────────────────────────────────────────────
        // Area trigger callbacks
        // ─────────────────────────────────────────────
        private void OnTriggerEnter(Collider other)
        {
            if (!TagMatches(other.gameObject)) return;
            OnTriggerEnter(other.gameObject);
        }

        private void OnTriggerExit(Collider other)
        {
            if (!TagMatches(other.gameObject)) return;
            OnTriggerExit(other.gameObject);
        }

        // ─────────────────────────────────────────────
        // Mouse callbacks (for button-cube usage)
        // ─────────────────────────────────────────────
        private void OnMouseEnter()
        {
            _isHovered = true;
            OnHoverEnter();
        }

        private void OnMouseExit()
        {
            _isHovered = false;
            OnHoverExit();
        }

        private void OnMouseDown()
        {
            if (_isHovered) OnClick();
        }

        // ─────────────────────────────────────────────
        // Public API — override in subclasses or wire via Inspector events
        // ─────────────────────────────────────────────
        public virtual void OnTriggerEnter(GameObject other)
        {
            onTriggerEnter?.Invoke(other);
        }

        public virtual void OnTriggerExit(GameObject other)
        {
            onTriggerExit?.Invoke(other);
        }

        public virtual void OnHoverEnter()
        {
            ScaleUp();
            onHoverEnter?.Invoke();
        }

        public virtual void OnHoverExit()
        {
            ScaleDown();
            onHoverExit?.Invoke();
        }

        public virtual void OnClick()
        {
            onClick?.Invoke();
        }

        // ─────────────────────────────────────────────
        // Scale helpers — call these directly if needed
        // ─────────────────────────────────────────────
        public void ScaleUp()
        {
            _targetScale = _originalScale * hoverScaleMultiplier;
        }

        public void ScaleDown()
        {
            _targetScale = _originalScale;
        }

        public void ResetScale()
        {
            _targetScale = _originalScale;
            transform.localScale = _originalScale;
        }

        // ─────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────
        private bool TagMatches(GameObject go)
        {
            return string.IsNullOrEmpty(interactorTag) || go.CompareTag(interactorTag);
        }
    }
}