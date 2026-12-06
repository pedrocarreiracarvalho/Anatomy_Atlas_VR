using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Orbit camera around the body (the class keeps its old name so existing scenes still work).
    ///
    /// Mouse:  left drag = orbit, right/middle drag or Shift + left drag = pan, wheel = zoom.
    /// Touch:  one finger = orbit, two fingers = pinch to zoom and drag to pan.
    /// Keys:   WASD = move the orbit centre, Q/E = down/up, Shift = faster.
    /// Small movements are ignored so that a click/tap still selects a structure.
    /// </summary>
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private Vector3 orbitCentre = new Vector3(0f, 0.95f, -0.08f);
        [SerializeField] private float distance = 2.5f;
        [SerializeField] private float minDistance = 0.2f;
        [SerializeField] private float maxDistance = 6f;
        [SerializeField] private float pitch = 6f;
        [SerializeField] private float orbitSpeed = 0.25f;
        [SerializeField] private float touchOrbitSpeed = 0.3f;
        [SerializeField] private float panSpeed = 1f;
        [SerializeField] private float moveSpeed = 1.0f;
        [SerializeField] private float fastMultiplier = 3f;

        private float yaw;
        private bool inputEnabled = true;
        private bool gestureFromUI;
        private float dragDistance;

        public bool InputEnabled
        {
            get => inputEnabled;
            set => inputEnabled = value;
        }

        private void Start()
        {
            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
            if (cameraPivot != null && cameraPivot != transform)
            {
                cameraPivot.localPosition = Vector3.zero;
                cameraPivot.localRotation = Quaternion.identity;
            }
            yaw = transform.eulerAngles.y;
            Apply();
        }

        private void Update()
        {
            if (!inputEnabled || AtlasUI.IsTyping) return;

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var ts = Touchscreen.current;
            int touches = PointerInput.TouchCount;

            if (touches >= 2)
            {
                // Two fingers: pinch = zoom, move together = pan
                if (PointerInput.Pinch(out float scale, out Vector2 pan) && !gestureFromUI)
                {
                    distance = Mathf.Clamp(distance / scale, minDistance, maxDistance);
                    Pan(pan);
                }
                dragDistance = float.MaxValue; // a pinch is never a tap
            }
            else if (touches == 1 && ts != null)
            {
                var t = ts.primaryTouch;
                if (t.press.wasPressedThisFrame) BeginGesture(t.position.ReadValue());
                Drag(t.delta.ReadValue(), touchOrbitSpeed, false);
            }
            else if (mouse != null)
            {
                if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame)
                    BeginGesture(mouse.position.ReadValue());

                bool shift = kb != null && kb.leftShiftKey.isPressed;
                Vector2 d = mouse.delta.ReadValue();
                if (mouse.rightButton.isPressed || mouse.middleButton.isPressed || (mouse.leftButton.isPressed && shift))
                    Drag(d, 0f, true);
                else if (mouse.leftButton.isPressed)
                    Drag(d, orbitSpeed, false);

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f && !AtlasUI.IsPointerOverUI(mouse.position.ReadValue()))
                    distance = Mathf.Clamp(distance * (scroll > 0f ? 0.9f : 1.1f), minDistance, maxDistance);
            }

            // Keyboard: move the orbit centre
            if (kb != null)
            {
                Vector3 input = Vector3.zero;
                if (kb.wKey.isPressed) input.z += 1f;
                if (kb.sKey.isPressed) input.z -= 1f;
                if (kb.dKey.isPressed) input.x += 1f;
                if (kb.aKey.isPressed) input.x -= 1f;
                if (kb.eKey.isPressed) input.y += 1f;
                if (kb.qKey.isPressed) input.y -= 1f;
                if (input != Vector3.zero)
                {
                    Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                    Vector3 move = forward * input.z + transform.right * input.x + Vector3.up * input.y;
                    float speed = moveSpeed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
                    orbitCentre += Vector3.ClampMagnitude(move, 1f) * speed * Time.deltaTime;
                }
            }

            Apply();
        }

        private void BeginGesture(Vector2 screenPos)
        {
            gestureFromUI = AtlasUI.IsPointerOverUI(screenPos);
            dragDistance = 0f;
        }

        private void Drag(Vector2 delta, float speed, bool pan)
        {
            if (gestureFromUI) return;
            dragDistance += delta.magnitude;
            if (dragDistance < PointerInput.DragThreshold) return; // still a possible click/tap
            if (pan) Pan(delta);
            else
            {
                yaw += delta.x * speed;
                pitch = Mathf.Clamp(pitch - delta.y * speed, -85f, 85f);
            }
        }

        private void Pan(Vector2 delta)
        {
            float k = distance * 0.0016f * panSpeed;
            orbitCentre -= (transform.right * delta.x + transform.up * delta.y) * k;
        }

        private void Apply()
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(orbitCentre - rot * Vector3.forward * distance, rot);
        }
    }
}
