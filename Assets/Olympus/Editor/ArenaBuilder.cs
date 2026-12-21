using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Olympus.Editor
{
    /// <summary>Creates an editable, collision-ready floating temple on first import or by menu.</summary>
    public sealed class ArenaBuilder
    {
        const string Folder = "Assets/Olympus/Generated";
        const string Path = Folder + "/MountOlympus.unity";
        ArenaLayout layout;
        Material shade, sandstone, sky;
        Transform group;

        [InitializeOnLoadMethod]
        static void Schedule()
        {
            if (!Application.isBatchMode) EditorApplication.delayCall += FirstImport;
        }
        static void FirstImport()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            { EditorApplication.delayCall += FirstImport; return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode || AssetDatabase.LoadAssetAtPath<SceneAsset>(Path)) return;
            Scene current = SceneManager.GetActiveScene();
            if (current.isDirty || !string.IsNullOrEmpty(current.path)) return;
            Generate();
        }

        [MenuItem("Olympus/Open Mount Olympus")]
        static void Open()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Path)) EditorSceneManager.OpenScene(Path);
            else Generate();
        }

        [MenuItem("Olympus/Rebuild Mount Olympus")]
        static void Rebuild()
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Path) &&
                !EditorUtility.DisplayDialog("Rebuild arena", "Replace the generated scene? Hero assets are preserved.",
                    "Rebuild", "Cancel")) return;
            Generate();
        }

        /// <summary>Batch entry point for a clean project. Also installs the scene in build settings.</summary>
        public static void Generate()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Olympus", "Generated");
            PipelineSetup.Ensure(Folder);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            new ArenaBuilder().Build();
            if (!EditorSceneManager.SaveScene(scene, Path)) throw new System.IO.IOException(Path);
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.RemoveAll(s => s.path == Path);
            scenes.Insert(0, new EditorBuildSettingsScene(Path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log("Mount Olympus ready. Press Play, pick a hero and enter the temple.");
        }

        Material Surface(string name, string hex, bool lit = true, float metal = 0)
        {
            string path = Folder + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat) return mat;
            var shader = Shader.Find(name == "Sky" ? "Olympus/Elysian Sky" :
                "Universal Render Pipeline/" + (lit ? "Lit" : "Unlit"));
            if (!shader) throw new System.InvalidOperationException("Shader import incomplete. Rebuild Olympus after import.");
            mat = new Material(shader) { name = name };
            if (name != "Sky" && ColorUtility.TryParseHtmlString("#" + hex, out var color))
                mat.SetColor("_BaseColor", color);
            if (lit && name != "Sky")
            {
                mat.SetFloat("_Metallic", metal);
                mat.SetFloat("_Smoothness", .24f + metal * .45f);
            }
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }
        void Build()
        {
            layout = new GameObject("OLYMPUS  /  Match").AddComponent<ArenaLayout>();
            layout.catalog = AssetDatabase.LoadAssetAtPath<GameCatalog>("Assets/Olympus/Content/GameCatalog.asset");
            if (!layout.catalog) throw new System.InvalidOperationException("GameCatalog missing");
            layout.gameObject.AddComponent<OlympusGame>();
            layout.marble = Surface("Ivory", "F2E4C8");
            layout.gold = Surface("Electrum", "F2AC42", true, .35f);
            layout.night = Surface("Obsidian", "20354B");
            layout.azure = Surface("Lapis", "1678AE");
            layout.ember = Surface("Cinnabar", "BE4144");
            layout.glow = Surface("Sunlight", "FFE69B", false);
            layout.cyan = Surface("Aether", "50F4FF", false);
            layout.coral = Surface("Flame", "FF6156", false);
            layout.green = Surface("Vitality", "6AF5AD", false);
            shade = Surface("Basalt", "455269");
            sandstone = Surface("Limestone", "D4B991");
            sky = Surface("Sky", "FFFFFF");
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.74f, .81f, .93f);
            RenderSettings.ambientEquatorColor = new Color(.56f, .56f, .63f);
            RenderSettings.ambientGroundColor = new Color(.35f, .29f, .26f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.93f, .78f, .67f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 40; RenderSettings.fogEndDistance = 165;
            var light = new GameObject("Helios").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(46, -142, 0);
            light.color = new Color(1, .893f, .75f); light.intensity = 1.45f; light.shadows = LightShadows.Soft;
            RenderSettings.sun = light;
            layout.eyes = new GameObject("First person").AddComponent<Camera>();
            layout.eyes.tag = "MainCamera";
            layout.eyes.nearClipPlane = .025f; layout.eyes.farClipPlane = 215;
            layout.eyes.fieldOfView = 73;
            layout.eyes.transform.SetPositionAndRotation(new Vector3(11, 8, -22), Quaternion.Euler(17, -26, 0));
            layout.eyes.gameObject.AddComponent<AudioListener>();
            layout.spawns = new Transform[10];
            Group("Naos  /  Sacred point");
            layout.point = Mark("Temple A", Vector3.zero);
            Slab(Vector3.zero, 28, 28);
            float r = layout.catalog.captureRadius;
            for (int i = 0; i < 48; i++)
            {
                float angle = i * 7.5f;
                var rot = Quaternion.Euler(0, angle, 0);
                Box("Sacred boundary", rot * new Vector3(0, .035f, r), new Vector3(r * .121f, .04f, .16f),
                    i % 4 == 0 ? layout.glow : layout.gold, false).rotation = rot;
            }
            Disk("Seal", new Vector3(0, .012f, 0), 5.4f, .025f, layout.night);
            Disk("Inlay", new Vector3(0, .026f, 0), 4.9f, .025f, layout.gold);
            Disk("Inner seal", new Vector3(0, .04f, 0), 4.7f, .025f, layout.night);
            for (int i = 0; i < 4; i++)
                Box("Compass", new Vector3(0, .06f, 0), new Vector3(3.1f, .025f, .16f), layout.gold, false)
                    .rotation = Quaternion.Euler(0, 45 * i, 0);
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    Column(new Vector3(x * 8, 0, z * 4.6f), 8, true);
                    Cover(new Vector3(x * 6.4f, 0, z * 9.4f), 3.6f, 2.25f, 1.7f);
                    Cover(new Vector3(x * 11.8f, 0, z * 7.5f), 1.5f, 1.25f, 4);
                }
                Box("Architrave", new Vector3(8 * x, 8.3f, 0), new Vector3(2.2f, .6f, 12), layout.marble);
                Box("Gilt edge", new Vector3(8 * x, 8.67f, 0), new Vector3(2.35f, .17f, 12.2f), layout.gold, false);
                Wing(x);
                Base(x);
            }
            Group("The distant peaks");
            for (int i = 0; i < 15; i++)
            {
                float angle = i * 2.39996f;
                var offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * (70 + i % 4 * 13);
                offset.y = (i % 5 - 2) * 7;
                Island(offset, 8 + (i % 3) * 3);
            }
        }

        void Wing(int sign)
        {
            Group("Watchtower " + sign);
            float x = sign * 18;
            Slab(new Vector3(x, 3, 0), 7, 22);
            Ramp(new Vector3(sign * 9, 0, 0), new Vector3(sign * 15, 3, 0), 5);
            foreach (int z in new[] { -1, 1 })
            {
                Ramp(new Vector3(x, 0, 23 * z), new Vector3(x, 3, 11 * z), 6);
                Column(new Vector3(x + 2.5f * sign, 3, z * 4), 6, true);
                Cover(new Vector3(x - 2 * sign, 3, z * 5), 1, 1.2f, 3.8f);
            }
            Box("Tower crown", new Vector3(x, 9.35f, 0), new Vector3(7, .7f, 10), layout.marble);
            Box("Tower crest", new Vector3(x, 9.84f, 0), new Vector3(7.3f, .28f, 10.3f), layout.gold, false);
        }
        void Base(int sign)
        {
            bool blue = sign < 0;
            Group(blue ? "Azure  /  West court" : "Ember  /  East court");
            Material team = blue ? layout.azure : layout.ember;
            Slab(new Vector3(0, 0, sign * 30), 44, 16);
            Slab(new Vector3(0, 0, sign * 18), 16, 8);
            for (int i = 0; i < 5; i++)
            {
                var t = Mark("Spawn " + (i + 1), new Vector3((i - 2) * 1.8f, .09f, sign * 32));
                t.rotation = Quaternion.LookRotation(Vector3.back * sign);
                layout.spawns[i + (blue ? 0 : 5)] = t;
            }
            Box("Rear wall", new Vector3(0, 3, sign * 36), new Vector3(19, 6, 1.5f), layout.marble);
            foreach (int x in new[] { -1, 1 })
            {
                Box("Bridge border", new Vector3(x * 7.6f, .45f, sign * 18), new Vector3(.65f, .9f, 8), sandstone);
                Box("Guide", new Vector3(x * 4.4f, .03f, sign * 23), new Vector3(.12f, .025f, 18), team, false);
                Cover(new Vector3(x * 6.2f, 0, sign * 19.3f), 2.6f, 1.9f, 1.2f);
                Cover(new Vector3(x * 11.5f, 0, sign * 26), 4.4f, 2.6f, 1.9f);
                foreach (int z in new[] { 26, 34 }) Column(new Vector3(x * 7.5f, 0, sign * z), 7, true);
                Box("Standard", new Vector3(x * 5.7f, 5, sign * 25.9f), new Vector3(1.55f, 3.95f, .11f), team, false);
                Box("Sigil", new Vector3(x * 5.7f, 4.7f, sign * 25.8f), new Vector3(.7f, .7f, .09f), layout.gold, false)
                    .rotation = Quaternion.Euler(0, 0, 45);
            }
            Box("Portico", new Vector3(0, 7.28f, 30 * sign), new Vector3(19, .56f, 12), layout.marble);
            Box("Frieze", new Vector3(0, 7.77f, 30 * sign), new Vector3(19.5f, .42f, 12.5f), team, false);
            Box("Cornice", new Vector3(0, 8.12f, 30 * sign), new Vector3(20, .28f, 13), layout.gold, false);
        }
        void Island(Vector3 top, float size)
        {
            for (int j = 0; j < 5; j++)
            {
                float width = size * (1 - j * .16f);
                Box("Floating basalt", top - Vector3.up * (1.6f + 3 * j), new Vector3(width, 3.4f, width),
                    j == 0 ? sandstone : shade, false).rotation = Quaternion.Euler(0, 26 * j, 0);
            }
            foreach (int a in new[] { -1, 1 }) foreach (int b in new[] { -1, 1 })
                Column(top + new Vector3(a * size * .31f, 0, b * size * .31f), 8, false);
            Box("Sanctuary", top + Vector3.up * 8.35f, new Vector3(size, .7f, size), layout.marble, false);
            Box("Cornice", top + Vector3.up * 8.9f, new Vector3(size + .4f, .4f, size + .4f), layout.gold, false);
        }
        void Column(Vector3 foot, float height, bool solid)
        {
            var shaft = Disk("Column", foot + Vector3.up * height * .5f, 1.42f, height, layout.marble, solid);
            if (solid)
            {
                for (int j = 0; j < 10; j++)
                {
                    var q = Quaternion.Euler(0, j * 36, 0);
                    Box("Flute", shaft.position + q * Vector3.forward * .703f,
                        new Vector3(.13f, height - 1.26f, .06f), sandstone, false).rotation = q;
                }
            }
            foreach (float y in new[] { .24f, height - .24f })
                Box("Capital", foot + Vector3.up * y, new Vector3(1.9f, .48f, 1.9f), sandstone, solid);
            foreach (float y in new[] { .55f, height - .55f })
                Disk("Band", foot + Vector3.up * y, 1.68f, .18f, layout.gold);
        }
        void Cover(Vector3 p, float w, float h, float d)
        {
            Box("Cover", p + Vector3.up * h * .5f, new Vector3(w, h, d), layout.night);
            Box("Edge", p + Vector3.up * (h - .18f), new Vector3(w + .04f, .14f, d + .04f), layout.gold, false);
            Box("Cap", p + Vector3.up * h, new Vector3(w + .09f, .14f, d + .09f), layout.marble, false);
        }
        void Slab(Vector3 p, float w, float d)
        {
            Box("Paving", p - Vector3.up * .55f, new Vector3(w, 1.1f, d), layout.marble);
            Box("Base", p - Vector3.up * 1.65f, new Vector3(w - .4f, 1.15f, d - .4f), shade, false);
            Box("Fillet", p - Vector3.up * 1.14f, new Vector3(w + .12f, .17f, d + .12f), layout.gold, false);
            for (float x = 3; x < w * .5f; x += 3)
                foreach (int s in new[] { -1, 1 })
                    Box("Joint", p + new Vector3(x * s, .003f, 0), new Vector3(.025f, .005f, d - .04f), sandstone, false);
            for (float z = 3; z < d * .5f; z += 3)
                foreach (int s in new[] { -1, 1 })
                    Box("Joint", p + new Vector3(0, .003f, z * s), new Vector3(w - .04f, .005f, .025f), sandstone, false);
        }
        void Ramp(Vector3 a, Vector3 b, float width)
        {
            var q = Quaternion.LookRotation(b - a);
            var t = Box("Ascent", (a + b) / 2 - q * Vector3.up * .25f,
                new Vector3(width, .5f, (b - a).magnitude + .15f), sandstone);
            t.rotation = q;
        }
        void Group(string name) => group = new GameObject(name).transform;
        Transform Mark(string name, Vector3 p)
        {
            var t = new GameObject(name).transform;
            t.SetParent(group, false); t.position = p;
            return t;
        }
        Transform Box(string name, Vector3 p, Vector3 size, Material mat, bool solid = true) =>
            Shape(PrimitiveType.Cube, name, p, size, mat, solid);
        Transform Disk(string name, Vector3 p, float diameter, float height, Material mat, bool solid = false) =>
            Shape(PrimitiveType.Cylinder, name, p, new Vector3(diameter, height * .5f, diameter), mat, solid);
        Transform Shape(PrimitiveType type, string name, Vector3 p, Vector3 size, Material mat, bool solid)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = name; obj.transform.SetParent(group, false);
            obj.transform.position = p; obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            if (!solid) Object.DestroyImmediate(obj.GetComponent<Collider>());
            obj.isStatic = true;
            return obj.transform;
        }
    }
}
