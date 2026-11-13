using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

// Phase 4 - "Noir film" renderer feature.
//
// Wraps the single full-screen NoirPostProcess pass (grain / chroma / vignette /
// colour grade / cold tint). Why a feature and not a Volume post-process effect:
// the look must (a) apply even when URP post-processing is off in the test scene,
// and (b) share the project's own stepped-noise clock, so grain boils on the same
// 12fps rhythm as the outline and wind instead of crawling every frame.
//
// The pass runs AFTER URP post-processing: the film layer sits on top of the
// graded image, so the grain is not smeared by tonemapping and the vignette is
// the last thing the eye sees.
public class NoirPostFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader _shader;

    [Tooltip("Debug bypass: 1 skips the whole effect, for A/B captures in one frame.")]
    [SerializeField] private bool _bypass = false;

    [Header("Film layer (grain/chroma/vignette/grade/cold tint)")]
    [Tooltip("Отдельное включение плёночного слоя. Работает независимо от общего Bypass.")]
    [Range(0f, 1f)] [SerializeField] private float _filmStrength = 1f;
    [Tooltip("Быстрое отключение ТОЛЬКО плёночного слоя, оставляя Retro и Sketch.")]
    [SerializeField] private bool _filmOff = false;

    [Header("Grain")]
    [Range(0f, 1f)] [SerializeField] private float _grainStrength = 0.15f;
    [Range(1f, 30f)] [SerializeField] private float _grainFps = 12f;
    [Range(0.5f, 8f)] [SerializeField] private float _grainScale = 1.6f;

    [Header("Chroma")]
    [Range(0f, 1f)] [SerializeField] private float _chromaStrength = 0.15f;

    [Header("Vignette")]
    [Range(0f, 1f)] [SerializeField] private float _vignetteStrength = 0.4f;
    [Range(0.01f, 1f)] [SerializeField] private float _vignetteSoftness = 0.45f;

    [Header("Cold tint")]
    [Range(0f, 1f)] [SerializeField] private float _coldTeint = 0.7f;
    [Range(0f, 1f)] [SerializeField] private float _coldSaturation = 0.8f;
    [SerializeField] private Color _coldColor = new Color(0.72f, 0.86f, 0.92f, 1f);

    [Header("Color grade")]
    [Range(-2f, 2f)] [SerializeField] private float _gradeExposure = 0f;
    [Range(0f, 2f)] [SerializeField] private float _gradeContrast = 1f;

    [Header("Retro (phase 3, merged in phase 8)")]
    [Tooltip("Off = only the noir film layer; on = posterise + dither on top.")]
    [SerializeField] private bool _retroOn = true;
    [Range(2f, 32f)] [SerializeField] private float _bitDepth = 5f;
    [Range(0f, 2f)] [SerializeField] private float _ditherStrength = 1f;
    [Range(0f, 1f)] [SerializeField] private float _snapGrid = 0f;
    [Range(16f, 480f)] [SerializeField] private float _snapResolution = 160f;

    [Header("Sketch (phase 5, rotoscope redraw)")]
    [Tooltip("0 = off (clean task-3 outline look), 1 = full ink overlay.")]
    [Range(0f, 1f)] [SerializeField] private float _sketchStrength = 0f;
    [Range(0f, 4f)] [SerializeField] private float _sketchJitter = 1.4f;
    [Range(4f, 30f)] [SerializeField] private float _sketchFps = 13f;
    [Range(0.001f, 1f)] [SerializeField] private float _sketchThreshold = 0.12f;
    [Range(0f, 1f)] [SerializeField] private float _sketchBreak = 0.25f;
    [SerializeField] private Color _sketchColor = new Color(0.03f, 0.04f, 0.05f, 1f);
    [Range(0f, 3f)] [SerializeField] private float _breathStrength = 0.15f;
    [Range(2f, 20f)] [SerializeField] private float _breathFps = 6f;

    private Material _material;
    private NoirPostPass _pass;

    // Внешний переключатель обхода (для сценарного включения эффекта в стенде).
    // Пишет в то же поле, что и инспектор, чтобы значение сразу ушло в материал.
    public void SetBypass(bool bypass)
    {
        if (_bypass == bypass) return;
        _bypass = bypass;

#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }

    public override void Create()
    {
        Shader shader = _shader != null ? _shader : Shader.Find("Hidden/Noir/PostProcess");
        if (shader == null)
        {
            _pass = null;
            return;
        }

        CoreUtils.Destroy(_material);
        _material = CoreUtils.CreateEngineMaterial(shader);

        _pass = new NoirPostPass();
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_pass == null || _material == null)
        {
            return;
        }

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
        {
            return;
        }

        // Push every slider into the material each frame: cheap (a dozen floats),
        // and it means the look can be tuned in the inspector without any rebuild.
        _material.SetFloat(GrainStrengthId, _grainStrength);
        _material.SetFloat(GrainFpsId, _grainFps);
        _material.SetFloat(GrainScaleId, _grainScale);
        _material.SetFloat(ChromaStrengthId, _chromaStrength);
        _material.SetFloat(VignetteStrengthId, _vignetteStrength);
        _material.SetFloat(VignetteSoftnessId, _vignetteSoftness);
        _material.SetFloat(ColdTeintId, _coldTeint);
        _material.SetFloat(ColdSaturationId, _coldSaturation);
        _material.SetColor(ColdColorId, _coldColor);
        _material.SetFloat(GradeExposureId, _gradeExposure);
        _material.SetFloat(GradeContrastId, _gradeContrast);
        _material.SetFloat(RetroOnId, _retroOn ? 1f : 0f);
        _material.SetFloat(FilmOffId, (_filmOff || _filmStrength <= 0.0001f) ? 1f : 0f);
        _material.SetFloat(BitDepthId, _bitDepth);
        _material.SetFloat(DitherStrengthId, _ditherStrength);
        _material.SetFloat(SnapGridId, _snapGrid);
        _material.SetFloat(SnapResolutionId, _snapResolution);
        _material.SetFloat(SketchStrengthId, _sketchStrength);
        _material.SetFloat(SketchJitterId, _sketchJitter);
        _material.SetFloat(SketchFpsId, _sketchFps);
        _material.SetFloat(SketchThresholdId, _sketchThreshold);
        _material.SetFloat(SketchBreakId, _sketchBreak);
        _material.SetColor(SketchColorId, _sketchColor);
        _material.SetFloat(BreathStrengthId, _breathStrength);
        _material.SetFloat(BreathFpsId, _breathFps);
        _material.SetFloat(BypassId, _bypass ? 1f : 0f);

        _pass.material = _material;
        _pass.renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_material);
        _pass = null;
    }

    private sealed class NoirPostPass : ScriptableRenderPass
    {
        internal Material material;

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            if (material == null)
            {
                return;
            }

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            if (!resources.activeColorTexture.IsValid())
            {
                return;
            }

            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            // A blit cannot read and write the same texture, so ping the colour
            // through a temporary sized to the camera, then blit back through the
            // material. Same shape URP itself uses for post-process blits.
            RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
            desc.depthBufferBits = 0;
            desc.msaaSamples = 1;
            desc.useMipMap = false;
            desc.autoGenerateMips = false;

            TextureHandle sourceCopy = UniversalRenderer.CreateRenderGraphTexture(
                renderGraph, desc, "_NoirPostSource", false, FilterMode.Point);

            RenderGraphUtils.AddCopyPass(renderGraph, resources.activeColorTexture, sourceCopy, "Noir Post Copy");

            RenderGraphUtils.BlitMaterialParameters blit = new RenderGraphUtils.BlitMaterialParameters(
                sourceCopy, resources.activeColorTexture, material, 0);
            RenderGraphUtils.AddBlitPass(renderGraph, blit, "Noir Post Process");
        }
    }

    private static readonly int GrainStrengthId = Shader.PropertyToID("_GrainStrength");
    private static readonly int GrainFpsId = Shader.PropertyToID("_GrainFps");
    private static readonly int GrainScaleId = Shader.PropertyToID("_GrainScale");
    private static readonly int ChromaStrengthId = Shader.PropertyToID("_ChromaStrength");
    private static readonly int VignetteStrengthId = Shader.PropertyToID("_VignetteStrength");
    private static readonly int VignetteSoftnessId = Shader.PropertyToID("_VignetteSoftness");
    private static readonly int ColdTeintId = Shader.PropertyToID("_ColdTeint");
    private static readonly int ColdSaturationId = Shader.PropertyToID("_ColdSaturation");
    private static readonly int ColdColorId = Shader.PropertyToID("_ColdColor");
    private static readonly int GradeExposureId = Shader.PropertyToID("_GradeExposure");
    private static readonly int GradeContrastId = Shader.PropertyToID("_GradeContrast");
    private static readonly int RetroOnId = Shader.PropertyToID("_RetroXOn");
    private static readonly int BitDepthId = Shader.PropertyToID("_BitDepth");
    private static readonly int DitherStrengthId = Shader.PropertyToID("_DitherStrength");
    private static readonly int SnapGridId = Shader.PropertyToID("_SnapGrid");
    private static readonly int SnapResolutionId = Shader.PropertyToID("_SnapResolution");
    private static readonly int FilmOffId = Shader.PropertyToID("_FilmOff");
    private static readonly int SketchStrengthId = Shader.PropertyToID("_SketchStrength");
    private static readonly int SketchJitterId = Shader.PropertyToID("_SketchJitter");
    private static readonly int SketchFpsId = Shader.PropertyToID("_SketchFps");
    private static readonly int SketchThresholdId = Shader.PropertyToID("_SketchThreshold");
    private static readonly int SketchBreakId = Shader.PropertyToID("_SketchBreak");
    private static readonly int SketchColorId = Shader.PropertyToID("_SketchColor");
    private static readonly int BreathStrengthId = Shader.PropertyToID("_BreathStrength");
    private static readonly int BreathFpsId = Shader.PropertyToID("_BreathFps");
    private static readonly int BypassId = Shader.PropertyToID("_NoirPostOff");
}
