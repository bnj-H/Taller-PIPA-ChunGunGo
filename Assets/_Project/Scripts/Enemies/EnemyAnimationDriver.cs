using UnityEngine;

/// <summary>
/// Maneja el Animator del modelo visual del enemigo: caminar/idle según la velocidad,
/// reacción al recibir daño, mordida cuando está cerca del jugador y animación de muerte
/// antes de que Health destruya el objeto.
/// Lo agrega EnemyVariantVisual en tiempo de ejecución cuando la variante tiene un controller.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemyAnimationDriver : MonoBehaviour
{
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int HitHash = Animator.StringToHash("Hit");
    private static readonly int AttackHash = Animator.StringToHash("Attack");
    private static readonly int DieHash = Animator.StringToHash("Die");

    [Header("Mordida")]
    [SerializeField, Min(0f)] private float attackRange = 1.9f;
    [SerializeField, Min(0.1f)] private float attackCooldown = 1.2f;

    [Header("Reacciones")]
    [SerializeField, Min(0.05f)] private float hitReactionCooldown = 0.35f;
    [SerializeField, Min(0f)] private float deathHoldSeconds = 0.35f;
    [SerializeField, Min(0.1f)] private float fallbackDeathSeconds = 0.6f;

    private Animator animator;
    private Rigidbody body;
    private Health health;
    private Transform player;
    private float lastHealth;
    private float nextHitReaction;
    private float nextAttack;
    private float nextPlayerSearch;
    private float deathClipSeconds;
    private bool dead;

    private void Awake()
    {
        body = GetComponent<Rigidbody>();
        health = GetComponent<Health>();
        if (health != null)
        {
            lastHealth = health.Current;
            health.HealthChanged += OnHealthChanged;
        }
    }

    private void OnDestroy()
    {
        if (health != null) health.HealthChanged -= OnHealthChanged;
    }

    /// <summary>Se llama una vez que el modelo visual ya existe y tiene su controller asignado.</summary>
    public void Bind(Animator visualAnimator)
    {
        animator = visualAnimator;
        if (health != null) lastHealth = health.Current;
        deathClipSeconds = FindClipLength("Death", fallbackDeathSeconds);
    }

    private void Update()
    {
        if (animator == null || dead) return;

        Vector3 planarVelocity = body != null ? body.velocity : Vector3.zero;
        planarVelocity.y = 0f;
        animator.SetFloat(SpeedHash, planarVelocity.magnitude, 0.08f, Time.deltaTime);

        if (player == null)
        {
            if (Time.time >= nextPlayerSearch)
            {
                GameObject playerObject = GameObject.FindWithTag("Player");
                player = playerObject != null ? playerObject.transform : null;
                nextPlayerSearch = Time.time + 1f;
            }
            return;
        }

        if (Time.time < nextAttack) return;
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude <= attackRange * attackRange)
        {
            animator.SetTrigger(AttackHash);
            nextAttack = Time.time + attackCooldown;
        }
    }

    private void OnHealthChanged(Health source)
    {
        if (source == null) return;

        bool tookDamage = source.Current < lastHealth - 0.0001f && source.Current > 0f;
        lastHealth = source.Current;
        if (dead || animator == null || !tookDamage || Time.time < nextHitReaction) return;

        animator.SetTrigger(HitHash);
        nextHitReaction = Time.time + hitReactionCooldown;
    }

    /// <summary>
    /// Congela al enemigo, reproduce la animación de muerte y devuelve cuántos segundos
    /// debe esperar Health antes de destruir el objeto.
    /// </summary>
    public float PlayDeath()
    {
        if (dead) return 0f;
        dead = true;
        if (animator == null) return 0f;

        EnemyChaser chaser = GetComponent<EnemyChaser>();
        if (chaser != null) chaser.enabled = false;
        EnemyContactDamage contactDamage = GetComponent<EnemyContactDamage>();
        if (contactDamage != null) contactDamage.enabled = false;

        if (body != null)
        {
            body.velocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        Collider[] colliders = GetComponentsInChildren<Collider>();
        for (int i = 0; i < colliders.Length; i++)
            if (colliders[i] != null) colliders[i].enabled = false;

        Transform healthBar = transform.Find("World Health Bar");
        if (healthBar != null) healthBar.gameObject.SetActive(false);

        animator.ResetTrigger(HitHash);
        animator.ResetTrigger(AttackHash);
        animator.SetTrigger(DieHash);
        return deathClipSeconds + deathHoldSeconds;
    }

    private float FindClipLength(string suffix, float fallback)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return fallback;

        AnimationClip[] clips = animator.runtimeAnimatorController.animationClips;
        for (int i = 0; i < clips.Length; i++)
            if (clips[i] != null && clips[i].name.EndsWith(suffix))
                return clips[i].length;
        return fallback;
    }
}
