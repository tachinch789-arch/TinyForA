using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterController), typeof(Animator))]
[DefaultExecutionOrder(-20)] // ให้ Player เริ่มก่อนกล้อง จะได้ย้ายตำแหน่งกลับจากร้านค้าก่อนกล้องจับตำแหน่ง
public class Player : Character
{
    [SerializeField] private float attackRange = 2f;
    [SerializeField] private float movementSpeed = 5f;
    [SerializeField] private float rotationSpeed = 15f;
    [SerializeField] private float interactRange = 2f;
    [SerializeField] private LayerMask interactableLayer; // ว่าง (Nothing) = ตรวจทุก Layer

    private CharacterController controller;
    private Animator animator;
    private readonly HashSet<string> animParams = new HashSet<string>(); // ชื่อ parameter ที่ Animator Controller มีจริง
    [SerializeField] private float gravity = -19.62f;
    private Vector3 velocity;
    private bool isGrounded;

    [Header("Magic (Turn-based)")]
    [SerializeField] private int maxMp = 30;
    [SerializeField] private int magicPoints = 12; // พลังเวทย์: ใช้คูณกับ power ของเวทย์โจมตี
    [SerializeField] private List<SpellSO> knownSpells = new List<SpellSO>(); // เวทย์ที่ผู้เล่นมี (ว่าง = ได้เวทย์เริ่มต้น)
    private int mp;

    [Header("Level-up Growth (สเตตัสที่เพิ่มต่อ 1 เลเวล)")]
    [SerializeField] private int hpPerLevel = 10;
    [SerializeField] private int mpPerLevel = 5;
    [SerializeField] private int attackPerLevel = 2;
    [SerializeField] private int defensePerLevel = 1;
    [SerializeField] private int magicPerLevel = 2;

    private bool statsReady;

    public int Mp => mp;
    public int MaxMp => maxMp;
    public IReadOnlyList<SpellSO> KnownSpells => knownSpells;

    // [Turn-based] ค่าสถานะที่ BattleManager อ่านไปใช้ในฉากต่อสู้ (รวมเลเวลและอุปกรณ์แล้ว)
    public string BattleName => IdentityName;
    public int BattleMaxHp => MaxHp;
    public int BattleAttack => attackPoints;
    public int BattleMagic => magicPoints;
    public int BattleDefense => defensePoints;

    protected override void Start()
    {
        base.Start();
        Debug.Log($"{IdentityName} has entered the game!");
        controller = GetComponent<CharacterController>();
        animator = FindModelAnimator();

        // จำชื่อ parameter ของ Animator ไว้ ถ้า Controller ไม่มี parameter ไหน จะข้ามคำสั่งนั้นเงียบๆ (ไม่ขึ้น warning ทุกเฟรม)
        animParams.Clear();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter ap in animator.parameters) animParams.Add(ap.name);
        }

        knownSpells.RemoveAll(s => s == null);
        if (knownSpells.Count == 0)
        {
            knownSpells.Add(SpellSO.Make("Fireball", SpellType.Damage, 8, 2f, "Fire damage"));
            knownSpells.Add(SpellSO.Make("Heal", SpellType.Heal, 6, 0.3f));
        }

        // ค่าใน Inspector = ค่าพื้นฐาน (เลเวล 1 ไม่ใส่อุปกรณ์) ส่งให้ GameManager ไว้คำนวณสเตตัสจริง (พื้นฐาน + เลเวล + อุปกรณ์)
        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            StatBlock baseValues = new StatBlock { maxHp = maxHp, maxMp = maxMp, attack = attackPoints, defense = defensePoints, magic = magicPoints };
            StatBlock growth = new StatBlock { maxHp = hpPerLevel, maxMp = mpPerLevel, attack = attackPerLevel, defense = defensePerLevel, magic = magicPerLevel };
            gm.RegisterPlayerStats(baseValues, growth);
        }
        statsReady = true;
        RecalculateStats();

        // HP/MP: ถ้ากลับมาจากซีนอื่นให้ใช้ค่าที่บันทึกไว้ ถ้าเพิ่งเริ่มเกมให้เต็ม
        if (gm != null && gm.HasSavedVitals)
        {
            SetHp(Mathf.Max(1, gm.SavedHp));
            mp = Mathf.Clamp(gm.SavedMp, 0, maxMp);
        }
        else
        {
            SetHp(MaxHp);
            mp = maxMp;
        }

        // ถ้ากลับมาจากร้านค้า ให้ยืนที่ตำแหน่งเดิมก่อนเข้าร้าน
        Vector3 returnPos;
        Quaternion returnRot;
        if (gm != null && gm.ConsumeReturnPoint(out returnPos, out returnRot))
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(returnPos, returnRot);
            controller.enabled = true;
        }

        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
        UIManager.Instance?.UpdateMpUI(mp, maxMp);
    }

    void Update()
    {
        Vector3 currentVelocity = velocity;
        currentVelocity.y += gravity * Time.deltaTime;
        velocity = currentVelocity;
        controller.Move(velocity * Time.deltaTime);

        isGrounded = controller.isGrounded;
        if (isGrounded && velocity.y < 0)
        {
            currentVelocity = velocity;
            currentVelocity.y = -2f;
            velocity = currentVelocity;
        }

        // I = เปิด/ปิดหน้ากระเป๋า (เกมหยุดชั่วคราวตอนเปิด)
        if (Input.GetKeyDown(KeyCode.I))
        {
            InventoryWindow.Toggle();
        }
        if (InventoryWindow.IsOpen) return;

        float moveX = Input.GetAxisRaw("Horizontal");
        float moveZ = Input.GetAxisRaw("Vertical");
        Vector3 moveDirection = new Vector3(moveX, 0f, moveZ).normalized;

        Movement(moveDirection);
        Turn(moveDirection);
        if (Input.GetKeyDown(KeyCode.E))
        {
            Interaction();
        }
        if(Input.GetMouseButtonDown(0))
        {
            // [Turn-based] คลิกใส่ศัตรูที่อยู่ตรงหน้า = เริ่มต่อสู้และ Player ได้ลงมือก่อน (Sneak attack)
            RaycastHit hit;
            if (Physics.Raycast(transform.position + transform.up * 0.8f, transform.forward, out hit, attackRange))
            {
                Enemy target = hit.collider.GetComponentInParent<Enemy>();
                if (target != null && BattleManager.Instance != null)
                {
                    BattleManager.Instance.RequestBattle(target, true);
                }
            }
        }
    }
    public void Movement(Vector3 moveDirection)
    {
        controller.Move(moveDirection * movementSpeed * Time.deltaTime);
        SetAnimFloat("MoveSpeed", moveDirection.magnitude);
    }
    public void Turn(Vector3 moveDirection)
    {
        if (moveDirection != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
    }
    void Interaction()
    {
        RaycastHit hit;
        // ถ้าไม่ได้ตั้ง Interactable Layer (ค่า Nothing) ให้ตรวจทุก Layer แทน จึงไม่ต้องสร้าง Layer เองก็ใช้ได้
        LayerMask mask = interactableLayer.value == 0 ? Physics.DefaultRaycastLayers : interactableLayer;
        if (Physics.Raycast(transform.position + transform.up * 0.8f, transform.forward, out hit, interactRange, mask))
        {
            Debug.Log("Interacted with: " + hit.collider.name);
            IInteractable interactable = hit.collider.GetComponent<IInteractable>();
            if (interactable != null)
            {
                interactable.Use(this);
            }
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawRay(transform.position + transform.up * 0.8f, transform.forward * interactRange);
    }

    // =====================================================================
    //  สเตตัส: พื้นฐาน (Inspector) + เลเวล + อุปกรณ์  คำนวณโดย GameManager.ComputeStats
    // =====================================================================
    public void RecalculateStats()
    {
        if (!statsReady) return;

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            StatBlock s = gm.ComputeStats();
            maxHp = s.maxHp;
            attackPoints = s.attack;
            defensePoints = s.defense;
            maxMp = s.maxMp;
            magicPoints = s.magic;
        }

        if (Hp > maxHp) SetHp(maxHp);
        if (mp > maxMp) mp = maxMp;
        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
        UIManager.Instance?.UpdateMpUI(mp, maxMp);
    }

    // ฟื้น HP/MP เต็ม (ใช้ตอนเลเวลอัปหลังชนะการต่อสู้)
    public void FullRestore()
    {
        SetHp(MaxHp);
        mp = maxMp;
        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
        UIManager.Instance?.UpdateMpUI(mp, maxMp);
    }

    // ข้อความสรุปสเตตัสที่เพิ่มเมื่อเลเวลอัป (แสดงในหน้าสรุปผล)
    public string BuildLevelGainText(int levels)
    {
        if (levels <= 0) return "";
        return "Stats up!  HP +" + (hpPerLevel * levels) + "  MP +" + (mpPerLevel * levels)
             + "  ATK +" + (attackPerLevel * levels) + "  DEF +" + (defensePerLevel * levels)
             + "  MAG +" + (magicPerLevel * levels);
    }

    // เรียนเวทย์ใหม่ (เช่นจากหนังสือเวทย์ หรือตอนเลเวลอัป)
    public void LearnSpell(SpellSO spell)
    {
        if (spell != null && !knownSpells.Contains(spell)) knownSpells.Add(spell);
    }

    public void RestoreMp(int amount)
    {
        mp = Mathf.Clamp(mp + amount, 0, maxMp);
        UIManager.Instance?.UpdateMpUI(mp, maxMp);
    }

    public override void TakeDamage(int damage, Character attacker)
    {
        base.TakeDamage(damage, attacker);
        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
        if (Hp > 0)
        {
            SetAnimTrigger("Hit");
        }
        else
        {
            SetAnimBool("isDead", true);
        }
    }

    public override void Die(Character attacker)
    {
        Debug.Log($"{IdentityName} has died.");
        this.enabled = false;
        GameManager.Instance.OnPlayerDeath();
    }

    public override void Heal(int amount)
    {
        base.Heal(amount);
        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
    }

    // [Turn-based] BattleManager เรียกตอนจบการต่อสู้ เพื่อเซ็ต HP/MP จริงให้เท่ากับที่เหลือในฉากต่อสู้
    public void ApplyBattleResult(int finalHp, int finalMp)
    {
        SetHp(finalHp);
        mp = Mathf.Clamp(finalMp, 0, maxMp);
        UIManager.Instance?.UpdateHealthUI(Hp, MaxHp);
        UIManager.Instance?.UpdateMpUI(mp, maxMp);

        if (Hp <= 0)
        {
            SetAnimBool("isDead", true);
            Die(null); // เข้าระบบ Life / Respawn / Game Over เดิมของ GameManager
        }
    }

    public void RespawnAt(Vector3 pos)
    {
        Debug.Log("Player Respawn!!");
        Heal(MaxHp);
        mp = maxMp;
        UIManager.Instance?.UpdateMpUI(mp, maxMp);
        controller.enabled = false;
        transform.position = pos;
        transform.rotation = Quaternion.identity;
        SetAnimBool("isDead", false);
        controller.enabled = true;
    }

    // ---------- Animator helpers (ปลอดภัยถ้า Animator ไม่มี Controller หรือไม่มี parameter นั้น) ----------
    public Animator ModelAnimator => animator; // Animator ที่ใช้เล่นท่าจริง (ของโมเดลลูก ถ้ามี) BattleManager ใช้ตัวนี้

    // หา Animator ของโมเดลที่เปิดอยู่ (ลูกของ Player) ใช้เล่นท่าแทน Animator บน Player
    // เหตุผล: Humanoid Avatar ต้องอยู่บน GameObject เดียวกับโมเดล ถ้าใช้ Animator ของ Player (พ่อ) ท่าจะไม่เล่น
    private Animator FindModelAnimator()
    {
        Animator rootAnimator = GetComponent<Animator>();
        foreach (Animator a in GetComponentsInChildren<Animator>(false))
        {
            if (a.gameObject == gameObject) continue;
            if (a.runtimeAnimatorController == null && rootAnimator != null) a.runtimeAnimatorController = rootAnimator.runtimeAnimatorController; // โมเดลยังไม่มี Controller = ยืมของ Player
            if (a.runtimeAnimatorController == null) continue;

            a.enabled = true;
            a.applyRootMotion = false; // CharacterController เป็นคนขยับ ไม่ใช่ท่าเดิน
            if (rootAnimator != null) rootAnimator.enabled = false; // ปิดตัวบน Player กันซ้อนกัน
            return a;
        }
        return rootAnimator;
    }

    private void SetAnimFloat(string n, float v) { if (animParams.Contains(n)) animator.SetFloat(n, v); }
    private void SetAnimTrigger(string n) { if (animParams.Contains(n)) animator.SetTrigger(n); }
    private void SetAnimBool(string n, bool v) { if (animParams.Contains(n)) animator.SetBool(n, v); }
}
