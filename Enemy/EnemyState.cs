// คลาสฐานของ State ทุกตัวของศัตรู (Idle, Patrol, Chase, Attack)
public abstract class EnemyState
{
    protected readonly Enemy enemy;

    protected EnemyState(Enemy enemy)
    {
        this.enemy = enemy;
    }

    public virtual void Enter() { }
    public abstract void Tick(float deltaTime);
}
