using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Экранная обводка вместо инвертированного хулла.
//
// Хулл рвётся на суставах: чтобы задняя грань силуэта вылезла наружу, толщину
// приходится поднимать до ~10.5 px, а одобренная линия - 2.8 px. Здесь контур
// строится как морфологическая дилатация 2D-маски, поэтому толщина постоянна и
// разорваться в суставе не может: рука и корпус в маске - один связный силуэт.
//
// Два растер-пасса: маска (только зарегистрированные OutlineManager рендереры)
// и композит (полоса вокруг объединённого силуэта, до пост-обработки, чтобы
// зерно/виньетка/CA действовали на обводку так же, как на остальную картинку).
public class NoirOutlineRendererFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader _maskShader;
    [SerializeField] private Shader _compositeShader;

    [Tooltip("Выключить выдавливаемый хулл, пока работает экранная обводка. Хулл остаётся в шейдере как fallback.")]
    [SerializeField] private bool _disableHull = true;

    private Material _maskMaterial;
    private Material _compositeMaterial;
    private OutlineRenderPass _pass;

    // Переиспользуется каждый кадр: Clear не аллоцирует, если хватает capacity.
    private readonly List<Renderer> _renderers = new List<Renderer>(64);

    public override void Create()
    {
        Shader mask = _maskShader != null ? _maskShader : Shader.Find("Hidden/Noir/OutlineMask");
        Shader composite = _compositeShader != null ? _compositeShader : Shader.Find("Hidden/Noir/OutlineComposite");

        if (mask == null || composite == null)
        {
            _pass = null;
            return;
        }

        CoreUtils.Destroy(_maskMaterial);
        CoreUtils.Destroy(_compositeMaterial);

        _maskMaterial = CoreUtils.CreateEngineMaterial(mask);
        _compositeMaterial = CoreUtils.CreateEngineMaterial(composite);

        _pass = new OutlineRenderPass(_maskMaterial, _compositeMaterial, _renderers);
        _pass.renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
    }

    // Кэш менеджера. Одноразовый поиск по сцене - только если статик пуст
    // (после domain reload в play mode Awake не перезапускается). Дальше
    // идёт обычная проверка поля, без поиска в кадре.
    private static OutlineManager _manager;

    private static OutlineManager ResolveManager()
    {
        if (OutlineManager.Active != null)
        {
            // НЕ выходим сразу: самовосстановление ниже должно сработать и для
            // этого пути. Иначе Active с пустым/устаревшим кэшем (entryCount>0,
            // entries==null после domain reload) ронял FillOutlineRenderers
            // каждый кадр, и консоль заваливало NullReferenceException.
            _manager = OutlineManager.Active;
        }

        if (_manager == null)
        {
            _manager = Object.FindFirstObjectByType<OutlineManager>();
        }

        // После domain reload кэш рендереров пуст, а Awake не перезапускается -
        // пересобираем, пока кэш пуст. RendererCount отдаёт 0, если массив записей
        // потерян, поэтому проверка ловит и рассогласованное состояние.
        if (_manager != null && _manager.RendererCount == 0 && _manager.TargetCount > 0)
        {
            _manager.BuildCache();
        }

        return _manager;
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (_pass == null)
        {
            return;
        }

        CameraType cameraType = renderingData.cameraData.cameraType;
        if (cameraType != CameraType.Game && cameraType != CameraType.SceneView)
        {
            return;
        }

        OutlineManager manager = ResolveManager();
        if (manager == null || manager.RendererCount == 0 || !manager.ScreenOutline)
        {
            // Нет контуров - возвращаем хулл, иначе он исчезнет навсегда.
            Shader.SetGlobalFloat(HullOffId, 0f);
            return;
        }

        Shader.SetGlobalFloat(HullOffId, _disableHull ? 1f : 0f);
        renderer.EnqueuePass(_pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(_maskMaterial);
        CoreUtils.Destroy(_compositeMaterial);
        _pass?.Release();
        _pass = null;
    }

    private sealed class OutlineRenderPass : ScriptableRenderPass
    {
        private static readonly ProfilingSampler s_Sampler = new ProfilingSampler("Noir Outline");

        private readonly Material _maskMaterial;
        private readonly Material _compositeMaterial;
        private readonly List<Renderer> _renderers;

        // Маска живёт в собственном RTHandle, а не в текстуре графа: её надо
        // передать в материал, а SetGlobalTexture внутри RenderGraph-пасса
        // запрещён ("Modifying global state ... is not allowed").
        private RTHandle _maskTexture;
        private readonly MaterialPropertyBlock _mpb = new MaterialPropertyBlock();

        private class MaskPassData
        {
            internal Material material;
            internal List<Renderer> renderers;
            internal readonly List<Material> materials = new List<Material>(8);
        }

        private class CompositePassData
        {
            internal Material material;
            internal MaterialPropertyBlock properties;
            internal RTHandle mask;
            // Глубина сцены (activeDepthTexture): по ней композит гасит полосу
            // там, где фон ближе силуэта (пол/тень у ног).
            internal TextureHandle depth;
        }

        public OutlineRenderPass(Material maskMaterial, Material compositeMaterial, List<Renderer> renderers)
        {
            _maskMaterial = maskMaterial;
            _compositeMaterial = compositeMaterial;
            _renderers = renderers;
        }

        // Пересоздаёт маску под текущий размер и MSAA камеры. MSAA обязан совпадать
        // с depth attachment: иначе RenderGraph отбрасывает пасс с ошибкой
        // "Mismatch in number of MSAA samples".
        private void EnsureMaskTexture(RenderTextureDescriptor camDesc)
        {
            if (_maskTexture != null && _maskTexture.rt != null
                && _maskTexture.rt.width == camDesc.width
                && _maskTexture.rt.height == camDesc.height
                && _maskTexture.rt.antiAliasing == camDesc.msaaSamples)
            {
                return;
            }

            _maskTexture?.Release();

            RenderTextureDescriptor desc = camDesc;
            desc.depthBufferBits = 0;
            // R = маска-силуэт, G = eye-depth силуэта (для depth-occlusion полосы
            // на полу/тени у ног). Float-формат: у пола на пологом взгляде дельта
            // глубин - сантиметры, но в значениях ~4-6 м half уже даёт шум.
            desc.graphicsFormat = GraphicsFormat.R32G32_SFloat;
            desc.depthStencilFormat = GraphicsFormat.None;
            desc.useMipMap = false;
            desc.autoGenerateMips = false;
            desc.bindMS = false;

            RenderTexture rt = new RenderTexture(desc)
            {
                name = "_NoirOutlineMask",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave,
            };
            rt.Create();

            _maskTexture = RTHandles.Alloc(rt);
        }

        public void Release()
        {
            _maskTexture?.Release();
            _maskTexture = null;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            OutlineManager manager = ResolveManager();
            if (manager == null)
            {
                return;
            }

            _renderers.Clear();
            manager.FillOutlineRenderers(_renderers);
            if (_renderers.Count == 0)
            {
                return;
            }

            UniversalResourceData resources = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            EnsureMaskTexture(cameraData.cameraTargetDescriptor);

            TextureHandle mask = renderGraph.ImportTexture(_maskTexture);

            using (IRasterRenderGraphBuilder builder =
                   renderGraph.AddRasterRenderPass<MaskPassData>("Noir Outline Mask", out MaskPassData maskData, s_Sampler))
            {
                maskData.material = _maskMaterial;
                maskData.renderers = _renderers;

                builder.SetRenderAttachment(mask, 0, AccessFlags.Write);

                // Глубина сцены нужна только для отсечения перекрытого: без неё
                // контур «протекал» бы сквозь стены и листву.
                if (resources.activeDepthTexture.IsValid())
                {
                    builder.SetRenderAttachmentDepth(resources.activeDepthTexture, AccessFlags.Read);
                }

                builder.SetRenderFunc(static (MaskPassData data, RasterGraphContext context) =>
                {
                    // Импортированная текстура не очищается RenderGraph'ом.
                    context.cmd.ClearRenderTarget(RTClearFlags.Color, Color.clear, 1.0f, 0);

                    List<Renderer> renderers = data.renderers;
                    for (int i = 0; i < renderers.Count; i++)
                    {
                        Renderer r = renderers[i];
                        if (r == null || !r.enabled)
                        {
                            continue;
                        }

                        // GetSharedMaterials пишет в переиспользуемый список и не
                        // аллоцирует, в отличие от sharedMaterials.Length.
                        data.materials.Clear();
                        r.GetSharedMaterials(data.materials);

                        int subMeshes = data.materials.Count;
                        if (subMeshes <= 0)
                        {
                            subMeshes = 1;
                        }

                        for (int s = 0; s < subMeshes; s++)
                        {
                            context.cmd.DrawRenderer(r, data.material, s, 0);
                        }
                    }
                });
            }

            using (IRasterRenderGraphBuilder builder =
                   renderGraph.AddRasterRenderPass<CompositePassData>("Noir Outline Composite", out CompositePassData compositeData, s_Sampler))
            {
                compositeData.material = _compositeMaterial;
                compositeData.mask = _maskTexture;
                compositeData.depth = resources.activeDepthTexture;
                compositeData.properties = _mpb;

                builder.UseTexture(mask, AccessFlags.Read);
                // Глубина СЦЕНЫ для окклюзии полосы: берём activeDepthTexture, а не
                // _CameraDepthTexture - последняя создаётся URP только когда постпроцесс/
                // эффекты явно запрашивают depthTexture (renderPostProcessing=false), а
                // activeDepth это та же single-sample глубина (MSAA=1), которую маска
                // уже читает как depth attachment.
                TextureHandle sceneDepth = resources.activeDepthTexture;
                bool sdValid = sceneDepth.IsValid();
                if (sdValid)
                {
                    builder.UseTexture(sceneDepth, AccessFlags.Read);
                }
                builder.SetRenderAttachment(resources.activeColorTexture, 0, AccessFlags.Write);

                builder.SetRenderFunc(static (CompositePassData data, RasterGraphContext context) =>
                {
                    data.properties.Clear();
                    data.properties.SetTexture(NoirOutlineRendererFeature.MaskTextureId, data.mask);
                    if (data.depth.IsValid())
                    {
                        data.properties.SetTexture(NoirOutlineRendererFeature.SceneDepthId, data.depth);
                        data.properties.SetFloat(NoirOutlineRendererFeature.DepthValidId, 1f);
                    }
                    else
                    {
                        data.properties.SetFloat(NoirOutlineRendererFeature.DepthValidId, 0f);
                    }
                    context.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, data.properties);
                });
            }
        }
    }

    internal static readonly int MaskTextureId = Shader.PropertyToID("_NoirOutlineMask");
    internal static readonly int SceneDepthId = Shader.PropertyToID("_NoirSceneDepth");
    internal static readonly int DepthValidId = Shader.PropertyToID("_NoirOutlineDepthValid");
    internal static readonly int HullOffId = Shader.PropertyToID("_NoirOutlineHullOff");
}