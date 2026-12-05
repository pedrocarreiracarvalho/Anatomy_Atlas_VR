using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Mouse interaction for desktop.
    /// Browsing: hover highlights a whole organ, click opens it in InspectMode.
    /// Inspecting: hover highlights a part of that organ, click (without dragging) selects it.
    /// Also draws the HUD with controls and the info panel.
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

        private GUIStyle hintStyle, tooltipStyle, titleStyle, subtitleStyle, bodyStyle;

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

            bool overPanel = SystemToggles.IsOverPanel(screenPoint);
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
                pressedWhileInspecting = true;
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

        private void OnGUI()
        {
            EnsureStyles();
            bool inspecting = inspect != null && inspect.IsInspecting;

            string hint;
            if (!inspecting)
            {
                hint = "WASD: move   •   Q/E: down/up   •   Shift: faster   •   Hold right mouse: look   •   Click a structure: inspect";
            }
            else
            {
                string cut = inspect.SectionActive ? "on" : "off";
                hint = $"Drag: rotate   •   Scroll: zoom   •   Click: select part   •   C: cross-section ({cut})   •   " +
                       "Shift+scroll / ↑↓: move cut   •   H: hide part   •   R: show all   •   Esc: back";
                if (inspect.HiddenPartCount > 0) hint += $"   ({inspect.HiddenPartCount} hidden)";
            }
            GUI.Label(new Rect(14, 10, Screen.width - 28, 50), hint, hintStyle);

            // Tooltip next to the cursor
            if (hovered != null && Mouse.current != null)
            {
                Vector2 m = Cursor.lockState == CursorLockMode.Locked
                    ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                    : Mouse.current.position.ReadValue();
                var content = new GUIContent(hovered.DisplayName);
                Vector2 size = tooltipStyle.CalcSize(content);
                GUI.Label(new Rect(m.x + 18, Screen.height - m.y + 6, size.x, size.y), content, tooltipStyle);
            }

            // Info panel while inspecting: the selected part, or the organ itself
            if (inspecting)
            {
                var s = inspect.SelectedPart ?? inspect.Current;
                float w = Mathf.Min(640, Screen.width - 40);
                float inner = w - 28;

                string subtitle = "";
                if (!string.IsNullOrEmpty(s.PartOf)) subtitle = "Part of: " + s.PartOf;
                if (!string.IsNullOrEmpty(s.BodySystem))
                    subtitle += (subtitle.Length > 0 ? "   •   " : "") + s.BodySystem + " system";

                // Size the panel to its text (definitions vary a lot in length)
                float h = titleStyle.CalcHeight(new GUIContent(s.DisplayName), inner)
                          + (subtitle.Length > 0 ? subtitleStyle.CalcHeight(new GUIContent(subtitle), inner) : 0f)
                          + bodyStyle.CalcHeight(new GUIContent(s.Description), inner) + 34f;
                h = Mathf.Min(h, Screen.height * 0.55f);

                var rect = new Rect(20, Screen.height - h - 20, w, h);
                GUI.Box(rect, GUIContent.none);
                GUILayout.BeginArea(new Rect(rect.x + 14, rect.y + 10, inner, rect.height - 20));
                GUILayout.Label(s.DisplayName, titleStyle);
                if (subtitle.Length > 0) GUILayout.Label(subtitle, subtitleStyle);
                GUILayout.Label(s.Description, bodyStyle);
                GUILayout.EndArea();
            }
        }

        private void EnsureStyles()
        {
            if (hintStyle != null) return;
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            tooltipStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 4, 4) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, wordWrap = true };
            subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Italic };
            subtitleStyle.normal.textColor = new Color(1f, 0.85f, 0.45f);
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        }

        private sealed class HitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new HitDistanceComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
