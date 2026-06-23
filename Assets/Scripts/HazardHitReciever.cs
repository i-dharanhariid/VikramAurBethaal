using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace VikramAndBetaal
{
    /// <summary>
    /// Attach to the Player root GameObject.
    /// Receives hits from HazardWeapon.cs, applies slow + screen flash,
    /// and triggers a level reset after maxHitsPerLevel hits.
    ///
    /// Wire: assign hitOverlayPanel in the Inspector (a full-screen UI Image).
    /// Wire: assign levelManager so a 3-hit reset can be triggered.
    /// </summary>
    public class HazardHitReceiver : MonoBehaviour
    {
        // ─────────────────────────────────────────────
        // Inspector
        // ─────────────────────────────────────────────
        [Header("References")]
        [Tooltip("Full-screen UI Image used for the hit color flash.")]
        public Image hitOverlayPanel;

        [Tooltip("The LevelManager — called on 3-hit reset.")]
        public LevelManager levelManager;

        [Tooltip("AudioSource used for the fade-out effect on death.")]
        public AudioSource ambientAudioSource;

        [Header("Hit Flash")]
        [Tooltip("Color shown on screen when the player is hit. Default: wine red.")]
        public Color hitColor = new Color(0.44f, 0.05f, 0.09f, 0.4f);   // wine red @ 40%

        [Tooltip("How long the hit overlay stays visible (seconds).")]
        public float hitFlashDuration = 2f;

        [Header("Slow Effect")]
        [Tooltip("Speed multiplier applied to the player on hit. 0.4 = 40% of normal speed.")]
        [Range(0.1f, 1f)]
        public float slowMultiplier = 0.4f;

        [Tooltip("How long the slow lasts (seconds). Should match or be less than hitFlashDuration.")]
        public float slowDuration = 2f;

        [Header("Death / Reset")]
        [Tooltip("Max hits before the level resets.")]
        public int maxHitsPerLevel = 3;

        [Tooltip("How long the audio fades out before the screen goes black on 3-hit death.")]
        public float audioFadeDuration = 1f;

        // ─────────────────────────────────────────────
        // Runtime state
        // ─────────────────────────────────────────────
        private int _hitCount;
        private bool _isInvulnerable;
        private bool _isDying;

        // Cached ref to TPC for speed manipulation
        private StarterAssets.ThirdPersonController _tpc;

        // ─────────────────────────────────────────────
        // Unity lifecycle
        // ─────────────────────────────────────────────
        private void Awake()
        {
            _tpc = GetComponent<StarterAssets.ThirdPersonController>();

            if (hitOverlayPanel != null)
                hitOverlayPanel.color = Color.clear;
        }

        // ─────────────────────────────────────────────
        // Public API — called by HazardWeapon
        // ─────────────────────────────────────────────
        public void RegisterHit()
        {
            if (_isInvulnerable || _isDying) return;

            _hitCount++;
            Debug.Log($"[HazardHit] Hit {_hitCount}/{maxHitsPerLevel}");

            if (_hitCount >= maxHitsPerLevel)
            {
                StartCoroutine(DeathSequence());
            }
            else
            {
                StartCoroutine(HitFlash());
                StartCoroutine(SlowPlayer());
            }
        }

        /// <summary>
        /// Called by LevelManager when the level resets so hit count is wiped.
        /// </summary>
        public void ResetHits()
        {
            _hitCount = 0;
            _isInvulnerable = false;
            _isDying = false;

            if (hitOverlayPanel != null)
                hitOverlayPanel.color = Color.clear;

            RestoreSpeed();
        }

        // ─────────────────────────────────────────────
        // Hit flash coroutine
        // ─────────────────────────────────────────────
        private IEnumerator HitFlash()
        {
            _isInvulnerable = true;

            // Snap overlay to hit color immediately
            if (hitOverlayPanel != null)
                hitOverlayPanel.color = hitColor;

            yield return new WaitForSeconds(hitFlashDuration);

            // Fade overlay out
            float elapsed = 0f;
            float fadeDuration = 0.3f;
            Color start = hitColor;
            Color end = Color.clear;

            while (elapsed < fadeDuration)
            {
                elapsed += Time.deltaTime;
                if (hitOverlayPanel != null)
                    hitOverlayPanel.color = Color.Lerp(start, end, elapsed / fadeDuration);
                yield return null;
            }

            if (hitOverlayPanel != null)
                hitOverlayPanel.color = Color.clear;

            _isInvulnerable = false;
        }

        // ─────────────────────────────────────────────
        // Slow coroutine
        // ─────────────────────────────────────────────
        private IEnumerator SlowPlayer()
        {
            ApplySlow();
            yield return new WaitForSeconds(slowDuration);
            RestoreSpeed();
        }

        private void ApplySlow()
        {
            if (_tpc == null) return;
            _tpc.MoveSpeed *= slowMultiplier;
        }

        private void RestoreSpeed()
        {
            if (_tpc == null) return;
            // Restore to default — re-read the original value via a cached baseline
            _tpc.MoveSpeed = _baseSpeed;
        }

        // Cache the original speed at startup
        private float _baseSpeed;
        private void Start()
        {
            if (_tpc != null)
                _baseSpeed = _tpc.MoveSpeed;
        }

        // ─────────────────────────────────────────────
        // 3-hit death + level reset
        // ─────────────────────────────────────────────
        private IEnumerator DeathSequence()
        {
            _isDying = true;

            // Show hit flash first
            if (hitOverlayPanel != null)
                hitOverlayPanel.color = hitColor;

            // Fade audio to silence
            if (ambientAudioSource != null)
            {
                float startVolume = ambientAudioSource.volume;
                float elapsed = 0f;

                while (elapsed < audioFadeDuration)
                {
                    elapsed += Time.deltaTime;
                    ambientAudioSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / audioFadeDuration);
                    yield return null;
                }

                ambientAudioSource.volume = 0f;
            }
            else
            {
                yield return new WaitForSeconds(audioFadeDuration);
            }

            // Fade overlay to full black
            float fadeElapsed = 0f;
            float fadeDur = 0.5f;
            Color startColor = hitColor;
            Color blackColor = Color.black;

            while (fadeElapsed < fadeDur)
            {
                fadeElapsed += Time.deltaTime;
                if (hitOverlayPanel != null)
                    hitOverlayPanel.color = Color.Lerp(startColor, blackColor, fadeElapsed / fadeDur);
                yield return null;
            }

            if (hitOverlayPanel != null)
                hitOverlayPanel.color = blackColor;

            // Restore audio volume for next level
            if (ambientAudioSource != null)
                ambientAudioSource.volume = 1f;

            // Tell LevelManager to reset the level
            ResetHits();
            levelManager?.ResetCurrentLevel();
        }
    }
}