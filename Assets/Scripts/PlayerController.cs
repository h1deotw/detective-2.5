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
    [Tooltip("Скорость движения персонажа при беге (зажата левая клавиша Shift). По умолчанию в сцене 4.")]
    public float runSpeed = 6f;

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

    void Start()
    {
        // Получаем нужные компоненты один раз при старте
        cc = GetComponent<CharacterController>();
        anim = GetComponentInChildren<Animator>();
        cam = Camera.main.transform;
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
        // ����������� ���������� ������� ��� ������������ �������� (+���������?), ����� ����������
        // ���������� ��� ������������ ��?����? ���� ����������?.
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
        var switcher = GetComponent<PlayerModelSwitcher>();
        if (switcher != null && switcher.ModelAnimator != null)
            anim = switcher.ModelAnimator;

        // Читаем ввод с клавиатуры (WASD) и состояние бега (Shift)
        Vector2 input = GetInput();
        bool running = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

        // Направление движения относительно камеры (вперёд = куда смотрит камера)
        Vector3 moveDir = GetCameraRelativeDirection(input);
        // Целевая скорость: бег / ходьба / остановка, затем плавно к ней разгоняемся
        float targetSpeed = input.sqrMagnitude > 0.01f ? (running ? runSpeed : walkSpeed) : 0f;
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
        cc.Move(velocity * Time.deltaTime);

        // Не даём выйти за границы платформы
        ClampToBounds();

        // Прокидываем скорость в аниматор (1 = бег, 0.5 = ходьба, 0 = стоп)
        if (anim != null)
        {
            float animSpeed = input.sqrMagnitude > 0.01f ? (running ? 1f : 0.5f) : 0f;
            anim.SetFloat("Speed", animSpeed, 0.15f, Time.deltaTime);
        }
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