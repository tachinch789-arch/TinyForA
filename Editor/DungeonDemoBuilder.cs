using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

// เมนูใน Tools > Dungeon Demo
//   1. Create Demo Scene Objects : สร้างฉากดันเจี้ยนเดโมให้ครบในคลิกเดียว (รวมประตูเข้าร้าน)
//   2. Create Shop Scene         : สร้าง Scene ร้านค้า + ใส่ทั้งสองซีนใน Build Settings ให้
//   3. Add Shop Entrance         : เพิ่มประตูเข้าร้านลงใน Scene ที่เปิดอยู่ (กรณีสร้างเดโมไปแล้ว)
//   4. Create Main Menu (Menu + Shop + Dungeon loop) : สร้างซีนเมนูหลักและเรียง Build Settings
//   5. Create Random Dungeon Objects : ตั้งค่าซีนสำหรับดันเจี้ยนสุ่ม (ผู้เล่น กล้อง GameManager ตัวสร้างดันเจี้ยน)
//   5. Check Installation        : ตรวจว่าสคริปต์ที่ต้องใช้อยู่ในโปรเจกต์ครบ
// (ไฟล์นี้ต้องอยู่ในโฟลเดอร์ชื่อ Editor เท่านั้น)
public static class DungeonDemoBuilder
{
    private const string MatFolder = "Assets/DungeonDemo";
    private const string ShopScenePath = "Assets/Scenes/Shop.unity";

    [MenuItem("Tools/Dungeon Demo/Create Demo Scene Objects")]
    public static void Build()
    {
        if (!EditorUtility.DisplayDialog("Dungeon Demo",
                "Create demo objects (floor, walls, player, enemy, checkpoint, exit, shop door) in the open scene?\n\nTip: use an empty scene.",
                "Create", "Cancel"))
        {
            return;
        }

        Material floorMat = GetMat("Demo_Floor", new Color(0.30f, 0.30f, 0.32f));
        Material wallMat = GetMat("Demo_Wall", new Color(0.20f, 0.18f, 0.17f));
        Material playerMat = GetMat("Demo_Player", new Color(0.20f, 0.50f, 1.00f));
        Material enemyMat = GetMat("Demo_Enemy", new Color(0.85f, 0.20f, 0.20f));
        Material checkMat = GetMat("Demo_Checkpoint", new Color(1.00f, 0.85f, 0.20f));
        Material exitMat = GetMat("Demo_Exit", new Color(0.20f, 0.90f, 0.40f));

        GameObject root = new GameObject("DungeonDemo");

        // ---- พื้นและกำแพง ----
        Block(root, "Floor", PrimitiveType.Cube, new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f), floorMat);
        Block(root, "Wall_North", PrimitiveType.Cube, new Vector3(0f, 2f, 15f), new Vector3(30f, 4f, 1f), wallMat);
        Block(root, "Wall_South", PrimitiveType.Cube, new Vector3(0f, 2f, -15f), new Vector3(30f, 4f, 1f), wallMat);
        Block(root, "Wall_East", PrimitiveType.Cube, new Vector3(15f, 2f, 0f), new Vector3(1f, 4f, 30f), wallMat);
        Block(root, "Wall_West", PrimitiveType.Cube, new Vector3(-15f, 2f, 0f), new Vector3(1f, 4f, 30f), wallMat);
        Block(root, "Wall_Mid_A", PrimitiveType.Cube, new Vector3(-8f, 2f, 0f), new Vector3(14f, 4f, 1f), wallMat);
        Block(root, "Wall_Mid_B", PrimitiveType.Cube, new Vector3(11f, 2f, 0f), new Vector3(8f, 4f, 1f), wallMat);

        // ---- ระบบหลัก ----
        new GameObject("AutoNavMesh").AddComponent<AutoNavMesh>();
        new GameObject("GameManager").AddComponent<GameManager>();

        // ---- ผู้เล่น ----
        GameObject playerGo = Block(root, "Player", PrimitiveType.Capsule, new Vector3(-10f, 1f, -10f), Vector3.one, playerMat);
        playerGo.transform.SetParent(null);
        playerGo.tag = "Player";
        Object.DestroyImmediate(playerGo.GetComponent<CapsuleCollider>()); // ใช้ CharacterController แทน
        Player player = playerGo.AddComponent<Player>();                  // เพิ่ม CharacterController + Animator ให้เอง
        SetString(player, "identityName", "Hero");

        // ---- กล้อง ----
        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        if (cam.GetComponent<CameraFollow>() == null) cam.gameObject.AddComponent<CameraFollow>();

        // ---- ศัตรู + จุดเดินตรวจ ----
        GameObject patrolRoot = new GameObject("PatrolPoints");
        Transform[] points = new Transform[4];
        Vector3[] pos = { new Vector3(8f, 0f, 8f), new Vector3(8f, 0f, 2f), new Vector3(2f, 0f, 2f), new Vector3(2f, 0f, 8f) };
        for (int i = 0; i < points.Length; i++)
        {
            GameObject p = new GameObject("Patrol_" + (i + 1));
            p.transform.SetParent(patrolRoot.transform, false);
            p.transform.position = pos[i];
            points[i] = p.transform;
        }

        GameObject enemyGo = Block(root, "Skeleton", PrimitiveType.Capsule, new Vector3(8f, 1f, 8f), Vector3.one, enemyMat);
        enemyGo.transform.SetParent(null);
        Enemy enemy = enemyGo.AddComponent<Enemy>();   // เพิ่ม NavMeshAgent ให้เอง
        EnemyBattleData battleData = enemyGo.AddComponent<EnemyBattleData>();
        battleData.goldReward = 200;                    // เดโม: ให้ Gold เยอะหน่อย จะได้ทดลองซื้อของในร้านได้เลย
        EditorUtility.SetDirty(battleData);
        NavMeshAgent agent = enemyGo.GetComponent<NavMeshAgent>();
        if (agent != null) agent.baseOffset = 1f;       // แคปซูลสูง 2 หน่วย ไม่ให้จมพื้น

        SerializedObject so = new SerializedObject(enemy);
        SerializedProperty pts = so.FindProperty("patrolPoints");
        if (pts != null)
        {
            pts.arraySize = points.Length;
            for (int i = 0; i < points.Length; i++) pts.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.ApplyModifiedProperties();
        }

        // ---- จุดเซฟ และทางออก ----
        GameObject check = Block(root, "Checkpoint_1", PrimitiveType.Cylinder, new Vector3(-10f, 0.75f, -5f), new Vector3(1f, 0.75f, 1f), checkMat);
        check.AddComponent<CheckPoint>();

        GameObject exit = Block(root, "ExitZone", PrimitiveType.Cube, new Vector3(0f, 1f, 13f), new Vector3(4f, 2f, 2f), exitMat);
        exit.GetComponent<BoxCollider>().isTrigger = true;
        exit.AddComponent<WinZone>();

        // ---- ประตูเข้าร้านค้า ----
        BuildShopEntrance(root);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = playerGo;
        Debug.Log("Dungeon Demo created. Next: save this scene (File > Save As), then Tools > Dungeon Demo > Create Shop Scene.  Press Play to test.");
    }

    [MenuItem("Tools/Dungeon Demo/Add Shop Entrance")]
    public static void AddShopEntranceMenu()
    {
        GameObject group = new GameObject("ShopEntranceGroup");
        BuildShopEntrance(group);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log("Shop entrance added at (-14, 1.5, -8). Move 'ShopEntranceGroup' children to where you want the door.");
    }

    private static void BuildShopEntrance(GameObject parent)
    {
        Material shopMat = GetMat("Demo_Shop", new Color(0.65f, 0.35f, 0.95f));
        Block(parent, "ShopDoor", PrimitiveType.Cube, new Vector3(-14.2f, 1.5f, -8f), new Vector3(0.4f, 3f, 2.5f), shopMat);

        GameObject zone = new GameObject("ShopEntranceZone");
        zone.transform.SetParent(parent.transform, false);
        zone.transform.position = new Vector3(-12.5f, 1f, -8f);
        BoxCollider bc = zone.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = new Vector3(4f, 3f, 5f);
        zone.AddComponent<ShopEntrance>();
    }

    [MenuItem("Tools/Dungeon Demo/Create Random Dungeon Objects")]
    public static void BuildRandomDungeon()
    {
        if (!EditorUtility.DisplayDialog("Dungeon Demo",
                "Create a randomly generated dungeon setup (player, camera, GameManager, generator) in the open scene?\n\nFloor, walls, enemies, checkpoint, exit and shop door are generated when you press Play, so every run is different.\n\nTip: use an empty scene.",
                "Create", "Cancel"))
        {
            return;
        }

        new GameObject("GameManager").AddComponent<GameManager>();
        new GameObject("AutoNavMesh").AddComponent<AutoNavMesh>();
        new GameObject("DungeonGenerator").AddComponent<DungeonGenerator>();

        GameObject playerGo = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        playerGo.name = "Player";
        playerGo.tag = "Player";
        playerGo.transform.position = new Vector3(0f, 1f, 0f); // ตำแหน่งจริงจะถูกย้ายไปห้องเริ่มต้นตอนกด Play
        playerGo.GetComponent<Renderer>().sharedMaterial = GetMat("Demo_Player", new Color(0.20f, 0.50f, 1.00f));
        Object.DestroyImmediate(playerGo.GetComponent<CapsuleCollider>()); // ใช้ CharacterController แทน
        Player player = playerGo.AddComponent<Player>();
        SetString(player, "identityName", "Hero");

        Camera cam = Camera.main;
        if (cam == null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            cam = camGo.AddComponent<Camera>();
            camGo.AddComponent<AudioListener>();
        }
        if (cam.GetComponent<CameraFollow>() == null) cam.gameObject.AddComponent<CameraFollow>();

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = playerGo;
        Debug.Log("Random dungeon setup created. Save the scene (File > Save As), then Tools > Dungeon Demo > Create Shop Scene. Press Play: every run generates a new dungeon.");
    }

    [MenuItem("Tools/Dungeon Demo/Create Shop Scene")]
    public static void CreateShopScene()
    {
        Scene current = EditorSceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(current.path))
        {
            EditorUtility.DisplayDialog("Dungeon Demo",
                "Please save the dungeon scene first (File > Save As), then run this menu again.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string dungeonPath = current.path;
        string dungeonName = Path.GetFileNameWithoutExtension(dungeonPath);

        if (File.Exists(ShopScenePath) &&
            !EditorUtility.DisplayDialog("Dungeon Demo", "Assets/Scenes/Shop.unity already exists. Overwrite it?", "Overwrite", "Cancel"))
        {
            return;
        }

        BuildShopSceneFile(dungeonName);
        AddToBuildSettings(dungeonPath);
        AddToBuildSettings(ShopScenePath);
        EditorSceneManager.OpenScene(dungeonPath, OpenSceneMode.Single);

        EditorUtility.DisplayDialog("Dungeon Demo",
            "Shop scene created: " + ShopScenePath + "\n\nBoth scenes were added to Build Settings:\n- " + dungeonName + "\n- Shop\n\nNow open the dungeon scene, press Play, walk to the purple door and press E.",
            "OK");
    }

    // สร้างซีนร้านค้าเป็นไฟล์ (ใช้ร่วมกันระหว่างเมนู Create Shop Scene และ Create Main Menu)
    private static void BuildShopSceneFile(string dungeonName)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");

        Scene shop = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        GameObject mgr = new GameObject("ShopManager");
        ShopManager sm = mgr.AddComponent<ShopManager>();
        SetString(sm, "dungeonSceneName", dungeonName);

        new GameObject("GameManager").AddComponent<GameManager>(); // ไว้ทดสอบเปิดซีนร้านโดยตรง (ตัวซ้ำจะทำลายตัวเองตอนมาจากเมนู/ดันเจี้ยน)

        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.09f);
        }

        EditorSceneManager.SaveScene(shop, ShopScenePath);
    }

    // =====================================================================
    //  เมนูหลัก + วงจรเกม (เมนู > ร้านค้า > ดันเจี้ยน > ร้านค้า ...)
    // =====================================================================
    private const string MenuScenePath = "Assets/Scenes/MainMenu.unity";

    [MenuItem("Tools/Dungeon Demo/Create Main Menu (Menu + Shop + Dungeon loop)")]
    public static void CreateMainMenuAndLoop()
    {
        Scene current = EditorSceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(current.path))
        {
            EditorUtility.DisplayDialog("Dungeon Demo",
                "Open and save your DUNGEON scene first (File > Save As), then run this menu again.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        string dungeonPath = current.path;
        string dungeonName = Path.GetFileNameWithoutExtension(dungeonPath);

        if (!AssetDatabase.IsValidFolder("Assets/Scenes")) AssetDatabase.CreateFolder("Assets", "Scenes");

        // 1) ซีนร้านค้า: ถ้ามีอยู่แล้วคงของเดิมไว้ (รายการสินค้าที่คุณแก้) แค่ตั้งชื่อซีนดันเจี้ยนให้ตรง
        if (File.Exists(ShopScenePath)) UpdateShopDungeonName(dungeonName);
        else BuildShopSceneFile(dungeonName);

        // 2) ซีนเมนูหลัก
        Scene menu = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        new GameObject("MainMenu").AddComponent<MainMenuManager>();
        new GameObject("GameManager").AddComponent<GameManager>();
        Camera cam = Camera.main;
        if (cam != null)
        {
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.06f, 0.09f);
        }
        EditorSceneManager.SaveScene(menu, MenuScenePath);

        // 3) Build Settings เรียงลำดับ: MainMenu, Shop, Dungeon (ซีนแรกคือซีนที่เกมเริ่ม)
        SetBuildOrder(new[] { MenuScenePath, ShopScenePath, dungeonPath });

        EditorUtility.DisplayDialog("Dungeon Demo",
            "Main menu created: " + MenuScenePath + "\n\nBuild Settings order:\n1. MainMenu\n2. Shop\n3. " + dungeonName
            + "\n\nThe MainMenu scene is now open. Press Play to start from the menu.",
            "OK");
    }

    private static void UpdateShopDungeonName(string dungeonName)
    {
        Scene sc = EditorSceneManager.OpenScene(ShopScenePath, OpenSceneMode.Single);
        ShopManager sm = Object.FindAnyObjectByType<ShopManager>();
        if (sm != null)
        {
            SetString(sm, "dungeonSceneName", dungeonName);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
        }
    }

    private static void SetBuildOrder(string[] ordered)
    {
        List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
        foreach (string path in ordered) list.Add(new EditorBuildSettingsScene(path, true));
        foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
        {
            bool already = false;
            foreach (EditorBuildSettingsScene l in list) if (l.path == existing.path) already = true;
            if (!already) list.Add(existing);
        }
        EditorBuildSettings.scenes = list.ToArray();
    }

    private static void AddToBuildSettings(string scenePath)
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (EditorBuildSettingsScene s in scenes)
        {
            if (s.path == scenePath)
            {
                s.enabled = true;
                EditorBuildSettings.scenes = scenes.ToArray();
                return;
            }
        }
        scenes.Add(new EditorBuildSettingsScene(scenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // เมนู Tools > Dungeon Demo > Check Installation
    // ตรวจว่าสคริปต์ที่ต้องใช้อยู่ในโปรเจกต์ครบหรือไม่ แล้วบอกชื่อคลาสที่ขาด
    [MenuItem("Tools/Dungeon Demo/Check Installation")]
    public static void CheckInstallation()
    {
        string[] required =
        {
            "Identity", "IDamageable", "IInteractable", "Character", "GameManager", "StatBlock", "UIManager", "CameraFollow", "AutoNavMesh",
            "CheckPoint", "WinZone", "Player",
            "Enemy", "EnemyState", "IdleState", "PatrolState", "ChaseState", "AttackState", "EnemyBattleData", "LostSightBehavior",
            "BattleManager", "BattleUI", "BattleArena", "BattleAction", "BattleOutcome", "BattleCommand", "ItemStack",
            "BattleUnit", "BattleResult", "SpellSO", "SpellType", "ItemSO", "ItemType",
            "UiKit", "InventoryPanel", "InventoryWindow", "ShopManager", "ShopEntrance",
            "DungeonGenerator", "DungeonExit", "MainMenuManager"
        };

        List<string> missing = new List<string>();
        foreach (string typeName in required)
        {
            if (!TypeExists(typeName)) missing.Add(typeName);
        }

        bool tmpOk = TypeExists("TMPro.TextMeshProUGUI");

        string message;
        if (missing.Count == 0)
        {
            message = "OK: all " + required.Length + " required script types were found.";
            if (!tmpOk) message += "\n\nBut TextMeshPro was NOT found. Import it: Window > Package Manager > Unity UI, then Window > TextMeshPro > Import TMP Essential Resources.";
            Debug.Log("[Dungeon Demo] " + message);
        }
        else
        {
            message = "MISSING script types (" + missing.Count + "):\n- " + string.Join("\n- ", missing)
                    + "\n\nCopy the missing files from the zip into Assets/Scripts (keep the Editor and Shop folder names). If there are red errors in the Console, fix those first.";
            if (!tmpOk) message += "\n\nTextMeshPro was also NOT found.";
            Debug.LogError("[Dungeon Demo] " + message);
        }
        EditorUtility.DisplayDialog("Dungeon Demo - Check Installation", message, "OK");
    }

    private static bool TypeExists(string typeName)
    {
        foreach (System.Reflection.Assembly assembly in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            try
            {
                if (assembly.GetType(typeName, false) != null) return true;
            }
            catch (System.Exception)
            {
                // บาง assembly อ่านชนิดข้อมูลไม่ได้ ข้ามไป
            }
        }
        return false;
    }

    private static GameObject Block(GameObject parent, string objName, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.name = objName;
        g.transform.SetParent(parent.transform, false);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    private static Material GetMat(string matName, Color color)
    {
        if (!AssetDatabase.IsValidFolder(MatFolder)) AssetDatabase.CreateFolder("Assets", "DungeonDemo");
        string path = MatFolder + "/" + matName + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m != null) return m;

        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        m = new Material(s);
        m.color = color;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static void SetString(Object target, string field, string value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
        {
            p.stringValue = value;
            so.ApplyModifiedProperties();
        }
    }
}
