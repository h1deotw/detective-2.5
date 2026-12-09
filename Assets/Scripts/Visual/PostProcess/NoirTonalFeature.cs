using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// Состояние тонального прохода. Пишется компонентом сцены (NoirTonalSceneProfile),
// по умолчанию Weight = 0, поэтому в сценах без компонента проход ничего не меняет.
public static class NoirTonalState
{
    public static float Weight;
    public static float HorizonY = 0.5f;
    public static float HorizonWidth = 0.12f;
    public static float HorizonLift = 0.08f;
    public static Color HorizonTint = new Color(0.85f, 0.88f, 0.9f, 1f);
    public static float TopDark = 0.55f;
    public static float TopStart = 0.55f;
    public static float BottomDark = 0.45f;
    public static float BottomEnd = 0.3f;
    public static float SideDark = 0.35f;
    public static float SideStart = 0.55f;
    public static float BlackCrush = 0.35f;
    public static float Contrast = 1.15f;
    public static float Saturation = 0.9f;
}

// Тональная структура кадра: отдельный полноэкранный проход перед NoirPostFeature.
public class NoirTonalFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader _shader;

    private Material _material;
    private NoirTonalPass _pass;

    public override void Create()
    {
        Shader shader = _shader != null ? _shader : Shader.Find("Hidden/Noir/Tonal");
        if (shader == null)
        {
            _pass = null;
            return;
        }

        CoreUtils.Destroy(_material);
        _material = CoreUtils.CreateEngineMaterial(shader);
        _pass = new NoirTonalPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_pass == null || _material == null || NoirTonalState.Weight <= 0.0001f) return;

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView) return;

        _material.SetFloat(WeightId, NoirTonalState.Weight);
        _material.SetFloat(HorizonYId, NoirTonalState.HorizonY);
        _material.SetFloat(HorizonWidthId, NoirTonalState.HorizonWidth);
        _material.SetFloat(HorizonLiftId, NoirTonalState.HorizonLift);
        _material.SetColor(HorizonTintId, NoirTonalState.HorizonTint);
        _material.SetFloat(TopDarkId, NoirTonalState.TopDark);
        _material.SetFloat(TopStartId, NoirTonalState.TopStart);
        _material.SetFloat(BottomDarkId, NoirTonalState.BottomDark);
        _material.SetFloat(BottomEndId, NoirTonalState.BottomEnd);
        _material.SetFloat(SideDarkId, NoirTonalState.SideDark);
        _material.SetFloat(SideStartId, NoirTonalState.SideStart);
        _material.SetFloat(BlackCrushId, NoirTonalState.BlackCrush);
        _material.SetFloat(ContrastId, NoirTonalState.Contrast);
        _material.SetFloat(SaturationId, NoirTonalState.Saturation);

        _pass.material = _material;
        // Строго перед NoirPostFeature (AfterRenderingPostProcessing), чтобы зерно и дизер лежали поверх.
        _pass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing - 1;
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        _pass = null;
    }

    private sealed class NoirTonalPass : ScriptableRenderPass
    {
        internal Material material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null) return;

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (!resources.activeColorTexture.IsValid()) return;

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();
            RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            desc.useMipMap = false;
            desc.autoGenerateMips = false;

            TextureHandle sourceCopy = UniversalRenderer.CreateRenderGraphTexture(
                renderGraph, desc, "_NoirTonalSource", false, FilterMode.Bilinear);

            RenderGraphUtils.AddCopyPass(renderGraph, resources.activeColorTexture, sourceCopy, "Noir Tonal Copy");
            RenderGraphUtils.BlitMaterialParameters blit = new RenderGraphUtils.BlitMaterialParameters(
                sourceCopy, resources.activeColorTexture, material, 0);
            RenderGraphUtils.AddBlitPass(renderGraph, blit, "Noir Tonal");
        }
    }

    private static readonly int WeightId = Shader.PropertyToID("_Weight");
    private static readonly int HorizonYId = Shader.PropertyToID("_HorizonY");
    private static readonly int HorizonWidthId = Shader.PropertyToID("_HorizonWidth");
    private static readonly int HorizonLiftId = Shader.PropertyToID("_HorizonLift");
    private static readonly int HorizonTintId = Shader.PropertyToID("_HorizonTint");
    private static readonly int TopDarkId = Shader.PropertyToID("_TopDark");
    private static readonly int TopStartId = Shader.PropertyToID("_TopStart");
    private static readonly int BottomDarkId = Shader.PropertyToID("_BottomDark");
    private static readonly int BottomEndId = Shader.PropertyToID("_BottomEnd");
    private static readonly int SideDarkId = Shader.PropertyToID("_SideDark");
    private static readonly int SideStartId = Shader.PropertyToID("_SideStart");
    private static readonly int BlackCrushId = Shader.PropertyToID("_BlackCrush");
    private static readonly int ContrastId = Shader.PropertyToID("_Contrast");
    private static readonly int SaturationId = Shader.PropertyToID("_Saturation");
}
