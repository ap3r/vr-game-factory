using UnityEngine;
using UnityEngine.XR;
using VRFactory.Core;

namespace VRFactory.Gameplay
{
    /// <summary>
    /// Reusable Meta Quest 3 VR + Mac/PC Desktop Player Controller.
    /// Supports Gorilla-Tag physical arm locomotion (push off ground/walls),
    /// pinch-climbing on ClimbableSurface, BouncySurface launches, SlideSurface sledding,
    /// optional thumbstick locomotion, and single-per-frame XR button polling.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class VRPlayerRig : MonoBehaviour
    {
        [Header("References")]
        public Transform xrOffset;
        public Transform headCamera;
        public Transform leftHandAnchor;
        public Transform rightHandAnchor;

        [Header("Locomotion Mode")]
        public bool gorillaArmLocomotion = true;
        public bool enableThumbstickMove = false;
        public float walkSpeed = 5.5f;
        public float jumpSpeed = 7.8f;
        public float gravity = 20.0f;
        public float smoothTurnSpeed = 115f;
        public float gorillaArmReachDrop = 0.32f;
        public float gorillaPushMultiplier = 1.45f;
        public float maxGorillaLaunchSpeed = 12.5f;
        public float voidRespawnY = -25f;

        // Single-per-frame XR button state (prevents systems swallowing each other's button presses)
        public bool LeftGripHeld { get; private set; }
        public bool RightGripHeld { get; private set; }
        public bool RightTriggerDown { get; private set; }
        public bool RightPrimaryDown { get; private set; }   // Quest A
        public bool RightSecondaryDown { get; private set; } // Quest B
        public bool LeftSecondaryDown { get; private set; }  // Quest Y

        private CharacterController _cc;
        private Vector3 _velocity;
        private Vector3 _spawnPos;
        private float _yaw;
        private float _pitch;
        private float _launchGraceTimer;

        private bool _prevRightTrigger;
        private bool _prevRightPrimary;
        private bool _prevRightSecondary;
        private bool _prevLeftSecondary;

        private Vector3 _prevLeftWorld;
        private Vector3 _prevRightWorld;
        private bool _hasPrevHands;
        private bool _leftClimbing;
        private bool _rightClimbing;
        private readonly Collider[] _overlapBuf = new Collider[12];

        private void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _spawnPos = transform.position;
        }

        private void Start()
        {
            if (!XRSettings.isDeviceActive)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
        }

        private void Update()
        {
            if (_launchGraceTimer > 0f) _launchGraceTimer -= Time.deltaTime;
            PollXRInputsOncePerFrame();

            if (XRSettings.isDeviceActive)
            {
                UpdateXRTrackingAndTurn();
                UpdateVRMovement();
            }
            else
            {
                UpdateDesktopControls();
            }

            CheckInteractions();
            CheckVoidRespawn();
        }

        public void Launch(Vector3 launchVelocity)
        {
            _velocity = launchVelocity;
            _launchGraceTimer = 0.25f;
            _leftClimbing = false;
            _rightClimbing = false;
        }

        private void PollXRInputsOncePerFrame()
        {
            var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);

            bool lg = false, rg = false, rt = false, rp = false, rs = false, ls = false;
            if (left.isValid)
            {
                left.TryGetFeatureValue(CommonUsages.gripButton, out lg);
                left.TryGetFeatureValue(CommonUsages.secondaryButton, out ls);
            }
            if (right.isValid)
            {
                right.TryGetFeatureValue(CommonUsages.gripButton, out rg);
                right.TryGetFeatureValue(CommonUsages.triggerButton, out rt);
                right.TryGetFeatureValue(CommonUsages.primaryButton, out rp);
                right.TryGetFeatureValue(CommonUsages.secondaryButton, out rs);
            }

            LeftGripHeld = lg;
            RightGripHeld = rg;
            RightTriggerDown = rt && !_prevRightTrigger;
            RightPrimaryDown = rp && !_prevRightPrimary;
            RightSecondaryDown = rs && !_prevRightSecondary;
            LeftSecondaryDown = ls && !_prevLeftSecondary;

            _prevRightTrigger = rt;
            _prevRightPrimary = rp;
            _prevRightSecondary = rs;
            _prevLeftSecondary = ls;
        }

        private void UpdateXRTrackingAndTurn()
        {
            var head = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            if (head.isValid && headCamera != null)
            {
                if (head.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 hp))
                    headCamera.localPosition = hp;
                if (head.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion hr))
                    headCamera.localRotation = hr;
            }

            UpdateHandNode(XRNode.LeftHand, leftHandAnchor);
            UpdateHandNode(XRNode.RightHand, rightHandAnchor);

            // Right thumbstick smooth turn
            var right = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (right.isValid && right.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 stick))
            {
                if (Mathf.Abs(stick.x) > 0.2f)
                {
                    transform.Rotate(0f, stick.x * smoothTurnSpeed * Time.deltaTime, 0f);
                }
            }
        }

        private void UpdateHandNode(XRNode node, Transform anchor)
        {
            if (anchor == null) return;
            var dev = InputDevices.GetDeviceAtXRNode(node);
            if (!dev.isValid) return;
            if (dev.TryGetFeatureValue(CommonUsages.devicePosition, out Vector3 p))
            {
                // Slight downward reach offset makes Gorilla-Tag floor pushing comfortable while standing
                anchor.localPosition = p + Vector3.down * gorillaArmReachDrop;
            }
            if (dev.TryGetFeatureValue(CommonUsages.deviceRotation, out Quaternion r))
                anchor.localRotation = r;
        }

        private void UpdateVRMovement()
        {
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            bool grounded = _cc.isGrounded;

            if (grounded && _launchGraceTimer <= 0f && _velocity.y < 0f)
                _velocity.y = -2.0f;

            // Optional Left Thumbstick locomotion (disabled by default for pure Gorilla-Tag feel)
            if (enableThumbstickMove)
            {
                var left = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if (left.isValid && left.TryGetFeatureValue(CommonUsages.primary2DAxis, out Vector2 move) && move.sqrMagnitude > 0.04f)
                {
                    Transform basis = headCamera != null ? headCamera : transform;
                    Vector3 fwd = Vector3.ProjectOnPlane(basis.forward, Vector3.up).normalized;
                    Vector3 right = Vector3.ProjectOnPlane(basis.right, Vector3.up).normalized;
                    Vector3 wish = (fwd * move.y + right * move.x) * walkSpeed;
                    _velocity.x = wish.x;
                    _velocity.z = wish.z;
                }
            }

            // Gorilla-Tag physical arm pushing & pinch climbing
            if (gorillaArmLocomotion && leftHandAnchor != null && rightHandAnchor != null)
            {
                Vector3 lWorld = leftHandAnchor.position;
                Vector3 rWorld = rightHandAnchor.position;
                if (_hasPrevHands)
                {
                    Vector3 lVel = (lWorld - _prevLeftWorld) / dt;
                    Vector3 rVel = (rWorld - _prevRightWorld) / dt;

                    ProcessHandContact(lWorld, lVel, LeftGripHeld, ref _leftClimbing, true);
                    ProcessHandContact(rWorld, rVel, RightGripHeld, ref _rightClimbing, false);
                }
                _prevLeftWorld = lWorld;
                _prevRightWorld = rWorld;
                _hasPrevHands = true;
            }

            // Slide surface physics
            if (Physics.Raycast(transform.position, Vector3.down, out RaycastHit hit, 1.5f))
            {
                var slide = hit.collider.GetComponent<SlideSurface>();
                if (slide != null)
                {
                    _velocity += slide.NormalizedDirection * (slide.slideAcceleration * dt);
                    if (_velocity.magnitude > slide.maxSlideSpeed)
                        _velocity = _velocity.normalized * slide.maxSlideSpeed;
                }
            }

            // Jump button (Quest A)
            if (RightPrimaryDown && (grounded || _leftClimbing || _rightClimbing))
            {
                _velocity.y = jumpSpeed;
                _leftClimbing = false;
                _rightClimbing = false;
            }

            if (!_leftClimbing && !_rightClimbing)
            {
                _velocity.y -= gravity * dt;
                float drag = grounded ? 6.5f : 0.35f;
                _velocity.x = Mathf.MoveTowards(_velocity.x, 0f, drag * dt);
                _velocity.z = Mathf.MoveTowards(_velocity.z, 0f, drag * dt);
            }

            _cc.Move(_velocity * dt);
        }

        private void ProcessHandContact(Vector3 handPos, Vector3 handVel, bool gripHeld, ref bool isClimbing, bool isLeft)
        {
            int count = Physics.OverlapSphereNonAlloc(handPos, 0.14f, _overlapBuf);
            bool touchingSolid = false;
            bool touchingClimbable = false;

            for (int i = 0; i < count; i++)
            {
                Collider col = _overlapBuf[i];
                if (col == null || col.isTrigger || col.transform.IsChildOf(transform)) continue;
                touchingSolid = true;
                if (col.GetComponent<ClimbableSurface>() != null)
                    touchingClimbable = true;
            }

            if (gripHeld && touchingClimbable)
            {
                isClimbing = true;
                Vector3 pull = -handVel;
                _velocity = Vector3.Lerp(_velocity, pull * 1.1f, 0.65f);
                return;
            }

            if (isClimbing && !gripHeld)
            {
                // Release fling!
                isClimbing = false;
                Vector3 fling = -handVel * 1.15f;
                _velocity = Vector3.ClampMagnitude(fling, maxGorillaLaunchSpeed);
                return;
            }

            isClimbing = false;

            if (touchingSolid && handVel.magnitude > 0.65f)
            {
                Vector3 push = -handVel * gorillaPushMultiplier;
                if (push.y > 0.4f || push.sqrMagnitude > 1.2f)
                {
                    _velocity = Vector3.ClampMagnitude(Vector3.Lerp(_velocity, push, 0.72f), maxGorillaLaunchSpeed);
                    _launchGraceTimer = 0.12f;
                    if (isLeft) HapticsHelper.PulseLeft(0.22f, 0.04f);
                    else HapticsHelper.PulseRight(0.22f, 0.04f);
                }
            }
        }

        private void UpdateDesktopControls()
        {
            if (VRInput.GetKeyDown(KeyCode.Escape))
            {
                bool locked = Cursor.lockState == CursorLockMode.Locked;
                Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = locked;
            }

            if (Cursor.lockState == CursorLockMode.Locked)
            {
                Vector2 md = VRInput.GetMouseDelta();
                _yaw += md.x * 2.2f;
                _pitch = Mathf.Clamp(_pitch - md.y * 2.2f, -80f, 80f);
                transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
                if (headCamera != null) headCamera.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
            }

            Vector2 axis = VRInput.GetMoveAxis();
            Vector3 move = (transform.forward * axis.y + transform.right * axis.x) * walkSpeed;

            if (_cc.isGrounded && _launchGraceTimer <= 0f)
            {
                if (_velocity.y < 0f) _velocity.y = -2f;
                _velocity.x = move.x;
                _velocity.z = move.z;
                if (VRInput.GetKeyDown(KeyCode.Space))
                    _velocity.y = jumpSpeed;
            }
            else
            {
                _velocity.x = Mathf.Lerp(_velocity.x, move.x, Time.deltaTime * 3.5f);
                _velocity.z = Mathf.Lerp(_velocity.z, move.z, Time.deltaTime * 3.5f);
                _velocity.y -= gravity * Time.deltaTime;
            }

            _cc.Move(_velocity * Time.deltaTime);
        }

        private void CheckInteractions()
        {
            bool pressed = RightSecondaryDown || VRInput.GetKeyDown(KeyCode.E);
            if (!pressed && !XRSettings.isDeviceActive) return;

            int count = Physics.OverlapSphereNonAlloc(transform.position, 2.5f, _overlapBuf);
            for (int i = 0; i < count; i++)
            {
                var interactable = _overlapBuf[i]?.GetComponentInParent<VRInteractable>();
                if (interactable == null || !interactable.CanInteract) continue;

                bool handTouch = interactable.triggerOnHandTouch && (
                    (leftHandAnchor != null && Vector3.Distance(leftHandAnchor.position, interactable.transform.position) < 0.45f) ||
                    (rightHandAnchor != null && Vector3.Distance(rightHandAnchor.position, interactable.transform.position) < 0.45f));

                if (pressed || handTouch)
                {
                    interactable.TriggerInteract(this);
                    break;
                }
            }
        }

        private void CheckVoidRespawn()
        {
            if (transform.position.y < voidRespawnY)
            {
                _cc.enabled = false;
                transform.position = _spawnPos;
                _velocity = Vector3.zero;
                _cc.enabled = true;
            }
        }
    }
}
