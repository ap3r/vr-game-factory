using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

namespace VRFactory.Core
{
    /// <summary>
    /// Zero-allocation desktop keyboard & mouse input helper compatible with
    /// Unity's New Input System (required by OpenXR on Meta Quest Android).
    /// Returns false/zero safely on Quest when no keyboard/mouse is attached.
    /// </summary>
    public static class VRInput
    {
        public static bool GetKey(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var ctrl = GetKeyControl(key);
            return ctrl != null && ctrl.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKey(key);
#else
            return false;
#endif
        }

        public static bool GetKeyDown(KeyCode key)
        {
#if ENABLE_INPUT_SYSTEM
            var ctrl = GetKeyControl(key);
            return ctrl != null && ctrl.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(key);
#else
            return false;
#endif
        }

        public static bool GetMouseButton(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var btn = GetMouseButtonControl(button);
            return btn != null && btn.isPressed;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButton(button);
#else
            return false;
#endif
        }

        public static bool GetMouseButtonDown(int button)
        {
#if ENABLE_INPUT_SYSTEM
            var btn = GetMouseButtonControl(button);
            return btn != null && btn.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetMouseButtonDown(button);
#else
            return false;
#endif
        }

        public static Vector2 GetMouseDelta()
        {
#if ENABLE_INPUT_SYSTEM
            var mouse = Mouse.current;
            if (mouse == null) return Vector2.zero;
            return mouse.delta.ReadValue() * 0.12f;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
#else
            return Vector2.zero;
#endif
        }

        public static Vector2 GetMoveAxis()
        {
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb == null) return Vector2.zero;
            float h = 0f;
            float v = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) h -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) h += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) v -= 1f;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) v += 1f;
            return new Vector2(h, v);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxis("Horizontal"), Input.GetAxis("Vertical"));
#else
            return Vector2.zero;
#endif
        }

#if ENABLE_INPUT_SYSTEM
        private static ButtonControl GetMouseButtonControl(int button)
        {
            var mouse = Mouse.current;
            if (mouse == null) return null;
            return button switch
            {
                0 => mouse.leftButton,
                1 => mouse.rightButton,
                2 => mouse.middleButton,
                _ => null
            };
        }

        private static KeyControl GetKeyControl(KeyCode key)
        {
            var kb = Keyboard.current;
            if (kb == null) return null;
            return key switch
            {
                KeyCode.Escape => kb.escapeKey,
                KeyCode.Space => kb.spaceKey,
                KeyCode.Tab => kb.tabKey,
                KeyCode.LeftShift => kb.leftShiftKey,
                KeyCode.RightShift => kb.rightShiftKey,
                KeyCode.C => kb.cKey,
                KeyCode.E => kb.eKey,
                KeyCode.F => kb.fKey,
                KeyCode.G => kb.gKey,
                KeyCode.Q => kb.qKey,
                KeyCode.R => kb.rKey,
                KeyCode.X => kb.xKey,
                KeyCode.Alpha1 => kb.digit1Key,
                KeyCode.Alpha2 => kb.digit2Key,
                KeyCode.Alpha3 => kb.digit3Key,
                KeyCode.Alpha4 => kb.digit4Key,
                KeyCode.Alpha5 => kb.digit5Key,
                _ => null
            };
        }
#endif
    }
}
