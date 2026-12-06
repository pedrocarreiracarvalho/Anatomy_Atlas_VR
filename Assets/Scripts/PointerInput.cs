using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace AnatomyAtlas
{
    /// <summary>Small helpers so the same code works with a mouse and with touch screens.</summary>
    public static class PointerInput
    {
        /// <summary>True on phones/tablets (also in mobile browsers).</summary>
        public static bool IsTouchDevice =>
            Application.isMobilePlatform || (Touchscreen.current != null && Mouse.current == null);

        /// <summary>Movement (pixels) below which a press + release counts as a click/tap, not a drag.</summary>
        public static float DragThreshold => Mathf.Max(6f, Mathf.Min(Screen.width, Screen.height) * 0.015f);

        public static int TouchCount
        {
            get
            {
                var ts = Touchscreen.current;
                if (ts == null) return 0;
                int n = 0;
                foreach (var t in ts.touches)
                    if (t.press.isPressed) n++;
                return n;
            }
        }

        /// <summary>
        /// Two-finger gesture this frame: scale > 1 when the fingers move apart (zoom in),
        /// pan = average movement of the two fingers in pixels.
        /// </summary>
        public static bool Pinch(out float scale, out Vector2 pan)
        {
            scale = 1f;
            pan = Vector2.zero;
            var ts = Touchscreen.current;
            if (ts == null) return false;

            TouchControl a = null, b = null;
            foreach (var t in ts.touches)
            {
                if (!t.press.isPressed) continue;
                if (a == null) a = t;
                else { b = t; break; }
            }
            if (a == null || b == null) return false;

            Vector2 pa = a.position.ReadValue(), pb = b.position.ReadValue();
            Vector2 da = a.delta.ReadValue(), db = b.delta.ReadValue();
            float now = (pa - pb).magnitude;
            float before = ((pa - da) - (pb - db)).magnitude;
            if (before > 1f) scale = now / before;
            pan = (da + db) * 0.5f;
            return true;
        }
    }
}
