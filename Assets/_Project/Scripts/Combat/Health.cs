using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class Health : MonoBehaviour, IDamageable
{
    // float permite aplicar reducciones exactas como 20% (3 -> 2.4 HP).
    [SerializeField, Min(0.1f)] private float maxHealth = 3f;
    [SerializeField] private float killY = -6.5f;
    [SerializeField] private float current;

    public float Current => current;
    public float Max => maxHealth;
    public bool FellOff { get; private set; }
    public event Action<Health> Died;
    public event Action<Health> HealthChanged;

    private bool dead;

    private void Awake()
    {
        maxHealth = Mathf.Max(0.1f, maxHealth);
        current = maxHealth;

        // Enemy bars remain world-space; the player uses the screen HUD only.
        if (!CompareTag("Player") && GetComponent<WorldHealthBar>() == null)
            gameObject.AddComponent<WorldHealthBar>();
    }

    private void Update()
    {
        if (!dead && transform.position.y < killY)
        {
            FellOff = true;
            Die();
        }
    }

    public bool TakeDamage(int amount)
    {
        if (dead || amount <= 0) return false;

        bool lethalHit = current - amount <= 0f;
        if (!CompareTag("Player")) HitmarkerPopup.Show(transform, lethalHit);
        current -= amount;
        if (current <= 0f)
        {
            current = 0f;
            HealthChanged?.Invoke(this);
            Die();
            return false;
        }

        HealthChanged?.Invoke(this);
        return true;
    }

    /// <summary>Restores health without exceeding the configured maximum.</summary>
    public float Heal(float amount)
    {
        if (dead || amount <= 0f || current >= maxHealth) return 0f;
        float previous = current;
        current = Mathf.Min(maxHealth, current + amount);
        float restored = current - previous;
        if (restored > 0f) HealthChanged?.Invoke(this);
        return restored;
    }

    /// <summary>Used by enemy variants to tune durability without replacing Health.</summary>
    public void SetMaximum(float value, bool refill)
    {
        maxHealth = Mathf.Max(0.1f, value);
        current = refill ? maxHealth : Mathf.Min(current, maxHealth);
        HealthChanged?.Invoke(this);
    }

    private void Die()
    {
        if (dead) return;

        dead = true;
        Died?.Invoke(this);

        // Los enemigos con animación de muerte esperan a que termine; si cayó al vacío o no tiene animación, se destruye al instante.
        float destroyDelay = 0f;
        if (!FellOff && TryGetComponent(out EnemyAnimationDriver animationDriver))
            destroyDelay = animationDriver.PlayDeath();
        Destroy(gameObject, destroyDelay);
    }
}

public static class DamageNumberPopup
{
    public static void Show(Transform target, int damage, bool isLethal)
    {
        HitmarkerPopup.Show(target, isLethal);
    }
}
