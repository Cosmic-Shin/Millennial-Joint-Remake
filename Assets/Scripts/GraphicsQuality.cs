using UnityEngine;
using UnityEngine.Rendering.Universal;

// The Graphics option: High is the project's URP asset as authored; Medium and Low run on a runtime copy
// with less anti-aliasing, a lower render scale and shorter shadows. The asset on disk is never changed.
public static class GraphicsQuality
{
    public static readonly string[] Names = { "Low", "Medium", "High" };

    private static UniversalRenderPipelineAsset authored;
    private static UniversalRenderPipelineAsset reduced;

    public static int Level
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt("GraphicsLevel", 2), 0, 2);
        set
        {
            PlayerPrefs.SetInt("GraphicsLevel", value);
            Apply();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Apply()
    {
        if (authored == null)
        {
            authored = QualitySettings.renderPipeline as UniversalRenderPipelineAsset;
#if UNITY_EDITOR
            // Put the authored asset back so leaving Play Mode never saves the runtime copy into Quality settings.
            UnityEditor.EditorApplication.playModeStateChanged += state =>
            {
                if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode && authored != null)
                    QualitySettings.renderPipeline = authored;
            };
#endif
        }
        if (authored == null)
            return;

        int level = Level;
        if (level == 2)
        {
            QualitySettings.renderPipeline = authored;
            return;
        }

        if (reduced == null)
        {
            reduced = Object.Instantiate(authored);
            reduced.name = authored.name + " (Reduced)";
        }

        bool low = level == 0;
        reduced.msaaSampleCount = low ? 1 : 2;
        reduced.renderScale = low ? 0.75f : 0.9f;
        reduced.shadowDistance = authored.shadowDistance * (low ? 0.5f : 0.75f);
        reduced.shadowCascadeCount = 1;
        QualitySettings.renderPipeline = reduced;
    }
}
