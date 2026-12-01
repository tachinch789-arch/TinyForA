using UnityEngine;
using UnityEngine.AI;

public enum LostSightBehavior { Idle, Patrol }

// ศัตรูแบบ State Machine: Idle/Patrol -> เห็น Player -> Chase -> เข้าระยะ -> Attack (เริ่มต่อสู้ Turn-based)
[RequireComponent(typeof(NavMeshAgent))]
public class Enemy : Character
{
    [Header("Detection")]
    [SerializeField] private float visionRange = 8f;
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float attackCooldown = 1.5f; // ไม่ได้ใช้ในโหมด Turn-based (เก็บไว้เพื่อให้โค้ดเดิมยัง compile ได้)

    [Header("Behaviour")]
    [SerializeField] private LostSightBehavior onLostSight = LostSightBehavior.Patrol; // เลือกได้ทีละตัวใน Inspector
    [SerializeField] private Transform[] patrolPoints;

    [Header("Animator")]
    [SerializeField] private string movementStateParam = "MovementState"; // int (หรือ float ก็ได้) 0 = ยืน, 1 = เคลื่อนที่
    [SerializeField] private string attackTrigger = "Attack";

    private NavMeshAgent agent;
    private Animator animator;
    private EnemyState currentState;
    private Player player;

    public NavMeshAgent Agent => agent != null ? agent : (agent = GetComponent<NavMeshAgent>());
    public Player Player => player;
    public float VisionRange => visionRange;
    public float AttackRange => attackRange;
    public float AttackCooldown => attackCooldown;
    public Transform[] PatrolPoints => patrolPoints;

    // กำหนดจุดเดินตรวจด้วยโค้ด (ใช้ตอนสร้างศัตรูแบบสุ่ม) ต้องเรียกก่อน Start
    public void SetPatrolPoints(Transform[] points) { patrolPoints = points; }

    // รหัสประจำตัวศัตรู (ซีน + ชื่อ + ตำแหน่งเริ่มต้น) ใช้จำว่าตัวไหนถูกฆ่าไปแล้ว จะได้ไม่เกิดใหม่เมื่อกลับมาจากร้านค้า
    public string PersistentId { get; private set; }

    protected override void Start()
    {
        base.Start();

        Vector3 p = transform.position;
        PersistentId = gameObject.scene.name + "|" + name + "|" + Mathf.RoundToInt(p.x * 10f) + "|" + Mathf.RoundToInt(p.z * 10f);
        if (GameManager.Instance != null && GameManager.Instance.IsEnemyDefeated(PersistentId))
        {
            Destroy(gameObject);
            return;
        }
        animator = GetComponentInChildren<Animator>();
        player = FindAnyObjectByType<Player>();

        // กัน stoppingDistance ใหญ่กว่าระยะโจมตี ไม่งั้นศัตรูหยุดก่อนถึงระยะแล้วไม่เริ่มสู้
        Agent.stoppingDistance = Mathf.Min(Agent.stoppingDistance, attackRange * 0.8f);

        TransitionTo(CreateLostSightState());
    }

    private void Update()
    {
        if (player == null) return;

        // ตรวจจับ Player จากศูนย์กลาง (ไม่ต้องพึ่งให้ทุก State เช็คเอง)
        bool engaged = currentState is ChaseState || currentState is AttackState;
        if (!engaged && player.Hp > 0)
        {
            float distance = Vector3.Distance(transform.position, player.transform.position);
            if (distance <= visionRange)
            {
                TransitionTo(new ChaseState(this));
                return;
            }
        }

        currentState?.Tick(Time.deltaTime);
    }

    // currentState ต้องถูกเซ็ตก่อนเรียก Enter เพื่อให้ State ที่สั่ง TransitionTo ซ้อนใน Enter (เช่น AttackState) ทำงานถูก
    public void TransitionTo(EnemyState newState)
    {
        if (newState == null) return;
        currentState = newState;
        newState.Enter();
    }

    // State ที่จะกลับไปเมื่อเสียเป้าหมาย / จบการต่อสู้
    public EnemyState CreateLostSightState()
    {
        if (onLostSight == LostSightBehavior.Patrol && patrolPoints != null && patrolPoints.Length > 0)
            return new PatrolState(this);
        return new IdleState(this);
    }

    public void SetMovementState(int state)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name != movementStateParam) continue;
            if (p.type == AnimatorControllerParameterType.Int) animator.SetInteger(movementStateParam, state);
            else if (p.type == AnimatorControllerParameterType.Float) animator.SetFloat(movementStateParam, state);
            return;
        }
    }

    // โหมด Turn-based: เล่นแค่อนิเมชันโจมตี ดาเมจคำนวณใน BattleManager
    public void PerformAttack()
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.name == attackTrigger && p.type == AnimatorControllerParameterType.Trigger)
            {
                animator.SetTrigger(attackTrigger);
                return;
            }
        }
    }

    // โหมด Turn-based: รางวัล EXP/Gold และการลบศัตรูหลังชนะจัดการโดย BattleManager (ค่าอยู่ใน EnemyBattleData)
    public override void Die(Character attacker)
    {
        enabled = false;
        if (agent != null && agent.enabled) agent.enabled = false;
        Destroy(gameObject, 2f);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, visionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
