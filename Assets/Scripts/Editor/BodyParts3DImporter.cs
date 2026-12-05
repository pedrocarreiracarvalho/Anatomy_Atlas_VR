using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace AnatomyAtlas.EditorTools
{
    /// <summary>
    /// Imports the whole BodyParts3D model (CC BY 4.0, Database Center for Life Science) and builds
    /// the scene "AtlasAnatomia", organised as  Body / System / Structure (/ Part).
    ///
    /// Inputs:
    ///  - AnatomySource/BodyParts3D/partof_BP3D_4.0_obj_99/*.obj   (raw meshes, outside Assets)
    ///  - Assets/Anatomy/Data/structures.json   (system, organ and tissue of every file; tools/build_structures.py)
    ///  - Assets/Anatomy/Data/definitions.json  (UBERON definitions; tools/build_definitions.py)
    /// Geometry is converted from millimetres/Z-up to metres/Y-up.
    /// </summary>
    public static class BodyParts3DImporter
    {
        private const string SourceRel = "AnatomySource/BodyParts3D";
        // The is-a set contains every part-of file (same ids, same geometry) plus ~1000 more structures
        private static readonly string[] ObjFolders = { "isa_BP3D_4.0_obj_99", "partof_BP3D_4.0_obj_99" };
        private const string MeshFolder = "Assets/Anatomy/Meshes";
        private const string ScenePath = "Assets/Scenes/AtlasAnatomia.unity";
        private const string SectionShader = "AnatomyAtlas/SectionLit";
        private const string StructuresPath = "Assets/Anatomy/Data/structures.json";
        private const string DefinitionsPath = "Assets/Anatomy/Data/definitions.json";

        // Systems that start switched off (the skin hides everything else)
        private static readonly HashSet<string> HiddenByDefault = new HashSet<string> { "Skin", "Muscular", "Other" };

        // ---------- JSON data ----------

        [Serializable] private class StructureEntry { public string file, name, system, organ, tissue; }
        [Serializable] private class StructureFile { public string source; public string[] systems; public StructureEntry[] structures; }
        [Serializable] private class DefinitionEntry { public string name, uberon, label, definition, match; }
        [Serializable] private class DefinitionFile { public string source, version, license; public DefinitionEntry[] entries; }

        private static T LoadJson<T>(string assetPath) where T : class
        {
            string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            return File.Exists(full) ? JsonUtility.FromJson<T>(File.ReadAllText(full)) : null;
        }

        // ---------- organ texts and colours ----------

        private static readonly Dictionary<string, (string system, string text, Color color)> OrganInfo =
            new Dictionary<string, (string, string, Color)>
            {
                { "Heart",      ("Cardiovascular", OrganTexts.Heart,     new Color(0.66f, 0.20f, 0.18f)) },
                { "Brain",      ("Nervous",        OrganTexts.Brain,     new Color(0.90f, 0.74f, 0.70f)) },
                { "Right lung", ("Respiratory",    OrganTexts.RightLung, new Color(0.86f, 0.56f, 0.56f)) },
                { "Left lung",  ("Respiratory",    OrganTexts.LeftLung,  new Color(0.86f, 0.56f, 0.56f)) },
                { "Liver",      ("Digestive",      OrganTexts.Liver,     new Color(0.45f, 0.17f, 0.12f)) },
                { "Pancreas",   ("Digestive",      OrganTexts.Pancreas,  new Color(0.93f, 0.78f, 0.55f)) },
            };

        // Colour for tissue "Organ" (soft tissue without a more specific type), per system
        private static readonly Dictionary<string, Color> SystemOrganColors = new Dictionary<string, Color>
        {
            { "Digestive",              new Color(0.88f, 0.62f, 0.55f) },
            { "Urinary & reproductive", new Color(0.62f, 0.25f, 0.22f) },
            { "Endocrine & lymphoid",   new Color(0.85f, 0.70f, 0.35f) },
            { "Respiratory",            new Color(0.86f, 0.56f, 0.56f) },
            { "Cardiovascular",         new Color(0.66f, 0.20f, 0.18f) },
            { "Nervous",                new Color(0.95f, 0.85f, 0.45f) },
        };

        private static readonly Dictionary<string, Color> TissueColors = new Dictionary<string, Color>
        {
            { "Bone",        new Color(0.93f, 0.90f, 0.82f) },
            { "Connective",  new Color(0.70f, 0.80f, 0.86f) },
            { "Muscle",      new Color(0.72f, 0.22f, 0.20f) },
            { "Blood",       new Color(0.45f, 0.04f, 0.06f) },
            { "Valve",       new Color(0.95f, 0.91f, 0.82f) },
            { "Airway",      new Color(0.93f, 0.86f, 0.74f) },
            { "Bile",        new Color(0.36f, 0.62f, 0.32f) },
            { "Artery",      new Color(0.80f, 0.12f, 0.12f) },
            { "Vein",        new Color(0.20f, 0.32f, 0.75f) },
            { "WhiteMatter", new Color(0.96f, 0.94f, 0.88f) },
            { "CSF",         new Color(0.55f, 0.78f, 0.95f) },
            { "Cortex",      new Color(0.90f, 0.74f, 0.70f) },
            { "Nervous",     new Color(0.92f, 0.80f, 0.70f) },
            { "Nerve",       new Color(0.96f, 0.84f, 0.36f) },
            { "Sense",       new Color(0.85f, 0.85f, 0.92f) },
            { "Skin",        new Color(0.90f, 0.72f, 0.60f) },
        };

        private static readonly Dictionary<string, string> TissueLabels = new Dictionary<string, string>
        {
            { "Bone", "Bone" }, { "Connective", "Connective tissue" }, { "Muscle", "Muscle" },
            { "Blood", "Blood-filled chamber" }, { "Valve", "Heart valve structure" },
            { "Airway", "Airway (bronchial tree)" }, { "Bile", "Bile duct" }, { "Artery", "Artery" },
            { "Vein", "Vein" }, { "WhiteMatter", "White matter" },
            { "CSF", "Ventricular system (cerebrospinal fluid)" }, { "Cortex", "Cerebral cortex" }, { "Nerve", "Nerve" },
        };

        private static Material MaterialFor(StructureEntry s, Dictionary<string, Material> cache)
        {
            string tissue = s.tissue;
            // Lung convention: pulmonary arteries carry deoxygenated blood (blue), pulmonary veins oxygenated (red)
            bool lung = s.organ == "Right lung" || s.organ == "Left lung";
            if (lung && tissue == "Artery") tissue = "Vein";
            else if (lung && tissue == "Vein") tissue = "Artery";

            string key;
            Color color;
            if (TissueColors.TryGetValue(tissue, out var tc)) { key = "Mat_Tissue_" + tissue; color = tc; }
            else if (!string.IsNullOrEmpty(s.organ) && OrganInfo.TryGetValue(s.organ, out var oi)) { key = "Mat_Organ_" + Safe(s.organ); color = oi.color; }
            else { key = "Mat_System_" + Safe(s.system); color = SystemOrganColors.TryGetValue(s.system, out var sc) ? sc : new Color(0.8f, 0.7f, 0.65f); }

            if (!cache.TryGetValue(key, out var mat))
            {
                mat = AtlasSceneSetup.GetMat(key, color, SectionShader);
                cache[key] = mat;
            }
            return mat;
        }

        /// <summary>
        /// Info-panel text. Definitions of a more general structure ("category"/"parent" matches)
        /// are introduced as "About the X", so they never pose as the structure's own definition.
        /// </summary>
        private static string Describe(string name, string tissue, string organ, Dictionary<string, DefinitionEntry> defs)
        {
            var sb = new StringBuilder();
            if (TissueLabels.TryGetValue(tissue, out var label)) sb.Append(label).Append('.');
            if (!string.IsNullOrEmpty(organ))
                sb.Append(sb.Length > 0 ? " " : "").Append("Part of the ").Append(organ.ToLowerInvariant()).Append('.');

            if (defs.TryGetValue(name, out var d) && !string.IsNullOrEmpty(d.definition))
            {
                if (sb.Length > 0) sb.Append("\n\n");
                if (d.match == "category" || d.match == "parent") sb.Append("About the ").Append(d.label).Append(": ");
                sb.Append(d.definition);
                sb.Append("\n\nSource: UBERON (").Append(d.uberon).Append(')');
            }
            return sb.ToString();
        }

        // ---------- menu ----------

        [MenuItem("Anatomy Atlas/Import BodyParts3D (whole body)")]
        public static void ImportWholeBody()
        {
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, "..", SourceRel));
            string ObjFolder = ObjFolders.FirstOrDefault(f => Directory.Exists(Path.Combine(root, f)));
            if (ObjFolder == null)
            {
                EditorUtility.DisplayDialog("Anatomy Atlas",
                    "BodyParts3D meshes not found in:\n" + root + "\n\nExtract isa_BP3D_4.0_obj_99.zip there.", "OK");
                return;
            }
            Debug.Log("[Anatomy Atlas] Reading meshes from " + ObjFolder);
            var structures = LoadJson<StructureFile>(StructuresPath);
            if (structures?.structures == null)
            {
                EditorUtility.DisplayDialog("Anatomy Atlas", StructuresPath + " not found.", "OK");
                return;
            }
            if (Shader.Find(SectionShader) == null)
                Debug.LogWarning("[Anatomy Atlas] Shader " + SectionShader + " not found, using URP/Lit (no cross-section).");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            var defs = new Dictionary<string, DefinitionEntry>(StringComparer.OrdinalIgnoreCase);
            var defFile = LoadJson<DefinitionFile>(DefinitionsPath);
            if (defFile?.entries != null)
                foreach (var e in defFile.entries) if (!string.IsNullOrEmpty(e.name)) defs[e.name] = e;

            var entries = structures.structures.Where(s => !string.IsNullOrEmpty(s.name)).ToList();
            var systems = (structures.systems ?? new string[0]).Where(n => entries.Any(e => e.system == n)).ToList();

            // Materials first (outside the batched asset editing)
            var matCache = new Dictionary<string, Material>();
            foreach (var s in entries) MaterialFor(s, matCache);
            AssetDatabase.SaveAssets();

            // Fresh mesh folders
            if (AssetDatabase.IsValidFolder(MeshFolder)) AssetDatabase.DeleteAsset(MeshFolder);
            EnsureFolder(MeshFolder);
            foreach (var sys in systems) AssetDatabase.CreateFolder(MeshFolder, Safe(sys));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            AtlasSceneSetup.CreateEnvironment(includePedestal: false);
            var player = AtlasSceneSetup.CreatePlayer(new Vector3(0f, 1.1f, -1.9f));

            // BodyParts3D is life-size with the feet near y = 0
            var body = new GameObject("Body (BodyParts3D)");
            var toggles = body.AddComponent<SystemToggles>();

            // Group files: same system + organ + name -> one mesh
            var groups = new Dictionary<string, List<StructureEntry>>();
            var order = new List<string>();
            foreach (var s in entries)
            {
                string key = s.system + "|" + s.organ + "|" + s.name;
                if (!groups.TryGetValue(key, out var list)) { groups[key] = list = new List<StructureEntry>(); order.Add(key); }
                list.Add(s);
            }

            var systemRoots = new Dictionary<string, Transform>();
            foreach (var sys in systems)
            {
                var go = new GameObject(sys);
                go.transform.SetParent(body.transform, false);
                systemRoots[sys] = go.transform;
            }

            // Load all meshes first (positions in body space)
            var loaded = new List<(StructureEntry info, MeshData data)>();
            int done = 0;
            try
            {
                foreach (var key in order)
                {
                    var files = groups[key];
                    var data = new MeshData();
                    foreach (var f in files)
                    {
                        if (++done % 20 == 0 &&
                            EditorUtility.DisplayCancelableProgressBar("Anatomy Atlas", "Reading " + f.name, (float)done / entries.Count))
                            throw new OperationCanceledException();
                        string objPath = Path.Combine(root, ObjFolder, f.file + ".obj");
                        if (File.Exists(objPath)) AppendObj(objPath, data);
                        else Debug.LogWarning("[Anatomy Atlas] Missing file: " + objPath);
                    }
                    if (data.Verts.Count > 0) loaded.Add((files[0], data));
                }
            }
            catch (OperationCanceledException)
            {
                EditorUtility.ClearProgressBar();
                Debug.Log("[Anatomy Atlas] Import cancelled.");
                return;
            }

            // The soles of the feet are ~7 cm below z = 0 in BodyParts3D: lift the body so it stands on the floor
            float minY = float.MaxValue;
            foreach (var (_, data) in loaded) minY = Mathf.Min(minY, data.ComputeBounds().min.y);
            body.transform.position = new Vector3(0f, -minY + 0.002f, 0f);

            // Organ pivots = centre of all their parts
            var organBounds = new Dictionary<string, Bounds>();
            foreach (var (info, data) in loaded)
            {
                if (string.IsNullOrEmpty(info.organ)) continue;
                var b = data.ComputeBounds();
                if (organBounds.TryGetValue(info.organ, out var ob)) { ob.Encapsulate(b); organBounds[info.organ] = ob; }
                else organBounds[info.organ] = b;
            }
            var organObjects = new Dictionary<string, Transform>();
            foreach (var kv in organBounds)
            {
                (string system, string text, Color color) oi = ("Other", "", Color.white);
                if (OrganInfo.TryGetValue(kv.Key, out var o)) oi = o;
                string sys = systemRoots.ContainsKey(oi.system) ? oi.system : loaded.First(l => l.info.organ == kv.Key).info.system;
                var go = new GameObject(kv.Key);
                go.transform.SetParent(systemRoots[sys], false);
                go.transform.localPosition = kv.Value.center;
                var sel = go.AddComponent<SelectableStructure>();
                sel.Configure(kv.Key, sys, oi.text);
                EditorUtility.SetDirty(sel);
                organObjects[kv.Key] = go.transform;
            }

            // Create mesh assets and objects
            int count = 0;
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var (info, data) in loaded)
                {
                    if (++count % 25 == 0)
                        EditorUtility.DisplayProgressBar("Anatomy Atlas", "Creating " + info.name, (float)count / loaded.Count);

                    var mesh = data.ToMesh(out Vector3 centre);
                    mesh.name = info.name;
                    AssetDatabase.CreateAsset(mesh, $"{MeshFolder}/{Safe(info.system)}/{count:D4}_{Safe(info.name)}.asset");

                    bool isPart = !string.IsNullOrEmpty(info.organ) && organObjects.ContainsKey(info.organ);
                    Transform parent = isPart ? organObjects[info.organ] : systemRoots[info.system];
                    Vector3 parentPos = isPart ? organBounds[info.organ].center : Vector3.zero;

                    var go = new GameObject(info.name);
                    go.transform.SetParent(parent, false);
                    go.transform.localPosition = centre - parentPos;
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    go.AddComponent<MeshRenderer>().sharedMaterial = MaterialFor(info, matCache);
                    go.AddComponent<MeshCollider>().sharedMesh = mesh;

                    var sel = go.AddComponent<SelectableStructure>();
                    sel.Configure(Capitalise(info.name), info.system, Describe(info.name, info.tissue, isPart ? info.organ : null, defs),
                        isPart ? info.organ : "");
                    EditorUtility.SetDirty(sel);
                }
            }
            finally
            {
                AssetDatabase.StopAssetEditing();
                EditorUtility.ClearProgressBar();
            }

            foreach (var sys in systems)
                toggles.Register(sys, systemRoots[sys].gameObject, !HiddenByDefault.Contains(sys));
            EditorUtility.SetDirty(toggles);
            AtlasSceneSetup.CreateAtlasUI(player, toggles, body.transform);

            AtlasSceneSetup.SaveSceneAndAddToBuild(scene, ScenePath);
            Selection.activeGameObject = player;
            Debug.Log($"[Anatomy Atlas] Imported {loaded.Count} structures in {systems.Count} systems. Scene: {ScenePath}");
        }

        // ---------- mesh reading ----------

        private sealed class MeshData
        {
            public readonly List<Vector3> Verts = new List<Vector3>();
            public readonly List<Vector3> Norms = new List<Vector3>();
            public readonly List<int> Tris = new List<int>();
            public bool MissingNormals;

            public Bounds ComputeBounds()
            {
                var b = new Bounds(Verts.Count > 0 ? Verts[0] : Vector3.zero, Vector3.zero);
                foreach (var v in Verts) b.Encapsulate(v);
                return b;
            }

            public Mesh ToMesh(out Vector3 centre)
            {
                centre = ComputeBounds().center;
                var local = new List<Vector3>(Verts.Count);
                foreach (var v in Verts) local.Add(v - centre);

                FixWinding(local, Norms, Tris);

                var mesh = new Mesh { indexFormat = local.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(local);
                mesh.SetNormals(Norms);
                mesh.SetTriangles(Tris, 0);
                if (MissingNormals) mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        private static void AppendObj(string path, MeshData data)
        {
            var pos = new List<Vector3>();
            var nrm = new List<Vector3>();
            var map = new Dictionary<(int, int), int>();
            var face = new List<int>(4);

            foreach (var raw in File.ReadLines(path))
            {
                if (raw.Length < 2 || raw[0] == '#') continue;
                var p = raw.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
                if (p.Length == 0) continue;

                if (p[0] == "v" && p.Length >= 4)
                    pos.Add(ToUnity(F(p[1]), F(p[2]), F(p[3])) * 0.001f); // mm -> m
                else if (p[0] == "vn" && p.Length >= 4)
                    nrm.Add(ToUnity(F(p[1]), F(p[2]), F(p[3])).normalized);
                else if (p[0] == "f" && p.Length >= 4)
                {
                    face.Clear();
                    for (int k = 1; k < p.Length; k++)
                    {
                        var s = p[k].Split('/');
                        int vi = Idx(s[0], pos.Count);
                        int ni = (s.Length >= 3 && s[2].Length > 0) ? Idx(s[2], nrm.Count) : -1;
                        var key = (vi, ni);
                        if (!map.TryGetValue(key, out int index))
                        {
                            index = data.Verts.Count;
                            data.Verts.Add(pos[vi]);
                            if (ni >= 0) data.Norms.Add(nrm[ni]);
                            else { data.Norms.Add(Vector3.zero); data.MissingNormals = true; }
                            map[key] = index;
                        }
                        face.Add(index);
                    }
                    for (int t = 1; t < face.Count - 1; t++)
                    {
                        data.Tris.Add(face[0]); data.Tris.Add(face[t]); data.Tris.Add(face[t + 1]);
                    }
                }
            }
        }

        /// <summary>
        /// BodyParts3D: +X = patient's left, -Y = anterior, +Z = up (millimetres).
        /// Unity: +Y up. Mapping (x, y, z) -> (x, z, y) makes the body face -Z (towards the player)
        /// with the patient's right on the viewer's left. Swapping two axes also converts
        /// right-handed to left-handed coordinates without mirroring the anatomy.
        /// </summary>
        private static Vector3 ToUnity(float x, float y, float z) => new Vector3(x, z, y);

        /// <summary>Makes triangle winding agree with the supplied normals (Unity front faces).</summary>
        private static void FixWinding(List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            int agree = 0, disagree = 0;
            for (int t = 0; t < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                Vector3 faceN = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                float d = Vector3.Dot(faceN, norms[a] + norms[b] + norms[c]);
                if (d > 0f) agree++;
                else if (d < 0f) disagree++;
            }
            if (disagree <= agree) return;
            for (int t = 0; t < tris.Count; t += 3)
                (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
        }

        private static float F(string s) => float.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        private static int Idx(string s, int count)
        {
            int i = int.Parse(s, CultureInfo.InvariantCulture);
            return i > 0 ? i - 1 : count + i; // OBJ indices are 1-based; negative = relative
        }

        private static string Capitalise(string s) =>
            string.IsNullOrEmpty(s) ? s : char.ToUpperInvariant(s[0]) + s.Substring(1);

        private static string Safe(string s)
        {
            var sb = new StringBuilder();
            foreach (char ch in s) sb.Append(char.IsLetterOrDigit(ch) ? ch : '_');
            string r = sb.ToString();
            return r.Length > 60 ? r.Substring(0, 60) : r;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
                current = next;
            }
        }
    }
}
