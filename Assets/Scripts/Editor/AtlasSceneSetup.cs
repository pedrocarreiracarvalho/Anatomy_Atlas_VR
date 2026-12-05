using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AnatomyAtlas.EditorTools
{
    /// <summary>
    /// Menu "Anatomy Atlas > Criar cena de demonstração": builds a ready-to-play scene with
    /// the first-person player and placeholder organs, so nothing has to be wired by hand.
    /// Placeholder primitives are meant to be replaced later by real anatomical models
    /// (e.g. Z-Anatomy / BodyParts3D) — just add SelectableStructure + a Collider to them.
    /// </summary>
    public static class AtlasSceneSetup
    {
        private const string ScenePath = "Assets/Scenes/AtlasDemo.unity";
        private const string MatFolder = "Assets/Materials";

        [MenuItem("Anatomy Atlas/Criar cena de demonstração")]
        public static void CreateDemoScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

            // Floor
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "Chao";
            floor.transform.localScale = new Vector3(2f, 1f, 2f);
            floor.GetComponent<Renderer>().sharedMaterial = GetMat("Mat_Chao", new Color(0.32f, 0.34f, 0.37f));

            // Pedestal under the "body"
            var pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "Pedestal";
            pedestal.transform.position = new Vector3(0f, 0.45f, 0.4f);
            pedestal.transform.localScale = new Vector3(0.45f, 0.45f, 0.45f);
            pedestal.GetComponent<Renderer>().sharedMaterial = GetMat("Mat_Pedestal", new Color(0.85f, 0.85f, 0.88f));

            // Player + camera
            var player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 1.42f, -0.45f);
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

            // Placeholder organs, roughly in anatomical position, facing the player.
            // The patient's right side appears on the viewer's left (-x).
            var body = new GameObject("Corpo (placeholders)");
            body.transform.position = new Vector3(0f, 0f, 0.4f);

            AddOrgan(body.transform, "Cerebro", PrimitiveType.Sphere,
                new Vector3(0f, 1.72f, 0f), new Vector3(0.16f, 0.13f, 0.18f), Vector3.zero,
                new Color(0.93f, 0.74f, 0.74f), "Cérebro", "Nervoso",
                "Principal órgão do sistema nervoso central. O córtex motor, no giro pré-central, planeia e executa os movimentos voluntários.");

            AddOrgan(body.transform, "Pulmao_Direito", PrimitiveType.Capsule,
                new Vector3(-0.09f, 1.38f, 0f), new Vector3(0.11f, 0.13f, 0.11f), Vector3.zero,
                new Color(0.95f, 0.6f, 0.65f), "Pulmão direito", "Respiratório",
                "Dividido em três lobos (superior, médio e inferior). É ligeiramente maior do que o esquerdo.");

            AddOrgan(body.transform, "Pulmao_Esquerdo", PrimitiveType.Capsule,
                new Vector3(0.09f, 1.38f, 0f), new Vector3(0.1f, 0.13f, 0.1f), Vector3.zero,
                new Color(0.95f, 0.6f, 0.65f), "Pulmão esquerdo", "Respiratório",
                "Tem dois lobos e uma reentrância (incisura cardíaca) que acomoda o coração.");

            AddOrgan(body.transform, "Coracao", PrimitiveType.Sphere,
                new Vector3(0.03f, 1.33f, -0.05f), new Vector3(0.1f, 0.12f, 0.09f), new Vector3(0f, 0f, -20f),
                new Color(0.75f, 0.1f, 0.12f), "Coração", "Cardiovascular",
                "Bomba muscular com quatro cavidades. O lado direito envia sangue para os pulmões; o esquerdo, para o resto do corpo.");

            AddOrgan(body.transform, "Figado", PrimitiveType.Cube,
                new Vector3(-0.05f, 1.18f, -0.01f), new Vector3(0.2f, 0.08f, 0.12f), new Vector3(0f, 0f, 10f),
                new Color(0.45f, 0.18f, 0.12f), "Fígado", "Digestivo",
                "A maior glândula do corpo. Produz bílis, armazena glicogénio e metaboliza fármacos e toxinas.");

            AddOrgan(body.transform, "Estomago", PrimitiveType.Capsule,
                new Vector3(0.08f, 1.15f, -0.02f), new Vector3(0.07f, 0.07f, 0.07f), new Vector3(0f, 0f, 70f),
                new Color(0.9f, 0.6f, 0.45f), "Estômago", "Digestivo",
                "Armazena e mistura os alimentos com o suco gástrico, iniciando a digestão das proteínas.");

            AddOrgan(body.transform, "Rim_Direito", PrimitiveType.Sphere,
                new Vector3(-0.065f, 1.06f, 0.06f), new Vector3(0.05f, 0.09f, 0.04f), new Vector3(0f, 0f, -10f),
                new Color(0.55f, 0.15f, 0.15f), "Rim direito", "Urinário",
                "Filtra o sangue e produz urina. Fica um pouco mais baixo do que o esquerdo por causa do fígado.");

            AddOrgan(body.transform, "Rim_Esquerdo", PrimitiveType.Sphere,
                new Vector3(0.065f, 1.08f, 0.06f), new Vector3(0.05f, 0.09f, 0.04f), new Vector3(0f, 0f, 10f),
                new Color(0.55f, 0.15f, 0.15f), "Rim esquerdo", "Urinário",
                "Cada rim tem cerca de um milhão de nefrónios, as unidades funcionais de filtração.");

            // Save and add to build settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes.ToList();
            if (!scenes.Any(s => s.path == ScenePath))
            {
                scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
                EditorBuildSettings.scenes = scenes.ToArray();
            }
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = player;
            Debug.Log("[Anatomy Atlas] Cena criada em " + ScenePath + ". Carrega em Play para explorar.");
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

        private static Material GetMat(string name, Color color)
        {
            if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets", "Materials");
            string path = MatFolder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
