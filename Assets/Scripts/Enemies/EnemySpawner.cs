using DC.HealthSystem;
using UnityEngine;

// Спавнер врагов-заражённых. Вешается на объект в сцене; в инспекторе задаются точки
// спавна и количество. Спавн — рантайм: капсула + CharacterController + Health + EnemyAI.
// Отдельно от сцены: размещать кнопкой в контекстном меню или вручную, чужие сцены не правим.
public class EnemySpawner : MonoBehaviour
{
    [Header("Спавн")]
    [Tooltip("Точки спавна (мировые координаты относительно этого объекта).")]
    [SerializeField] private Vector3[] _spawnPoints = new Vector3[0];

    [Tooltip("Высота капсулы врага.")]
    [SerializeField, Min(0.5f)] private float _height = 1.8f;

    [Tooltip("Радиус капсулы врага.")]
    [SerializeField, Min(0.1f)] private float _radius = 0.35f;

    [Tooltip("Здоровье врага.")]
    [SerializeField, Min(1f)] private float _health = 120f;

    [Tooltip("Окраска капсулы (тёмная, «нуарная»).")]
    [SerializeField] private Color _color = new Color(0.35f, 0.32f, 0.30f);

    private void Start()
    {
        SpawnAll();
    }

    // Заспавнить всех врагов по точкам. Если точек нет — ничего не делаем.
    public void SpawnAll()
    {
        for (int i = 0; i < _spawnPoints.Length; i++)
            SpawnOne(transform.position + _spawnPoints[i]);
    }

    // Создаёт одного врага в заданной мировой точке.
    public GameObject SpawnOne(Vector3 worldPosition)
    {
        GameObject enemy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        enemy.name = "Infected";
        enemy.transform.position = worldPosition + Vector3.up * (_height * 0.5f);
        enemy.transform.localScale = new Vector3(_radius * 2f, _height * 0.5f, _radius * 2f);

        // Капсула-примитив несёт CapsuleCollider; для движения используем CharacterController,
        // поэтому штатный коллайдер отключаем (иначе двойная физика).
        var collider = enemy.GetComponent<Collider>();
        if (collider != null) collider.enabled = false;

        var renderer = enemy.GetComponent<Renderer>();
        if (renderer != null)
        {
            // Рантайм-материал, чтобы не плодить ассеты.
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = _color;
            renderer.material = mat;
        }

        var cc = enemy.AddComponent<CharacterController>();
        cc.height = _height;
        cc.radius = _radius;
        cc.center = Vector3.zero;
        cc.slopeLimit = 60f;
        cc.stepOffset = 0.4f;

        var health = enemy.AddComponent<Health>();
        ConfigureHealth(health, _health);

        enemy.AddComponent<EnemyAI>();
        return enemy;
    }

    // Здоровье плагина DC задаётся приватными [SerializeField]-полями (maxValue/minValue/value),
    // публичного сеттера для максимума нет. Пишем напрямую через рефлексию — единственный
    // способ настроить спавненного врага без правки сцены/префаба.
    public static void ConfigureHealth(Health health, float max)
    {
        if (health == null) return;

        var type = typeof(Health);
        const System.Reflection.BindingFlags flags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        type.GetField("minValue", flags)?.SetValue(health, 0f);
        type.GetField("maxValue", flags)?.SetValue(health, max);
        type.GetField("value", flags)?.SetValue(health, max);
    }
}
