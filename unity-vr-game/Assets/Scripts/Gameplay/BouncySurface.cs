using UnityEngine;
using VRFactory.Core;

namespace VRFactory.Gameplay
{
    /// <summary>
    /// Attach to any trampoline, mushroom, jump pad, or geyser to launch players skyward
    /// when stepped on OR slapped with a VR hand!
    /// </summary>
    public class BouncySurface : MonoBehaviour
    {
        public float launchUpSpeed = 16.5f;
        public float forwardBoost = 3.5f;
        public float triggerRadius = 1.6f;
        public float topHeightOffset = 0.8f;

        private Vector3 _baseScale;
        private float _bounceAnim;
        private float _cooldown;
        private VRPlayerRig _player;

        private void Awake() => _baseScale = transform.localScale;
        private void Start() => _player = FindAnyObjectByType<VRPlayerRig>();

        private void Update()
        {
            if (_cooldown > 0f) _cooldown -= Time.deltaTime;

            if (_bounceAnim > 0f)
            {
                _bounceAnim = Mathf.MoveTowards(_bounceAnim, 0f, Time.deltaTime * 3.0f);
                float wave = Mathf.Sin(_bounceAnim * Mathf.PI * 3f) * _bounceAnim;
                transform.localScale = new Vector3(
                    _baseScale.x * (1f + wave * 0.25f),
                    _baseScale.y * (1f - wave * 0.35f),
                    _baseScale.z * (1f + wave * 0.25f));
                if (_bounceAnim <= 0.001f) transform.localScale = _baseScale;
            }

            if (_cooldown > 0f || _player == null) return;

            Vector3 padCenter = transform.position + Vector3.up * topHeightOffset;
            Vector3 feetPos = _player.transform.position - Vector3.up * 0.85f;
            bool hit = Vector3.Distance(feetPos, padCenter) <= triggerRadius
                    || (_player.leftHandAnchor != null && Vector3.Distance(_player.leftHandAnchor.position, padCenter) <= triggerRadius * 0.85f)
                    || (_player.rightHandAnchor != null && Vector3.Distance(_player.rightHandAnchor.position, padCenter) <= triggerRadius * 0.85f);

            if (hit)
            {
                _cooldown = 0.55f;
                _bounceAnim = 1.0f;
                Transform basis = _player.headCamera != null ? _player.headCamera : _player.transform;
                Vector3 fwd = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
                _player.Launch(fwd * forwardBoost + Vector3.up * launchUpSpeed);
                HapticsHelper.PulseBoth(0.65f, 0.14f);
            }
        }
    }
}
