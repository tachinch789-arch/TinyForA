using System;
using UnityEngine;

public enum BattleAction { Fight, Magic, Item, Run }
public enum BattleOutcome { Victory, Defeat, Fled }

// คำสั่งที่ผู้เล่นเลือกในเทิร์น (Magic จะมี Spell, Item จะมี Item แนบมาด้วย)
public struct BattleCommand
{
    public BattleAction Action;
    public SpellSO Spell;
    public ItemSO Item;
}

// ช่องเก็บไอเทมในคลัง (ไอเทม + จำนวน)
[Serializable]
public class ItemStack
{
    public ItemSO item;
    public int count = 1;
}

// ข้อมูลของตัวละครฝั่งใดฝั่งหนึ่งขณะอยู่ในฉากต่อสู้ (เป็น "ตัวจำลอง" ไม่แตะ HP จริงจนกว่าการต่อสู้จะจบ)
public class BattleUnit
{
    public string Name;
    public bool IsPlayer;
    public int MaxHp;
    public int Hp;
    public int MaxMp;
    public int Mp;
    public int Attack;
    public int Magic;
    public int Defense;
    public bool Guarding;      // ใช้กับท่าตั้งการ์ดของศัตรู
    public int HeavyCooldown;  // ใช้กับท่าแรงของศัตรู

    public Transform Transform;
    public Animator Animator;
    public Action<bool> SetMoving; // เปิด/ปิดอนิเมชันวิ่งตอนพุ่งเข้าไปโจมตี

    public bool IsDead => Hp <= 0;
    public float HpRatio => MaxHp > 0 ? (float)Hp / MaxHp : 0f;
    public float MpRatio => MaxMp > 0 ? (float)Mp / MaxMp : 0f;
}

// ข้อมูลที่ใช้แสดงในหน้าสรุปผล
public class BattleResult
{
    public BattleOutcome Outcome;
    public string EnemyName;
    public int Turns;
    public int DamageDealt;
    public int DamageTaken;
    public int SpellsCast;
    public int ItemsUsed;
    public int Exp;
    public int Gold;
    public int LevelBefore;
    public int LevelAfter;
    public string StatGains; // ข้อความสเตตัสที่เพิ่มเมื่อเลเวลอัป
}
