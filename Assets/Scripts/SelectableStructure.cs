using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// An anatomical structure (organ, bone, muscle...) that can be hovered and inspected.
    /// Needs a Collider on this object or a child so the raycast can hit it.
    /// </summary>
    public class SelectableStructure : MonoBehaviour, ISelectable
    {
        [SerializeField] private string displayName = "Structure";
        [SerializeField] private string bodySystem = "";
        [SerializeField, TextArea(2, 6)] private string description = "";
        [SerializeField] private string partOf = "";

        [Header("Highlight")]
        [SerializeField] private Color highlightColor = new Color(1f, 0.85f, 0.35f);
        [SerializeField, Range(0f, 1f)] private float highlightStrength = 0.45f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private Renderer[] renderers;
        private Color[] baseColors;
        private MaterialPropertyBlock mpb;

        public string DisplayName => displayName;
        public string BodySystem => bodySystem;
        public string Description => description;
        public string PartOf => partOf;
        public Transform Transform => transform;

        /// <summary>Used by the editor setup script to fill in the data.</summary>
        public void Configure(string newName, string newSystem, string newDescription, string newPartOf = "")
        {
            displayName = newName;
            bodySystem = newSystem;
            description = newDescription;
            partOf = newPartOf;
        }

        private void Awake() => Init();

        private void Init()
        {
            if (renderers != null) return;
            renderers = GetComponentsInChildren<Renderer>();
            baseColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                var m = renderers[i].sharedMaterial;
                if (m == null) baseColors[i] = Color.white;
                else if (m.HasProperty(BaseColorId)) baseColors[i] = m.GetColor(BaseColorId);
                else if (m.HasProperty(ColorId)) baseColors[i] = m.GetColor(ColorId);
                else baseColors[i] = Color.white;
            }
            mpb = new MaterialPropertyBlock();
        }

        public void SetHighlighted(bool on)
        {
            Init();
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (on)
                {
                    r.GetPropertyBlock(mpb);
                    Color c = Color.Lerp(baseColors[i], highlightColor, highlightStrength);
                    mpb.SetColor(BaseColorId, c);
                    mpb.SetColor(ColorId, c);
                    r.SetPropertyBlock(mpb);
                }
                else
                {
                    mpb.Clear();
                    r.SetPropertyBlock(mpb);
                }
            }
        }
    }
}
