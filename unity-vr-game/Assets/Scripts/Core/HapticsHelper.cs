using UnityEngine;
using UnityEngine.XR;

namespace VRFactory.Core
{
    /// <summary>
    /// Meta Quest / OpenXR controller haptic feedback helper (safe no-op on Desktop).
    /// </summary>
    public static class HapticsHelper
    {
        public static void PulseRight(float amplitude = 0.45f, float duration = 0.08f)
            => PulseNode(XRNode.RightHand, amplitude, duration);

        public static void PulseLeft(float amplitude = 0.45f, float duration = 0.08f)
            => PulseNode(XRNode.LeftHand, amplitude, duration);

        public static void PulseBoth(float amplitude = 0.55f, float duration = 0.12f)
        {
            PulseNode(XRNode.LeftHand, amplitude, duration);
            PulseNode(XRNode.RightHand, amplitude, duration);
        }

        private static void PulseNode(XRNode node, float amplitude, float duration)
        {
            if (!XRSettings.isDeviceActive) return;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid) return;
            if (dev.TryGetHapticCapabilities(out HapticCapabilities caps) && caps.supportsImpulse)
            {
                dev.SendHapticImpulse(0u, Mathf.Clamp01(amplitude), Mathf.Clamp(duration, 0.01f, 0.8f));
            }
        }
    }
}
