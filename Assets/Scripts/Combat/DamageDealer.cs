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

    private void FixedUpdate()
    {
        var box = GetComponent<BoxCollider>();
        Vector3 center = transform.TransformPoint(box.center);
        Vector3 halfExtents = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;

        Collider[] overlaps = Physics.OverlapBox(center, halfExtents, transform.rotation);

        var damagedHealths = new HashSet<Health>();
        foreach (var other in overlaps)
        {
            if (other == null || other.transform == transform) continue;

            Health health = other.GetComponentInParent<Health>();
            if (health == null) continue;
            if (!damagedHealths.Add(health)) continue;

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