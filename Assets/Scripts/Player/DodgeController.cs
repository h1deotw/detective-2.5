using UnityEngine;
using UnityEngine.InputSystem;

// Уворот игрока: по Space — резкий рывок влево/вправо относительно камеры.
// Работает как в Silver Pine: короткий дэш с неуязвимостью; во время рывка
// обычное управление отключается. Уворот НЕ срабатывает, если игрок идёт
// «в глубь экрана» (W/S), — только чисто боковое движение.
[RequireComponent(typeof(PlayerController))]
public class DodgeController : MonoBehaviour
{
    [Header("Уворот")]
    [Tooltip("Длительность рывка (сек).")]
    [SerializeField, Min(0.05f)] private float _duration = 0.35f;

    [Tooltip("Дистанция рывка (м).")]
    [SerializeField, Min(0.1f)] private float _distance = 3.2f;

    [Tooltip("Перезарядка между уворотами (сек).")]
    [SerializeField, Min(0f)] private float _cooldown = 0.5f;

    [Tooltip("Стоимость рывка в очках выносливости (дороже секунды бега).")]
    [SerializeField, Min(0f)] private float _staminaCost = 25f;

    [Tooltip("Неуязвимость во время рывка. По спеке П4 кадров неуязвимости нет.")]
    [SerializeField] private bool _invulnerableDuringDodge = false;

    [Tooltip("Направление уворота при отсутствии бокового ввода: вправо или влево (true — вправо).")]
    [SerializeField] private bool _defaultRight = true;

    private PlayerController _controller;
    private PlayerStamina _stamina;
    private DodgeLogic _logic;
    private Transform _cam;
    private float _cooldownUntil;

    // Читает PlayerHealth, чтобы включить кадры неуязвимости.
    public bool IsInvulnerable { get; private set; }

    private void Awake()
    {
        EnsureInitialized();
    }

    // Ленивая инициализация: компонент могут добавить после загрузки сцены (Bootstrap)
    // или включать объект позже, поэтому Update не должен падать, если Awake ещё не отработал.
    private void EnsureInitialized()
    {
        if (_controller == null) _controller = GetComponent<PlayerController>();
        if (_stamina == null) _stamina = GetComponent<PlayerStamina>();
        if (_logic == null) _logic = new DodgeLogic(_duration, _distance);
        if (_cam == null && Camera.main != null) _cam = Camera.main.transform;
    }

    // Само-вешается на игрока при загрузке сцены — сцену и префабы не правим.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null && controller.GetComponent<DodgeController>() == null)
            controller.gameObject.AddComponent<DodgeController>();
    }

    private void Start()
    {
        EnsureInitialized();
    }

    private void Update()
    {
        // Страховка от NRE: без инициализированных ссылок и логики уворот не считаем.
        if (_logic == null || _controller == null)
        {
            EnsureInitialized();
            if (_logic == null || _controller == null) return;
        }

        if (_logic.IsActive)
        {
            _controller.AddExternalDelta(_logic.Tick(Time.deltaTime));
            if (!_logic.IsActive)
            {
                _controller.EndExternalMove();
                IsInvulnerable = false;
            }
            return;
        }

        // Движение сейчас внешнее (подбор, рестарт) — свой уворот не начинаем.
        if (_controller.IsExternallyControlled) return;
        if (UiInputLock.Blocked) return;
        if (Keyboard.current == null) return;
        if (!Keyboard.current.spaceKey.wasPressedThisFrame) return;
        if (Time.time < _cooldownUntil) return;

        Vector2 input = ReadInput();
        // Запрещено уворачиваться при движении в глубь экрана / назад (W/S).
        if (Mathf.Abs(input.y) > 0.01f) return;

        Vector3 dir = ResolveDirection(input);
        if (dir.sqrMagnitude < 0.0001f) return;

        // Рывок стоит выносливости; не хватает — рывка нет.
        if (_stamina == null) _stamina = GetComponent<PlayerStamina>();
        if (_stamina != null && !_stamina.TrySpend(_staminaCost)) return;

        _controller.BeginExternalMove();
        _logic.Start(dir);
        _cooldownUntil = Time.time + _cooldown;
        IsInvulnerable = _invulnerableDuringDodge;

        // Сразу продвигаем первый шаг, чтобы рывок начался в этот же кадр.
        _controller.AddExternalDelta(_logic.Tick(Time.deltaTime));
        if (!_logic.IsActive)
        {
            _controller.EndExternalMove();
            IsInvulnerable = false;
        }
    }

    private static Vector2 ReadInput()
    {
        float h = 0f;
        float v = 0f;
        if (Keyboard.current.aKey.isPressed) h -= 1f;
        if (Keyboard.current.dKey.isPressed) h += 1f;
        if (Keyboard.current.wKey.isPressed) v += 1f;
        if (Keyboard.current.sKey.isPressed) v -= 1f;
        return new Vector2(h, v);
    }

    // Направление рывка — вбок относительно камеры. При отсутствии ввода берём сторону по умолчанию.
    private Vector3 ResolveDirection(Vector2 input)
    {
        Vector3 right = _cam != null ? _cam.right : transform.right;
        right.y = 0f;
        if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
        right.Normalize();

        float side = Mathf.Abs(input.x) > 0.01f ? Mathf.Sign(input.x) : (_defaultRight ? 1f : -1f);
        return right * side;
    }
}
