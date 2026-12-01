using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// ชุดตัวเลขสเตตัส (ใช้เก็บค่าพื้นฐาน / ค่าที่เพิ่มต่อเลเวล / โบนัสอุปกรณ์)
[System.Serializable]
public struct StatBlock
{
    public int maxHp, maxMp, attack, defense, magic;

    public static StatBlock operator +(StatBlock a, StatBlock b)
    {
        return new StatBlock { maxHp = a.maxHp + b.maxHp, maxMp = a.maxMp + b.maxMp, attack = a.attack + b.attack, defense = a.defense + b.defense, magic = a.magic + b.magic };
    }

    public static StatBlock operator *(StatBlock a, int k)
    {
        return new StatBlock { maxHp = a.maxHp * k, maxMp = a.maxMp * k, attack = a.attack * k, defense = a.defense * k, magic = a.magic * k };
    }
}

// Singleton ที่ "อยู่ข้ามซีน" (DontDestroyOnLoad): เก็บสถานะทั้งหมดของเกมที่ต้องไม่หายเมื่อเปลี่ยนซีน
// เช่น Gold, EXP, เลเวล, ชีวิต, คลังไอเทม, อุปกรณ์ที่สวม, HP/MP ล่าสุด, จุดเซฟ, ศัตรูที่ฆ่าแล้ว
// ใส่ GameManager ไว้ทุกซีน (ตัวซ้ำที่ซีนถัดไปจะทำลายตัวเองอัตโนมัติ)
[DefaultExecutionOrder(-300)] // ทำงานก่อนสคริปต์อื่น (DungeonGenerator ต้องเรียกใช้ GameManager ได้ทันที)
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    // ---------- ความก้าวหน้าของเกม ----------
    private int gold;
    public int Gold => gold;

    private int experiencePoints;
    private int level = 1;
    public int Level => level;
    public int ExpToNextLevel => level * 100;

    [SerializeField] private int StartLife = 3;
    private int life;
    public int Life { get { return life; } set { life = value; } }

    // ---------- คลังไอเทมและอุปกรณ์ ----------
    [SerializeField] private List<ItemStack> startItems = new List<ItemStack>(); // ว่าง = ได้ Health Potion x3
    private readonly List<ItemStack> inventory = new List<ItemStack>();
    public IReadOnlyList<ItemStack> Inventory => inventory;

    private ItemSO equippedWeapon;
    private ItemSO equippedArmor;
    public ItemSO EquippedWeapon => equippedWeapon;
    public ItemSO EquippedArmor => equippedArmor;

    // ---------- เกิดใหม่ / จุดเซฟ ----------
    public float respawnDelay = 5f;
    private Vector3 checkPoint;
    private bool hasCheckPoint;

    public Player player; // ผู้เล่นในซีนปัจจุบัน (ซีนร้านค้าไม่มี = null)

    // ---------- สถานะที่ส่งต่อข้ามซีน ----------
    private bool hasSavedVitals;
    private int savedHp, savedMp;
    private bool hasReturnPoint;
    private Vector3 returnPosition;
    private Quaternion returnRotation;
    private string lastDungeonScene;
    private readonly HashSet<string> defeatedEnemies = new HashSet<string>();

    // ---------- วงจรเกม: เมนู → ร้านค้า → ดันเจี้ยน → ร้านค้า ... ----------
    [Header("Game Loop (เมื่อเริ่มจากเมนูหลัก)")]
    [SerializeField] private int runClearGoldBonus = 100; // โบนัส Gold เมื่อเคลียร์ดันเจี้ยนครบทุกชั้น
    [SerializeField] private float endRunDelay = 3f;      // วินาทีที่แสดง YOU WIN / GAME OVER ก่อนกลับร้านค้า
    private bool hubLoop;       // true = เริ่มเกมจากเมนู (ใช้วงจรร้านค้า <-> ดันเจี้ยน)
    private bool runActive;     // true = กำลังอยู่ในรอบดันเจี้ยน (ไปร้านกลางทางได้)
    private string hubSceneName;
    private string menuSceneName;
    private string runMessage = "";
    public bool HubLoop => hubLoop;
    public bool RunActive => runActive;

    // ค่าพื้นฐานของผู้เล่น (Player ลงทะเบียนไว้ตอนเริ่ม) ใช้คำนวณสเตตัสแม้อยู่ในซีนร้านที่ไม่มี Player
    private StatBlock baseStats = new StatBlock { maxHp = 100, maxMp = 30, attack = 10, defense = 2, magic = 12 };
    private StatBlock perLevelStats = new StatBlock { maxHp = 10, maxMp = 5, attack = 2, defense = 1, magic = 2 };

    private int boundSceneHandle = -1;

    // ---------- ดันเจี้ยนสุ่ม ----------
    private int floor = 1;
    private int dungeonSeed;
    private bool seedAssigned;
    public int Floor => floor;

    // seed ของดันเจี้ยนชั้นปัจจุบัน: ออกไปร้านแล้วกลับมาจะได้ seed เดิม (ผังเดิม) ลงชั้นใหม่จึงจะเปลี่ยน
    public int DungeonSeed
    {
        get
        {
            if (!seedAssigned)
            {
                dungeonSeed = Random.Range(1, int.MaxValue);
                seedAssigned = true;
            }
            return dungeonSeed;
        }
    }

    // ลงชั้นถัดไป: เพิ่มเลขชั้น สุ่ม seed ใหม่ ล้างข้อมูลที่ผูกกับผังเก่า (ศัตรูที่ฆ่า จุดเซฟ ตำแหน่งกลับ) แล้วโหลดซีนใหม่
    public void NextFloor(string sceneName)
    {
        if (player != null)
        {
            savedHp = player.Hp;
            savedMp = player.Mp;
            hasSavedVitals = true; // HP/MP ที่เหลือติดตัวไปชั้นถัดไป
        }
        floor++;
        dungeonSeed = Random.Range(1, int.MaxValue);
        seedAssigned = true;
        defeatedEnemies.Clear();
        hasReturnPoint = false;
        hasCheckPoint = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    private void Awake()
    {
        // ถ้ามี GameManager ตัวจริงอยู่แล้ว (มาจากซีนก่อนหน้า) ให้ทำลายตัวที่เพิ่งมากับซีนนี้ทิ้ง
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        SceneManager.sceneLoaded += OnSceneLoaded;

        life = StartLife;
        GiveStartingItems();

        if (GetComponent<BattleManager>() == null) gameObject.AddComponent<BattleManager>();
        EnsureUiManager();
    }

    private void Start()
    {
        BindScene(SceneManager.GetActiveScene());
        RefreshHud();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            Instance = null;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        BindScene(scene);
    }

    // เรียกทุกครั้งที่เข้าซีนใหม่: หา Player ของซีนนั้น, สร้าง HUD ถ้าจำเป็น, อัปเดตตัวเลขบนจอ
    private void BindScene(Scene scene)
    {
        if (boundSceneHandle == scene.handle) return;
        boundSceneHandle = scene.handle;

        Time.timeScale = 1f;
        EnsureUiManager();

        player = FindAnyObjectByType<Player>();
        if (player != null && !hasCheckPoint)
        {
            checkPoint = player.transform.position;
            hasCheckPoint = true;
        }
        RefreshHud();
    }

    private void EnsureUiManager()
    {
        if (FindAnyObjectByType<ShopManager>() != null) return; // ซีนร้านค้ามี UI ของตัวเอง ไม่ต้องมี HUD ดันเจี้ยน
        if (FindAnyObjectByType<MainMenuManager>() != null) return; // ซีนเมนูหลักก็เช่นกัน
        if (UIManager.Instance == null && FindAnyObjectByType<UIManager>() == null)
        {
            new GameObject("UIManager").AddComponent<UIManager>();
        }
    }

    public void RefreshHud()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null) return;
        ui.UpdateExpUI(experiencePoints, ExpToNextLevel);
        ui.UpdateLevelUI(level);
        ui.UpdateGoldUI(gold);
        ui.UpdateLifeUI(life);
        ui.UpdateFloorUI(floor);
    }

    // =====================================================================
    //  ซีน: ไป/กลับ ร้านค้า
    // =====================================================================
    public void EnterShop(string shopSceneName)
    {
        if (player == null) return;
        lastDungeonScene = SceneManager.GetActiveScene().name;
        LoadScene(shopSceneName);
    }

    public void ReturnToDungeon(string fallbackSceneName)
    {
        string target = string.IsNullOrEmpty(lastDungeonScene) ? fallbackSceneName : lastDungeonScene;
        LoadScene(target);
    }

    public void LoadScene(string sceneName)
    {
        if (player != null) SavePlayerState();
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }

    private void SavePlayerState()
    {
        savedHp = player.Hp;
        savedMp = player.Mp;
        hasSavedVitals = true;
        returnPosition = player.transform.position;
        returnRotation = player.transform.rotation;
        hasReturnPoint = true;
    }

    public bool HasSavedVitals => hasSavedVitals;
    public int SavedHp => savedHp;
    public int SavedMp => savedMp;

    // Player เรียกตอนเริ่มซีน: ถ้ากลับมาจากร้านจะได้ตำแหน่งเดิม (ใช้ได้ครั้งเดียว)
    public bool ConsumeReturnPoint(out Vector3 position, out Quaternion rotation)
    {
        position = returnPosition;
        rotation = returnRotation;
        bool had = hasReturnPoint;
        hasReturnPoint = false;
        return had;
    }

    // ศัตรูที่ฆ่าแล้ว จะไม่เกิดใหม่เมื่อกลับมาซีนดันเจี้ยน
    public void MarkEnemyDefeated(string id) { if (!string.IsNullOrEmpty(id)) defeatedEnemies.Add(id); }
    public bool IsEnemyDefeated(string id) { return !string.IsNullOrEmpty(id) && defeatedEnemies.Contains(id); }

    // =====================================================================
    //  สเตตัส (ค่าพื้นฐาน + เลเวล + อุปกรณ์)
    // =====================================================================
    public void RegisterPlayerStats(StatBlock baseValues, StatBlock perLevelValues)
    {
        baseStats = baseValues;
        perLevelStats = perLevelValues;
    }

    public StatBlock ComputeStats()
    {
        int growth = Mathf.Max(0, level - 1);
        return baseStats + perLevelStats * growth + EquipmentBonus();
    }

    public StatBlock EquipmentBonus()
    {
        StatBlock b = new StatBlock();
        AddBonus(ref b, equippedWeapon);
        AddBonus(ref b, equippedArmor);
        return b;
    }

    private static void AddBonus(ref StatBlock b, ItemSO it)
    {
        if (it == null) return;
        b.attack += it.bonusAttack;
        b.defense += it.bonusDefense;
        b.magic += it.bonusMagic;
        b.maxHp += it.bonusMaxHp;
        b.maxMp += it.bonusMaxMp;
    }

    public string BuildStatusText()
    {
        StatBlock s = ComputeStats();
        StatBlock e = EquipmentBonus();
        int hp, mp;
        GetVitals(out hp, out mp, s);
        string w = equippedWeapon != null ? equippedWeapon.itemName : "-";
        string a = equippedArmor != null ? equippedArmor.itemName : "-";
        return "Lv " + level + "      Gold " + gold + "\n"
             + "HP " + hp + "/" + s.maxHp + "      MP " + mp + "/" + s.maxMp + "\n"
             + "ATK " + s.attack + (e.attack != 0 ? " (+" + e.attack + ")" : "")
             + "      DEF " + s.defense + (e.defense != 0 ? " (+" + e.defense + ")" : "")
             + "      MAG " + s.magic + (e.magic != 0 ? " (+" + e.magic + ")" : "") + "\n"
             + "Weapon: " + w + "      Armor: " + a;
    }

    private void GetVitals(out int hp, out int mp, StatBlock max)
    {
        if (player != null) { hp = player.Hp; mp = player.Mp; }
        else if (hasSavedVitals) { hp = Mathf.Min(savedHp, max.maxHp); mp = Mathf.Min(savedMp, max.maxMp); }
        else { hp = max.maxHp; mp = max.maxMp; }
    }

    // =====================================================================
    //  EXP / เลเวล / Gold
    // =====================================================================
    public void AddGold(int amount)
    {
        gold += amount;
        Debug.Log($"Gained {amount} gold. Total: {gold}");
        UIManager.Instance?.UpdateGoldUI(gold);
    }

    public bool TrySpendGold(int amount)
    {
        if (amount < 0 || gold < amount) return false;
        gold -= amount;
        UIManager.Instance?.UpdateGoldUI(gold);
        return true;
    }

    public void GainExperience(int exp)
    {
        experiencePoints += exp;
        Debug.Log($"Player gained {exp} experience points.");
        CheckLevelUp();
        UIManager.Instance?.UpdateExpUI(experiencePoints, ExpToNextLevel);
        UIManager.Instance?.UpdateLevelUI(level);
    }

    private void CheckLevelUp()
    {
        bool leveled = false;
        while (experiencePoints >= ExpToNextLevel)
        {
            experiencePoints -= ExpToNextLevel;
            level++;
            leveled = true;
            Debug.Log($"Leveled up to Level {level}!");
        }
        if (leveled && player != null) player.RecalculateStats(); // สเตตัสใหม่ตามเลเวล
    }

    // =====================================================================
    //  คลังไอเทมและอุปกรณ์
    // =====================================================================
    public static bool SameItem(ItemSO a, ItemSO b)
    {
        if (a == null || b == null) return false;
        return a == b || (a.itemName == b.itemName && a.itemType == b.itemType);
    }

    public void AddItem(ItemSO item, int count = 1)
    {
        if (item == null || count <= 0) return;
        foreach (ItemStack s in inventory)
        {
            if (SameItem(s.item, item)) { s.count += count; return; }
        }
        inventory.Add(new ItemStack { item = item, count = count });
    }

    // เอาไอเทมออกจากคลัง 1 ชิ้น คืนค่า false ถ้าไม่มี
    public bool UseItem(ItemSO item)
    {
        for (int i = 0; i < inventory.Count; i++)
        {
            if (!SameItem(inventory[i].item, item)) continue;
            if (inventory[i].count <= 0) return false;
            inventory[i].count--;
            if (inventory[i].count <= 0) inventory.RemoveAt(i);
            return true;
        }
        return false;
    }

    public int CountOf(ItemSO item)
    {
        foreach (ItemStack s in inventory) if (SameItem(s.item, item)) return s.count;
        return 0;
    }

    public bool EquipItem(ItemSO item)
    {
        if (item == null || item.itemType == ItemType.Consumable) return false;
        if (!UseItem(item)) return false;

        if (item.itemType == ItemType.Weapon)
        {
            if (equippedWeapon != null) AddItem(equippedWeapon, 1);
            equippedWeapon = item;
        }
        else
        {
            if (equippedArmor != null) AddItem(equippedArmor, 1);
            equippedArmor = item;
        }
        OnEquipmentChanged();
        return true;
    }

    public void Unequip(ItemType slot)
    {
        if (slot == ItemType.Weapon && equippedWeapon != null) { AddItem(equippedWeapon, 1); equippedWeapon = null; }
        else if (slot == ItemType.Armor && equippedArmor != null) { AddItem(equippedArmor, 1); equippedArmor = null; }
        else return;
        OnEquipmentChanged();
    }

    private void OnEquipmentChanged()
    {
        if (player != null)
        {
            player.RecalculateStats();
        }
    }

    // ใช้ยานอกการต่อสู้ (จากหน้ากระเป๋า) คืนข้อความบอกผล
    public string UseConsumableOutsideBattle(ItemSO item)
    {
        if (item == null || item.itemType != ItemType.Consumable) return "";
        if (BattleManager.Instance != null && BattleManager.Instance.IsInBattle) return "";

        StatBlock max = ComputeStats();
        int hp, mp;
        GetVitals(out hp, out mp, max);
        bool needHp = item.healHp > 0 && hp < max.maxHp;
        bool needMp = item.healMp > 0 && mp < max.maxMp;
        if (!needHp && !needMp) return "No effect right now.";
        if (!UseItem(item)) return "";

        if (player != null)
        {
            if (item.healHp > 0) player.Heal(item.healHp);
            if (item.healMp > 0) player.RestoreMp(item.healMp);
        }
        else
        {
            savedHp = Mathf.Min(max.maxHp, hp + Mathf.Max(0, item.healHp));
            savedMp = Mathf.Min(max.maxMp, mp + Mathf.Max(0, item.healMp));
            hasSavedVitals = true;
        }
        return "Used " + item.itemName + ".";
    }

    // =====================================================================
    //  ตาย / เกิดใหม่ / จุดเซฟ / ชนะ
    // =====================================================================
    public void OnPlayerDeath()
    {
        life--;
        if( life <= 0 )
        {
            // GameOver
            SetEnablePlayer(false);
            UIManager.Instance?.SetVisibleLosePenel(true);
            if (hubLoop) StartCoroutine(EndRunAfterDelay(false)); // วงจรเกม: กลับร้านค้า
        }
        else
        {
            StartCoroutine(Respawn());
        }
        UIManager.Instance?.UpdateLifeUI(life);
    }

    private IEnumerator Respawn()
    {
        yield return new WaitForSeconds(respawnDelay);

        if(player != null )
        {
            SetEnablePlayer(true);
            player.RespawnAt(checkPoint);
        }
    }

    public void SetEnablePlayer(bool enable)
    {
        if (player != null)
        {
            player.enabled = enable;
        }
    }

    public void SetCheckPoint(Vector3 pos)
    {
        checkPoint = pos;
        hasCheckPoint = true;
    }

    public void EnterWinZone()
    {
        // you Win!!
        SetEnablePlayer(false);
        UIManager.Instance?.SetVisibleWinPenel(true);
        if (hubLoop) StartCoroutine(EndRunAfterDelay(true)); // วงจรเกม: กลับร้านค้า พร้อมโบนัส
    }

    // =====================================================================
    //  วงจรเกม: เริ่มเกมใหม่ / เริ่มรอบดันเจี้ยน / จบรอบ / กลับเมนู
    // =====================================================================
    private void GiveStartingItems()
    {
        foreach (ItemStack s in startItems)
        {
            if (s != null && s.item != null && s.count > 0) AddItem(s.item, s.count);
        }
        if (inventory.Count == 0) AddItem(ItemSO.DefaultHealthPotion, 3);
    }

    // ล้างความก้าวหน้าทั้งหมดกลับเป็นเริ่มเกมใหม่
    private void ResetState()
    {
        StopAllCoroutines();
        gold = 0;
        experiencePoints = 0;
        level = 1;
        life = StartLife;
        inventory.Clear();
        equippedWeapon = null;
        equippedArmor = null;
        hasSavedVitals = false;
        hasReturnPoint = false;
        hasCheckPoint = false;
        lastDungeonScene = null;
        defeatedEnemies.Clear();
        floor = 1;
        seedAssigned = false;
        runActive = false;
        GiveStartingItems();
    }

    // กดปุ่ม Start Game ที่เมนูหลัก: เริ่มเกมใหม่ มีเงินเริ่มต้น แล้วไปซีนร้านค้า
    public void StartNewGame(int startingGold, string shopSceneName)
    {
        menuSceneName = SceneManager.GetActiveScene().name;
        hubSceneName = shopSceneName;
        ResetState();
        gold = Mathf.Max(0, startingGold);
        hubLoop = true;
        runMessage = "Welcome! You start with " + gold + " gold. Buy some gear, then enter the dungeon.";
        Time.timeScale = 1f;
        SceneManager.LoadScene(shopSceneName);
    }

    // กดปุ่ม Enter Dungeon ที่ร้านค้า: เริ่มรอบใหม่ที่ชั้น 1 (ผังใหม่ HP/MP เต็ม ชีวิตเต็ม)
    public void StartRun(string dungeonSceneName)
    {
        runActive = true;
        floor = 1;
        dungeonSeed = Random.Range(1, int.MaxValue);
        seedAssigned = true;
        life = StartLife;
        defeatedEnemies.Clear();
        hasCheckPoint = false;
        hasReturnPoint = false;
        hasSavedVitals = false;
        runMessage = "";
        lastDungeonScene = dungeonSceneName;
        Time.timeScale = 1f;
        SceneManager.LoadScene(dungeonSceneName);
    }

    private IEnumerator EndRunAfterDelay(bool victory)
    {
        yield return new WaitForSecondsRealtime(endRunDelay);
        EndRun(victory);
    }

    // จบรอบดันเจี้ยน (เคลียร์ครบ หรือแพ้จนชีวิตหมด) แล้วกลับร้านค้า ของ เลเวล Gold ที่ได้มายังอยู่ครบ
    public void EndRun(bool victory)
    {
        runActive = false;
        hasSavedVitals = false;   // กลับร้านแล้วพักฟื้นเต็ม
        hasReturnPoint = false;
        hasCheckPoint = false;
        defeatedEnemies.Clear();
        life = StartLife;

        if (victory)
        {
            gold += runClearGoldBonus;
            runMessage = "Dungeon cleared!  +" + runClearGoldBonus + " gold bonus.";
        }
        else
        {
            runMessage = "You were defeated... Rest up and try again.";
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(string.IsNullOrEmpty(hubSceneName) ? "Shop" : hubSceneName);
    }

    // ข้อความจากรอบที่เพิ่งจบ (หน้าร้านค้าอ่านไปแสดง ใช้แล้วหาย)
    public string TakeRunMessage()
    {
        string m = runMessage;
        runMessage = "";
        return m;
    }

    public void GoToMenu()
    {
        hubLoop = false;
        runActive = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(string.IsNullOrEmpty(menuSceneName) ? "MainMenu" : menuSceneName);
    }
}
