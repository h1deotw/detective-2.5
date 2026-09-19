using UnityEngine;

// Скрипт переключения модели игрока.
// Живёт на корневом объекте Player вместе с PlayerController / PlayerScaler /
// CharacterController — их не трогает. В инспекторе в поле "Модель" выбирается
// любой prefab модели (скелет + меш + свой Animator с контроллером). При смене:
//   * старый скелет/меш/аниматор заменяется новым (во вложенном контейнере);
//   * Animator берётся у самой модели (её контроллер подтягивается вместе с ней);
//   * дублирующие компоненты (CC, контроллеры, коллайдеры) с корня модели снимаются;
//   * CharacterController автоматически подгоняется под рост новой модели;
//   * PlayerController / PlayerScaler / ThirdPersonCamera не трогаются.
[DisallowMultipleComponent]
public class PlayerModelSwitcher : MonoBehaviour
{
    [Header("Модель игрока")]
    [Tooltip("Prefab модели: скелет + меш + Animator с контроллером. Драгится из Project.")]
    public GameObject modelPrefab;

    [Header("Автоподгонка")]
    [Tooltip("Автоматически подгонять CharacterController под размер меша модели.")]
    public bool autoFitController = true;

    [Tooltip("Зазор между полом меша модели и дном капсулы (м).")]
    public float feetGap = 0.02f;

    [Tooltip("Запас над головой при автоподгонке высоты капсулы (м).")]
    public float headMargin = 0.05f;

    [Header("Сервис (не менять)")]
    [Tooltip("Контейнер, куда монтируется текущая модель.")]
    [SerializeField] Transform modelContainer;

    GameObject spawned;      // текущий инстанс модели внутри контейнера
    Animator modelAnim;      // аниматор, который пришёл с моделью
    bool guard;              // защита от рекурсии OnValidate/OnDestroy
    bool rebuildQueued;      // флаг отложенной пересборки (из OnValidate)
    float cachedModelHeight; // рост модели, посчитанный при последней пересборке

    public Animator ModelAnimator
    {
        get { return modelAnim; }
    }

    // Рост модели (от подошв до макушки) — актуальный после Rebuild.
    // Используется камерой для автоподстройки высоты под выбранную модель.
    public float ModelHeight
    {
        get { return cachedModelHeight; }
    }

    void Awake()
    {
        EnsureContainer();
        Rebuild();
    }

    void OnValidate()
    {
#if UNITY_EDITOR
        // В OnValidate DestroyImmediate запрещён, поэтому планируем пересборку
        // на следующий кадр редактора (только в не-игровом режиме).
        if (Application.isPlaying) return;
        if (rebuildQueued) return;
        rebuildQueued = true;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            rebuildQueued = false;
            if (this == null) return;
            Rebuild();
        };
#else
        Rebuild();
#endif
    }

    // Публично: назначить модель во время игры или из другого скрипта.
    public void SetModel(GameObject prefab)
    {
        modelPrefab = prefab;
        Rebuild();
    }

    void EnsureContainer()
    {
        if (modelContainer != null) return;
        var t = transform.Find("_PlayerModel");
        if (t == null)
        {
            var go = new GameObject("_PlayerModel");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            t = go.transform;
        }
        modelContainer = t;
    }

    public void Rebuild()
    {
        if (guard) return;
        guard = true;
        try
        {
            EnsureContainer();

            // Убираем аниматор с КОРНЯ Player, чтобы не было двух аниматоров:
            // единственный аниматор живёт внутри модели.
            var rootAnim = GetComponent<Animator>();
            if (rootAnim != null)
                DestroyInternal(rootAnim);

            // Удаляем всех прямых детей корня, кроме контейнера: это остатки
            // предыдущей модели, которые могли оказаться прямо под Player
            // (например, если Player раньше был самим префабом модели).
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform ch = transform.GetChild(i);
                if (ch != modelContainer)
                    DestroyInternal(ch.gameObject);
            }

            ClearContainer();
            modelAnim = null;

            if (modelPrefab == null)
            {
                RecalcController();
                return;
            }

            spawned = Instantiate(modelPrefab, modelContainer, false);
            spawned.name = "Model";

            // Снимаем с корня модели всё, что дублирует корневые скрипты Player
            // (у своих моделей этого нет, но у Player_Old.prefab — есть).
            StripRoot(spawned);

            modelAnim = spawned.GetComponentInChildren<Animator>();

            RecalcController();
        }
        finally
        {
            guard = false;
        }
    }

    void StripRoot(GameObject go)
    {
        // Сначала удаляем скрипты-зависимости от CC, иначе Unity не даст
        // снять CharacterController ("depends on it").
        // Внимание: в Awake физики ещё не было, поэтому удаляем МГНОВЕННО
        // (DestroyImmediate), иначе у дочерней модели в первый физический кадр
        // останутся её собственные CC/коллайдеры и расталкиваются с корневым CC,
        // толкая игрока в сторону. Отложенный Destroy() для этого не подходит.
        var pc = go.GetComponent<PlayerController>();
        if (pc != null) DestroyImmediate(pc);
        var ps = go.GetComponent<PlayerScaler>();
        if (ps != null) DestroyImmediate(ps);
        var sw = go.GetComponent<PlayerModelSwitcher>();
        if (sw != null) DestroyImmediate(sw);

        var cc = go.GetComponent<CharacterController>();
        if (cc != null) DestroyImmediate(cc);
        var coll = go.GetComponent<Collider>();
        if (coll != null) DestroyImmediate(coll);
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null) DestroyImmediate(rb);
    }

    void ClearContainer()
    {
        if (modelContainer == null) return;
        for (int i = modelContainer.childCount - 1; i >= 0; i--)
            DestroyInternal(modelContainer.GetChild(i).gameObject);
        spawned = null;
    }

    void RecalcController()
    {
        var cc = GetComponent<CharacterController>();
        if (cc == null || !autoFitController) return;

        // Считаем баунд модели по РЕАЛЬНЫМ вершинам скиннированного меша
        // (BakeMesh), а не по Renderer.bounds: у скелетных моделей статичный
        // Bounds часто больше фактической позы, и ноги «висят» над полом.
        // Координаты приводим к локальным координатам КОНТЕЙНЕРА — так низ
        // модели не зависит от текущего положения контейнера, и повторные
        // вызовы Rebuild не «расползаются».
        bool found = false;
        Vector3 min = Vector3.zero;
        Vector3 max = Vector3.zero;
        if (spawned != null)
        {
            foreach (var r in spawned.GetComponentsInChildren<Renderer>(true))
            {
                Vector3 rMin;
                Vector3 rMax;
                if (r is SkinnedMeshRenderer)
                {
                    var s = (SkinnedMeshRenderer)r;
                    if (s.sharedMesh == null) continue;
                    rMin = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
                    rMax = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
                    var mesh = new Mesh();
                    s.BakeMesh(mesh);
                    var verts = mesh.vertices;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 w = s.transform.TransformPoint(verts[i]);
                        Vector3 c = modelContainer.InverseTransformPoint(w);
                        rMin = Vector3.Min(rMin, c);
                        rMax = Vector3.Max(rMax, c);
                    }
                    if (Application.isPlaying) Destroy(mesh);
                    else DestroyImmediate(mesh);
                }
                else
                {
                    rMin = modelContainer.InverseTransformPoint(r.bounds.min);
                    rMax = modelContainer.InverseTransformPoint(r.bounds.max);
                }
                if (!found)
                {
                    min = rMin;
                    max = rMax;
                    found = true;
                }
                else
                {
                    min = Vector3.Min(min, rMin);
                    max = Vector3.Max(max, rMax);
                }
            }
        }

        if (!found)
        {
            // Модели нет — оставляем капсулу как есть.
            return;
        }

        float feetLocal = min.y;  // низ меша относительно контейнера
        float modelHeight = max.y - min.y;
        cachedModelHeight = modelHeight;

        // Подгоняем капсулу под рост модели.
        float newH = Mathf.Max(0.3f, modelHeight + feetGap + headMargin);
        // Радиус считаем от МЕНЬШЕЙ оси (глубины торса), а не от максимальной
        // ширины: в idle-позе руки разведены, и ширина с руками сильно больше
        // тела. Капсула радиуса от меньшей оси покрывает тело при любом
        // повороте, но позволяет проходить в узкие проходы.
        float bodyWidth = Mathf.Min(max.x - min.x, max.z - min.z);
        float newR = Mathf.Clamp(bodyWidth * 0.5f, 0.12f, Mathf.Min(0.5f, newH * 0.5f));

        cc.height = newH;
        cc.radius = newR;
        // Центрируем капсулу и по горизонтали на фактический центр тела:
        // корень префаба модели может быть смещён по XZ (например, локально
        // z=0.15), и без этого капсула "выпирает" из модели сбоку.
        cc.center = new Vector3((min.x + max.x) * 0.5f, newH * 0.5f - feetGap, (min.z + max.z) * 0.5f);

        // Дно капсулы в мире, с учётом skinWidth: CharacterController «покоится»
        // на полу с зазором в skinWidth, поэтому при посадке ноги модели будут
        // ровно на полу (зазор компенсируем).
        float bottom = transform.position.y + cc.center.y - cc.height * 0.5f - cc.skinWidth;
        // Ставим контейнер так, чтобы подошвы модели были на дно капсулы + зазор.
        Vector3 cPos = modelContainer.position;
        modelContainer.position = new Vector3(cPos.x, bottom + feetGap - feetLocal, cPos.z);
    }

    void DestroyInternal(Component c)
    {
        if (c == null) return;
        if (Application.isPlaying) Destroy(c);
        else DestroyImmediate(c);
    }

    void DestroyInternal(GameObject o)
    {
        if (o == null) return;
        if (Application.isPlaying) Destroy(o);
        else DestroyImmediate(o);
    }
}