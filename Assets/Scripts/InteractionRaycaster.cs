using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Mouse interaction for desktop.
    /// Works with a mouse and with touch (Pointer). Browsing: hover highlights a structure, click/tap opens it
    /// in InspectMode. Inspecting: click/tap (without dragging) selects a part of the organ.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class InteractionRaycaster : MonoBehaviour
    {
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private LayerMask layers = ~0;
        [SerializeField] private InspectMode inspect;

        private Camera cam;
        private ISelectable hovered;
        private Vector2 pressPos;
        private Vector2 lastPos;
        private bool pressValid;
        private bool multiTouch;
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
            var pointer = Pointer.current;
            if (pointer == null || inspect == null) return;

            bool inspecting = inspect.IsInspecting;
            bool interactive = !inspecting || !inspect.IsReturning;
            bool touch = pointer is Touchscreen;
            Vector2 screenPoint = pointer.position.ReadValue();
            bool overUI = AtlasUI.IsPointerOverUI(screenPoint);

            // Hover highlight + tooltip only with a mouse (a finger has no hover)
            if (!touch) SetHover(interactive && !overUI ? Pick(screenPoint, inspecting) : null);
            else if (!pointer.press.isPressed) SetHover(null);

            // Click/tap = press and release without dragging (dragging orbits or rotates)
            if (pointer.press.wasPressedThisFrame)
            {
                pressPos = screenPoint;
                pressValid = !overUI && !(Mouse.current != null && Mouse.current.rightButton.isPressed);
                multiTouch = false;
            }
            if (pointer.press.isPressed)
            {
                if (PointerInput.TouchCount > 1) multiTouch = true;
                lastPos = screenPoint;
            }
            if (!pointer.press.wasReleasedThisFrame || !pressValid) return;
            pressValid = false;

            Vector2 releasePos = touch ? lastPos : screenPoint;
            if (multiTouch || !interactive || (releasePos - pressPos).magnitude > PointerInput.DragThreshold) return;

            var target = Pick(releasePos, inspecting);
            SetHover(null);
            if (!inspecting)
            {
                if (target != null) inspect.Begin(target);
            }
            else
            {
                // Clicking the selected part again, or empty space, clears the selection
                inspect.SelectPart(ReferenceEquals(target, inspect.SelectedPart) ? null : target);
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
