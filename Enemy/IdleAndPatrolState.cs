using UnityEngine;

// ไฟล์เสริม: ถ้าโปรเจกต์มี IdleState / PatrolState อยู่แล้วให้ลบไฟล์นี้ทิ้ง (ไม่งั้นคลาสซ้ำ)
// สมมติว่า EnemyState มี constructor EnemyState(Enemy), เมธอด virtual Enter() และ abstract/virtual Tick(float)

public class IdleState : EnemyState
{
    public IdleState(Enemy enemy) : base(enemy) { }

    public override void Enter()
    {
        enemy.Agent.isStopped = true;
        enemy.SetMovementState(0);
    }

    public override void Tick(float deltaTime) { }
}

public class PatrolState : EnemyState
{
    private int index;

    public PatrolState(Enemy enemy) : base(enemy) { }

    public override void Enter()
    {
        enemy.Agent.isStopped = false;
        enemy.SetMovementState(1);
        GoToCurrentPoint();
    }

    public override void Tick(float deltaTime)
    {
        Transform[] points = enemy.PatrolPoints;
        if (points == null || points.Length == 0) return;

        var agent = enemy.Agent;
        if (!agent.pathPending && agent.remainingDistance <= agent.stoppingDistance + 0.3f)
        {
            index = (index + 1) % points.Length;
            GoToCurrentPoint();
        }
    }

    private void GoToCurrentPoint()
    {
        Transform[] points = enemy.PatrolPoints;
        if (points == null || points.Length == 0) return;
        enemy.Agent.SetDestination(points[index].position);
    }
}
