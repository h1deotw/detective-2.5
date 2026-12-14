using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

// Ищет ближайший интерактивный объект в радиусе игрока, рисует ЕДИНУЮ подсказку [E]
// чуть выше объекта и по нажатию E запускает взаимодействие. Объекты берутся из реестра
// InteractableEvent, поиск по сцене не используется. Подсказка одна на всю игру —
// предметы и NPC выглядят одинаково.
[DefaultExecutionOrder(-50)]
public class PlayerInteractor : MonoBehaviour
{
    public static PlayerInteractor Instance { get; private set; }

    [Header("Ввод")]
    [SerializeField] private Key _interactKey = Key.E;

    [Header("Поиск цели")]
    [Tooltip("Радиус, в котором ищется интерактивный объект вокруг игрока.")]
    [SerializeField] private float _radius = 3f;

    [Tooltip("Как часто (сек) пересчитывать ближайший объект. Поиск каждый кадр не нужен.")]
    [SerializeField] private float _searchInterval = 0.1f;

    [Tooltip("Автоматически создавать объект-интерактор, если его нет в сцене.")]
    [SerializeField] private bool _autoCreate = true;

    [Header("Подсказка")]
    [Tooltip("Префикс подсказки; подставляется перед меткой объекта.")]
    [SerializeField] private string _promptPrefix = "[E] ";

    [Tooltip("Зазор над верхней гранью объекта, в мировых единицах.")]
    [SerializeField] private float _promptGap = 0.25f;

    [Tooltip("Высота текста подсказки в мировых единицах.")]
    [SerializeField] private float _promptSize = 0.22f;

    [SerializeField] private Color _promptColor = new Color(0.92f, 0.92f, 0.88f, 1f);
    [SerializeField] private int _promptSortingOrder = 10;

    private Transform _player;
    private IInteractable _focused;
    private bool _inputBlocked;

    private TextMeshPro _prompt;
    private Camera _camera;
    private readonly List<Renderer> _focusRenderers = new List<Renderer>(8);
    private float _nextSearchTime;
    private float _nextPlayerSearchTime;

    public IInteractable Focused => _focused;
    public bool InputBlocked => _inputBlocked;

    public static void EnsureExists()
    {
        if (Instance != null) return;
        new GameObject("[PlayerInteractor]").AddComponent<PlayerInteractor>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        EnsureExists();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }
        Instance = this;
        _camera = Camera.main;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (_prompt != null) Destroy(_prompt.gameObject);
    }

    // Блокировка ввода на время диалога: цель и подсказка гаснут, E не срабатывает.
    public void SetInputBlocked(bool blocked)
    {
        _inputBlocked = blocked;
        if (blocked) SetFocus(null);
    }

    // Ссылка на цель может устареть: объект уничтожили (например, подобрали предмет),
    // а интерфейс не даёт сравнить её с null как UnityEngine.Object — проверяем явно.
    private static bool IsAlive(IInteractable target)
    {
        if (target == null) return false;
        if (target is Object unityObject) return unityObject != null;
        return true;
    }

    private void Update()
    {
        // Сброс мёртвой цели до любых обращений к ней: иначе на следующем кадре
        // до перерасчёта ближайшего объекта получим MissingReferenceException.
        if (_focused != null && !IsAlive(_focused)) SetFocus(null);

        if (_inputBlocked)
        {
            SetFocus(null);
            return;
        }

        // Пауза: подсказка и E не работают, пока открыт модальный экран.
        if (UiInputLock.Blocked)
        {
            SetFocus(null);
            return;
        }

        if (!ResolvePlayer())
        {
            SetFocus(null);
            return;
        }

        // Ближайший объект пересчитываем не чаще указанного интервала: игрок
        // движется плавно, а перебор реестра каждый кадр ничего не добавляет.
        if (Time.unscaledTime >= _nextSearchTime)
        {
            _nextSearchTime = Time.unscaledTime + Mathf.Max(0.02f, _searchInterval);
            SetFocus(FindNearest());
        }

        if (_focused == null || !_focused.CanInteract) return;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard[_interactKey].wasPressedThisFrame)
        {
            InteractableEvent.RaiseInteracted(_focused);
            _focused.Interact();
        }
    }

    private void LateUpdate()
    {
        if (_focused != null && !IsAlive(_focused))
        {
            SetFocus(null);
            return;
        }

        if (_prompt == null || !_prompt.gameObject.activeSelf || _focused == null) return;

        if (_camera == null) _camera = Camera.main;
        if (_camera == null) return;

        // Подсказка всегда над объектом и лицом к камере.
        _prompt.transform.position = GetPromptPosition();
        _prompt.transform.rotation = _camera.transform.rotation;
    }

    // Игрок ищется не чаще интервала поиска, пока не найден; дальше ссылка кэшируется.
    private bool ResolvePlayer()
    {
        if (_player != null) return true;
        if (Time.unscaledTime < _nextPlayerSearchTime) return false;

        _nextPlayerSearchTime = Time.unscaledTime + 0.5f;
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null) _player = controller.transform;
        return _player != null;
    }

    private IInteractable FindNearest()
    {
        IInteractable best = null;
        float bestSqr = _radius * _radius;

        var active = InteractableEvent.Active;
        for (int i = 0; i < active.Count; i++)
        {
            IInteractable candidate = active[i];
            if (candidate == null || !candidate.CanInteract || candidate.Transform == null) continue;

            float sqr = (candidate.Transform.position - _player.position).sqrMagnitude;
            if (sqr <= bestSqr)
            {
                bestSqr = sqr;
                best = candidate;
            }
        }
        return best;
    }

    private void SetFocus(IInteractable target)
    {
        if (ReferenceEquals(_focused, target)) return;
        _focused = target;

        // Рендерики собираем только при смене цели, в переиспользуемый список —
        // без аллокации массива на каждое переключение.
        _focusRenderers.Clear();
        if (target != null && target.Transform != null)
        {
            target.Transform.GetComponentsInChildren(false, _focusRenderers);
        }

        UpdatePrompt();
        InteractableEvent.RaiseFocusChanged(target);
    }

    private void UpdatePrompt()
    {
        bool show = _focused != null && _focused.CanInteract;
        if (show && _prompt == null) BuildPrompt();
        if (_prompt == null) return;

        if (show)
        {
            _prompt.text = _promptPrefix + _focused.Prompt;
            _prompt.transform.position = GetPromptPosition();
        }
        _prompt.gameObject.SetActive(show);
    }

    // Верхняя грань объекта: берём максимум по всем рендерикам, чтобы подсказка
    // висела чуть выше головы NPC или над предметом.
    private Vector3 GetPromptPosition()
    {
        Vector3 position = _focused.Transform.position;
        float top = position.y;

        if (_focusRenderers.Count > 0)
        {
            for (int i = 0; i < _focusRenderers.Count; i++)
            {
                Renderer renderer = _focusRenderers[i];
                if (renderer == null) continue;

                float rendererTop = renderer.bounds.max.y;
                if (rendererTop > top) top = rendererTop;
            }
        }

        position.y = top + _promptGap;
        return position;
    }

    private void BuildPrompt()
    {
        var go = new GameObject("InteractPrompt");
        _prompt = go.AddComponent<TextMeshPro>();
        _prompt.fontSize = _promptSize;
        _prompt.color = _promptColor;
        _prompt.alignment = TextAlignmentOptions.Center;
        _prompt.enableWordWrapping = false;
        _prompt.sortingOrder = _promptSortingOrder;
        go.SetActive(false);
    }
}
