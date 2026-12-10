using DC.HealthSystem;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
public class DamageDealer : MonoBehaviour
{
    [SerializeField] private float damageAmount = 25f;

    [Tooltip("How often this object can damage the same target (seconds).")]
    [SerializeField] private float cooldown = 0.5f;

    [SerializeField] private bool destroyOnHit = false;

    private readonly Dictionary<Health, float> _lastHitTime = new Dictionary<Health, float>();
    // Переиспользуемые буферы: FixedUpdate не должен аллоцировать каждый тик.
    private readonly HashSet<Health> _damagedThisTick = new HashSet<Health>();
    private readonly Collider[] _overlapBuffer = new Collider[16];
    private BoxCollider _box;

    private void Awake()
    {
        _box = GetComponent<BoxCollider>();
    }

    private void FixedUpdate()
    {
        if (_box == null) return;

        Vector3 center = transform.TransformPoint(_box.center);
        Vector3 halfExtents = Vector3.Scale(_box.size, transform.lossyScale) * 0.5f;

        int count = Physics.OverlapBoxNonAlloc(center, halfExtents, _overlapBuffer, transform.rotation);

        _damagedThisTick.Clear();
        for (int i = 0; i < count; i++)
        {
            Collider other = _overlapBuffer[i];
            if (other == null || other.transform == transform) continue;

            Health health = other.GetComponentInParent<Health>();
            if (health == null || !_damagedThisTick.Add(health)) continue;

            TryDamage(health);
        }
    }

    private void TryDamage(Health health)
    {
        float last;
        if (_lastHitTime.TryGetValue(health, out last) && Time.time - last < cooldown)
            return;

        _lastHitTime[health] = Time.time;
        health.Damage(damageAmount);

        if (destroyOnHit) Destroy(gameObject);
    }
}