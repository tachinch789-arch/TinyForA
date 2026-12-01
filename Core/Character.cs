using UnityEngine;

// คลาสพื้นฐานของตัวละครที่มีเลือดและสู้ได้ (Player / Enemy)
// สมมติว่า Identity มี IdentityName และ IDamageable มีเมธอด TakeDamage(int, Character)
public class Character : Identity, IDamageable
{
    [Header("Stats")]
    [SerializeField] protected int maxHp = 100;
    [SerializeField] protected int attackPoints = 10;
    [SerializeField] protected int defensePoints = 2;

    private int hp;

    public int Hp => hp;
    public int MaxHp => maxHp;
    public bool IsDead => hp <= 0;

    protected virtual void Start()
    {
        hp = maxHp;
    }

    // [Turn-based] ใช้ตอนจบการต่อสู้ เพื่อเซ็ต HP จริงให้ตรงกับ HP ที่เหลือในฉากต่อสู้
    public void SetHp(int value)
    {
        hp = Mathf.Clamp(value, 0, maxHp);
    }

    public virtual void Attack(IDamageable target)
    {
        if (target == null) return;
        target.TakeDamage(attackPoints, this);
    }

    public virtual void TakeDamage(int damage, Character attacker)
    {
        if (IsDead) return;

        int finalDamage = Mathf.Max(1, damage - defensePoints);
        hp = Mathf.Max(0, hp - finalDamage);
        Debug.Log($"{IdentityName} took {finalDamage} damage. HP: {hp}/{maxHp}");

        if (hp <= 0)
        {
            Die(attacker);
        }
    }

    // ไม่ล็อกตอนตายอยู่ เพราะ Player.RespawnAt เรียก Heal(MaxHp) ตอนที่ HP = 0
    public virtual void Heal(int amount)
    {
        hp = Mathf.Min(maxHp, hp + Mathf.Max(0, amount));
    }

    public virtual void Die(Character attacker)
    {
        Debug.Log($"{IdentityName} has died.");
        Destroy(gameObject);
    }
}
