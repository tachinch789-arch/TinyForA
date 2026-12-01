using System.Collections.Generic;
using UnityEngine;

// สร้างฉากดันเจี้ยนสำหรับต่อสู้ด้วยโค้ด (พื้นหิน กำแพง เสา คบเพลิง) ไม่ต้องทำ asset เพิ่ม
// ถ้าอยากใช้ฉากของตัวเอง ให้ลาก Prefab ใส่ BattleManager.arenaPrefab
// โดยตั้งชื่อ child ว่า PlayerSlot / EnemySlot / CameraPoint (ถ้าไม่มีจะสร้างให้ตามค่าเริ่มต้น)
public class BattleArena : MonoBehaviour
{
    public Transform PlayerSlot { get; private set; }
    public Transform EnemySlot { get; private set; }
    public Transform CameraPoint { get; private set; }

    private readonly List<Light> torches = new List<Light>();
    private readonly List<float> seeds = new List<float>();

    public static BattleArena Create(Vector3 origin, GameObject prefab)
    {
        GameObject root = new GameObject("BattleArena");
        root.transform.position = origin;
        BattleArena arena = root.AddComponent<BattleArena>();

        if (prefab != null)
        {
            Instantiate(prefab, root.transform).transform.localPosition = Vector3.zero;
        }
        else
        {
            arena.BuildDungeon();
        }

        Vector3 camPos = new Vector3(0f, 3.2f, -9f);
        arena.PlayerSlot = arena.FindOrCreate("PlayerSlot", new Vector3(-3f, 0.25f, 0f), Quaternion.LookRotation(Vector3.right));
        arena.EnemySlot = arena.FindOrCreate("EnemySlot", new Vector3(3f, 0.25f, 0f), Quaternion.LookRotation(Vector3.left));
        arena.CameraPoint = arena.FindOrCreate("CameraPoint", camPos, Quaternion.LookRotation(new Vector3(0f, 0.9f, 0f) - camPos));
        return arena;
    }

    private Transform FindOrCreate(string slotName, Vector3 localPos, Quaternion localRot)
    {
        foreach (Transform t in GetComponentsInChildren<Transform>(true))
        {
            if (t.name == slotName) return t;
        }
        GameObject go = new GameObject(slotName);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = localRot;
        return go.transform;
    }

    private void BuildDungeon()
    {
        Material floorMat = MakeMat(new Color(0.32f, 0.30f, 0.28f));
        Material wallMat = MakeMat(new Color(0.20f, 0.18f, 0.17f));
        Material pillarMat = MakeMat(new Color(0.28f, 0.26f, 0.24f));
        Material torchMat = MakeMat(new Color(1f, 0.55f, 0.1f));

        Block("Floor", new Vector3(0f, 0f, 0f), new Vector3(18f, 0.5f, 14f), floorMat);
        Block("Ceiling", new Vector3(0f, 6.5f, 0f), new Vector3(18f, 0.5f, 14f), wallMat);
        Block("BackWall", new Vector3(0f, 3.2f, 7f), new Vector3(18f, 6.5f, 0.6f), wallMat);
        Block("LeftWall", new Vector3(-9f, 3.2f, 0f), new Vector3(0.6f, 6.5f, 14f), wallMat);
        Block("RightWall", new Vector3(9f, 3.2f, 0f), new Vector3(0.6f, 6.5f, 14f), wallMat);

        foreach (float x in new[] { -6f, 6f })
        {
            foreach (float z in new[] { -3.5f, 3.5f })
            {
                Block("Pillar", new Vector3(x, 3.2f, z), new Vector3(1f, 6.5f, 1f), pillarMat);
            }
        }

        AddTorch(new Vector3(-4.5f, 3.2f, 6.5f), torchMat);
        AddTorch(new Vector3(4.5f, 3.2f, 6.5f), torchMat);
        AddTorch(new Vector3(-8.5f, 3.2f, 0f), torchMat);
        AddTorch(new Vector3(8.5f, 3.2f, 0f), torchMat);

        // แสงกลางห้องอ่อนๆ กันตัวละครมืดเกินไป
        GameObject fill = new GameObject("FillLight");
        fill.transform.SetParent(transform, false);
        fill.transform.localPosition = new Vector3(0f, 5f, -1f);
        Light l = fill.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 16f;
        l.intensity = 1.5f;
        l.color = new Color(1f, 0.85f, 0.7f);
    }

    private void AddTorch(Vector3 pos, Material mat)
    {
        GameObject stick = Block("Torch", pos, new Vector3(0.25f, 0.7f, 0.25f), mat);
        GameObject lightGo = new GameObject("TorchLight");
        lightGo.transform.SetParent(stick.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.2f, 0f);
        Light l = lightGo.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.6f, 0.25f);
        l.range = 10f;
        l.intensity = 3f;
        torches.Add(l);
        seeds.Add(Random.value * 100f);
    }

    private GameObject Block(string blockName, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = blockName;
        g.transform.SetParent(transform, false);
        g.transform.localPosition = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        Destroy(g.GetComponent<Collider>());
        return g;
    }

    public static Material MakeMat(Color c)
    {
        Shader s = Shader.Find("Universal Render Pipeline/Lit");
        if (s == null) s = Shader.Find("Standard");
        Material m = new Material(s);
        m.color = c;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        return m;
    }

    private void Update()
    {
        // คบเพลิงกะพริบ
        for (int i = 0; i < torches.Count; i++)
        {
            if (torches[i] != null)
                torches[i].intensity = 2.4f + Mathf.PerlinNoise(Time.time * 3f, seeds[i]) * 1.2f;
        }
    }
}
