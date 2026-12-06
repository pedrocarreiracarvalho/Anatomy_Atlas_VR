using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Brings a selected organ in front of the camera so it can be examined.
    /// Drag: rotate. Scroll: zoom. C: cross-section on/off (the cut stays fixed to the organ while you rotate it).
    /// V: re-align the cut with the current view. Shift+scroll or Up/Down: move the cut.
    /// H: hide the selected part. R: show all parts. Esc: put the organ back.
    /// Everything else is hidden while inspecting so the view (and the cut) only shows this structure.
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
        [SerializeField] private float sectionSpeed = 0.08f; // metres per second with the arrow keys

        private static readonly int SectionPlaneId = Shader.PropertyToID("_SectionPlane");
        private static readonly int SectionEnabledId = Shader.PropertyToID("_SectionEnabled");

        private Camera cam;
        private ISelectable current;
        private ISelectable selectedPart;
        private Transform target;
        private Vector3 originalPos;
        private Quaternion originalRot;
        private Vector3 returnStartPos;
        private Quaternion returnStartRot;
        private float distance;
        private float returnT;
        private bool returning;

        private bool rotateFromUI;
        private bool sectionOn;
        private float sectionOffset;
        private Vector4 plane;
        // The cut is stored in the organ's local space, so it rotates together with the organ
        private Vector3 sectionNormalLocal = Vector3.back;
        private Vector3 sectionPointLocal;

        private readonly List<Renderer> hiddenOthers = new List<Renderer>();
        private readonly List<GameObject> hiddenParts = new List<GameObject>();

        public bool IsInspecting => current != null;
        public bool IsReturning => returning;
        public ISelectable Current => current;
        public ISelectable SelectedPart => selectedPart;
        public bool SectionActive => sectionOn && current != null && !returning;
        public int HiddenPartCount => hiddenParts.Count;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (controller == null) controller = GetComponentInParent<FirstPersonController>();
            Shader.SetGlobalFloat(SectionEnabledId, 0f);
        }

        private void OnDisable() => Shader.SetGlobalFloat(SectionEnabledId, 0f);

        public void Begin(ISelectable selectable)
        {
            if (current != null || selectable == null) return;
            current = selectable;
            target = selectable.Transform;
            originalPos = target.position;
            originalRot = target.rotation;
            returning = false;
            sectionOn = false;
            sectionOffset = 0f;

            Bounds b = GetBounds(target);
            distance = Mathf.Clamp(b.extents.magnitude * distanceFactor, minDistance, maxDistance);

            selectable.SetHighlighted(false);
            HideOtherOrgans();
            if (controller != null) controller.InputEnabled = false;
        }

        public void End()
        {
            if (current == null || returning) return;
            SelectPart(null);
            ShowAllParts();
            sectionOn = false;
            Shader.SetGlobalFloat(SectionEnabledId, 0f);
            returning = true;
            returnT = 0f;
            returnStartPos = target.position;
            returnStartRot = target.rotation;
        }

        /// <summary>Selects (and highlights) one part of the inspected organ. Null clears it.</summary>
        public void SelectPart(ISelectable part)
        {
            if (ReferenceEquals(part, selectedPart)) return;
            selectedPart?.SetHighlighted(false);
            selectedPart = part;
            selectedPart?.SetHighlighted(true);
        }

        /// <summary>True if a world point is on the removed side of the cut.</summary>
        public bool IsClipped(Vector3 worldPoint)
        {
            return SectionActive && Vector3.Dot(new Vector3(plane.x, plane.y, plane.z), worldPoint) + plane.w > 0f;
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
                    ShowOtherOrgans();
                    current = null;
                    target = null;
                    returning = false;
                    if (controller != null) controller.InputEnabled = true;
                }
                return;
            }

            var kb = Keyboard.current;
            var mouse = Mouse.current;

            if (kb != null && !AtlasUI.IsTyping)
            {
                if (kb.escapeKey.wasPressedThisFrame) { End(); return; }
                if (kb.cKey.wasPressedThisFrame) ToggleSection();
                if (kb.vKey.wasPressedThisFrame && sectionOn) AlignSectionToView();
                if (kb.hKey.wasPressedThisFrame) HideSelectedPart();
                if (kb.rKey.wasPressedThisFrame) ShowAllParts();
                if (sectionOn)
                {
                    if (kb.upArrowKey.isPressed) sectionOffset += sectionSpeed * Time.deltaTime;
                    if (kb.downArrowKey.isPressed) sectionOffset -= sectionSpeed * Time.deltaTime;
                }
            }

            Bounds b = GetBounds(target);

            var pointer = Pointer.current;
            int touches = PointerInput.TouchCount;
            if (touches >= 2)
            {
                // Pinch to zoom
                if (PointerInput.Pinch(out float scale, out _))
                    distance = Mathf.Clamp(distance / scale, minDistance, maxDistance);
            }
            else if (pointer != null && pointer.press.isPressed)
            {
                if (pointer.press.wasPressedThisFrame) rotateFromUI = AtlasUI.IsPointerOverUI(pointer.position.ReadValue());
                if (!rotateFromUI)
                {
                    // Rotate around the structure's visual centre
                    Vector2 d = pointer.delta.ReadValue() * rotateSpeed;
                    Vector3 c = GetBounds(target).center;
                    target.RotateAround(c, cam.transform.up, -d.x);
                    target.RotateAround(c, cam.transform.right, d.y);
                }
            }

            if (mouse != null)
            {
                // Scroll: zoom, or move the cut while Shift is held (only the sign is used)
                float scroll = mouse.scroll.ReadValue().y;
                bool shift = kb != null && kb.leftShiftKey.isPressed;
                if (Mathf.Abs(scroll) > 0.01f && !AtlasUI.IsPointerOverUI(mouse.position.ReadValue()))
                {
                    if (shift && sectionOn) sectionOffset += Mathf.Sign(scroll) * 0.006f;
                    else distance *= scroll > 0f ? 0.9f : 1.1f;
                }
            }
            distance = Mathf.Clamp(distance, minDistance, maxDistance);

            // Smoothly move the organ so its centre sits in front of the camera
            Vector3 desiredCentre = cam.transform.position + cam.transform.forward * distance;
            b = GetBounds(target);
            Vector3 offset = desiredCentre - b.center;
            target.position += offset * (1f - Mathf.Exp(-followSharpness * Time.deltaTime));

            UpdateSection(GetBounds(target));
        }

        private void UpdateSection(Bounds b)
        {
            if (!sectionOn)
            {
                Shader.SetGlobalFloat(SectionEnabledId, 0f);
                return;
            }
            // Plane fixed to the organ (set by AlignSectionToView); the offset slides it along its normal.
            float limit = b.extents.magnitude;
            sectionOffset = Mathf.Clamp(sectionOffset, -limit, limit);
            Vector3 n = target.TransformDirection(sectionNormalLocal).normalized;
            Vector3 point = target.TransformPoint(sectionPointLocal) + n * sectionOffset;
            plane = new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, point));
            Shader.SetGlobalVector(SectionPlaneId, plane);
            Shader.SetGlobalFloat(SectionEnabledId, 1f);
        }

        public void ToggleSection()
        {
            if (current == null || returning) return;
            sectionOn = !sectionOn;
            if (sectionOn) AlignSectionToView();
        }

        /// <summary>
        /// Places the cut through the organ's centre, facing the camera (the half nearer to you is removed).
        /// From then on the cut is fixed to the organ: rotate it to look at the cut surface from any side.
        /// </summary>
        public void AlignSectionToView()
        {
            if (current == null || target == null) return;
            Bounds b = GetBounds(target);
            sectionNormalLocal = target.InverseTransformDirection(-cam.transform.forward).normalized;
            sectionPointLocal = target.InverseTransformPoint(b.center);
            sectionOffset = 0f;
        }

        /// <summary>Slides the cut along its normal (used by the on-screen buttons on touch devices).</summary>
        public void NudgeSection(float metres)
        {
            if (sectionOn) sectionOffset += metres;
        }

        public void HideSelectedPart()
        {
            if (selectedPart == null) return;
            var go = selectedPart.Transform.gameObject;
            SelectPart(null);
            SetPartVisible(go, false);
            hiddenParts.Add(go);
        }

        public void ShowAllParts()
        {
            foreach (var go in hiddenParts)
                if (go != null) SetPartVisible(go, true);
            hiddenParts.Clear();
        }

        private static void SetPartVisible(GameObject go, bool visible)
        {
            foreach (var r in go.GetComponents<Renderer>()) r.enabled = visible;
            foreach (var c in go.GetComponents<Collider>()) c.enabled = visible;
        }

        /// <summary>Hides every other visible structure of the body, so only the inspected one is seen (and cut).</summary>
        private void HideOtherOrgans()
        {
            hiddenOthers.Clear();
            foreach (var r in target.root.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r.transform.IsChildOf(target)) continue;
                r.enabled = false;
                hiddenOthers.Add(r);
            }
        }

        private void ShowOtherOrgans()
        {
            foreach (var r in hiddenOthers)
                if (r != null) r.enabled = true;
            hiddenOthers.Clear();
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
