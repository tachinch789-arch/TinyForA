using UnityEngine;

public enum SpellType { Damage, Heal }

// สร้างเวทย์ได้จาก Project > คลิกขวา > Create > Battle > Spell แล้วลากใส่ Player.knownSpells
[CreateAssetMenu(fileName = "NewSpell", menuName = "Battle/Spell")]
public class SpellSO : ScriptableObject
{
    public string spellName = "Fireball";
    public SpellType type = SpellType.Damage;
    public int mpCost = 8;

    [Tooltip("Damage: ตัวคูณของค่า Magic ของผู้ใช้ | Heal: สัดส่วนของ HP สูงสุดที่ฟื้น (0.3 = 30%)")]
    public float power = 2f;

    [Range(0f, 1f)] public float accuracy = 1f;
    [Tooltip("เวทย์โจมตีทะลุเกราะ (ไม่หักค่า Defense ของเป้าหมาย)")]
    public bool ignoreDefense = true;

    [TextArea] public string description;

    // สร้างเวทย์ตอนรันเกม (ใช้เป็นค่าเริ่มต้นเมื่อยังไม่ได้ใส่เวทย์ใน Inspector)
    public static SpellSO Make(string spellName, SpellType type, int mpCost, float power, string description = "")
    {
        SpellSO s = CreateInstance<SpellSO>();
        s.name = spellName;
        s.spellName = spellName;
        s.type = type;
        s.mpCost = mpCost;
        s.power = power;
        s.description = description;
        return s;
    }
}
