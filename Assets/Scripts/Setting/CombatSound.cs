using UnityEngine;

public enum CombatSoundId { Hit, Critical, PlayerHurt, PlayerDeath, EnemyDeath }

public static class CombatSound
{
    private static bool applyingPlayerHit;
    private static bool critical;
    public static bool IsApplyingTrapDamage { get; private set; }

    public static void ApplyTrapDamage(IDamageable target, float damage, Vector2 source, bool applyKnockback)
    {
        if (target == null) return;
        bool previous = IsApplyingTrapDamage;
        IsApplyingTrapDamage = true;
        try { target.TakeDamage(damage, source, applyKnockback, false); }
        finally { IsApplyingTrapDamage = previous; }
    }

    public static void ApplyPlayerHit(IDamageable target, float damage, Vector2 source, bool isCritical = false)
    {
        bool previousActive = applyingPlayerHit;
        bool previousCritical = critical;
        applyingPlayerHit = true;
        critical = isCritical;
        try { target.TakeDamage(damage, source); }
        finally { applyingPlayerHit = previousActive; critical = previousCritical; }
    }

    public static void ConfirmPlayerHit(Component target)
    {
        if (applyingPlayerHit) PlayImpact(target, critical);
    }

    public static void PlayImpact(Component target, bool isCritical)
    {
        if (AudioManager.Instance != null)
            AudioManager.Instance.PlayCombat(isCritical ? CombatSoundId.Critical : CombatSoundId.Hit, StageFor(target));
    }

    // Scene identity wins over shared/copied prefab data (e.g. Stage2 enemies using Stage1 prefabs).
    public static int StageFor(Component target)
    {
        if (target == null) return 1;
        int stage = ParseStage(target.gameObject.scene.name);
        if (stage != 0) return stage;
        if (target is EnemyController enemy && enemy.data != null) stage = ParseStage(enemy.data.name);
        else if (target is MidBossController boss && boss.data != null) stage = ParseStage(boss.data.name);
        if (stage == 0) stage = ParseStage(target.GetType().Name);
        if (stage == 0) stage = ParseStage(target.name);
        return stage == 0 ? 1 : stage;
    }

    private static int ParseStage(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length < 6 ||
            !name.StartsWith("Stage", System.StringComparison.OrdinalIgnoreCase)) return 0;
        if (name.Length > 6 && char.IsDigit(name[6])) return 0;
        return name[5] >= '1' && name[5] <= '5' ? name[5] - '0' : 0;
    }

    public static void PlaySwing(WeaponType weapon)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayWeaponSwing(weapon);
    }

    public static void Play(CombatSoundId id)
    {
        if (AudioManager.Instance != null) AudioManager.Instance.PlayCombat(id);
    }
}
