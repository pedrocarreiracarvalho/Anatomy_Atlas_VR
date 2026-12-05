using UnityEngine;
using UnityEngine.InputSystem;

namespace AnatomyAtlas
{
    /// <summary>
    /// Mouse interaction for desktop: hover highlights a structure and shows its name,
    /// left click opens it in InspectMode. Also draws a simple HUD with the controls
    /// and an info panel for the structure being inspected.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class InteractionRaycaster : MonoBehaviour
    {
        [SerializeField] private float maxDistance = 30f;
        [SerializeField] private LayerMask layers = ~0;
        [SerializeField] private InspectMode inspect;

        private Camera cam;
        private ISelectable hovered;

        private GUIStyle hintStyle, tooltipStyle, titleStyle, subtitleStyle, bodyStyle;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            if (inspect == null) inspect = GetComponent<InspectMode>();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            bool busy = inspect != null && inspect.IsInspecting;
            ISelectable hit = null;

            if (!busy)
            {
                Vector2 screenPoint = Cursor.lockState == CursorLockMode.Locked
                    ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                    : mouse.position.ReadValue();

                Ray ray = cam.ScreenPointToRay(screenPoint);
                if (Physics.Raycast(ray, out RaycastHit info, maxDistance, layers, QueryTriggerInteraction.Ignore))
                    hit = info.collider.GetComponentInParent<ISelectable>();
            }

            if (!ReferenceEquals(hit, hovered))
            {
                hovered?.SetHighlighted(false);
                hovered = hit;
                hovered?.SetHighlighted(true);
            }

            if (!busy && hovered != null && inspect != null &&
                mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed)
            {
                var selected = hovered;
                hovered.SetHighlighted(false);
                hovered = null;
                inspect.Begin(selected);
            }
        }

        private void OnGUI()
        {
            EnsureStyles();
            bool inspecting = inspect != null && inspect.IsInspecting;

            string hint = inspecting
                ? "Arrastar (botão esq.): rodar   •   Roda do rato: zoom   •   Esc: voltar"
                : "WASD: mover   •   Q/E: descer/subir   •   Shift: rápido   •   Botão dir.: olhar   •   Clique: inspecionar";
            GUI.Label(new Rect(14, 10, Screen.width - 28, 30), hint, hintStyle);

            // Tooltip next to the cursor
            if (!inspecting && hovered != null && Mouse.current != null)
            {
                Vector2 m = Cursor.lockState == CursorLockMode.Locked
                    ? new Vector2(Screen.width * 0.5f, Screen.height * 0.5f)
                    : Mouse.current.position.ReadValue();
                GUI.Label(new Rect(m.x + 18, Screen.height - m.y + 6, 320, 30), hovered.DisplayName, tooltipStyle);
            }

            // Info panel while inspecting
            if (inspecting)
            {
                var s = inspect.Current;
                float w = Mathf.Min(560, Screen.width - 40);
                var rect = new Rect(20, Screen.height - 170, w, 150);
                GUI.Box(rect, GUIContent.none);
                GUILayout.BeginArea(new Rect(rect.x + 14, rect.y + 10, rect.width - 28, rect.height - 20));
                GUILayout.Label(s.DisplayName, titleStyle);
                if (!string.IsNullOrEmpty(s.BodySystem)) GUILayout.Label("Sistema " + s.BodySystem, subtitleStyle);
                GUILayout.Label(s.Description, bodyStyle);
                GUILayout.EndArea();
            }
        }

        private void EnsureStyles()
        {
            if (hintStyle != null) return;
            hintStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            tooltipStyle = new GUIStyle(GUI.skin.box) { fontSize = 16, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(8, 8, 4, 4) };
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            subtitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Italic };
            subtitleStyle.normal.textColor = new Color(1f, 0.85f, 0.45f);
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true };
        }
    }
}
