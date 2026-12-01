using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

// ควบคุมการต่อสู้แบบ Turn-based ทั้งหมด
// Flow: เจอศัตรู -> หยุดโลกปกติ -> ย้าย Player/Enemy ไปฉากดันเจี้ยนต่อสู้ -> วนเทิร์น -> หน้าสรุปผล -> กลับที่เดิม
// คำสั่งของผู้เล่น: Fight (ตี), Magic (ใช้เวทย์ กิน MP), Item (ใช้ไอเทมฟื้นเลือด/มานา), Run (หนี)
public class BattleManager : MonoBehaviour
{
    public static BattleManager Instance { get; private set; }

    [Header("Arena")]
    [SerializeField] private Vector3 arenaOrigin = new Vector3(0f, -500f, 0f); // ตำแหน่งสร้างฉากต่อสู้ (ไกลจากแมพจริง)
    [SerializeField] private GameObject arenaPrefab; // ไม่ใส่ = สร้างดันเจี้ยนด้วยโค้ด

    [Header("Rules")]
    [SerializeField] private float engageCooldown = 4f; // หลังหนี ศัตรูจะยืนนิ่งช่วงนี้ ให้ Player วิ่งหนีทัน
    [SerializeField, Range(0f, 1f)] private float runChance = 0.5f;
    [SerializeField, Range(0f, 1f)] private float critChance = 0.1f;

    [Header("UI")]
    [SerializeField] private TMP_FontAsset uiFont;

    private bool inBattle;
    private float nextEngageTime;

    public bool IsInBattle => inBattle;
    public bool CanEngage => !inBattle && Time.time >= nextEngageTime;

    // สถานะของการต่อสู้ที่กำลังเกิดขึ้น (มีได้ทีละหนึ่งการต่อสู้)
    private BattleUI cUI;
    private Player cPlayerChar;
    private BattleUnit cPlayer, cEnemy;
    private BattleResult cResult;
    private EnemyBattleData cData;
    private Camera cCam;
    private Vector3 camBasePos;
    private bool cFled;

    private class FrozenEnemy { public Enemy enemy; public bool wasEnabled; public bool wasStopped; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    // เรียกจาก AttackState (ศัตรูชน) หรือ Player (คลิกโจมตีศัตรู = ได้ตีก่อน)
    public bool RequestBattle(Enemy enemy, bool playerFirst)
    {
        if (!CanEngage || enemy == null) return false;
        if (InventoryWindow.IsOpen) return false; // หน้ากระเป๋าเปิดอยู่ (เกมหยุดชั่วคราว) ยังไม่เริ่มสู้
        GameManager gm = GameManager.Instance;
        if (gm == null || gm.player == null || gm.player.Hp <= 0) return false;
        StartCoroutine(BattleRoutine(enemy, gm.player, playerFirst));
        return true;
    }

    private IEnumerator BattleRoutine(Enemy enemy, Player player, bool playerFirst)
    {
        inBattle = true;
        GameManager gm = GameManager.Instance;
        cPlayerChar = player;

        // ---------- 1) หยุดโลกปกติ ----------
        List<FrozenEnemy> frozen = new List<FrozenEnemy>();
        foreach (Enemy e in FindObjectsByType<Enemy>(FindObjectsSortMode.None))
        {
            if (e == enemy) continue;
            NavMeshAgent a = e.Agent;
            bool onMesh = a != null && a.enabled && a.isOnNavMesh;
            frozen.Add(new FrozenEnemy { enemy = e, wasEnabled = e.enabled, wasStopped = onMesh && a.isStopped });
            if (onMesh) a.isStopped = true;
            e.enabled = false;
        }

        Vector3 playerPos = player.transform.position;
        Quaternion playerRot = player.transform.rotation;
        Vector3 enemyPos = enemy.transform.position;
        Quaternion enemyRot = enemy.transform.rotation;

        CharacterController pc = player.GetComponent<CharacterController>();
        bool pcWasEnabled = pc != null && pc.enabled;
        if (pc != null) pc.enabled = false;
        player.enabled = false;

        enemy.enabled = false;
        NavMeshAgent enemyAgent = enemy.Agent;
        if (enemyAgent != null) enemyAgent.enabled = false;

        // ซ่อน UI ของโลกปกติ (HUD) ชั่วคราว: UI ฝั่งต่อสู้เป็นคนละชุดกันโดยสิ้นเชิง
        List<Canvas> hiddenCanvases = new List<Canvas>();
        foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (c.enabled) { c.enabled = false; hiddenCanvases.Add(c); }
        }

        Camera mainCam = Camera.main;
        AudioListener mainListener = mainCam != null ? mainCam.GetComponent<AudioListener>() : null;
        if (mainCam != null) mainCam.enabled = false;
        if (mainListener != null) mainListener.enabled = false;

        // ---------- 2) สร้างฉากต่อสู้ ----------
        BattleArena arena = BattleArena.Create(arenaOrigin, arenaPrefab);

        GameObject camGo = new GameObject("BattleCamera");
        cCam = camGo.AddComponent<Camera>();
        camGo.AddComponent<AudioListener>();
        cCam.clearFlags = CameraClearFlags.SolidColor;
        cCam.backgroundColor = Color.black;
        cCam.fieldOfView = 50f;
        camGo.transform.SetPositionAndRotation(arena.CameraPoint.position, arena.CameraPoint.rotation);
        camBasePos = camGo.transform.position;

        cData = enemy.GetComponent<EnemyBattleData>();
        if (cData == null)
        {
            cData = enemy.gameObject.AddComponent<EnemyBattleData>();
            cData.displayName = enemy.name;
        }

        Animator pAnim = player.ModelAnimator != null ? player.ModelAnimator : player.GetComponent<Animator>();
        Animator eAnim = enemy.GetComponentInChildren<Animator>();

        cPlayer = new BattleUnit
        {
            Name = player.BattleName, IsPlayer = true,
            MaxHp = player.BattleMaxHp, Hp = player.Hp,
            MaxMp = player.MaxMp, Mp = player.Mp,
            Attack = player.BattleAttack, Magic = player.BattleMagic, Defense = player.BattleDefense,
            Transform = player.transform, Animator = pAnim,
            SetMoving = m => TrySetFloat(pAnim, "MoveSpeed", m ? 1f : 0f)
        };
        cEnemy = new BattleUnit
        {
            Name = cData.displayName,
            MaxHp = cData.maxHp, Hp = cData.maxHp,
            Attack = cData.attack, Defense = cData.defense,
            Transform = enemy.transform, Animator = eAnim,
            SetMoving = m => enemy.SetMovementState(m ? 1 : 0)
        };
        cEnemy.SetMoving(false);

        PlaceOnSlot(player.transform, arena.PlayerSlot);
        PlaceOnSlot(enemy.transform, arena.EnemySlot);

        cUI = BattleUI.Create(uiFont);
        cUI.Setup(cPlayer, cEnemy);
        cResult = new BattleResult { EnemyName = cEnemy.Name, LevelBefore = gm.Level };
        cFled = false;

        cUI.SetLog(playerFirst ? $"You strike first!\n{cEnemy.Name} appears!" : $"Ambushed by {cEnemy.Name}!");
        yield return new WaitForSeconds(1.2f);

        // ---------- 3) วนเทิร์น ----------
        int round = 1;
        while (true)
        {
            cUI.SetTurn(round);
            for (int i = 0; i < 2; i++)
            {
                bool playerTurn = (i == 0) == playerFirst;
                if (playerTurn) yield return PlayerTurn();
                else yield return EnemyTurn();
                if (BattleOver()) break;
            }
            if (BattleOver()) break;
            round++;
        }
        cResult.Turns = round;

        BattleOutcome outcome = cFled ? BattleOutcome.Fled : (cEnemy.IsDead ? BattleOutcome.Victory : BattleOutcome.Defeat);
        cResult.Outcome = outcome;
        yield return new WaitForSeconds(1.2f);

        // ---------- 4) สรุปผล ----------
        string footer = "";
        if (outcome == BattleOutcome.Victory)
        {
            cResult.Exp = cData.expReward;
            cResult.Gold = cData.goldReward;
            gm.GainExperience(cResult.Exp);
            gm.AddGold(cResult.Gold);
        }
        else if (outcome == BattleOutcome.Defeat)
        {
            int livesAfter = gm.Life - 1;
            footer = livesAfter > 0
                ? $"Lives left: {livesAfter}\nYou will respawn at the last checkpoint."
                : "No lives left...  GAME OVER";
        }
        cResult.LevelAfter = gm.Level;
        cResult.StatGains = player.BuildLevelGainText(cResult.LevelAfter - cResult.LevelBefore);

        cUI.ShowSummary(cResult, footer);
        bool done = false;
        System.Action onDone = () => done = true;
        cUI.SummaryContinue += onDone;
        yield return new WaitUntil(() => done);

        // ---------- 5) กลับสู่โลกปกติ ----------
        cUI.Close();
        Destroy(arena.gameObject);
        Destroy(camGo);
        if (mainCam != null) mainCam.enabled = true;
        if (mainListener != null) mainListener.enabled = true;
        foreach (Canvas c in hiddenCanvases) { if (c != null) c.enabled = true; }

        player.transform.SetPositionAndRotation(playerPos, playerRot);
        if (pc != null) pc.enabled = pcWasEnabled;

        foreach (FrozenEnemy f in frozen)
        {
            if (f.enemy == null) continue;
            f.enemy.enabled = f.wasEnabled;
            NavMeshAgent a = f.enemy.Agent;
            if (a != null && a.enabled && a.isOnNavMesh) a.isStopped = f.wasStopped;
        }

        if (outcome == BattleOutcome.Victory)
        {
            gm.MarkEnemyDefeated(enemy.PersistentId); // จำไว้ว่าตัวนี้ตายแล้ว (ไม่เกิดใหม่เมื่อกลับจากร้านค้า)
            Destroy(enemy.gameObject);
        }
        else
        {
            enemy.transform.SetPositionAndRotation(enemyPos, enemyRot);
            if (enemyAgent != null) { enemyAgent.enabled = true; enemyAgent.Warp(enemyPos); }

            if (outcome == BattleOutcome.Fled)
            {
                // Run สำเร็จ: ศัตรูยืนนิ่งชั่วคราว ให้ Player วิ่งหนีทัน แล้วค่อยกลับไปทำงานตามปกติ
                if (enemyAgent != null && enemyAgent.isOnNavMesh) enemyAgent.isStopped = true;
                enemy.SetMovementState(0);
                StartCoroutine(ResumeEnemyAfter(enemy, engageCooldown));
            }
            else
            {
                enemy.enabled = true;
                enemy.TransitionTo(enemy.CreateLostSightState());
            }
        }

        // ส่ง HP/MP ที่เหลือกลับไปที่ Player จริง (ถ้า HP = 0 จะเข้าระบบตาย/respawn ของ GameManager เดิม)
        player.ApplyBattleResult(cPlayer.Hp, cPlayer.Mp);
        if (outcome == BattleOutcome.Victory && cResult.LevelAfter > cResult.LevelBefore) player.FullRestore(); // เลเวลอัป = ฟื้นเต็ม
        if (outcome != BattleOutcome.Defeat) player.enabled = true;

        cUI = null; cCam = null; cPlayerChar = null;
        nextEngageTime = Time.time + engageCooldown;
        inBattle = false;
    }

    private IEnumerator ResumeEnemyAfter(Enemy enemy, float seconds)
    {
        yield return new WaitForSeconds(seconds);
        if (enemy == null) yield break;
        enemy.enabled = true;
        enemy.TransitionTo(enemy.CreateLostSightState());
    }

    private bool BattleOver() { return cPlayer.IsDead || cEnemy.IsDead || cFled; }

    // ---------- Turns ----------
    private IEnumerator PlayerTurn()
    {
        GameManager gm = GameManager.Instance;
        cUI.SetLog("Your turn!\nChoose a command.");
        cUI.ShowCommands(cPlayer, cPlayerChar.KnownSpells, gm.Inventory);

        BattleCommand? picked = null;
        System.Action<BattleCommand> handler = c => picked = c;
        cUI.CommandChosen += handler;
        yield return new WaitUntil(() => picked.HasValue);
        cUI.CommandChosen -= handler;
        cUI.HideCommands();

        BattleCommand cmd = picked.Value;
        switch (cmd.Action)
        {
            case BattleAction.Fight:
                yield return Strike(cPlayer, cEnemy, 1f, 0.95f, "Attack");
                break;

            case BattleAction.Magic:
                yield return CastSpell(cPlayer, cEnemy, cmd.Spell);
                break;

            case BattleAction.Item:
                yield return UseItem(cmd.Item);
                break;

            case BattleAction.Run:
                if (Random.value < runChance)
                {
                    cFled = true;
                    cUI.SetLog("You got away safely!");
                }
                else
                {
                    cUI.SetLog("Couldn't escape!");
                }
                yield return new WaitForSeconds(1f);
                break;
        }
    }

    private IEnumerator EnemyTurn()
    {
        cEnemy.Guarding = false;
        if (cEnemy.HeavyCooldown > 0) cEnemy.HeavyCooldown--;

        cUI.SetLog($"{cEnemy.Name}'s turn...");
        yield return new WaitForSeconds(0.7f);

        float r = Random.value;
        if (cEnemy.HeavyCooldown == 0 && r < cData.heavyChance)
        {
            cEnemy.HeavyCooldown = 3;
            yield return Strike(cEnemy, cPlayer, 1.8f, 0.75f, "Heavy Strike");
        }
        else if (r > 1f - cData.guardChance)
        {
            cEnemy.Guarding = true;
            cUI.SetLog($"{cEnemy.Name} guards.");
            yield return new WaitForSeconds(0.9f);
        }
        else
        {
            yield return Strike(cEnemy, cPlayer, 1f, 0.95f, "Attack");
        }
    }

    // ---------- Actions ----------
    private IEnumerator Strike(BattleUnit atk, BattleUnit def, float mult, float accuracy, string moveName)
    {
        Vector3 start = atk.Transform.position;
        Vector3 dir = def.Transform.position - start; dir.y = 0f;
        Vector3 lunge = def.Transform.position - dir.normalized * 1.6f;
        lunge.y = start.y;

        atk.SetMoving?.Invoke(true);
        yield return MoveTo(atk.Transform, lunge, 0.35f);
        atk.SetMoving?.Invoke(false);

        TrySetTrigger(atk.Animator, "Attack");
        yield return new WaitForSeconds(0.35f);

        // ผู้เล่นตั้งการ์ดไม่ได้แล้ว (ตัดออกตามเมนูใหม่) แต่ศัตรูยังใช้ Guard ได้ จึงคำนวณเผื่อไว้
        if (Random.value > accuracy)
        {
            Float(def, "MISS", Color.white);
            cUI.SetLog($"{atk.Name}'s {moveName} missed!");
        }
        else
        {
            bool crit = Random.value < critChance;
            float raw = atk.Attack * mult * Random.Range(0.9f, 1.1f);
            if (crit) raw *= 1.5f;
            float dmg = raw - def.Defense * 0.5f;
            if (def.Guarding) dmg *= 0.5f;
            int final = Mathf.Max(1, Mathf.RoundToInt(dmg));

            cUI.SetLog($"{atk.Name} uses {moveName}!\n{final} damage{(crit ? "  (CRITICAL!)" : "")}");
            ApplyDamage(def, final, crit);
        }

        yield return new WaitForSeconds(0.6f);
        yield return MoveTo(atk.Transform, start, 0.3f);
        yield return new WaitForSeconds(0.2f);
    }

    private IEnumerator CastSpell(BattleUnit caster, BattleUnit target, SpellSO spell)
    {
        caster.Mp = Mathf.Max(0, caster.Mp - spell.mpCost);
        cResult.SpellsCast++;
        cUI.RefreshUnits();
        cUI.SetLog($"{caster.Name} casts {spell.spellName}!");

        PlayCast(caster.Animator);
        yield return new WaitForSeconds(0.5f);

        if (spell.type == SpellType.Heal)
        {
            int heal = Mathf.Min(Mathf.RoundToInt(caster.MaxHp * spell.power), caster.MaxHp - caster.Hp);
            caster.Hp += heal;
            cUI.RefreshUnits();
            Float(caster, $"+{heal}", new Color(0.4f, 1f, 0.4f));
            cUI.SetLog($"{spell.spellName} restores {heal} HP.");
        }
        else
        {
            yield return Projectile(caster.Transform, target.Transform, new Color(1f, 0.5f, 0.1f));

            if (Random.value > spell.accuracy)
            {
                Float(target, "MISS", Color.white);
                cUI.SetLog($"{spell.spellName} missed!");
            }
            else
            {
                float raw = caster.Magic * spell.power * Random.Range(0.9f, 1.1f);
                if (!spell.ignoreDefense) raw -= target.Defense * 0.5f;
                if (target.Guarding) raw *= 0.5f;
                int dmg = Mathf.Max(1, Mathf.RoundToInt(raw));

                cUI.SetLog($"{spell.spellName} hits {target.Name}!\n{dmg} damage");
                ApplyDamage(target, dmg, false);
            }
        }
        yield return new WaitForSeconds(0.9f);
    }

    private IEnumerator UseItem(ItemSO item)
    {
        if (item == null || !GameManager.Instance.UseItem(item))
        {
            cUI.SetLog("Nothing happened...");
            yield return new WaitForSeconds(0.8f);
            yield break;
        }

        int hp = Mathf.Min(item.healHp, cPlayer.MaxHp - cPlayer.Hp);
        int mp = Mathf.Min(item.healMp, cPlayer.MaxMp - cPlayer.Mp);
        cPlayer.Hp += Mathf.Max(0, hp);
        cPlayer.Mp += Mathf.Max(0, mp);
        cResult.ItemsUsed++;
        cUI.RefreshUnits();

        if (hp > 0) Float(cPlayer, $"+{hp}", new Color(0.4f, 1f, 0.4f));
        if (mp > 0) Float(cPlayer, $"+{mp} MP", new Color(0.5f, 0.7f, 1f));
        cUI.SetLog($"{cPlayer.Name} uses {item.itemName}.\n{item.GetDescription()}");
        yield return new WaitForSeconds(1.1f);
    }

    private void ApplyDamage(BattleUnit def, int dmg, bool crit)
    {
        def.Hp = Mathf.Max(0, def.Hp - dmg);
        if (def.IsPlayer) cResult.DamageTaken += dmg; else cResult.DamageDealt += dmg;

        cUI.RefreshUnits();
        Float(def, crit ? $"{dmg}!" : $"{dmg}", crit ? new Color(1f, 0.85f, 0.2f) : new Color(1f, 0.35f, 0.35f));
        StartCoroutine(Shake(0.25f, crit ? 0.25f : 0.12f));

        if (def.IsDead) PlayDeath(def.Animator);
        else TrySetTrigger(def.Animator, "Hit");
    }

    // ---------- Visual helpers ----------
    private void Float(BattleUnit u, string text, Color c)
    {
        cUI.Floating(u.Transform.position + Vector3.up * 2f, cCam, text, c);
    }

    private IEnumerator Projectile(Transform from, Transform to, Color c)
    {
        GameObject orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(orb.GetComponent<Collider>());
        orb.transform.localScale = Vector3.one * 0.5f;
        orb.GetComponent<Renderer>().sharedMaterial = BattleArena.MakeMat(c);
        Light l = orb.AddComponent<Light>();
        l.color = c; l.range = 5f; l.intensity = 3f;

        Vector3 a = from.position + Vector3.up * 1.2f;
        Vector3 b = to.position + Vector3.up * 1.2f;
        float e = 0f, dur = 0.45f;
        while (e < dur)
        {
            e += Time.deltaTime;
            orb.transform.position = Vector3.Lerp(a, b, e / dur);
            yield return null;
        }
        Destroy(orb);
    }

    // วางตัวละครบน Slot โดยปรับความสูงอัตโนมัติ ให้จุดต่ำสุดของโมเดล (เท้า) แตะพื้นพอดี ไม่จมฉาก
    // วัดระยะจากจุดหมุนถึงเท้า "ก่อนย้าย" แล้วค่อยบวกกลับ จึงไม่ต้องรอให้ Renderer อัปเดตตำแหน่ง
    private static void PlaceOnSlot(Transform t, Transform slot)
    {
        float lowest = float.MaxValue;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (!(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            lowest = Mathf.Min(lowest, r.bounds.min.y);
        }

        float feetOffset = 0f; // เท้าอยู่ต่ำกว่าจุดหมุนกี่เมตร (ติดลบ = เท้าอยู่ใต้จุดหมุน)
        if (lowest != float.MaxValue)
        {
            feetOffset = lowest - t.position.y;
        }
        else
        {
            // ไม่มี Mesh ที่มองเห็น: ใช้พื้นของ Collider แทน
            float sy = t.lossyScale.y;
            CharacterController cc = t.GetComponent<CharacterController>();
            CapsuleCollider cap = t.GetComponent<CapsuleCollider>();
            if (cc != null) feetOffset = (cc.center.y - cc.height * 0.5f) * sy;
            else if (cap != null) feetOffset = (cap.center.y - Mathf.Max(cap.height * 0.5f, cap.radius)) * sy;
        }

        Vector3 pos = slot.position;
        pos.y = slot.position.y - feetOffset;
        t.SetPositionAndRotation(pos, slot.rotation);
    }

    private IEnumerator MoveTo(Transform t, Vector3 target, float dur)
    {
        Vector3 s = t.position;
        float e = 0f;
        while (e < dur)
        {
            e += Time.deltaTime;
            t.position = Vector3.Lerp(s, target, Mathf.SmoothStep(0f, 1f, e / dur));
            yield return null;
        }
        t.position = target;
    }

    private IEnumerator Shake(float dur, float amp)
    {
        float t = 0f;
        while (t < dur && cCam != null)
        {
            t += Time.deltaTime;
            cCam.transform.position = camBasePos + Random.insideUnitSphere * amp * (1f - t / dur);
            yield return null;
        }
        if (cCam != null) cCam.transform.position = camBasePos;
    }

    // ตรวจว่ามี parameter นั้นจริงก่อนค่อยสั่ง กัน error/warning กรณี Enemy ใช้ Animator Controller คนละชุดกับ Player
    private static bool HasParam(Animator a, string n, AnimatorControllerParameterType type)
    {
        if (a == null || a.runtimeAnimatorController == null) return false;
        foreach (AnimatorControllerParameter p in a.parameters)
            if (p.name == n && p.type == type) return true;
        return false;
    }
    private static void TrySetTrigger(Animator a, string n) { if (HasParam(a, n, AnimatorControllerParameterType.Trigger)) a.SetTrigger(n); }
    private static void TrySetFloat(Animator a, string n, float v) { if (HasParam(a, n, AnimatorControllerParameterType.Float)) a.SetFloat(n, v); }
    private static void PlayCast(Animator a)
    {
        // ถ้ามี Trigger ชื่อ "Cast" ใช้อนิเมชันร่ายเวทย์ ถ้าไม่มีใช้ "Attack" แทน
        if (HasParam(a, "Cast", AnimatorControllerParameterType.Trigger)) a.SetTrigger("Cast");
        else TrySetTrigger(a, "Attack");
    }
    private static void PlayDeath(Animator a)
    {
        if (a == null) return;
        if (HasParam(a, "isDead", AnimatorControllerParameterType.Bool)) { a.SetBool("isDead", true); return; }
        foreach (string n in new[] { "Die", "Death", "Dead" })
            if (HasParam(a, n, AnimatorControllerParameterType.Trigger)) { a.SetTrigger(n); return; }
    }
}
