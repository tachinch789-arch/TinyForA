using UnityEngine;

// เปลี่ยนจากโจมตี Real-time เป็น "เข้าระยะ = เริ่มต่อสู้แบบ Turn-based"
public class AttackState : EnemyState
{
    public AttackState(Enemy enemy) : base(enemy) { }

    public override void Enter()
    {
        enemy.Agent.isStopped = true;
        enemy.SetMovementState(0);

        // ศัตรูเป็นฝ่ายเริ่ม -> ศัตรูได้ลงมือก่อน (playerFirst = false)
        BattleManager bm = BattleManager.Instance;
        if (bm == null || !bm.RequestBattle(enemy, false))
        {
            // เริ่มไม่ได้ (เช่นอยู่ช่วง cooldown หลังหนี) ให้ไล่ตามต่อ
            enemy.TransitionTo(new ChaseState(enemy));
        }
    }

    public override void Tick(float deltaTime)
    {
        if (enemy.Player == null) return;
        if (BattleManager.Instance != null && BattleManager.Instance.IsInBattle) return;

        float distance = Vector3.Distance(enemy.transform.position, enemy.Player.transform.position);
        if (distance > enemy.AttackRange || enemy.Player.Hp <= 0)
        {
            enemy.TransitionTo(new ChaseState(enemy));
        }
    }
}
