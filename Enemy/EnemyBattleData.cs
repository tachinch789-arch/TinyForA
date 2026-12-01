using UnityEngine;

// แปะไว้ที่ Enemy แต่ละตัว (ปรับค่าได้ทีละตัวใน Inspector)
// ถ้าลืมแปะ BattleManager จะสร้างให้เองด้วยค่าเริ่มต้นด้านล่าง
public class EnemyBattleData : MonoBehaviour
{
    public string displayName = "Skeleton";

    [Header("Battle Stats")]
    public int maxHp = 60;
    public int attack = 10;
    public int defense = 3;

    [Header("Rewards")]
    public int expReward = 40;
    public int goldReward = 25;

    [Header("AI")]
    [Range(0f, 1f)] public float heavyChance = 0.2f;
    [Range(0f, 1f)] public float guardChance = 0.15f;
}
