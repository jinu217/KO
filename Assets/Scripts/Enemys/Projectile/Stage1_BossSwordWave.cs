using UnityEngine;

public sealed class Stage1_BossSwordWave : MonoBehaviour, IBossSpawnedSkillObject, IDamageable
{
    [SerializeField] private float speed = 8.5f;
    [SerializeField] private float lifeTime = 3.2f;
    [SerializeField, Tooltip("일반 검기의 넉백 힘")]
    private Vector2 knockbackForce = new Vector2(4f, 1.5f);
    private float damage;
    private LayerMask playerLayer;
    private int direction;
    private bool hasHit;
    private Vector2 currentKnockbackForce;

    public void Init(int direction, float damage, LayerMask playerLayer, float sizeMultiplier = 1f, float projectileSpeed = 0f)
    {
        this.direction = direction == 0 ? 1 : direction;
        this.damage = damage;
        this.playerLayer = playerLayer;
        if (projectileSpeed > 0f) speed = projectileSpeed;
        currentKnockbackForce = sizeMultiplier > 1f ? knockbackForce * 1.35f : knockbackForce;
        transform.localScale *= sizeMultiplier;
        SpriteRenderer renderer = GetComponent<SpriteRenderer>();
        if (renderer != null) renderer.flipX = this.direction < 0;
        Destroy(gameObject, lifeTime);
        AudioManager.Instance?.PlayWorldSound(WorldSoundId.SwordWaveLaunch);
    }

    private void Update()
    {
        transform.position += Vector3.right * direction * speed * Time.deltaTime;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit || (playerLayer.value & (1 << other.gameObject.layer)) == 0) return;
        // A dodged wave remains alive and never calls the player's hit/blink path.
        var player = other.GetComponentInParent<PlayerController>();
        if (player != null && player.IsDodging) return;
        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;
        hasHit = true;
        target.TakeDamage(damage, transform.position, true, false);
        Rigidbody2D targetBody = other.GetComponentInParent<Rigidbody2D>();
        if (targetBody != null)
        {
            targetBody.linearVelocity = Vector2.zero;
            targetBody.AddForce(new Vector2(direction * currentKnockbackForce.x, currentKnockbackForce.y), ForceMode2D.Impulse);
        }
        Destroy(gameObject);
    }

    // The existing wave trigger is also its hurtbox. One positive player hit breaks it.
    public void TakeDamage(float incomingDamage, Vector2 sourcePos, bool applyKnockback = true, bool applyIFrame = true)
    {
        if (hasHit || incomingDamage <= 0f) return;
        hasHit = true;
        AudioManager.Instance?.PlayWorldSound(WorldSoundId.SwordWaveBreak);
        foreach (var hitbox in GetComponentsInChildren<Collider2D>()) hitbox.enabled = false;
        foreach (var visual in GetComponentsInChildren<SpriteRenderer>()) visual.enabled = false;
        Destroy(gameObject);
    }
}
