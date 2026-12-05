using System;
using System.Collections.Generic;
using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// Holds the body systems (one child object of the body per system) and their visibility.
    /// The checkboxes themselves are drawn by AtlasUI.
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

        public IReadOnlyList<SystemEntry> Entries => systems;

        /// <summary>Used by the editor importer.</summary>
        public void Register(string systemName, GameObject root, bool visible)
        {
            systems.Add(new SystemEntry { name = systemName, root = root, visible = visible });
            root.SetActive(visible);
        }

        public bool IsVisible(string systemName)
        {
            var e = Find(systemName);
            return e != null && e.visible;
        }

        public void SetVisible(string systemName, bool visible)
        {
            var e = Find(systemName);
            if (e == null) return;
            e.visible = visible;
            if (e.root != null) e.root.SetActive(visible);
        }

        public void SetAll(bool visible)
        {
            foreach (var e in systems) SetVisible(e.name, visible);
        }

        private SystemEntry Find(string systemName) => systems.Find(e => e.name == systemName);

        private void Start()
        {
            foreach (var e in systems)
                if (e.root != null) e.root.SetActive(e.visible);
        }
    }
}
