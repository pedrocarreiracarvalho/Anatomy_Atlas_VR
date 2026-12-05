using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Mouse interaction for desktop.
    /// Browsing: hover highlights a whole organ, click opens it in InspectMode.
    /// Inspecting: hover highlights a part of that organ, click (without dragging) selects it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class InteractionRaycaster : MonoBehaviour
    {
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private LayerMask layers = ~0;
        [SerializeField] private InspectMode inspect;
        [SerializeField] private float clickMaxDragPixels = 6f;

        private Camera cam;
        private ISelectable hovered;
        private Vector2 pressPos;
        private bool pressedWhileInspecting;
        private readonly RaycastHit[] hits = new RaycastHit[32];

        /// <summary>The structure currently under the mouse (shown as a tooltip by AtlasUI).</summary>
        public ISelectable Hovered => hovered;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (inspect == null) inspect = GetComponent<InspectMode>();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null || inspect == null) return;

            bool inspecting = inspect.IsInspecting;
            bool interactive = !inspecting || !inspect.IsReturning;
            Vector2 screenPoint = Cursor.lockState == CursorLockMode.Locked
                ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                : mouse.position.ReadValue();

            bool overPanel = AtlasUI.IsPointerOverUI(screenPoint);
            SetHover(interactive && !overPanel ? Pick(screenPoint, inspecting) : null);

            if (!inspecting)
            {
                if (hovered != null && mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
                {
                    var organ = hovered;
                    SetHover(null);
                    pressedWhileInspecting = false;
                    inspect.Begin(organ);
                }
                return;
            }

            if (!interactive) return;

            // Click = press and release without dragging (dragging rotates the organ)
            if (mouse.leftButton.wasPressedThisFrame)
            {
                pressPos = screenPoint;
                pressedWhileInspecting = !overPanel; // clicks on the UI (e.g. toolbar buttons) are not scene clicks
            }
            if (mouse.leftButton.wasReleasedThisFrame && pressedWhileInspecting)
            {
                pressedWhileInspecting = false;
                if ((screenPoint - pressPos).magnitude <= clickMaxDragPixels)
                {
                    var part = hovered;
                    SetHover(null);
                    // Clicking the selected part again, or empty space, clears the selection
                    inspect.SelectPart(ReferenceEquals(part, inspect.SelectedPart) ? null : part);
                }
            }
        }

        private ISelectable Pick(Vector2 screenPoint, bool inspecting)
        {
            Ray ray = cam.ScreenPointToRay(screenPoint);
            int count = Physics.RaycastNonAlloc(ray, hits, maxDistance, layers, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, 0, count, HitDistanceComparer.Instance);

            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (inspect.IsClipped(h.point)) continue; // removed by the cross-section

                var chain = h.collider.GetComponentsInParent<ISelectable>(); // from the hit object upwards
                if (chain.Length == 0) continue;

                if (!inspecting) return chain[chain.Length - 1]; // top-level organ

                var organ = inspect.Current;
                foreach (var c in chain)
                {
                    if (ReferenceEquals(c, organ)) break;
                    if (c.Transform.IsChildOf(organ.Transform)) return c; // deepest part of this organ
                }
            }
            return null;
        }

        private void SetHover(ISelectable h)
        {
            if (ReferenceEquals(h, hovered)) return;
            if (hovered != null && !ReferenceEquals(hovered, inspect != null ? inspect.SelectedPart : null))
                hovered.SetHighlighted(false);
            hovered = h;
            hovered?.SetHighlighted(true);
        }

        private sealed class HitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new HitDistanceComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
