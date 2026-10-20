using UnityEngine;

// Алиас для вложенного enum, чтобы не писать OutlineTarget.OutlineState везде.
using OutlineState = OutlineTarget.OutlineState;

// Централизованное управление тёмной обводкой.
//
// Почему не MaterialPropertyBlock: MPB ломает SRP Batcher (Unity не может
// батчить объекты с override-ными пропсами) - это требование сценария. Поэтому
// обводка живёт в самом toon-шейдере, а пер-объектные различия делаются
// вариантами материала. Вариант создаётся ЛЕНИВО и кэшируется: в обычной сцене
// у каждого рендерера остаётся ровно один материал, батчинг не страдает.
//
// Обновление централизовано: API только ставит заявку в очередь, все заявки
// применяются ОДИН раз за кадр в LateUpdate. Очередь - фиксированный массив,
// поэтому ни одной аллокации в кадре.
[DisallowMultipleComponent]
public class OutlineManager : MonoBehaviour
{
    // Набор параметров обводки для одного состояния.
    [System.Serializable]
    public struct OutlineStyle
    {
        public Color Color;
        public float WidthMin;
        public float WidthMax;
        public float PulseAmount;
        public float PulseSpeed;
        public float FillOpacity;
    }

    private const int StateCount = 3;

    [Header("Объекты")]
    // Только явные ссылки в инспекторе. Никаких Find/тегов/авто-скана.
    [SerializeField] private OutlineTarget[] _targets = new OutlineTarget[0];

    [Header("Фильтры")]
    // Объекты крупнее этого размера по любой оси отбрасываются (полы, стены, небо).
    [SerializeField] private float _maxObjectSize = 50f;

    [Header("Стили состояний")]
    [SerializeField] private OutlineStyle _normalStyle = new OutlineStyle
    {
        Color = new Color(0.06f, 0.07f, 0.09f, 0.85f),
        WidthMin = 2.3f,
        WidthMax = 3.5f,
        PulseAmount = 1f,
        PulseSpeed = 0.6f,
        FillOpacity = 0.85f
    };

    [SerializeField] private OutlineStyle _blockedStyle = new OutlineStyle
    {
        Color = new Color(0.10f, 0.11f, 0.13f, 0.9f),
        WidthMin = 2.0f,
        WidthMax = 2.6f,
        PulseAmount = 0f,
        PulseSpeed = 0.35f,
        FillOpacity = 0.9f
    };

    [SerializeField] private OutlineStyle _highlightedStyle = new OutlineStyle
    {
        Color = new Color(0.28f, 0.16f, 0.06f, 0.85f),
        WidthMin = 2.8f,
        WidthMax = 4.4f,
        PulseAmount = 1f,
        PulseSpeed = 1.1f,
        FillOpacity = 0.85f
    };

    [Header("Прочее")]
    // Сколько заявок на смену состояния можно накопить за один кадр.
    [SerializeField] private int _pendingCapacity = 128;
    [SerializeField] private bool _logOnAwake = true;

    // Экранная обводка (композит-пасс рендер-фичи) вкл/выкл. Пресеты стиля
    // переключают её вместе с материалами: пресет None выключает совсем.
    [SerializeField] private bool _screenOutline = true;

    private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
    private static readonly int OutlineOnId = Shader.PropertyToID("_OutlineOn");
    private static readonly int PulseMinWidthId = Shader.PropertyToID("_PulseMinWidth");
    private static readonly int PulseMaxWidthId = Shader.PropertyToID("_PulseMaxWidth");
    private static readonly int PulseAmountId = Shader.PropertyToID("_PulseAmount");
    private static readonly int PulseSpeedId = Shader.PropertyToID("_PulseSpeed");
    private static readonly int PulseSeedId = Shader.PropertyToID("_PulseSeed");
    private static readonly int FillOpacityId = Shader.PropertyToID("_FillOpacity");
    private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
    private static readonly int OutlineOffId = Shader.PropertyToID("_OutlineOff");
    private static readonly int OutlineRadiusId = Shader.PropertyToID("_OutlineRadius");
    private static readonly int OutlineHalfDepthId = Shader.PropertyToID("_OutlineHalfDepth");

    // Ось взгляда камеры на момент BuildCache. От неё зависит, насколько сильно
    // схлопывается силуэт задних граней, поэтому габарит считается по
    // проекции на эту ось. Кэш живёт долго, поэтому ось фиксируется один раз:
    // камера в игре идёт примерно с одного направления, а при заметном уходе
    // достаточно пересобрать кэш (BuildCache публичный).
    private static Vector3 _cameraForward = Vector3.forward;

    // Камера кэшируется один раз: искать её в LateUpdate запрещено по правилам
    // проекта, а в кадре она нужна только для оверлея метрик.
    private Camera _cachedCamera;

    private Camera ResolveCamera()
    {
        if (_cachedCamera != null)
        {
            return _cachedCamera;
        }

        _cachedCamera = Camera.main;
        if (_cachedCamera == null)
        {
            Camera[] all = FindObjectsOfType<Camera>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].isActiveAndEnabled)
                {
                    _cachedCamera = all[i];
                    break;
                }
            }
        }

        return _cachedCamera;
    }

    // Один слот на каждый зарегистрированный рендерер объекта.
    private sealed class Entry
    {
        public Renderer Renderer;
        public OutlineTarget Owner;
        public Material[] Source;
        public Material[] Disabled;

        // Кэш вариантов по состояниям; null = вариант ещё не создан.
        public readonly Material[][] Variants = new Material[StateCount][];

        public OutlineState State;
        public bool Enabled;
        public OutlineState PendingState;
        public bool PendingEnabled;

        // Ставится, если для Normal попросили нестандартный цвет: тогда
        // нужен собственный вариант вместо исходного материала.
        public bool ColorOverridden;

        // Габариты из bounds: нужны шейдеру для компенсации усадки силуэта
        // задних граней. Считаются один раз в BuildCache.
        public float Radius;
        public float HalfDepth;
    }

    private struct PendingChange
    {
        public int Entry;
    }

    private Entry[] _entries;
    private int _entryCount;

    private PendingChange[] _pending;
    private int _pendingCount;

    private bool _dirty;

    // Метрики для экранного оверлея в редакторе.
    private int _batchCount;
    private int _drawCalls;
    private int _skippedCount;

    // Переиспользуемый набор для подсчёта уникальных материалов.
    // Ссылаемся на сам Material, а не на GetInstanceID - он deprecated в 6000.5.
    private System.Collections.Generic.HashSet<Material> _batchSeen;
    private int _batchSeenCapacity = 256;

    public int TargetCount
    {
        get { return _targets != null ? _targets.Length : 0; }
    }

    // Включена ли экранная обводка. Рендер-фича читает это, чтобы решить,
    // добавлять ли композит-пасс. Материальная часть (hull/ink) переключается
    // отдельно - через пропсы материалов в пресете.
    public bool ScreenOutline
    {
        get { return _screenOutline; }
        set { _screenOutline = value; }
    }

    // Валидное число рендереров возможно только вместе с массивом записей.
    // После пересборки скриптов (domain reload) управляемый _entries теряется,
    // а _entryCount может остаться прежним: тогда 0 - единственное честное число.
    public int RendererCount
    {
        get { return _entries != null ? _entryCount : 0; }
    }

    // Активный менеджер. Рендер-фича берёт список отсюда, чтобы не искать
    // менеджер поиском по сцене каждый кадр.
    public static OutlineManager Active { get; private set; }

    // Отдаёт рендереры с включённым контуром в переиспользуемый список.
    // Список чистится и заполняется заново каждый кадр, поэтому переиспользуй
    // свой экземпляр List<Renderer> - новый создавать не нужно.
    public void FillOutlineRenderers(System.Collections.Generic.List<Renderer> results)
    {
        // Кэш теряется на domain reload, а _entryCount может остаться - без этой
        // проверки проход по _entries падал бы NullReference каждый кадр.
        if (_entries == null)
        {
            return;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            Entry e = _entries[i];
            if (e != null && e.Enabled && e.Renderer != null && e.Renderer.enabled)
            {
                results.Add(e.Renderer);
            }
        }
    }

    // Статик обнуляется на domain reload, а Awake в play mode повторно не
    // вызывается - поэтому восстанавливаем ссылку и на включении объекта.
    private void OnEnable()
    {
        Active = this;
    }

    private void Awake()
    {
        Active = this;
        BuildCache();

        _pending = new PendingChange[Mathf.Max(1, _pendingCapacity)];
        _pendingCount = 0;

        if (_logOnAwake)
        {
            Debug.Log("[OutlineManager] зарегистрировано рендереров: " + _entryCount +
                      ", пропущено фильтром: " + _skippedCount +
                      ", вариантов материалов: " + CountVariants(), this);
        }
    }

    // Единственное место, где строится кэш. Вызывается только из Awake и из
    // редакторской пересборки, чтобы не искать объекты в рантайме.
    public void BuildCache()
    {
        _entryCount = 0;
        _skippedCount = 0;

        // Ось взгляда камеры нужна для расчёта полуглубины габарита.
        Camera cacheCam = ResolveCamera();
        _cameraForward = cacheCam != null ? cacheCam.transform.forward : Vector3.forward;

        int capacity = 0;
        if (_targets != null)
        {
            for (int i = 0; i < _targets.Length; i++)
            {
                if (_targets[i] != null)
                {
                    capacity += _targets[i].RendererCount;
                }
            }
        }

        if (_entries == null || _entries.Length != capacity)
        {
            _entries = new Entry[Mathf.Max(1, capacity)];
        }

        if (_targets == null)
        {
            return;
        }

        for (int t = 0; t < _targets.Length; t++)
        {
            OutlineTarget target = _targets[t];
            if (target == null)
            {
                continue;
            }

            for (int r = 0; r < target.RendererCount; r++)
            {
                Renderer renderer = target.GetRenderer(r);
                if (!IsEligible(renderer))
                {
                    _skippedCount++;
                    continue;
                }

                if (_entryCount >= _entries.Length)
                {
                    break;
                }

                Entry entry = _entries[_entryCount];
                if (entry == null)
                {
                    entry = new Entry();
                    _entries[_entryCount] = entry;
                }

                entry.Owner = target;
                entry.Renderer = renderer;
                entry.Source = renderer.sharedMaterials;
                entry.Disabled = null;
                for (int s = 0; s < StateCount; s++)
                {
                    entry.Variants[s] = null;
                }

                entry.State = target.InitialState;
                entry.PendingState = entry.State;
                entry.Enabled = target.OutlineEnabled;
                entry.PendingEnabled = entry.Enabled;

                // Габариты для компенсации усадки силуэта. Радиус берём по
                // наибольшему экранному измерению, полуглубину — по проекции
                // габарита на ось взгляда камеры: именно насколько «задняя»
                // поверхность уходит от фронтальной, настолько и схлопывается
                // силуэт задних граней.
                Bounds b = renderer.bounds;
                entry.Radius = Mathf.Max(0.01f, Mathf.Max(b.extents.x, b.extents.y));
                Vector3 fwd = _cameraForward;
                entry.HalfDepth = Mathf.Max(
                    0.01f,
                    b.extents.x * Mathf.Abs(fwd.x)
                  + b.extents.y * Mathf.Abs(fwd.y)
                  + b.extents.z * Mathf.Abs(fwd.z));

                _entryCount++;
            }
        }

        // Начальное состояние применяем сразу, до первого кадра.
        for (int i = 0; i < _entryCount; i++)
        {
            ApplyState(_entries[i], i);
        }

        RecountBatches();
    }

    // ---------------------------------------------------------------- API

    public void SetState(OutlineTarget target, OutlineState state)
    {
        if (_entries == null)
        {
            return;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            if (_entries[i].Owner == target)
            {
                Enqueue(i, state);
            }
        }
    }

    public void SetOutlineEnabled(OutlineTarget target, bool enabled)
    {
        if (_entries == null)
        {
            return;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            if (_entries[i].Owner == target)
            {
                Enqueue(i, _entries[i].PendingState);
                _entries[i].PendingEnabled = enabled;
                _dirty = true;
            }
        }
    }

    // Перекрашивает обводку конкретного объекта поверх текущего состояния.
    public void SetOutlineColor(OutlineTarget target, Color color)
    {
        if (_entries == null)
        {
            return;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            Entry entry = _entries[i];
            if (entry.Owner != target || !entry.Enabled)
            {
                continue;
            }

            OutlineStyle style = GetStyle(entry.PendingState);
            style.Color = color;

            // Помечаем объект, чтобы GetVariant не вернул исходный материал.
            entry.ColorOverridden = true;

            Material[] mats = GetVariant(entry, entry.PendingState, style, i);
            for (int m = 0; m < mats.Length; m++)
            {
                // Исходный материал трогать нельзя - он общий ассет.
                if (mats[m] != null && !ReferenceEquals(mats[m], entry.Source[m]))
                {
                    mats[m].SetColor(OutlineColorId, color);
                }
            }

            if (!ReferenceEquals(mats, entry.Renderer.sharedMaterials))
            {
                entry.Renderer.sharedMaterials = mats;
            }
        }

        RecountBatches();
    }

    public OutlineState GetState(OutlineTarget target)
    {
        if (_entries == null)
        {
            return OutlineTarget.OutlineState.Normal;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            if (_entries[i].Owner == target)
            {
                return _entries[i].State;
            }
        }

        return OutlineTarget.OutlineState.Normal;
    }

    public bool IsOutlineEnabled(OutlineTarget target)
    {
        if (_entries == null)
        {
            return false;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            if (_entries[i].Owner == target)
            {
                return _entries[i].Enabled;
            }
        }

        return false;
    }

    // ------------------------------------------------------ фильтрация

    // Проверка выполняется только при построении кэша (Awake), не в кадре.
    private bool IsEligible(Renderer renderer)
    {
        if (renderer == null)
        {
            return false;
        }

        // Частицы рисуются аддитивно и без depth write - обводка там не нужна.
        if (renderer is ParticleSystemRenderer)
        {
            return false;
        }

        if (renderer.GetComponentInParent<Canvas>() != null)
        {
            return false;
        }

        Bounds bounds = renderer.bounds;
        float maxAxis = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (maxAxis > _maxObjectSize)
        {
            return false;
        }

        Material[] mats = renderer.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            Material mat = mats[i];
            if (mat == null)
            {
                continue;
            }

            // Прозрачные материалы (очередь 3000+) исключаем полностью.
            if (mat.renderQueue >= 3000)
            {
                return false;
            }

            // URP-материалы помечают прозрачность флагом _Surface.
            if (mat.HasProperty(SurfaceId) && mat.GetFloat(SurfaceId) > 0.5f)
            {
                return false;
            }

            // Материал сам отказался от hull-обводки: плоские карточки листвы,
            // окружение. Для них инвертированная оболочка дала бы двоение, а не
            // контур, поэтому уважаем решение шейдера и не тратим на них слот.
            if (mat.HasProperty(OutlineOffId) && mat.IsKeywordEnabled("_OUTLINE_OFF"))
            {
                return false;
            }
        }

        return true;
    }

    // ------------------------------------------------------- очередь

    private void Enqueue(int entryIndex, OutlineState state)
    {
        if (_entries == null || _entryCount == 0)
        {
            return;
        }

        _entries[entryIndex].PendingState = state;
        _dirty = true;

        if (_pending == null)
        {
            return;
        }

        if (_pendingCount < _pending.Length)
        {
            PendingChange change = new PendingChange();
            change.Entry = entryIndex;
            _pending[_pendingCount] = change;
            _pendingCount++;
        }
        else if (_pendingCount == _pending.Length)
        {
            // Переполнение: применяем накопленное сразу, чтобы не терять запрос.
            Flush();
        }
    }

    private void LateUpdate()
    {
        if (_dirty || _pendingCount > 0)
        {
            Flush();
        }
    }

    // Одна централизованная точка применения всех заявок за кадр.
    private void Flush()
    {
        for (int i = 0; i < _pendingCount; i++)
        {
            int index = _pending[i].Entry;
            if (index >= 0 && index < _entryCount)
            {
                ApplyState(_entries[index], index);
            }
        }

        _pendingCount = 0;
        _dirty = false;
    }

    private void ApplyState(Entry entry, int index)
    {
        if (entry.State == entry.PendingState && entry.Enabled == entry.PendingEnabled)
        {
            return;
        }

        entry.State = entry.PendingState;
        entry.Enabled = entry.PendingEnabled;

        Material[] target;
        if (!entry.Enabled)
        {
            target = GetDisabledVariant(entry);
        }
        else
        {
            // Индекс записи служит сидом: разводит объекты по фазе пульса.
            target = GetVariant(entry, entry.State, GetStyle(entry.State), index);
        }

        if (target != null)
        {
            entry.Renderer.sharedMaterials = target;
        }

        RecountBatches();
    }

    private OutlineStyle GetStyle(OutlineState state)
    {
        switch (state)
        {
            case OutlineState.Blocked:
                return _blockedStyle;
            case OutlineState.Highlighted:
                return _highlightedStyle;
            default:
                return _normalStyle;
        }
    }

    // Возвращает готовый массив материалов для состояния, создавая вариант
    // один раз и кэшируя его навсегда.
    private Material[] GetVariant(Entry entry, OutlineState state, OutlineStyle style, int seed)
    {
        int slot = (int)state;

        // Обычное состояние без перекраски - это исходный материал,
        // дополнительных материалов в сцене не появляется.
        if (state == OutlineState.Normal && !entry.ColorOverridden)
        {
            entry.Variants[slot] = entry.Source;
            return entry.Source;
        }

        Material[] cached = entry.Variants[slot];
        if (cached == null)
        {
            cached = BuildVariant(entry.Source, style, seed, entry.Radius, entry.HalfDepth);
            entry.Variants[slot] = cached;
        }

        return cached;
    }

    // Вариант без обводки: копия исходных материалов с _OutlineOn = 0.
    private Material[] GetDisabledVariant(Entry entry)
    {
        if (entry.Disabled != null)
        {
            return entry.Disabled;
        }

        Material[] mats = entry.Source;
        Material[] copies = new Material[mats.Length];
        for (int i = 0; i < mats.Length; i++)
        {
            Material src = mats[i];
            if (src == null)
            {
                copies[i] = null;
                continue;
            }

            Material copy = new Material(src);
            copy.name = src.name + "_NoOutline";
            if (copy.HasProperty(OutlineOnId))
            {
                copy.SetFloat(OutlineOnId, 0f);
            }

            copies[i] = copy;
        }

        entry.Disabled = copies;
        return copies;
    }

    private Material[] BuildVariant(Material[] source, OutlineStyle style, int seed, float radius, float halfDepth)
    {
        Material[] result = new Material[source.Length];
        for (int i = 0; i < source.Length; i++)
        {
            Material src = source[i];
            if (src == null)
            {
                result[i] = null;
                continue;
            }

            Material copy = new Material(src);
            copy.name = src.name + "_OutlineVariant";
            copy.enableInstancing = src.enableInstancing;

            if (copy.HasProperty(OutlineColorId))
            {
                copy.SetColor(OutlineColorId, style.Color);
            }

            if (copy.HasProperty(PulseMinWidthId))
            {
                copy.SetFloat(PulseMinWidthId, style.WidthMin);
            }

            if (copy.HasProperty(PulseMaxWidthId))
            {
                copy.SetFloat(PulseMaxWidthId, style.WidthMax);
            }

            if (copy.HasProperty(PulseAmountId))
            {
                copy.SetFloat(PulseAmountId, style.PulseAmount);
            }

            if (copy.HasProperty(PulseSpeedId))
            {
                // Сид разводит объекты по фазе, чтобы контур дышал не синхронно.
                copy.SetFloat(PulseSeedId, Mathf.Abs(seed % 997) * 0.137f);
                copy.SetFloat(PulseSpeedId, style.PulseSpeed);
            }

            if (copy.HasProperty(FillOpacityId))
            {
                copy.SetFloat(FillOpacityId, style.FillOpacity);
            }

            if (copy.HasProperty(OutlineOnId))
            {
                copy.SetFloat(OutlineOnId, 1f);
            }

            // Габариты объекта нужны шейдеру для компенсации усадки силуэта.
            // Обводка строится по ЗАДНИМ граням, а под перспективой задняя
            // поверхность проецируется меньше фронтальной, и тонкий хулл целиком
            // уходит внутрь тела, где его съедает depth-тест. Шейдер раздувает хулл
            // ровно настолько, насколько силуэт «схлопнулся». Радиус и полуглубина
            // берутся из bounds, поэтому ящик и персонаж получают свою поправку.
            if (copy.HasProperty(OutlineRadiusId) && copy.HasProperty(OutlineHalfDepthId))
            {
                copy.SetFloat(OutlineRadiusId, radius);
                copy.SetFloat(OutlineHalfDepthId, halfDepth);
            }

            result[i] = copy;
        }

        return result;
    }

    // ------------------------------------------------------- метрики

    private void RecountBatches()
    {
        if (_entries == null)
        {
            return;
        }

        // Реальные draw calls в рантайме не читаются дёшево; здесь считаем
        // число уникальных материалов - надёжный прокси для батчей SRP Batcher.
        // HashSet переиспользуется, иначе каждая смена состояния давала бы GC.
        if (_batchSeen == null)
        {
            _batchSeen = new System.Collections.Generic.HashSet<Material>(_batchSeenCapacity);
        }

        _batchSeen.Clear();
        int draw = 0;

        for (int i = 0; i < _entryCount; i++)
        {
            Entry entry = _entries[i];
            Material[] mats = entry.Renderer.sharedMaterials;
            for (int m = 0; m < mats.Length; m++)
            {
                if (mats[m] != null)
                {
                    _batchSeen.Add(mats[m]);
                    draw++;
                }
            }
        }

        _batchCount = _batchSeen.Count;

        // Каждый рендерер с обводкой рисует базовый проход + два outline-pass.
        int outlined = 0;
        for (int i = 0; i < _entryCount; i++)
        {
            if (_entries[i].Enabled)
            {
                outlined++;
            }
        }

        _drawCalls = draw + outlined * 2;
    }

    private int CountVariants()
    {
        if (_entries == null)
        {
            return 0;
        }

        int count = 0;
        for (int i = 0; i < _entryCount; i++)
        {
            Entry entry = _entries[i];
            for (int s = 0; s < StateCount; s++)
            {
                if (entry.Variants[s] != null)
                {
                    count++;
                }
            }

            if (entry.Disabled != null)
            {
                count++;
            }
        }

        return count;
    }

    public int BatchCount
    {
        get { return _batchCount; }
    }

    public int DrawCallCount
    {
        get { return _drawCalls; }
    }

    public int SkippedCount
    {
        get { return _skippedCount; }
    }

    // Экранный оверлей только для редактора/отладки, в сборку не попадает.
    private void OnGUI()
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
        {
            return;
        }

        string text = "OutlineManager\n" +
                      "  targets: " + TargetCount + "\n" +
                      "  renderers: " + RendererCount + "\n" +
                      "  skipped: " + _skippedCount + "\n" +
                      "  batches (прокси): " + _batchCount + "\n" +
                      "  drawCalls (оценка): " + _drawCalls;

        GUI.Label(new Rect(10f, 10f, 420f, 120f), text);
#endif
    }


    // Снимок трёх стилей обводки (Normal/Blocked/Highlighted) для пресетов стиля.
    public OutlineStyle[] GetStyles()
    {
        return new[] { _normalStyle, _blockedStyle, _highlightedStyle };
    }

    // Применяет три стиля обводки и пересобирает варианты материалов, чтобы
    // новые цвета/ширины вступили в силу без пересборки сцены.
    public void SetStyles(OutlineStyle[] styles)
    {
        if (styles == null || styles.Length < StateCount)
        {
            return;
        }

        _normalStyle = styles[0];
        _blockedStyle = styles[1];
        _highlightedStyle = styles[2];

        RefreshVariants();
    }

    // Варианты кэшируют ЦВЕТ и ШИРИНУ стиля, поэтому после смены стиля кэш нужно
    // обнулить и переприменить состояние каждого объекта.
    private void RefreshVariants()
    {
        // В edit mode Awake не вызывался - строим кэш на месте.
        if (_entries == null)
        {
            BuildCache();
        }

        if (_entries == null)
        {
            return;
        }

        for (int i = 0; i < _entryCount; i++)
        {
            Entry entry = _entries[i];
            if (entry == null)
            {
                continue;
            }

            for (int s = 0; s < StateCount; s++)
            {
                Material[] cached = entry.Variants[s];
                if (cached != null && cached != entry.Source)
                {
                    for (int m = 0; m < cached.Length; m++)
                    {
                        SafeDestroy(cached[m]);
                    }
                }

                entry.Variants[s] = null;
            }
        }

        for (int i = 0; i < _entryCount; i++)
        {
            Entry entry = _entries[i];
            if (entry == null || entry.Renderer == null)
            {
                continue;
            }

            Material[] target = entry.Enabled
                ? GetVariant(entry, entry.State, GetStyle(entry.State), i)
                : GetDisabledVariant(entry);

            if (target != null)
            {
                entry.Renderer.sharedMaterials = target;
            }
        }

        RecountBatches();
    }

    private static void SafeDestroy(Material material)
    {
        if (material == null)
        {
            return;
        }

        if (Application.isPlaying)
        {
            UnityEngine.Object.Destroy(material);
        }
        else
        {
            UnityEngine.Object.DestroyImmediate(material);
        }
    }
}