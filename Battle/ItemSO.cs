using System.Collections.Generic;
using UnityEngine;

public enum ItemType { Consumable, Weapon, Armor }

// ไอเทมทุกชนิดในเกม: ยา (ใช้แล้วหมด) / อาวุธ / เกราะ (สวมใส่ เพิ่มค่าสเตตัส)
// สร้างได้จาก Project > คลิกขวา > Create > Battle > Item
[CreateAssetMenu(fileName = "NewItem", menuName = "Battle/Item")]
public class ItemSO : ScriptableObject
{
    public string itemName = "Health Potion";
    public ItemType itemType = ItemType.Consumable;
    [Min(0)] public int price = 30;

    [Header("Consumable (ยา ใช้แล้วหมด)")]
    public int healHp = 40;
    public int healMp = 0;

    [Header("Equipment (อาวุธ/เกราะ สวมแล้วเพิ่มค่า)")]
    public int bonusAttack;
    public int bonusDefense;
    public int bonusMagic;
    public int bonusMaxHp;
    public int bonusMaxMp;

    [TextArea] public string description;

    public string GetDescription()
    {
        if (!string.IsNullOrEmpty(description)) return description;

        List<string> parts = new List<string>();
        if (itemType == ItemType.Consumable)
        {
            if (healHp > 0) parts.Add("Restore " + healHp + " HP");
            if (healMp > 0) parts.Add("Restore " + healMp + " MP");
        }
        else
        {
            if (bonusAttack != 0) parts.Add("+" + bonusAttack + " ATK");
            if (bonusDefense != 0) parts.Add("+" + bonusDefense + " DEF");
            if (bonusMagic != 0) parts.Add("+" + bonusMagic + " MAG");
            if (bonusMaxHp != 0) parts.Add("+" + bonusMaxHp + " HP");
            if (bonusMaxMp != 0) parts.Add("+" + bonusMaxMp + " MP");
        }
        return string.Join(", ", parts);
    }

    // ---------- สร้างไอเทมด้วยโค้ด ----------
    public static ItemSO Make(string itemName, int healHp, int healMp = 0, int price = 30)
    {
        ItemSO i = CreateInstance<ItemSO>();
        i.name = itemName;
        i.itemName = itemName;
        i.itemType = ItemType.Consumable;
        i.healHp = healHp;
        i.healMp = healMp;
        i.price = price;
        return i;
    }

    public static ItemSO MakeEquipment(string itemName, ItemType type, int attack, int defense, int price,
                                       int magic = 0, int maxHp = 0, int maxMp = 0)
    {
        ItemSO i = CreateInstance<ItemSO>();
        i.name = itemName;
        i.itemName = itemName;
        i.itemType = type;
        i.bonusAttack = attack;
        i.bonusDefense = defense;
        i.bonusMagic = magic;
        i.bonusMaxHp = maxHp;
        i.bonusMaxMp = maxMp;
        i.healHp = 0;
        i.healMp = 0;
        i.price = price;
        return i;
    }

    // ---------- ไอเทมเริ่มต้น (ใช้เมื่อยังไม่ได้สร้าง Asset เอง) ----------
    private static ItemSO healthPotion, manaPotion, ironArmor, ironSword;

    public static ItemSO DefaultHealthPotion { get { return healthPotion != null ? healthPotion : (healthPotion = Make("Health Potion", 40, 0, 30)); } }
    public static ItemSO DefaultManaPotion { get { return manaPotion != null ? manaPotion : (manaPotion = Make("Mana Potion", 0, 20, 40)); } }
    public static ItemSO DefaultIronArmor { get { return ironArmor != null ? ironArmor : (ironArmor = MakeEquipment("Iron Armor", ItemType.Armor, 0, 4, 150, 0, 20, 0)); } }
    public static ItemSO DefaultIronSword { get { return ironSword != null ? ironSword : (ironSword = MakeEquipment("Iron Sword", ItemType.Weapon, 5, 0, 120)); } }
}
