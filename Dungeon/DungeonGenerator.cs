using System.Collections.Generic;
using UnityEngine;

// สร้างดันเจี้ยนแบบสุ่มตอนเริ่มซีน: ห้องสี่เหลี่ยมหลายห้อง + ทางเดินเชื่อมกัน + กำแพง
// แล้ววางผู้เล่น ศัตรู จุดเซฟ ประตูร้านค้า และทางลงชั้นถัดไปให้เอง
//
// - ทุกครั้งที่ลงชั้นใหม่ (หรือเริ่มเกมใหม่) จะได้ผังไม่ซ้ำกัน เพราะใช้ seed ใหม่
// - ออกไปร้านค้าแล้วกลับมา จะได้ผังเดิม (seed เดิมถูกเก็บไว้ที่ GameManager)
// - ศัตรูที่ฆ่าแล้วไม่เกิดใหม่ (ผังเดิมทำให้รหัสศัตรูตรงกัน)
//
// วิธีใช้: ใส่ไว้ใน Scene ที่มี Player, GameManager (ไม่ต้องมีพื้น/กำแพง/ศัตรูในซีน เพราะสร้างให้เอง)
[DefaultExecutionOrder(-200)] // ทำก่อน AutoNavMesh และ Player
public class DungeonGenerator : MonoBehaviour
{
    [Header("Seed")]
    [Tooltip("0 = สุ่มใหม่ทุกครั้งที่ลงดันเจี้ยน, ใส่เลขอื่น = ได้ผังเดิมทุกครั้ง (ใช้ทดสอบ/แชร์ผังกัน)")]
    [SerializeField] private int fixedSeed = 0;

    [Header("Layout (หน่วย tile)")]
    [SerializeField] private int gridX = 4;          // จำนวนช่องห้องแนวกว้าง
    [SerializeField] private int gridY = 4;          // จำนวนช่องห้องแนวลึก
    [SerializeField] private int cellTiles = 14;     // ขนาดแต่ละช่อง
    [SerializeField] private int roomMinTiles = 5;   // ขนาดห้องเล็กสุด
    [SerializeField] private int roomMaxTiles = 11;  // ขนาดห้องใหญ่สุด
    [SerializeField] private int roomCountMin = 6;   // จำนวนห้องน้อยสุด
    [SerializeField] private int roomCountMax = 10;  // จำนวนห้องมากสุด
    [SerializeField] private int extraLoops = 2;     // ทางเดินเพิ่มให้วนกลับได้
    [SerializeField] private int corridorTiles = 2;  // ความกว้างทางเดิน
    [SerializeField] private float tileSize = 2f;    // 1 tile = กี่เมตร
    [SerializeField] private float wallHeight = 3f;

    [Header("Floors & Enemies")]
    [SerializeField] private int finalFloor = 3;               // ชั้นสุดท้าย ทางออกชั้นนี้ = ชนะเกม
    [SerializeField] private int minEnemiesPerRoom = 1;   // ศัตรูต่อห้องถูกจำกัดไม่เกิน 1 ตัวในโค้ด (0 = บางห้องว่างได้)
    [SerializeField] private int maxEnemiesPerRoom = 1;
    [SerializeField] private float statGrowthPerFloor = 0.3f;  // ศัตรูแข็งขึ้นกี่ % ต่อชั้น (0.3 = 30%)

    [Header("Enemy Models (ลาก Prefab โมเดลมาใส่ ว่าง = ใช้แคปซูลสีเดิม)")]
    [SerializeField] private GameObject skeletonModel;
    [SerializeField] private GameObject goblinModel;
    [SerializeField] private GameObject knightModel;
    [SerializeField] private GameObject bossModel;
    [Tooltip("Animator Controller ที่ใช้เล่นท่าเดิน/โจมตีของศัตรู (ใช้กับโมเดลที่ยังไม่มี Controller) ต้องมีพารามิเตอร์ MovementState (Int) และ Attack (Trigger)")]
    [SerializeField] private RuntimeAnimatorController enemyAnimatorController;

    [Header("Enemy Names (ชื่อที่แสดงในหน้าต่อสู้ ว่าง = ใช้ชื่อเดิม)")]
    [SerializeField] private string skeletonName = "Skeleton";
    [SerializeField] private string goblinName = "Goblin";
    [SerializeField] private string knightName = "Knight";
    [SerializeField] private string bossName = "Boss";

    private class Room
    {
        public int index;
        public Vector2Int cell;
        public int x, y, w, h; // หน่วย tile
        public readonly List<Room> links = new List<Room>();
        public int dist = -1;
        public Vector2Int Center { get { return new Vector2Int(x + w / 2, y + h / 2); } }
    }

    private struct Archetype
    {
        public string name;
        public int hp, attack, defense, exp, gold;
        public float heavy, guard, scale;
        public Color color;

        public Archetype(string name, int hp, int attack, int defense, int exp, int gold, float heavy, float guard, float scale, Color color)
        {
            this.name = name; this.hp = hp; this.attack = attack; this.defense = defense; this.exp = exp; this.gold = gold;
            this.heavy = heavy; this.guard = guard; this.scale = scale; this.color = color;
        }
    }

    private struct Theme
    {
        public Color floor, wall, light;
        public Theme(Color floor, Color wall, Color light) { this.floor = floor; this.wall = wall; this.light = light; }
    }

    private static readonly Archetype Skeleton = new Archetype("Skeleton", 60, 10, 3, 40, 25, 0.20f, 0.15f, 1.00f, new Color(0.85f, 0.85f, 0.80f));
    private static readonly Archetype Goblin = new Archetype("Goblin", 40, 12, 1, 30, 20, 0.30f, 0.10f, 0.85f, new Color(0.30f, 0.70f, 0.20f));
    private static readonly Archetype Knight = new Archetype("Knight", 110, 14, 6, 80, 60, 0.25f, 0.25f, 1.10f, new Color(0.45f, 0.50f, 0.75f));
    private static readonly Archetype Boss = new Archetype("Boss", 250, 18, 8, 300, 200, 0.35f, 0.20f, 1.50f, new Color(0.65f, 0.10f, 0.75f));

    private static readonly Theme[] Themes =
    {
        new Theme(new Color(0.30f, 0.30f, 0.32f), new Color(0.20f, 0.18f, 0.17f), new Color(1.00f, 0.80f, 0.55f)), // หิน
        new Theme(new Color(0.22f, 0.30f, 0.22f), new Color(0.14f, 0.20f, 0.14f), new Color(0.70f, 1.00f, 0.60f)), // มอส
        new Theme(new Color(0.35f, 0.25f, 0.22f), new Color(0.25f, 0.12f, 0.10f), new Color(1.00f, 0.55f, 0.35f)), // ลาวา
        new Theme(new Color(0.30f, 0.34f, 0.42f), new Color(0.18f, 0.22f, 0.32f), new Color(0.60f, 0.80f, 1.00f))  // น้ำแข็ง
    };

    private static readonly Vector2Int[] Dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    private System.Random rng;
    private GameObject root;
    private readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

    public int LastSeed { get; private set; }

    private void Awake()
    {
        Generate();
    }

    // สร้างใหม่ (เรียกซ้ำได้ตอนเล่นเพื่อทดสอบ: คลิกขวาที่คอมโพเนนต์ > Regenerate Now)
    [ContextMenu("Regenerate Now")]
    public void Generate()
    {
        if (root != null) Destroy(root);
        root = new GameObject("GeneratedDungeon");

        GameManager gm = GameManager.Instance;
        int floor = gm != null ? gm.Floor : 1;
        int seed = fixedSeed != 0 ? fixedSeed + floor * 7919 : (gm != null ? gm.DungeonSeed : Random.Range(1, int.MaxValue));
        LastSeed = seed;
        rng = new System.Random(seed);

        int W = gridX * cellTiles;
        int H = gridY * cellTiles;
        int rMax = Mathf.Max(3, Mathf.Min(roomMaxTiles, cellTiles - 2));
        int rMin = Mathf.Clamp(roomMinTiles, 3, rMax);

        // ---------- 1) วางห้องและทางเดินในตาราง ----------
        bool[,] floorGrid = new bool[W, H];
        Room[,] cellRoom = new Room[gridX, gridY];
        List<Room> rooms = new List<Room>();

        int target = Mathf.Clamp(rng.Next(roomCountMin, roomCountMax + 1), 2, gridX * gridY);
        AddRoom(new Vector2Int(rng.Next(gridX), rng.Next(gridY)), rooms, cellRoom, floorGrid, rMin, rMax);

        while (rooms.Count < target)
        {
            List<Room> parents = new List<Room>();
            List<Vector2Int> cells = new List<Vector2Int>();
            foreach (Room r in rooms)
            {
                foreach (Vector2Int d in Dirs)
                {
                    Vector2Int c = r.cell + d;
                    if (c.x < 0 || c.y < 0 || c.x >= gridX || c.y >= gridY || cellRoom[c.x, c.y] != null) continue;
                    parents.Add(r);
                    cells.Add(c);
                }
            }
            if (cells.Count == 0) break;

            int pick = rng.Next(cells.Count);
            Room nr = AddRoom(cells[pick], rooms, cellRoom, floorGrid, rMin, rMax);
            Link(parents[pick], nr, floorGrid, W, H);
        }

        for (int i = 0; i < extraLoops; i++)
        {
            Room a = rooms[rng.Next(rooms.Count)];
            Vector2Int c = a.cell + Dirs[rng.Next(Dirs.Length)];
            if (c.x < 0 || c.y < 0 || c.x >= gridX || c.y >= gridY) continue;
            Room b = cellRoom[c.x, c.y];
            if (b == null || a.links.Contains(b)) continue;
            Link(a, b, floorGrid, W, H);
        }

        // ---------- 2) เลือกบทบาทของแต่ละห้อง ----------
        Room start = rooms[0];
        ComputeDistances(start, rooms);

        Room exit = start;
        foreach (Room r in rooms)
        {
            if (r == start) continue;
            if (r.dist > exit.dist || (r.dist == exit.dist && rng.Next(2) == 0)) exit = r;
        }

        List<Room> others = new List<Room>();
        foreach (Room r in rooms) if (r != start && r != exit) others.Add(r);

        Room shop = others.Count > 0 ? others[rng.Next(others.Count)] : start;
        Room checkpointRoom = start;
        int bestGap = int.MaxValue;
        foreach (Room r in others)
        {
            if (r == shop && others.Count > 1) continue;
            int gap = Mathf.Abs(r.dist * 2 - exit.dist);
            if (gap < bestGap) { bestGap = gap; checkpointRoom = r; }
        }

        // ---------- 3) สร้างพื้นและกำแพง ----------
        Theme theme = Themes[rng.Next(Themes.Length)];
        Material floorMat = Mat(theme.floor);
        Material wallMat = Mat(theme.wall);

        Transform geo = new GameObject("Geometry").transform;
        geo.SetParent(root.transform, false);

        foreach (RectInt r in MergeRects(floorGrid, W, H))
        {
            Box(geo, "Floor", RectCenter(r, W, H, -0.5f), new Vector3(r.width * tileSize, 1f, r.height * tileSize), floorMat);
        }

        bool[,] wallGrid = new bool[W, H];
        for (int x = 0; x < W; x++)
        {
            for (int y = 0; y < H; y++)
            {
                if (floorGrid[x, y]) continue;
                for (int dx = -1; dx <= 1 && !wallGrid[x, y]; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        if (floorGrid[nx, ny]) { wallGrid[x, y] = true; break; }
                    }
                }
            }
        }
        foreach (RectInt r in MergeRects(wallGrid, W, H))
        {
            Box(geo, "Wall", RectCenter(r, W, H, wallHeight * 0.5f), new Vector3(r.width * tileSize, wallHeight, r.height * tileSize), wallMat);
        }

        foreach (Room r in rooms)
        {
            GameObject lightGo = new GameObject("RoomLight_" + r.index);
            lightGo.transform.SetParent(root.transform, false);
            lightGo.transform.position = TileToWorld(r.Center, W, H) + Vector3.up * 2.4f;
            Light l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = theme.light;
            l.intensity = 1.4f;
            l.range = Mathf.Max(r.w, r.h) * tileSize * 0.9f;
        }

        // ---------- 4) NavMesh (แผนที่เดินได้ของศัตรู) ----------
        AutoNavMesh nav = FindAnyObjectByType<AutoNavMesh>();
        if (nav == null) nav = new GameObject("AutoNavMesh").AddComponent<AutoNavMesh>();
        nav.Configure(Vector3.zero, new Vector3(W * tileSize + 20f, 30f, H * tileSize + 20f));
        nav.Build();

        // ---------- 5) ผู้เล่น ทางออก ร้านค้า จุดเซฟ ----------
        Player player = FindAnyObjectByType<Player>();
        if (player != null)
        {
            Vector3 p = TileToWorld(start.Center, W, H);
            p.y = player.transform.position.y;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.position = p;
            if (cc != null) cc.enabled = true;
        }
        else
        {
            Debug.LogWarning("[Dungeon] ไม่พบ Player ใน Scene (ต้องมี Player อยู่ใน Scene)");
        }

        Vector3 exitPos = TileToWorld(exit.Center, W, H);
        GameObject exitGo = Box(root.transform, "ExitStairs", exitPos + Vector3.up, new Vector3(3f, 2f, 3f), Mat(floor >= finalFloor ? new Color(1f, 0.85f, 0.2f) : new Color(0.2f, 0.9f, 0.4f)));
        exitGo.GetComponent<BoxCollider>().isTrigger = true;
        exitGo.AddComponent<DungeonExit>().Setup(floor >= finalFloor);

        if (shop != null)
        {
            Vector3 sp = TileToWorld(shop.Center, W, H);
            Box(root.transform, "ShopDoor", sp + new Vector3(0f, 1.5f, 2.5f), new Vector3(2.5f, 3f, 0.4f), Mat(new Color(0.65f, 0.35f, 0.95f)));
            GameObject zone = new GameObject("ShopEntranceZone");
            zone.transform.SetParent(root.transform, false);
            zone.transform.position = sp + Vector3.up;
            BoxCollider bc = zone.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.size = new Vector3(5f, 3f, 4f);
            zone.AddComponent<ShopEntrance>();
        }

        if (checkpointRoom != null)
        {
            Vector3 cp = TileToWorld(checkpointRoom.Center, W, H) + new Vector3(-2f, 0.75f, -2f);
            GameObject cylinder = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinder.name = "Checkpoint";
            cylinder.transform.SetParent(root.transform, false);
            cylinder.transform.position = cp;
            cylinder.transform.localScale = new Vector3(1f, 0.75f, 1f);
            cylinder.GetComponent<Renderer>().sharedMaterial = Mat(new Color(1f, 0.85f, 0.2f));
            cylinder.AddComponent<CheckPoint>();
        }

        // ---------- 6) ศัตรู ----------
        Transform enemyRoot = new GameObject("Enemies").transform;
        enemyRoot.SetParent(root.transform, false);
        Transform patrolRoot = new GameObject("PatrolPoints").transform;
        patrolRoot.SetParent(root.transform, false);

        int enemyCount = 0;
        foreach (Room r in rooms)
        {
            if (r == start || r == shop) continue;

            if (r == exit && floor >= finalFloor)
            {
                SpawnEnemy(r, 0, Boss, floor, W, H, enemyRoot, patrolRoot);
                enemyCount++;
                continue;
            }

            // ห้องละไม่เกิน 1 ตัว (ห้องบอสไม่เกี่ยว ถูกจัดการด้านบนแล้ว)
            int count = Mathf.Clamp(rng.Next(minEnemiesPerRoom, maxEnemiesPerRoom + 1), 0, 1);
            for (int i = 0; i < count; i++)
            {
                SpawnEnemy(r, i, PickArchetype(floor), floor, W, H, enemyRoot, patrolRoot);
                enemyCount++;
            }
        }

        Debug.Log("[Dungeon] Floor " + floor + "  seed " + seed + "  rooms " + rooms.Count + "  enemies " + enemyCount
                  + (floor >= finalFloor ? "  (FINAL FLOOR)" : ""));
    }

    // =====================================================================
    //  ห้องและทางเดิน
    // =====================================================================
    private Room AddRoom(Vector2Int cell, List<Room> rooms, Room[,] cellRoom, bool[,] floorGrid, int rMin, int rMax)
    {
        int w = rng.Next(rMin, rMax + 1);
        int h = rng.Next(rMin, rMax + 1);
        Room r = new Room { index = rooms.Count, cell = cell, w = w, h = h };
        r.x = cell.x * cellTiles + 1 + rng.Next(0, cellTiles - w - 1);
        r.y = cell.y * cellTiles + 1 + rng.Next(0, cellTiles - h - 1);
        for (int i = 0; i < w; i++)
            for (int j = 0; j < h; j++)
                floorGrid[r.x + i, r.y + j] = true;
        rooms.Add(r);
        cellRoom[cell.x, cell.y] = r;
        return r;
    }

    private void Link(Room a, Room b, bool[,] g, int W, int H)
    {
        a.links.Add(b);
        b.links.Add(a);

        Vector2Int pa = a.Center, pb = b.Center;
        bool horizontalFirst = rng.Next(2) == 0;
        Vector2Int corner = horizontalFirst ? new Vector2Int(pb.x, pa.y) : new Vector2Int(pa.x, pb.y);
        CarveLine(g, pa, corner, W, H);
        CarveLine(g, corner, pb, W, H);
    }

    private void CarveLine(bool[,] g, Vector2Int a, Vector2Int b, int W, int H)
    {
        int dx = Mathf.Clamp(b.x - a.x, -1, 1);
        int dy = Mathf.Clamp(b.y - a.y, -1, 1);
        Vector2Int p = a;
        int guard = W + H + 4;
        while (guard-- > 0)
        {
            CarveSquare(g, p, W, H);
            if (p == b) break;
            p.x += dx;
            p.y += dy;
        }
    }

    private void CarveSquare(bool[,] g, Vector2Int p, int W, int H)
    {
        int off = corridorTiles / 2;
        for (int i = 0; i < corridorTiles; i++)
        {
            for (int j = 0; j < corridorTiles; j++)
            {
                int x = p.x + i - off;
                int y = p.y + j - off;
                if (x >= 1 && y >= 1 && x < W - 1 && y < H - 1) g[x, y] = true;
            }
        }
    }

    private void ComputeDistances(Room start, List<Room> rooms)
    {
        foreach (Room r in rooms) r.dist = -1;
        Queue<Room> queue = new Queue<Room>();
        start.dist = 0;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            Room cur = queue.Dequeue();
            foreach (Room n in cur.links)
            {
                if (n.dist >= 0) continue;
                n.dist = cur.dist + 1;
                queue.Enqueue(n);
            }
        }
    }

    // รวมช่องที่ติดกันเป็นสี่เหลี่ยมใหญ่ๆ เพื่อลดจำนวนกล่อง (เกมจะไม่หน่วง)
    private List<RectInt> MergeRects(bool[,] grid, int W, int H)
    {
        bool[,] used = new bool[W, H];
        List<RectInt> result = new List<RectInt>();
        for (int y = 0; y < H; y++)
        {
            for (int x = 0; x < W; x++)
            {
                if (!grid[x, y] || used[x, y]) continue;

                int w = 1;
                while (x + w < W && grid[x + w, y] && !used[x + w, y]) w++;

                int h = 1;
                bool ok = true;
                while (ok && y + h < H)
                {
                    for (int i = 0; i < w; i++)
                    {
                        if (!grid[x + i, y + h] || used[x + i, y + h]) { ok = false; break; }
                    }
                    if (ok) h++;
                }

                for (int i = 0; i < w; i++)
                    for (int j = 0; j < h; j++)
                        used[x + i, y + j] = true;

                result.Add(new RectInt(x, y, w, h));
            }
        }
        return result;
    }

    // =====================================================================
    //  ศัตรู
    // =====================================================================
    private Archetype PickArchetype(int floor)
    {
        int roll = rng.Next(100);
        if (floor >= 2 && roll < 25) return Knight;
        if (roll < 60) return Skeleton;
        return Goblin;
    }

    private void SpawnEnemy(Room room, int index, Archetype a, int floor, int W, int H, Transform enemyRoot, Transform patrolRoot)
    {
        Vector3 pos = RandomPointInRoom(room, W, H);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = a.name + "_" + room.index + "_" + index;
        go.transform.SetParent(enemyRoot, false);
        go.transform.position = pos;
        go.transform.localScale = Vector3.one * a.scale;
        go.GetComponent<Renderer>().sharedMaterial = Mat(a.color);
        AttachModel(go, a.name);

        Enemy enemy = go.AddComponent<Enemy>(); // เพิ่ม NavMeshAgent ให้เอง (ต้องวางบน NavMesh ก่อน จึงสร้างหลัง Build)
        NavMeshAgentOffset(go, a.scale);

        // จุดเดินตรวจ 3 จุดในห้องเดียวกัน
        Transform[] points = new Transform[3];
        for (int i = 0; i < points.Length; i++)
        {
            GameObject p = new GameObject(go.name + "_Patrol_" + i);
            p.transform.SetParent(patrolRoot, false);
            p.transform.position = RandomPointInRoom(room, W, H);
            points[i] = p.transform;
        }
        enemy.SetPatrolPoints(points);

        float stat = 1f + statGrowthPerFloor * (floor - 1);
        float reward = 1f + 0.25f * (floor - 1);
        EnemyBattleData d = go.AddComponent<EnemyBattleData>();
        d.displayName = DisplayNameFor(a.name) + (floor > 1 ? " Lv" + floor : "");
        d.maxHp = Mathf.RoundToInt(a.hp * stat);
        d.attack = Mathf.RoundToInt(a.attack * stat);
        d.defense = Mathf.RoundToInt(a.defense * (1f + 0.2f * (floor - 1)));
        d.expReward = Mathf.RoundToInt(a.exp * reward);
        d.goldReward = Mathf.RoundToInt(a.gold * reward);
        d.heavyChance = a.heavy;
        d.guardChance = a.guard;
    }

    // ถ้าใส่ Prefab โมเดลของศัตรูชนิดนี้ไว้ใน Inspector: ซ่อนแคปซูล แล้วเอาโมเดลมาเป็นลูกแทน
    // (แคปซูลยังอยู่เป็น Collider ให้ผู้เล่นคลิกโจมตีได้ และ Enemy จะหา Animator จากโมเดลลูกเอง)
    private void AttachModel(GameObject capsule, string archetypeName)
    {
        GameObject prefab = null;
        switch (archetypeName)
        {
            case "Skeleton": prefab = skeletonModel; break;
            case "Goblin": prefab = goblinModel; break;
            case "Knight": prefab = knightModel; break;
            case "Boss": prefab = bossModel; break;
        }
        if (prefab == null) return;

        capsule.GetComponent<MeshRenderer>().enabled = false;

        GameObject model = Instantiate(prefab, capsule.transform);
        model.transform.SetLocalPositionAndRotation(new Vector3(0f, -1f, 0f), prefab.transform.localRotation); // -1 = ปลายเท้าอยู่ที่พื้นของแคปซูล
        foreach (Collider c in model.GetComponentsInChildren<Collider>()) c.enabled = false;
        foreach (Animator an in model.GetComponentsInChildren<Animator>())
        {
            an.applyRootMotion = false; // ให้ NavMeshAgent เป็นคนขยับ ไม่งั้นโมเดลอาจไหลหรือจม
            if (an.runtimeAnimatorController == null && enemyAnimatorController != null) an.runtimeAnimatorController = enemyAnimatorController;
        }

        // ปรับความสูงอัตโนมัติ: ให้จุดต่ำสุดของโมเดลอยู่ที่พื้นของแคปซูลพอดี (แก้ปัญหาโมเดลจมหรือลอยเพราะจุดหมุนไม่เท่ากัน)
        float lowest = float.MaxValue;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) lowest = Mathf.Min(lowest, r.bounds.min.y);
        }
        if (lowest == float.MaxValue) return;

        float capsuleBottom = capsule.transform.position.y - capsule.transform.lossyScale.y; // แคปซูลสูง 2 x scale จุดหมุนอยู่กลางตัว
        model.transform.position += Vector3.up * (capsuleBottom - lowest);
    }

    // ชื่อที่ตั้งใน Inspector (ใช้แสดงในหน้าต่อสู้เท่านั้น ชื่อ GameObject ภายในยังเป็นชื่อเดิม เพื่อให้ระบบจำศัตรูที่ถูกฆ่าไปแล้วทำงานถูก)
    private string DisplayNameFor(string archetypeName)
    {
        string custom = null;
        switch (archetypeName)
        {
            case "Skeleton": custom = skeletonName; break;
            case "Goblin": custom = goblinName; break;
            case "Knight": custom = knightName; break;
            case "Boss": custom = bossName; break;
        }
        return string.IsNullOrWhiteSpace(custom) ? archetypeName : custom;
    }

    private static void NavMeshAgentOffset(GameObject go, float scale)
    {
        UnityEngine.AI.NavMeshAgent agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) agent.baseOffset = scale; // แคปซูลสูง 2 x scale จุดหมุนอยู่กลางตัว
    }

    private Vector3 RandomPointInRoom(Room room, int W, int H)
    {
        int mx = Mathf.Min(2, (room.w - 1) / 2);
        int my = Mathf.Min(2, (room.h - 1) / 2);
        int tx = room.x + mx + rng.Next(0, Mathf.Max(1, room.w - mx * 2));
        int ty = room.y + my + rng.Next(0, Mathf.Max(1, room.h - my * 2));
        return TileToWorld(new Vector2Int(tx, ty), W, H);
    }

    // =====================================================================
    //  ตัวช่วย
    // =====================================================================
    private Vector3 TileToWorld(Vector2Int t, int W, int H)
    {
        return new Vector3((t.x + 0.5f - W * 0.5f) * tileSize, 0f, (t.y + 0.5f - H * 0.5f) * tileSize);
    }

    private Vector3 RectCenter(RectInt r, int W, int H, float y)
    {
        return new Vector3((r.x + r.width * 0.5f - W * 0.5f) * tileSize, y, (r.y + r.height * 0.5f - H * 0.5f) * tileSize);
    }

    private GameObject Box(Transform parent, string objName, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = objName;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    private Material Mat(Color c)
    {
        Material m;
        if (!materials.TryGetValue(c, out m))
        {
            m = BattleArena.MakeMat(c);
            materials[c] = m;
        }
        return m;
    }
}
