using UnityEngine;

namespace AnatomyAtlas
{
    /// <summary>
    /// "Atlas" look: dark studio background, soft sky/ground fill light and a subtle rim light
    /// on anatomy materials (read by the AnatomyAtlas/SectionLit shader as global values).
    /// </summary>
    [ExecuteAlways]
    public class AtlasLook : MonoBehaviour
    {
        [SerializeField] private Color background = new Color(0.075f, 0.085f, 0.105f);
        [SerializeField] private Color skyFill = new Color(0.42f, 0.45f, 0.52f);
        [SerializeField] private Color groundFill = new Color(0.16f, 0.14f, 0.13f);
        [SerializeField] private Color rim = new Color(0.35f, 0.45f, 0.6f);

        private static readonly int SkyId = Shader.PropertyToID("_AtlasSkyColor");
        private static readonly int GroundId = Shader.PropertyToID("_AtlasGroundColor");
        private static readonly int RimId = Shader.PropertyToID("_AtlasRimColor");

        private void OnEnable() => Apply();
        private void OnValidate() => Apply();

        private void Apply()
        {
            // alpha = 1 tells the shader that these values are set
            Shader.SetGlobalColor(SkyId, new Color(skyFill.r, skyFill.g, skyFill.b, 1f));
            Shader.SetGlobalColor(GroundId, new Color(groundFill.r, groundFill.g, groundFill.b, 1f));
            Shader.SetGlobalColor(RimId, rim);

            var cam = Camera.main;
            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = background;
            }
        }
    }
}
