using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using N = System.Numerics;

namespace OlympusDawn
{
    /// <summary>Opt-in by scene path. The prefab, scene and baked navigation assets stay read-only.</summary>
    [DefaultExecutionOrder(200)]
    public sealed class DawnStage : MonoBehaviour
    {
        public const string ArenaPath = "Assets/Scenes/OlympusGame.unity";
        const string RuntimeRoot = "Dawn | visual meshes";
        readonly Dictionary<Finish, Material> palette = new Dictionary<Finish, Material>();
        readonly List<Mesh> environmentMeshes = new List<Mesh>();
        Material sky;
        Texture2D limestone;
        MapGenerator map;
        Transform appliedTo;
        DawnInterface ui;
        Shader surface, cloud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            SceneManager.sceneLoaded += SceneLoaded;
        }

        static void SceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (SquadSession.Current.World) return;
            if (scene.path != ArenaPath || mode == LoadSceneMode.Additive || !scene.isLoaded) return;
            if (InScene<DawnStage>(scene)) return;
            var generator = InScene<MapGenerator>(scene);
            if (!generator) return;
            var stage = new GameObject("Olympus | Dawn");
            SceneManager.MoveGameObjectToScene(stage,scene);
            stage.AddComponent<DawnStage>().map = generator;
        }

        internal static T InScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                T value = root.GetComponentInChildren<T>(true);
                if (value) return value;
            }
            return null;
        }

        void Start()
        {
            surface = Shader.Find("Universal Render Pipeline/Lit");
            cloud = Resources.Load<Shader>("OlympusDawn/CloudSea");
            Shader skyShader = Resources.Load<Shader>("OlympusDawn/DawnSky");
            if (!map || !surface || !skyShader || !cloud)
            {
                Debug.LogWarning("Olympus Dawn needs the map and its URP shaders. Keeping the original look.", this);
                return;
            }
            sky = new Material(skyShader) { name = "Dawn | Sky" };
            limestone = Veining();
            SetLight();
            map.MapGenerated += Apply;
            Apply(map);
            ui = gameObject.AddComponent<DawnInterface>();
            ui.Bind(this, map);
        }

        internal static Color Tint(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var color);
            return color;
        }

        void SetLight()
        {
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Tint("CBDDF6");
            RenderSettings.ambientEquatorColor = Tint("A6ADC3");
            RenderSettings.ambientGroundColor = Tint("9D826D");
            RenderSettings.fogColor = Tint("F4D9B7");
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 47;
            RenderSettings.fogEndDistance = 162;
            RenderSettings.fog = true;
            Light key = RenderSettings.sun;
            if (!key || key.type != LightType.Directional)
            {
                key = new GameObject("Helios").AddComponent<Light>();
                key.transform.SetParent(transform,false);
                key.type = LightType.Directional;
                RenderSettings.sun = key;
            }
            key.transform.rotation = Quaternion.LookRotation(new Vector3(.71f,-.86f,.55f));
            key.color = Tint("FFE4C5");
            key.intensity = 1.48f;
            key.shadows = LightShadows.Soft;
            key.shadowStrength = .76f;
        }

        // One periodic texture shared by the stone surfaces. No imported texture dependencies.
        static Texture2D Veining()
        {
            const int n = 256;
            var tex = new Texture2D(n,n,TextureFormat.RGBA32,true,true)
                { name="Dawn | marble veins", wrapMode=TextureWrapMode.Repeat, anisoLevel=4 };
            var pixels = new Color32[n*n];
            for (int y=0; y<n; y++)
            for (int x=0; x<n; x++)
            {
                float a=x*2*Mathf.PI/n, b=y*2*Mathf.PI/n;
                float pattern = Mathf.Sin(a*3+b + .64f*Mathf.Sin(2*b-a) + .24f*Mathf.Cos(5*a+4*b)
                                        + .09f*Mathf.Sin(12*b+7*a));
                float vein = Mathf.Pow(Mathf.Abs(pattern),48);
                byte value = (byte)Mathf.Clamp(244 + 9*Mathf.Sin(a+b)*Mathf.Sin(b*2) - 24*vein,0,255);
                pixels[y*n+x] = new Color32(value,value,value,255);
            }
            tex.SetPixels32(pixels); tex.Apply(true,true);
            return tex;
        }

        internal Material Paint(Finish f)
        {
            if (palette.TryGetValue(f,out var mat)) return mat;
            mat = new Material(f == Finish.Sea ? cloud : surface) { name="Dawn | "+f };
            palette[f] = mat;
            if (f == Finish.Sea) return mat;
            var color = Tint(DawnPalette.Hex(f));
            mat.SetColor("_BaseColor", color);
            bool metal = f==Finish.Gold || f==Finish.Bronze;
            mat.SetFloat("_Metallic",metal ? .47f : .025f);
            mat.SetFloat("_Smoothness",metal ? .56f : .25f);
            if (f == Finish.Ivory || f == Finish.Stone || f == Finish.Basalt)
                mat.SetTexture("_BaseMap",limestone);
            if (f==Finish.Sun || f==Finish.Cyan || f==Finish.Gold || f==Finish.Seal)
            {
                mat.EnableKeyword("_EMISSION");
                float strength = f==Finish.Gold ? .16f : f==Finish.Seal ? .24f : 1.35f;
                mat.SetColor("_EmissionColor",color.linear*strength);
            }
            return mat;
        }

        internal void Upload(Sculpture shape, Transform parent, List<Mesh> owned, bool castShadows)
        {
            foreach (var pair in shape.Surfaces)
            {
                int count = pair.Value.Count;
                if (count == 0) continue;
                var v = new Vector3[count];
                var elements = new int[count];
                for(int i=0;i<count;i++)
                {
                    var p=pair.Value[i];
                    v[i]=new Vector3(p.X,p.Y,p.Z);
                    elements[i]=i;
                }
                var mesh = new Mesh { name = "Dawn | "+pair.Key };
                owned.Add(mesh);
                if(count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices=v;
                mesh.triangles=elements;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var go = new GameObject(pair.Key.ToString());
                go.transform.SetParent(parent,false);
                go.AddComponent<MeshFilter>().sharedMesh=mesh;
                var renderer=go.AddComponent<MeshRenderer>();
                renderer.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                renderer.receiveShadows=castShadows;
                renderer.sharedMaterial=Paint(pair.Key);
            }
        }

        void Apply(MapGenerator source)
        {
            var root=source.transform.Find(MapGenerator.GeneratedRootName);
            if (!root || root == appliedTo) return;
            appliedTo=root;
            foreach (Mesh old in environmentMeshes) if (old) Destroy(old);
            environmentMeshes.Clear();

            var sculpt = new Sculpture();
            float radius=84;
            foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var t = renderer.transform;
                if (t.name == "Wind" || t.name == "Ring")
                {
                    if (!t.parent || !t.parent.name.StartsWith("HermesPad_")) continue;
                }
                else if (!t.parent || t.parent.parent != root) continue;
                var p = root.InverseTransformPoint(t.position);
                var r = Quaternion.Inverse(root.rotation) * t.rotation;
                var s = t.localScale;
                var kind = sculpt.Dress(t.name,new N.Vector3(p.x,p.y,p.z),
                    new N.Vector3(s.x,s.y,s.z),new N.Quaternion(r.x,r.y,r.z,r.w));
                if (kind == Finish.None) continue;
                if (kind == Finish.Sea) renderer.shadowCastingMode=ShadowCastingMode.Off;
                else radius = Mathf.Max(radius, new Vector2(p.x,p.z).magnitude+30);
                renderer.sharedMaterial=Paint(kind);
            }
            sculpt.Horizon(radius);
            var decor = new GameObject(RuntimeRoot);
            decor.transform.SetParent(root,false);
            Upload(sculpt,decor.transform,environmentMeshes,true);
            if (ui) ui.RebindPoint(root);
        }

        void OnDestroy()
        {
            if (map) map.MapGenerated -= Apply;
            foreach (Mesh m in environmentMeshes) if (m) Destroy(m);
            foreach (var m in palette.Values) if (m) Destroy(m);
            if (limestone) Destroy(limestone);
            if (sky) Destroy(sky);
        }
    }
}
