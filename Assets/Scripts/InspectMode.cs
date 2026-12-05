using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Brings a selected structure in front of the camera so it can be examined.
    /// Left drag rotates, scroll wheel zooms, Esc puts it back where it was.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class InspectMode : MonoBehaviour
    {
        [SerializeField] private FirstPersonController controller;
        [SerializeField] private float rotateSpeed = 0.3f;
        [SerializeField] private float distanceFactor = 2.4f;
        [SerializeField] private float minDistance = 0.12f;
        [SerializeField] private float maxDistance = 2f;
        [SerializeField] private float followSharpness = 12f;
        [SerializeField] private float returnTime = 0.35f;

        private Camera cam;
        private ISelectable current;
        private Transform target;
        private Vector3 originalPos;
        private Quaternion originalRot;
        private Vector3 returnStartPos;
        private Quaternion returnStartRot;
        private float distance;
        private float returnT;
        private bool returning;

        public bool IsInspecting => current != null;
        public ISelectable Current => current;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (controller == null) controller = GetComponentInParent<FirstPersonController>();
        }

        public void Begin(ISelectable selectable)
        {
            if (current != null || selectable == null) return;
            current = selectable;
            target = selectable.Transform;
            originalPos = target.position;
            originalRot = target.rotation;
            returning = false;

            Bounds b = GetBounds(target);
            distance = Mathf.Clamp(b.extents.magnitude * distanceFactor, minDistance, maxDistance);

            selectable.SetHighlighted(false);
            if (controller != null) controller.InputEnabled = false;
        }

        public void End()
        {
            if (current == null || returning) return;
            returning = true;
            returnT = 0f;
            returnStartPos = target.position;
            returnStartRot = target.rotation;
        }

        private void Update()
        {
            if (current == null) return;

            if (returning)
            {
                returnT += Time.deltaTime / Mathf.Max(0.01f, returnTime);
                float k = Mathf.SmoothStep(0f, 1f, returnT);
                target.position = Vector3.Lerp(returnStartPos, originalPos, k);
                target.rotation = Quaternion.Slerp(returnStartRot, originalRot, k);
                if (returnT >= 1f)
                {
                    target.SetPositionAndRotation(originalPos, originalRot);
                    current = null;
                    target = null;
                    returning = false;
                    if (controller != null) controller.InputEnabled = true;
                }
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                End();
                return;
            }

            if (mouse != null)
            {
                // Rotate around the structure's visual centre
                if (mouse.leftButton.isPressed)
                {
                    Vector2 d = mouse.delta.ReadValue() * rotateSpeed;
                    Vector3 c = GetBounds(target).center;
                    target.RotateAround(c, cam.transform.up, -d.x);
                    target.RotateAround(c, cam.transform.right, d.y);
                }

                // Zoom (only the sign is used, so it works with any mouse/touchpad)
                float scroll = mouse.scroll.ReadValue().y;
                if (scroll > 0.01f) distance *= 0.9f;
                else if (scroll < -0.01f) distance *= 1.1f;
                distance = Mathf.Clamp(distance, minDistance, maxDistance);
            }

            // Smoothly move the structure so its centre sits in front of the camera
            Vector3 desiredCentre = cam.transform.position + cam.transform.forward * distance;
            Vector3 offset = desiredCentre - GetBounds(target).center;
            target.position += offset * (1f - Mathf.Exp(-followSharpness * Time.deltaTime));
        }

        private static Bounds GetBounds(Transform t)
        {
            var renderers = t.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return new Bounds(t.position, Vector3.one * 0.1f);
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }
    }
}
