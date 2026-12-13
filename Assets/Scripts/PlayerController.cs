using UnityEngine;
using UnityEngine.InputSystem;

// Скрипт управления игроком: отвечает за передвижение (ходьба/бег),
// поворот модели, гравитацию, прилипание к земле, движение вместе с
// платформой и ограничение позиции в границах площадки.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    // ===== РАЗДЕЛ "ДВИЖЕНИЕ" =====
    [Header("Движение")]
    [InspectorName("Скорость ходьбы")]
    [Tooltip("Скорость движения персонажа при ходьбе (м/с). Задаётся в инспекторе — значение из сцены по умолчанию 2.5.")]
    public float walkSpeed = 3f;

    [InspectorName("Скорость бега")]
    [Tooltip("Скорость движения персонажа при беге (зажата левая клавиша Shift и есть выносливость). По умолчанию в сцене 4.")]
    public float runSpeed = 6f;

    [InspectorName("Скорость приседа")]
    [Tooltip("Скорость движения в приседе (зажат левый Ctrl).")]
    public float crouchSpeed = 1.5f;

    [InspectorName("Плавность поворота")]
    [Tooltip("Время плавного поворота модели в сторону движения. Чем меньше — тем резче поворот.")]
    public float turnSmoothTime = 0.1f;

    // ===== РАЗДЕЛ "ГРАВИТАЦИЯ" =====
    [Header("Гравитация")]
    [InspectorName("Сила гравитации")]
    [Tooltip("Значение ускорения свободного падения (отрицательное — вниз). По умолчанию в сцене -2.")]
    public float gravity = -20f;

    [InspectorName("Дистанция проверки земли")]
    [Tooltip("Как далеко под ногами ищется земля для прилипания. Если пол ближе этого расстояния — персонаж прижимается вниз.")]
    public float groundCheckDistance = 0.3f;

    [InspectorName("Сила прилипания к земле")]
    [Tooltip("Сила, с которой персонаж притягивается вниз при приземлении, чтобы капсула не 'прыгала' на выпуклостях.")]
    public float groundStickForce = 20f;

    // ===== РАЗДЕЛ "ГРАНИЦЫ ПЛАТФОРМЫ" =====
    [Header("Границы платформы")]
    [InspectorName("Границы платформы")]
    [Tooltip("Прямоугольная область (Bounds), за которую персонаж не может выйти. Заполняется автоматически из объекта Ground при старте.")]
    public Bounds platformBounds;

    // Обязательные/внутренние компоненты (не показываются в инспекторе):
    CharacterController cc;        // Движение через физику-капсулу
    Animator anim;                 // Анимации персонажа
    Transform cam;                 // Ссылка на камеру (для направления движения от камеры)
    Transform currentPlatform;     // Платформа, на которой сейчас стоит игрок
    Vector3 lastPlatformPosition;  // Позиция платформы в прошлом кадре (для расчёта сдвига)
    float turnSmooth;              // Аккумулятор сглаживания поворота (для SmoothDampAngle)
    float verticalVelocity;        // Текущая вертикальная скорость (гравитация)
    float currentSpeed;            // Текущая скорость со сглаживанием разгона

    // Уворот: пока true, ввод не обрабатывается, а горизонталь задаёт внешний код (DodgeController).
    bool _dodgeOverride;
    Vector3 _dodgeDelta;

    // Шаги: накапливаем пройденный путь и периодически публикуем шум (для врагов-заражённых).
    [Header("Шум шагов")]
    [Tooltip("Радиус слышимости шагов (м). Бег слышно дальше ходьбы.")]
    [SerializeField, Min(0f)] private float _walkNoiseRadius = 8f;
    [Tooltip("Множитель радиуса шума при беге.")]
    [SerializeField, Min(1f)] private float _runNoiseMultiplier = 2f;
    [Tooltip("Дистанция между шагами (м), после которой публикуется шум.")]
    [SerializeField, Min(0.1f)] private float _stepDistance = 1.6f;
    float _stepAccumulator;

    // Звук шагов: громкость ходьбы/бега и небольшой разброс высоты, чтобы шаги не «долбили» одинаково.
    [Header("Звук шагов")]
    [SerializeField, Range(0f, 1f)] private float _stepVolume = 0.35f;
    [SerializeField, Range(0f, 1f)] private float _runStepVolume = 0.5f;
    [SerializeField, Range(0f, 0.5f)] private float _stepPitchVariation = 0.08f;

    // Режимы движения подключаются позднее через bootstrap.
    private CrouchController _crouch;
    private PlayerStamina _stamina;
    private PlayerModelSwitcher _modelSwitcher;

    // Включает/выключает управление на время внешнего рывка (уворот).
    public void BeginExternalMove() => _dodgeOverride = true;

    public void EndExternalMove()
    {
        _dodgeOverride = false;
        _dodgeDelta = Vector3.zero;
    }

    // Задаёт разовое горизонтальное смещение на текущий кадр (в метрах).
    public void AddExternalDelta(Vector3 delta) => _dodgeDelta += delta;

    public bool IsExternallyControlled => _dodgeOverride;

    void Start()
    {
        // Получаем нужные компоненты один раз при старте
        cc = GetComponent<CharacterController>();
        anim = GetComponentInChildren<Animator>();
        cam = Camera.main.transform;
        _crouch = GetComponent<CrouchController>();
        _stamina = GetComponent<PlayerStamina>();
        _modelSwitcher = GetComponent<PlayerModelSwitcher>();
        Cursor.lockState = CursorLockMode.Locked; // прячем курсор

        // Автоопределение границ площадки по объекту "Ground"
        // (сначала пробуем взять коллайдер, если его нет — рендерер)
        var ground = GameObject.Find("Ground");
        if (ground != null)
        {
            var col = ground.GetComponent<Collider>();
            if (col != null) platformBounds = col.bounds;
            else
            {
                var rend = ground.GetComponent<Renderer>();
                if (rend != null) platformBounds = rend.bounds;
            }
        }
        // Чуть поджимаем границы на радиус капсулы, чтобы персонаж не маячил краем капсулы на самом краю площадки.
        // (платформа может быть чуть больше видимой геометрии).
        platformBounds.Expand(new Vector3(
            -(cc.radius + 0.1f) * 2f,
            0f,
            -(cc.radius + 0.1f) * 2f
        ));
    }

    public void SetPlatformBounds(Collider collider)
    {
        if (collider != null)
        {
            platformBounds = collider.bounds;
        }
    }

    public void SetPlatformBounds(Bounds bounds)
    {
        platformBounds = bounds;
    }

    void Update()
    {
        // Если стоим на движущейся платформе — перемещаем персонажа вместе с ней
        FollowMovingPlatform();

        // Свежий аниматор: модель могла быть переключена через PlayerModelSwitcher,
        // поэтому каждый кадр берём текущую модель, а не кэшированную ссылку.
        if (_modelSwitcher != null && _modelSwitcher.ModelAnimator != null)
            anim = _modelSwitcher.ModelAnimator;

        // Читаем ввод с клавиатуры (WASD), присед (Ctrl) и запрос бега (Shift).
        Vector2 input = GetInput();
        bool crouching = _crouch != null && _crouch.IsCrouching;
        bool moveRequested = input.sqrMagnitude > 0.01f;
        bool sprintHeld = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        bool running = moveRequested && !crouching && sprintHeld &&
                       (_stamina == null || _stamina.CanRun);

        // Во время уворота управление внешнее: ввод игнорируем, но гравитацию и границы держим.
        if (_dodgeOverride)
        {
            input = Vector2.zero;
            moveRequested = false;
            running = false;
            currentSpeed = 0f;
        }

        // Выносливость тратится только в кадрах реального бега.
        if (_stamina != null) _stamina.SetSprinting(running);

        // Направление движения относительно камеры (вперёд = куда смотрит камера)
        Vector3 moveDir = GetCameraRelativeDirection(input);
        // Целевая скорость: бег / присед / ходьба / остановка, затем плавно к ней разгоняемся
        float targetSpeed = moveRequested
            ? (crouching ? crouchSpeed : (running ? runSpeed : walkSpeed))
            : 0f;
        currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, Time.deltaTime * 10f);

        // Поворот модели в сторону движения (только по оси Y, плавно)
        if (moveDir.sqrMagnitude > 0.01f)
        {
            float angle = Mathf.Atan2(moveDir.x, moveDir.z) * Mathf.Rad2Deg;
            float smoothAngle = Mathf.SmoothDampAngle(transform.eulerAngles.y, angle, ref turnSmooth, turnSmoothTime);
            transform.rotation = Quaternion.Euler(0f, smoothAngle, 0f);
        }

        // Гравитация + прилипание к земле
        ApplyGravity();
        StickToGround();

        // Итоговая скорость с вертикальной составляющей, двигаем капсулу
        Vector3 velocity = new Vector3(moveDir.x * currentSpeed, verticalVelocity, moveDir.z * currentSpeed);
        velocity += _dodgeDelta / Mathf.Max(Time.deltaTime, 0.0001f);
        cc.Move(velocity * Time.deltaTime);
        _dodgeDelta = Vector3.zero;

        // Не даём выйти за границы платформы
        ClampToBounds();

        // Шаги: накапливаем путь и публикуем шум, на который реагируют враги.
        EmitFootsteps(moveDir, running);

        // Прокидываем скорость в аниматор (1 = бег, 0.5 = ходьба, 0 = стоп)
        if (anim != null)
        {
            float animSpeed = moveRequested
                ? (crouching ? 0.35f : (running ? 1f : 0.5f))
                : 0f;
            anim.SetFloat("Speed", animSpeed, 0.15f, Time.deltaTime);
        }
    }

    // Внешнее управление скоростью анимации (например, при открытии инвентаря).
    // Нужно, чтобы персонаж не «зависал» на бегу, когда контроллер выключен.
    public void SetAnimationSpeed(float value)
    {
        if (_modelSwitcher != null && _modelSwitcher.ModelAnimator != null) anim = _modelSwitcher.ModelAnimator;
        if (anim == null) anim = GetComponentInChildren<Animator>();
        if (anim != null) anim.SetFloat("Speed", value);
    }

    // Ввод: WASD -> вектор (h, v). W вперёд(+), S назад(-), A влево(-), D вправо(+).
    Vector2 GetInput()
    {
        if (Keyboard.current == null) return Vector2.zero;

        float h = 0f;
        float v = 0f;
        if (Keyboard.current.aKey.isPressed) h -= 1f;
        if (Keyboard.current.dKey.isPressed) h += 1f;
        if (Keyboard.current.wKey.isPressed) v += 1f;
        if (Keyboard.current.sKey.isPressed) v -= 1f;

        // Блокировка по осям: приоритет у глубины (W/S). Если зажаты W/S,
        // A/D игнорируются — движение строго вперёд/назад.
        if (Mathf.Abs(v) > 0.01f)
            return new Vector2(0f, Mathf.Clamp(v, -1f, 1f));
        else
            return new Vector2(Mathf.Clamp(h, -1f, 1f), 0f);
    }

    // Переводит ввод в мировое направление относительно камеры:
    // fwd/right = направления камеры (без наклона по Y), комбинируем с вводом.
    Vector3 GetCameraRelativeDirection(Vector2 input)
    {
        Vector3 fwd = cam.forward;
        Vector3 right = cam.right;
        fwd.y = 0f;
        right.y = 0f;
        fwd.Normalize();
        right.Normalize();
        return (fwd * input.y + right * input.x).normalized;
    }

    // Публикует шум шагов, когда игрок прошёл достаточное расстояние. Бег «звонче» ходьбы.
    void EmitFootsteps(Vector3 moveDir, bool running)
    {
        if (moveDir.sqrMagnitude < 0.01f || currentSpeed < 0.1f) return;

        _stepAccumulator += currentSpeed * Time.deltaTime;
        if (_stepAccumulator < _stepDistance) return;

        _stepAccumulator = 0f;
        float radius = _walkNoiseRadius * (running ? _runNoiseMultiplier : 1f);
        NoiseEvent.Publish(transform.position, radius, gameObject);

        // Звук шага: бег — свой клип громче, ходьба/присед — обычный шаг по твёрдому покрытию.
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.Play(
                running ? SoundId.StepFast : SoundId.StepConcrete,
                running ? _runStepVolume : _stepVolume,
                _stepPitchVariation);
        }
    }

    // Ограничивает X и Z позиции персонажа границами платформы.
    void ClampToBounds()
    {
        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, platformBounds.min.x, platformBounds.max.x);
        pos.z = Mathf.Clamp(pos.z, platformBounds.min.z, platformBounds.max.z);
        transform.position = pos;
    }

    // Прилипание: если чуть-чуть над землёй (в пределах groundCheckDistance),
    // придаём вертикальной скорости большое отрицательное значение,
    // чтобы капсула мягко прижималась к полу.
    void StickToGround()
    {
        if (cc.isGrounded) return;

        Vector3 rayOrigin = transform.position + Vector3.up * (cc.radius + 0.05f);
        RaycastHit hit;
        if (Physics.Raycast(rayOrigin, Vector3.down, out hit, groundCheckDistance + cc.radius + 0.15f))
        {
            float groundDist = hit.distance - cc.skinWidth;
            if (groundDist <= groundCheckDistance)
                verticalVelocity = -groundStickForce;
        }
    }

    // Следование за движущейся платформой: каждый кадр сравниваем позицию
    // платформы с прошлым кадром и сдвигаем персонажа на эту дельту.
    void FollowMovingPlatform()
    {
        Transform platform = null;
        if (cc.isGrounded)
        {
            RaycastHit hit;
            if (Physics.Raycast(transform.position + Vector3.up * 0.1f, Vector3.down, out hit, cc.height * 0.6f))
                platform = hit.transform;
        }

        // Не стоим ни на чём — сбрасываем платформу
        if (platform == null)
        {
            currentPlatform = null;
            return;
        }

        // Только что ступили на новую платформу — запоминаем её позицию и выходим
        if (platform != currentPlatform)
        {
            currentPlatform = platform;
            lastPlatformPosition = platform.position;
            return;
        }

        // Платформа та же: считаем её сдвиг и двигаем персонажа на эту величину
        Vector3 delta = platform.position - lastPlatformPosition;
        lastPlatformPosition = platform.position;
        if (delta.sqrMagnitude > 0.0001f)
            cc.Move(delta);
    }

    // Гравитация: если на земле и летим вниз — фиксируем лёгкий прижим (-2),
    // иначе накапливаем вертикальную скорость через gravity * dt.
    void ApplyGravity()
    {
        if (cc.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        else
            verticalVelocity += gravity * Time.deltaTime;
    }
}
