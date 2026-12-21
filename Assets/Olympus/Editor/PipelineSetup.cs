using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Olympus.Editor
{
    /// <summary>Persist both renderer and pipeline. Preserve an existing URP configuration.</summary>
    internal static class PipelineSetup
    {
        public static void Ensure(string folder)
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset) return;
            string path = folder + "/OlympusURP.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (!pipeline)
            {
                string dataPath = folder + "/Forward.asset";
                var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(dataPath);
                if (!data)
                {
                    data = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(data, dataPath);
                }
                ResourceReloader.ReloadAllNullIn(data, "Packages/com.unity.render-pipelines.universal");
                EditorUtility.SetDirty(data);
                pipeline = UniversalRenderPipelineAsset.Create(data);
                pipeline.shadowDistance = 72;
                pipeline.msaaSampleCount = 4;
                AssetDatabase.CreateAsset(pipeline, path);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.renderPipeline = pipeline;
            AssetDatabase.SaveAssets();
        }
    }
}
