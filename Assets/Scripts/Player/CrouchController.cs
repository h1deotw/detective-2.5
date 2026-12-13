using UnityEngine;
using UnityEngine.InputSystem;

// Присед по удержанию левого Ctrl: плавно меняет высоту капсулы CharacterController
// и не даёт встать, если над головой низкий потолок.
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerController))]
public class CrouchController : MonoBehaviour
{
    [Header("Присед")]
    [Tooltip("Высота капсулы в приседе (м). Высота стоя берётся из CharacterController на старте.")]
    [SerializeField, Min(0.4f)] private float _crouchHeight = 1.1f;

    [Tooltip("Время перехода между стойкой и приседом (сек).")]
    [SerializeField, Min(0.01f)] private float _transition = 0.15f;

    [Tooltip("Слои, которые считаются потолком при проверке возможности встать.")]
    [SerializeField] private LayerMask _ceilingMask = ~0;

    private CharacterController _cc;
    private float _standHeight;
    private Vector3 _standCenter;
    private float _currentHeight;
    private bool _crouched;
    // Буфер для проверки потолка без аллокаций на кадр.
    private readonly RaycastHit[] _ceilingHits = new RaycastHit[8];

    // Нужен PlayerController для скорости и анимации; желаемое состояние — сразу.
    public bool IsCrouching => _crouched;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        PlayerController controller = FindFirstObjectByType<PlayerController>();
        if (controller != null && controller.GetComponent<CrouchController>() == null)
            controller.gameObject.AddComponent<CrouchController>();
    }

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _standHeight = _cc.height;
        _standCenter = _cc.center;
        _currentHeight = _standHeight;
    }

    private void Update()
    {
        // На паузе не меняем состояние приседа: ввод не читаем.
        if (UiInputLock.Blocked) return;

        bool wantCrouch = Keyboard.current != null && Keyboard.current.leftCtrlKey.isPressed;

        // Встать можно только если над головой свободно.
        if (!wantCrouch && _crouched && HasCeiling())
            wantCrouch = true;

        _crouched = wantCrouch;

        float targetHeight = _crouched ? _crouchHeight : _standHeight;
        float step = Mathf.Abs(_standHeight - _crouchHeight) / _transition * Time.deltaTime;

        if (!Mathf.Approximately(_currentHeight, targetHeight))
        {
            _currentHeight = Mathf.MoveTowards(_currentHeight, targetHeight, step);
            ApplyHeight(_currentHeight);
        }
    }

    // Держим низ капсулы на месте: центр опускается на половину разницы высот.
    private void ApplyHeight(float height)
    {
        _cc.height = height;
        Vector3 center = _standCenter;
        center.y = _standCenter.y - (_standHeight - height) * 0.5f;
        _cc.center = center;
    }

    // Проверяет свободное место над присевшим игроком до полной высоты стойки.
    private bool HasCeiling()
    {
        float radius = _cc.radius * 0.95f;
        Vector3 origin = transform.position + Vector3.up * (radius + 0.1f);
        float distance = Mathf.Max(0f, _standHeight - radius * 2f - 0.1f);
        if (distance <= 0f) return false;

        int count = Physics.SphereCastNonAlloc(origin, radius, Vector3.up, _ceilingHits,
            distance, _ceilingMask, QueryTriggerInteraction.Ignore);

        // Свои коллайдеры (игрока) потолком не считаются — иначе присед «залипает».
        for (int i = 0; i < count; i++)
        {
            Collider hit = _ceilingHits[i].collider;
            if (hit != null && hit.transform.root != transform.root)
                return true;
        }

        return false;
    }
}
