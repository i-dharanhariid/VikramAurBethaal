using UnityEngine;
using System.Collections.Generic;

namespace VikramAndBetaal
{
    /// <summary>
    /// Attach this to a GameObject (the pivot cube).
    /// Spawn weapon prefabs as children and swing them like pendulum hazards.
    /// Each weapon entry is fully configurable from the Inspector.
    /// </summary>
    public class SwingingWeaponController : MonoBehaviour
    {
        // ─────────────────────────────────────────────
        // Per-weapon configuration (visible in Inspector)
        // ─────────────────────────────────────────────
        [System.Serializable]
        public class WeaponEntry
        {
            [Tooltip("Drag a weapon prefab here. It will be instantiated as a child of this pivot.")]
            public GameObject prefab;

            [Tooltip("Local position offset from the pivot centre where the weapon spawns.")]
            public Vector3 spawnOffset = new Vector3(0f, -1f, 0f);

            [Space(4)]
            [Tooltip("Swing arc in degrees (total angle swept, split symmetrically around the rest angle).")]
            [Range(10f, 180f)]
            public float swingAngle = 60f;

            [Tooltip("Full back-and-forth cycles per second.")]
            [Range(0.1f, 5f)]
            public float swingSpeed = 1f;

            [Tooltip("Which local axis the weapon rotates around.")]
            public SwingAxis swingAxis = SwingAxis.Z;

            [Tooltip("LEFT_TO_RIGHT starts the swing toward the positive axis direction. RIGHT_TO_LEFT reverses it.")]
            public SwingDirection direction = SwingDirection.LeftToRight;

            [Tooltip("Seconds to wait before this weapon starts swinging. " +
                     "Set all to 0 for simultaneous swing; stagger values for sequential.")]
            [Min(0f)]
            public float startDelay = 0f;

            [Tooltip("Pendulum: oscillates back and forth within swingAngle arc.\n" +
                     "Continuous: rotates full 360° around the pivot — use for arrow-shot effect.")]
            public RotationMode rotationMode = RotationMode.Pendulum;

            [Tooltip("Rest/neutral local rotation of the weapon prefab (degrees).")]
            public Vector3 restRotation = Vector3.zero;

            // Runtime state — not shown in Inspector
            [HideInInspector] public GameObject instance;   // the prefab
            [HideInInspector] public GameObject arm;        // invisible pivot arm that actually rotates
            [HideInInspector] public float timer;           // counts up from -startDelay
            [HideInInspector] public float currentAngle;    // accumulated angle for Continuous mode
            [HideInInspector] public bool started;
        }

        public enum SwingAxis { X, Y, Z }
        public enum SwingDirection { LeftToRight, RightToLeft }
        public enum RotationMode { Pendulum, Continuous }

        // ─────────────────────────────────────────────
        // Inspector fields
        // ─────────────────────────────────────────────
        [Header("Weapons")]
        [Tooltip("Add as many weapon entries as you need.")]
        public List<WeaponEntry> weapons = new List<WeaponEntry>();

        [Header("Global Overrides")]
        [Tooltip("When enabled, ignores each weapon's individual startDelay and fires them all at once.")]
        public bool swingSimultaneously = false;

        [Tooltip("Only used when swingSimultaneously is TRUE — auto-staggers each weapon by this many seconds.")]
        [Min(0f)]
        public float autoStaggerInterval = 0f;

        // ─────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────
        private void Awake()
        {
            SpawnWeapons();
        }

        private void Update()
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponEntry w = weapons[i];
                if (w.instance == null || w.arm == null) continue;

                // count up the delay timer
                w.timer += Time.deltaTime;
                if (w.timer < 0f) continue;   // still in delay period

                // Pendulum angle: sine wave centred on 0, scaled to half the arc
                if (w.rotationMode == RotationMode.Pendulum)
                {
                    float halfArc = w.swingAngle * 0.5f;
                    float phase = w.timer * w.swingSpeed * Mathf.PI * 2f;
                    float dirSign = w.direction == SwingDirection.LeftToRight ? 1f : -1f;
                    float angle = Mathf.Sin(phase) * halfArc * dirSign;

                    Vector3 axis = AxisToVector(w.swingAxis);
                    Quaternion swing = Quaternion.AngleAxis(angle, axis);
                    w.arm.transform.localRotation = swing;
                }
                else // Continuous — full 360° spin
                {
                    float dirSign = w.direction == SwingDirection.LeftToRight ? 1f : -1f;
                    // swingSpeed here = full rotations per second
                    w.currentAngle += dirSign * w.swingSpeed * 360f * Time.deltaTime;
                    w.currentAngle = w.currentAngle % 360f;

                    Vector3 axis = AxisToVector(w.swingAxis);
                    Quaternion spin = Quaternion.AngleAxis(w.currentAngle, axis);
                    w.arm.transform.localRotation = spin;
                }
            }
        }

        // ─────────────────────────────────────────────
        // Helpers
        // ─────────────────────────────────────────────
        private void SpawnWeapons()
        {
            for (int i = 0; i < weapons.Count; i++)
            {
                WeaponEntry w = weapons[i];
                if (w.prefab == null)
                {
                    Debug.LogWarning($"[SwingingWeaponController] Weapon entry {i} has no prefab assigned.", this);
                    continue;
                }

                // Create an invisible arm at the cube's origin — this is what swings
                GameObject arm = new GameObject($"Arm_{i}_{w.prefab.name}");
                arm.transform.SetParent(transform, false);  // sits at cube pivot, no offset
                arm.transform.localPosition = Vector3.zero;
                arm.transform.localRotation = Quaternion.identity;
                w.arm = arm;

                // Instantiate weapon as child of the arm, offset from the pivot
                GameObject go = Instantiate(w.prefab, arm.transform);
                go.transform.localPosition = w.spawnOffset;
                go.transform.localRotation = Quaternion.Euler(w.restRotation);
                go.name = $"Weapon_{i}_{w.prefab.name}";
                w.instance = go;

                // Resolve delay
                if (swingSimultaneously)
                {
                    // All start together; optional auto-stagger offsets each one
                    w.timer = -(autoStaggerInterval * i);
                }
                else
                {
                    // Use each weapon's own configured delay
                    w.timer = -w.startDelay;
                }
            }
        }

        private static Vector3 AxisToVector(SwingAxis axis)
        {
            return axis switch
            {
                SwingAxis.X => Vector3.right,
                SwingAxis.Y => Vector3.up,
                _ => Vector3.forward,   // Z default
            };
        }

        // ─────────────────────────────────────────────
        // Editor gizmo — shows swing arc in Scene view
        // ─────────────────────────────────────────────
#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            foreach (WeaponEntry w in weapons)
            {
                if (w.prefab == null) continue;

                Vector3 pivot = transform.position + transform.TransformDirection(w.spawnOffset);
                Vector3 axis = transform.TransformDirection(AxisToVector(w.swingAxis));
                float halfArc = w.swingAngle * 0.5f;
                float dirSign = w.direction == SwingDirection.LeftToRight ? 1f : -1f;

                // Draw arc lines at the two extremes
                Quaternion left = Quaternion.AngleAxis(-halfArc * dirSign, axis);
                Quaternion right = Quaternion.AngleAxis(halfArc * dirSign, axis);

                Vector3 up = transform.up;
                Vector3 leftDir = left * up;
                Vector3 rightDir = right * up;

                Gizmos.color = new Color(1f, 0.4f, 0f, 0.8f);
                Gizmos.DrawLine(pivot, pivot + leftDir * 1.5f);
                Gizmos.DrawLine(pivot, pivot + rightDir * 1.5f);
                Gizmos.DrawLine(pivot + leftDir * 1.5f, pivot + rightDir * 1.5f);
            }
        }
#endif
    }
}