using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Сценарный «включатель» нуар-фильма (зерно/битые пиксели/винъетка) для стенда визуального
// теста. Сам по себе фильм-эффект (NoirPostFeature) отключён глобально во всём проекте через
// `_bypass = true` в общем `PC_Renderer.asset` — чтобы он не мешал тестировать геймплей.
// Этот компонент, положенный в конкретную сцену (например `VisualTest`), возвращает эффект
// ТОЛЬКО в ней: в OnEnable снимает `_bypass`, в OnDisable ставит обратно.
//
// Как использовать (зона A): создать пустой объект в сцене визуального теста, повесить
// `NoirPostSceneToggle`. Никакие общие файлы при этом не трогаются.
[ExecuteAlways]
public class NoirPostSceneToggle : MonoBehaviour
{
    [Tooltip("Снять обход и показать нуар-фильм в этой сцене (по умолчанию — да).")]
    [SerializeField] private bool _enableInThisScene = true;

    [Tooltip("Рендерер, чей NoirPostFeature включаем. Пусто — ищем в активном URP-ассете.")]
    [SerializeField] private UniversalRendererData _rendererData;

    private void OnEnable()
    {
        Apply(_enableInThisScene);
    }

    private void OnDisable()
    {
        // Возвращаем глобальный обход, чтобы эффект не «протёк» в другие сцены.
        Apply(false);
    }

    private void Apply(bool enabledInScene)
    {
        NoirPostFeature feature = FindFeature();
        if (feature == null) return;
        feature.SetBypass(!enabledInScene);
    }

    private NoirPostFeature FindFeature()
    {
        if (_rendererData != null)
            return FindIn(_rendererData);

        // Активный URP-ассет хранит данные рендерера в rendererDataList (ReadOnlySpan).
        var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (pipeline == null) return null;

        var list = pipeline.rendererDataList;
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i] is UniversalRendererData data)
            {
                var feature = FindIn(data);
                if (feature != null) return feature;
            }
        }

        return null;
    }

    private static NoirPostFeature FindIn(UniversalRendererData data)
    {
        foreach (var feature in data.rendererFeatures)
        {
            if (feature is NoirPostFeature noir)
                return noir;
        }

        return null;
    }
}
