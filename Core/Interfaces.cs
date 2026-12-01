// สิ่งที่รับดาเมจได้ (Player / Enemy ผ่าน Character)
public interface IDamageable
{
    void TakeDamage(int damage, Character attacker);
}

// สิ่งที่ผู้เล่นกด E ใช้งานได้ (CheckPoint ฯลฯ)
public interface IInteractable
{
    void Use(Player player);
}
