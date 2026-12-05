using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// On-screen panel (top right) with one checkbox per body system.
    /// Each system is a child object of the body; unchecking it deactivates that object.
    /// The panel is hidden while an organ is being inspected.
    /// </summary>
    public class SystemToggles : MonoBehaviour
    {
        [Serializable]
        public class SystemEntry
        {
            public string name;
            public GameObject root;
            public bool visible = true;
        }

        [SerializeField] private List<SystemEntry> systems = new List<SystemEntry>();
        [SerializeField] private InspectMode inspect;

        private static Rect panelRect;
        private static bool panelShown;
        private GUIStyle titleStyle, toggleStyle;

        public InspectMode Inspect { get => inspect; set => inspect = value; }

        /// <summary>Used by the editor importer.</summary>
        public void Register(string systemName, GameObject root, bool visible)
        {
            systems.Add(new SystemEntry { name = systemName, root = root, visible = visible });
            root.SetActive(visible);
        }

        /// <summary>True if a screen point (Input System coordinates, origin bottom-left) is over the panel.</summary>
        public static bool IsOverPanel(Vector2 screenPoint)
        {
            if (!panelShown) return false;
            var guiPoint = new Vector2(screenPoint.x, Screen.height - screenPoint.y);
            return panelRect.Contains(guiPoint);
        }

        private void Start()
        {
            foreach (var s in systems)
                if (s.root != null) s.root.SetActive(s.visible);
        }

        private void OnGUI()
        {
            panelShown = inspect == null || !inspect.IsInspecting;
            if (!panelShown) return;
            EnsureStyles();

            const float width = 230f, row = 24f;
            float height = 70f + systems.Count * row;
            panelRect = new Rect(Screen.width - width - 14f, 72f, width, height);
            GUI.Box(panelRect, GUIContent.none);

            GUILayout.BeginArea(new Rect(panelRect.x + 10, panelRect.y + 8, width - 20, height - 16));
            GUILayout.Label("Body systems", titleStyle);
            foreach (var s in systems)
            {
                bool v = GUILayout.Toggle(s.visible, " " + s.name, toggleStyle, GUILayout.Height(row - 2));
                if (v != s.visible)
                {
                    s.visible = v;
                    if (s.root != null) s.root.SetActive(v);
                }
            }
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("All")) SetAll(true);
            if (GUILayout.Button("None")) SetAll(false);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void SetAll(bool visible)
        {
            foreach (var s in systems)
            {
                s.visible = visible;
                if (s.root != null) s.root.SetActive(visible);
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold };
            toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 14 };
        }
    }
}
