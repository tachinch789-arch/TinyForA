using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// สร้าง NavMesh (แผนที่เดินได้ของศัตรู) ให้อัตโนมัติตอนเริ่มเกม ไม่ต้อง Bake เองและไม่ต้องติดตั้งแพ็กเกจเพิ่ม
// วิธีใช้: สร้าง Empty GameObject แล้วแปะสคริปต์นี้ (ตั้งตำแหน่งไว้กลางแมพ)
// ระบบจะอ่าน Collider ของพื้น/กำแพงทั้งหมดในกรอบ Size แล้วสร้างพื้นที่เดินได้จากมัน
// (ข้าม Collider ที่เป็น Trigger และตัวละคร Player/Enemy ไม่ให้กลายเป็นกำแพง)
[DefaultExecutionOrder(-100)] // ทำงานก่อนสคริปต์อื่น เพื่อให้ NavMesh พร้อมก่อนที่ศัตรูจะเริ่มเดิน
public class AutoNavMesh : MonoBehaviour
{
    [SerializeField] private Vector3 size = new Vector3(100f, 20f, 100f); // กรอบที่ใช้สร้าง NavMesh (กลางกรอบ = ตำแหน่งของ object นี้)

    private NavMeshDataInstance instance;

    private void Awake()
    {
        // ถ้าในซีนมีตัวสร้างดันเจี้ยนสุ่ม ให้มันสั่ง Build เองหลังสร้างห้องเสร็จ
        if (FindAnyObjectByType<DungeonGenerator>() != null) return;
        Build();
    }

    // ตั้งตำแหน่งกลางและขนาดกรอบที่ใช้สร้าง NavMesh (DungeonGenerator เรียกใช้)
    public void Configure(Vector3 center, Vector3 newSize)
    {
        transform.position = center;
        size = newSize;
    }

    // สร้าง NavMesh ใหม่จาก Collider ในกรอบ (เรียกซ้ำได้ ตัวเก่าจะถูกแทนที่)
    public void Build()
    {
        if (instance.valid) NavMesh.RemoveNavMeshData(instance);

        Bounds bounds = new Bounds(transform.position, size);

        List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>();
        NavMeshBuilder.CollectSources(bounds, ~0, NavMeshCollectGeometry.PhysicsColliders, 0,
                                      new List<NavMeshBuildMarkup>(), sources);

        sources.RemoveAll(IsIgnored);

        NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
        NavMeshData data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, transform.position, transform.rotation);
        instance = NavMesh.AddNavMeshData(data);
    }

    private static bool IsIgnored(NavMeshBuildSource source)
    {
        Component c = source.component;
        if (c == null) return false;

        Collider col = c as Collider;
        if (col != null && col.isTrigger) return true;           // เช่น ExitZone
        if (c.GetComponentInParent<Character>() != null) return true; // Player / Enemy
        return false;
    }

    private void OnDestroy()
    {
        if (instance.valid) NavMesh.RemoveNavMeshData(instance);
    }
}
