using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Free-fly first-person camera for exploring the atlas on desktop.
    /// WASD move, Q/E down/up, Shift faster, hold right mouse button to look around.
    /// The cursor stays free otherwise, so the left button can be used to select.
    /// </summary>
    public class FirstPersonController : MonoBehaviour
    {
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private float moveSpeed = 1.2f;
        [SerializeField] private float fastMultiplier = 3f;
        [SerializeField] private float lookSensitivity = 0.12f;

        private float yaw;
        private float pitch;
        private bool inputEnabled = true;

        public bool InputEnabled
        {
            get => inputEnabled;
            set
            {
                inputEnabled = value;
                if (!value) SetCursorLocked(false);
            }
        }

        private void Start()
        {
            if (cameraPivot == null)
            {
                var cam = GetComponentInChildren<Camera>();
                if (cam != null) cameraPivot = cam.transform;
            }
            yaw = transform.eulerAngles.y;
            if (cameraPivot != null)
            {
                pitch = cameraPivot.localEulerAngles.x;
                if (pitch > 180f) pitch -= 360f;
            }
        }

        private void Update()
        {
            if (!inputEnabled || cameraPivot == null) return;
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb == null || mouse == null) return;
            if (AtlasUI.IsTyping) { SetCursorLocked(false); return; }

            // Look (only while the right button is held)
            bool looking = mouse.rightButton.isPressed;
            SetCursorLocked(looking);
            if (looking)
            {
                Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
                yaw += d.x;
                pitch = Mathf.Clamp(pitch - d.y, -85f, 85f);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                cameraPivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }

            // Move
            Vector3 input = Vector3.zero;
            if (kb.wKey.isPressed) input.z += 1f;
            if (kb.sKey.isPressed) input.z -= 1f;
            if (kb.dKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed) input.x -= 1f;
            if (kb.eKey.isPressed) input.y += 1f;
            if (kb.qKey.isPressed) input.y -= 1f;

            float speed = moveSpeed * (kb.leftShiftKey.isPressed ? fastMultiplier : 1f);
            Vector3 move = cameraPivot.forward * input.z + cameraPivot.right * input.x + Vector3.up * input.y;
            transform.position += Vector3.ClampMagnitude(move, 1f) * speed * Time.deltaTime;
        }

        private static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
