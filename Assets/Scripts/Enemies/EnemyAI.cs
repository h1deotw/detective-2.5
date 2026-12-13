using DC.HealthSystem;
using UnityEngine;

// Враг-заражённый: не видит игрока, а слышит шум (NoiseEvent). Состояния:
// Patrol (бродит вокруг точки спавна), Investigate (идёт к последнему шуму),
// Chase (преследует, если шум рядом и свежий), Attack (бьёт игрока в упор).
// Требует Health — урон наносит оружие игрока через неё же.
[RequireComponent(typeof(Health))]
public class EnemyAI : MonoBehaviour
{
    [Header("Слух")]
    [Tooltip("Множитель чувствительности: 1 — обычный, меньше — глухой.")]
    [SerializeField, Min(0.01f)] private float _hearingSensitivity = 1f;

    [Tooltip("Сколько секунд враг помнит последний шум (память).")]
    [SerializeField, Min(0f)] private float _noiseMemory = 6f;

    [Tooltip("Радиус, с которого шум заставляет перейти в погоню (а не просто проверить).")]
    [SerializeField, Min(0.1f)] private float _chaseRadius = 9f;

    [Header("Движение")]
    [SerializeField, Min(0f)] private float _patrolSpeed = 1.6f;
    [SerializeField, Min(0f)] private float _chaseSpeed = 3.4f;
    [Tooltip("Плавность поворота модели.")]
    [SerializeField, Min(0.01f)] private float _turnSpeed = 6f;

    [Header("Патруль")]
    [Tooltip("Радиус блуждания вокруг точки спавна.")]
    [SerializeField, Min(0.1f)] private float _patrolRadius = 7f;
    [Tooltip("Пауза в точке патруля (сек).")]
    [SerializeField, Min(0f)] private float _patrolPause = 2f;

    [Header("Атака")]
    [SerializeField, Min(0f)] private float _attackDamage = 12f;
    [SerializeField, Min(0.05f)] private float _attackCooldown = 1f;
    [SerializeField, Min(0.1f)] private float _attackRange = 1.8f;

    [Header("Заражение (контактная смерть)")]
    [Tooltip("Если задано, при смерти враг умрёт без спавна объектов (см. Health).")]
    [SerializeField] private bool _logState = false;

    // Звук врага: рычание при переходе в погоню/атаку. Звук смерти пока не подключён.
    [Header("Звук")]
    [SerializeField, Range(0f, 1f)] private float _voiceVolume = 0.7f;

    public enum State { Patrol, Investigate, Chase, Attack }

    private Health _health;
    private CharacterController _cc;
    private EnemyHearingLogic _hearing;
    private PlayerHealth _player;
    private float _nextPlayerSearchTime;

    private State _state = State.Patrol;
    private Vector3 _homePosition;
    private Vector3 _patrolTarget;
    private float _stateTimer;
    private float _nextAttackTime;
    private float _verticalVelocity;
    private float _gravity = -20f;

    public State CurrentState => _state;

    private void Awake()
    {
        _health = GetComponent<Health>();
        _cc = GetComponent<CharacterController>();
        _hearing = new EnemyHearingLogic(_hearingSensitivity);
        _homePosition = transform.position;
        _patrolTarget = _homePosition;
    }

    private void OnEnable()
    {
        NoiseEvent.OnNoise += HandleNoise;
    }

    private void OnDisable()
    {
        NoiseEvent.OnNoise -= HandleNoise;
    }

    private void Start()
    {
        _player = FindPlayerHealth();
    }

    private void HandleNoise(NoiseEvent.Noise noise)
    {
        // Игнорируем собственный шум (на будущее — если враг тоже шумит).
        if (noise.Source != null && noise.Source == gameObject) return;
        if (_health.IsDead) return;

        if (!_hearing.CanHear(transform.position, noise.Position, noise.Radius, Time.time)) return;

        _hearing.RegisterNoise(noise.Position, Time.time);

        // Громкий шум вблизи — сразу погоня; далёкий — просто идём проверить.
        float dist = Vector3.Distance(transform.position, noise.Position);
        if (dist <= _chaseRadius)
            SetState(State.Chase);
        else if (_state == State.Patrol || _state == State.Investigate)
            SetState(State.Investigate);
    }

    private void Update()
    {
        if (_health.IsDead) return;

        // Игрока ищем не каждый кадр: FindFirstObjectByType дорогой, а игрок не исчезает из сцены.
        if (_player == null && Time.time >= _nextPlayerSearchTime)
        {
            _nextPlayerSearchTime = Time.time + 0.5f;
            _player = FindPlayerHealth();
        }

        switch (_state)
        {
            case State.Patrol: TickPatrol(); break;
            case State.Investigate: TickInvestigate(); break;
            case State.Chase: TickChase(); break;
            case State.Attack: TickAttack(); break;
        }
    }

    private void TickPatrol()
    {
        // Идём к точке патруля; по достижении — пауза и новая точка.
        if (MoveTowards(_patrolTarget, _patrolSpeed))
        {
            _stateTimer += Time.deltaTime;
            if (_stateTimer >= _patrolPause)
            {
                _stateTimer = 0f;
                _patrolTarget = RandomPointAround(_homePosition, _patrolRadius);
            }
        }
        else
        {
            _stateTimer = 0f;
        }
    }

    private void TickInvestigate()
    {
        // Идём к последнему шуму; если память истекла — назад в патруль.
        if (!_hearing.ShouldInvestigate(Time.time, _noiseMemory))
        {
            _hearing.Clear();
            SetState(State.Patrol);
            return;
        }

        if (MoveTowards(_hearing.LastNoisePosition, _chaseSpeed))
        {
            // Дошли до точки шума, шума больше нет — забываем и патрулируем.
            _hearing.Clear();
            SetState(State.Patrol);
        }
    }

    private void TickChase()
    {
        if (!_hearing.ShouldInvestigate(Time.time, _noiseMemory))
        {
            _hearing.Clear();
            SetState(State.Patrol);
            return;
        }

        // Если игрок близко — атакуем, иначе бежим к последнему шуму.
        if (_player != null && !_player.IsDead)
        {
            float dist = Vector3.Distance(transform.position, _player.transform.position);
            if (dist <= _attackRange)
            {
                SetState(State.Attack);
                return;
            }
        }

        MoveTowards(_hearing.LastNoisePosition, _chaseSpeed);
    }

    private void TickAttack()
    {
        if (_player == null || _player.IsDead)
        {
            SetState(State.Patrol);
            return;
        }

        float dist = Vector3.Distance(transform.position, _player.transform.position);
        if (dist > _attackRange)
        {
            SetState(State.Chase);
            return;
        }

        FaceTowards(_player.transform.position);

        if (Time.time >= _nextAttackTime)
        {
            _nextAttackTime = Time.time + _attackCooldown;
            _player.TakeDamage(_attackDamage);
            if (_logState) Debug.Log($"[Enemy] Атака игрока на -{_attackDamage}.");
        }
    }

    // Двигает врага к цели. Возвращает true, если цель достигнута.
    private bool MoveTowards(Vector3 target, float speed)
    {
        Vector3 flatTarget = new Vector3(target.x, transform.position.y, target.z);
        Vector3 toTarget = flatTarget - transform.position;
        toTarget.y = 0f;

        if (toTarget.sqrMagnitude < 0.04f) return true;

        Vector3 dir = toTarget.normalized;
        FaceTowards(flatTarget);

        if (_cc != null && _cc.enabled)
        {
            if (_cc.isGrounded && _verticalVelocity < 0f) _verticalVelocity = -2f;
            else _verticalVelocity += _gravity * Time.deltaTime;

            Vector3 velocity = dir * speed + Vector3.up * _verticalVelocity;
            _cc.Move(velocity * Time.deltaTime);
        }
        else
        {
            transform.position += dir * speed * Time.deltaTime;
        }

        return false;
    }

    private void FaceTowards(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;

        Quaternion look = Quaternion.LookRotation(dir);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, _turnSpeed * Time.deltaTime);
    }

    private void SetState(State next)
    {
        if (_state == next) return;
        _state = next;
        _stateTimer = 0f;

        // Рычание — только в момент, когда враг реально нашёл игрока (погоня или удар).
        if ((next == State.Chase || next == State.Attack) && AudioManager.Instance != null)
            AudioManager.Instance.Play(SoundId.MonsterVoice, _voiceVolume, 0.1f);

        if (_logState) Debug.Log($"[Enemy] {name}: {next}");
    }

    private static Vector3 RandomPointAround(Vector3 center, float radius)
    {
        Vector2 circle = Random.insideUnitCircle * radius;
        return center + new Vector3(circle.x, 0f, circle.y);
    }

    private static PlayerHealth FindPlayerHealth()
    {
        var health = FindFirstObjectByType<PlayerHealth>();
        return health;
    }

    // Публичный хук: заставить врага пойти на шум (для тестов/скриптов).
    public void HearNoise(Vector3 position, float radius, float now)
    {
        if (!_hearing.CanHear(transform.position, position, radius, now)) return;
        _hearing.RegisterNoise(position, now);
        SetState(State.Investigate);
    }
}
