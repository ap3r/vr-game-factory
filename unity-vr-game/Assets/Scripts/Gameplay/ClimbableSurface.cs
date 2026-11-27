using UnityEngine;

namespace VRFactory.Gameplay
{
    /// <summary>
    /// Attach to any collider (tree, cliff, tower, ladder, wall) to make it Gorilla-Tag pinch-climbable in VR!
    /// </summary>
    public class ClimbableSurface : MonoBehaviour
    {
        public float climbPullMultiplier = 1.15f;
    }
}
