using UnityEngine;
using UnityEngine.Events;
using VRFactory.Core;

namespace VRFactory.Gameplay
{
    /// <summary>
    /// Drop onto any button, lever, portal, NPC, chest, or prop for zero-boilerplate
    /// VR hand-touch + Right B + Desktop E interaction.
    /// </summary>
    public class VRInteractable : MonoBehaviour
    {
        public string promptLabel = "Interact";
        public float interactRadius = 2.2f;
        public bool triggerOnHandTouch = true;
        public UnityEvent onInteract;

        private float _cooldown;

        public bool CanInteract => _cooldown <= 0f;

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;
        }

        public void TriggerInteract(VRPlayerRig player)
        {
            if (_cooldown > 0f) return;
            _cooldown = 0.35f;
            HapticsHelper.PulseRight(0.5f, 0.08f);
            onInteract?.Invoke();
            Debug.Log($"[VRInteractable] Triggered '{name}' ({promptLabel})");
        }
    }
}
