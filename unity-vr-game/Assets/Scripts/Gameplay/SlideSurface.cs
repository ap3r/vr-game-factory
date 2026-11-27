using UnityEngine;

namespace VRFactory.Gameplay
{
    /// <summary>
    /// Attach to any ice chute, water slide, sand dune, or ramp for smooth downhill sledding physics!
    /// </summary>
    public class SlideSurface : MonoBehaviour
    {
        public Vector3 slideDirection = new Vector3(0f, -0.3f, 1f);
        public float slideAcceleration = 13.5f;
        public float maxSlideSpeed = 20.0f;

        public Vector3 NormalizedDirection =>
            slideDirection.sqrMagnitude > 0.001f ? slideDirection.normalized : Vector3.forward;
    }
}
