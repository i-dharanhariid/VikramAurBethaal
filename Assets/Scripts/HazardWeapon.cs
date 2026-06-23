using UnityEngine;

namespace VikramAndBetaal
{
    /// <summary>
    /// Attach to each weapon prefab (or the arm GameObject).
    /// Requires a Collider on the weapon (can be trigger or solid).
    ///
    /// When the weapon touches the player, it calls HazardHitReceiver.RegisterHit().
    /// The weapon should be on the "Weapons" layer; player on the "Player" layer.
    /// Make sure those two layers interact in Physics Settings (Edit → Project Settings → Physics).
    /// </summary>
    public class HazardWeapon : MonoBehaviour
    {
        [Tooltip("Tag used to identify the player. Must match the Player GameObject's tag.")]
        public string playerTag = "Player";

        // ─────────────────────────────────────────────
        // Trigger mode (isTrigger = true on the collider)
        // ─────────────────────────────────────────────
        private void OnTriggerEnter(Collider other)
        {
            if (!other.CompareTag(playerTag)) return;
            NotifyPlayer(other.gameObject);
        }

        // ─────────────────────────────────────────────
        // Solid collider mode (isTrigger = false)
        // ─────────────────────────────────────────────
        private void OnCollisionEnter(Collision collision)
        {
            if (!collision.gameObject.CompareTag(playerTag)) return;
            NotifyPlayer(collision.gameObject);
        }

        // ─────────────────────────────────────────────
        // Notify
        // ─────────────────────────────────────────────
        private void NotifyPlayer(GameObject playerGO)
        {
            HazardHitReceiver receiver = playerGO.GetComponentInParent<HazardHitReceiver>();

            if (receiver == null)
            {
                Debug.LogWarning("[HazardWeapon] Player hit but no HazardHitReceiver found on player or its parents.", this);
                return;
            }

            receiver.RegisterHit();
        }
    }
}