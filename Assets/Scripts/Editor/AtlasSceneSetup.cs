using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace AnatomyAtlas.EditorTools
{
    /// <summary>
    /// Scene-building helpers shared by the demo scene and the BodyParts3D importer.
    /// Menu "Anatomy Atlas > Create placeholder demo scene" builds a scene with placeholder organs.
    /// </summary>
    public static class AtlasSceneSetup
    {
        private const string DemoScenePath = "Assets/Scenes/AtlasDemo.unity";
        private const string MatFolder = "Assets/Materials";

        [MenuItem("Anatomy Atlas/Create placeholder demo scene")]
        public static void CreateDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            CreateEnvironment(includePedestal: true);
            var player = CreatePlayer(new Vector3(0f, 1.42f, -0.45f));

            // Placeholder organs, roughly in anatomical position, facing the player.
            // The patient's right side appears on the viewer's left (-x).
            var body = new GameObject("Corpo (placeholders)");
            body.transform.position = new Vector3(0f, 0f, 0.4f);

            AddOrgan(body.transform, "Cerebro", PrimitiveType.Sphere,
                new Vector3(0f, 1.72f, 0f), new Vector3(0.16f, 0.13f, 0.18f), Vector3.zero,
                new Color(0.93f, 0.74f, 0.74f), "Brain", "Nervous", OrganTexts.Brain);
            AddOrgan(body.transform, "Pulmao_Direito", PrimitiveType.Capsule,
                new Vector3(-0.09f, 1.38f, 0f), new Vector3(0.11f, 0.13f, 0.11f), Vector3.zero,
                new Color(0.95f, 0.6f, 0.65f), "Right lung", "Respiratory", OrganTexts.RightLung);
            AddOrgan(body.transform, "Pulmao_Esquerdo", PrimitiveType.Capsule,
                new Vector3(0.09f, 1.38f, 0f), new Vector3(0.1f, 0.13f, 0.1f), Vector3.zero,
                new Color(0.95f, 0.6f, 0.65f), "Left lung", "Respiratory", OrganTexts.LeftLung);
            AddOrgan(body.transform, "Coracao", PrimitiveType.Sphere,
                new Vector3(0.03f, 1.33f, -0.05f), new Vector3(0.1f, 0.12f, 0.09f), new Vector3(0f, 0f, -20f),
                new Color(0.75f, 0.1f, 0.12f), "Heart", "Cardiovascular", OrganTexts.Heart);
            AddOrgan(body.transform, "Figado", PrimitiveType.Cube,
                new Vector3(-0.05f, 1.18f, -0.01f), new Vector3(0.2f, 0.08f, 0.12f), new Vector3(0f, 0f, 10f),
                new Color(0.45f, 0.18f, 0.12f), "Liver", "Digestive", OrganTexts.Liver);
            AddOrgan(body.transform, "Estomago", PrimitiveType.Capsule,
                new Vector3(0.08f, 1.15f, -0.02f), new Vector3(0.07f, 0.07f, 0.07f), new Vector3(0f, 0f, 70f),
                new Color(0.9f, 0.6f, 0.45f), "Stomach", "Digestive", OrganTexts.Stomach);
            AddOrgan(body.transform, "Rim_Direito", PrimitiveType.Sphere,
                new Vector3(-0.065f, 1.06f, 0.06f), new Vector3(0.05f, 0.09f, 0.04f), new Vector3(0f, 0f, -10f),
                new Color(0.55f, 0.15f, 0.15f), "Right kidney", "Urinary", OrganTexts.RightKidney);
            AddOrgan(body.transform, "Rim_Esquerdo", PrimitiveType.Sphere,
                new Vector3(0.065f, 1.08f, 0.06f), new Vector3(0.05f, 0.09f, 0.04f), new Vector3(0f, 0f, 10f),
                new Color(0.55f, 0.15f, 0.15f), "Left kidney", "Urinary", OrganTexts.LeftKidney);

            CreateAtlasUI(player, null, body.transform);
            SaveSceneAndAddToBuild(scene, DemoScenePath);
            Selection.activeGameObject = player;
            Debug.Log("[Anatomy Atlas] Scene created at " + DemoScenePath + ". Press Play to explore.");
        }

        // ---------- shared helpers ----------

        public static void CreateEnvironment(bool includePedestal)
        {
            // Dark "studio" floor disc without a collider (so it never blocks clicks)
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -0.005f, 0f);
            floor.transform.localScale = new Vector3(2.4f, 0.005f, 2.4f);
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.GetComponent<Renderer>().sharedMaterial = GetMat("Mat_Floor", new Color(0.12f, 0.13f, 0.155f));

            new GameObject("Atlas Look").AddComponent<AtlasLook>();

            var light = Object.FindFirstObjectByType<Light>();
            if (light != null)
            {
                light.transform.rotation = Quaternion.Euler(40f, -35f, 0f);
                light.intensity = 1.1f;
                light.color = new Color(1f, 0.97f, 0.92f);
            }

            if (includePedestal)
            {
                var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pedestal.name = "Pedestal";
                pedestal.transform.position = new Vector3(0f, 0.45f, 0.4f);
                pedestal.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
                pedestal.GetComponent<Renderer>().sharedMaterial = GetMat("Mat_Pedestal", new Color(0.85f, 0.85f, 0.88f));
            }
        }

        /// <summary>Adds the UI Toolkit atlas interface (sidebar, info card, toolbar) to the scene.</summary>
        public static void CreateAtlasUI(GameObject player, SystemToggles toggles, Transform body)
        {
            const string folder = "Assets/UI/Atlas";
            var uxml = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(folder + "/AtlasUI.uxml");
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(folder + "/AtlasTheme.tss");
            if (uxml == null) Debug.LogWarning("[Anatomy Atlas] " + folder + "/AtlasUI.uxml not found.");

            string psPath = folder + "/AtlasPanelSettings.asset";
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(psPath);
            if (ps == null)
            {
                ps = ScriptableObject.CreateInstance<PanelSettings>();
                ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
                ps.referenceResolution = new Vector2Int(1920, 1080);
                ps.match = 0.5f;
                AssetDatabase.CreateAsset(ps, psPath);
            }
            if (theme != null) ps.themeStyleSheet = theme;
            EditorUtility.SetDirty(ps);

            var go = new GameObject("Atlas UI");
            var doc = go.AddComponent<UIDocument>();
            doc.panelSettings = ps;
            doc.visualTreeAsset = uxml;
            var ui = go.AddComponent<AtlasUI>();
            ui.Configure(player.GetComponentInChildren<InspectMode>(), player.GetComponentInChildren<InteractionRaycaster>(), toggles, body);
            EditorUtility.SetDirty(ui);
        }

        public static GameObject CreatePlayer(Vector3 position)
        {
            var player = new GameObject("Player");
            player.transform.position = position;
            player.AddComponent<FirstPersonController>();

            var cam = Object.FindFirstObjectByType<Camera>();
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            cam.transform.SetParent(player.transform, false);
            cam.transform.localPosition = Vector3.zero;
            cam.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
            cam.nearClipPlane = 0.02f;
            cam.gameObject.AddComponent<InspectMode>();
            cam.gameObject.AddComponent<InteractionRaycaster>();
            return player;
        }

        public static void SaveSceneAndAddToBuild(UnityEngine.SceneManagement.Scene scene, string path)
        {
            EditorSceneManager.SaveScene(scene, path);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == path))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(path, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
        }

        public static Material GetMat(string name, Color color, string shaderName = "Universal Render Pipeline/Lit")
        {
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets", "Materials");
            string path = MatFolder + "/" + name + ".mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void AddOrgan(Transform parent, string objectName, PrimitiveType shape,
            Vector3 localPos, Vector3 scale, Vector3 euler, Color color,
            string displayName, string system, string description)
        {
            var go = GameObject.CreatePrimitive(shape);
            go.name = objectName;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = GetMat("Mat_" + objectName, color);

            var s = go.AddComponent<SelectableStructure>();
            s.Configure(displayName, system, description);
            EditorUtility.SetDirty(s);
        }
    }

    /// <summary>Short descriptions shared by both scenes.</summary>
    public static class OrganTexts
    {
        public const string Brain = "Main organ of the central nervous system. The primary motor cortex, in the precentral gyrus, plans and executes voluntary movement.";
        public const string RightLung = "Divided into three lobes (superior, middle and inferior). Slightly larger than the left lung.";
        public const string LeftLung = "Has two lobes and a cardiac notch that makes room for the heart.";
        public const string Heart = "Four-chambered muscular pump. The right side sends blood to the lungs; the left side pumps it to the rest of the body.";
        public const string Liver = "The largest gland in the body. Produces bile, stores glycogen and metabolises drugs and toxins.";
        public const string Stomach = "Stores food and mixes it with gastric juice, starting the digestion of proteins.";
        public const string RightKidney = "Filters the blood and produces urine. Sits slightly lower than the left kidney because of the liver.";
        public const string Pancreas = "Gland with two roles: it releases digestive enzymes into the duodenum and hormones such as insulin and glucagon into the blood.";
        public const string LeftKidney = "Each kidney contains around one million nephrons, the functional filtering units.";
    }
}
