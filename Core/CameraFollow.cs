using UnityEngine;

// กล้องตามผู้เล่นมุมสูง (ใส่ที่ Main Camera)
// ตัวละครเดินตามแกนโลก (WASD = X/Z) จึงใช้กล้องมุมเฉียงที่ไม่หมุนตามผู้เล่น
public class CameraFollow : MonoBehaviour
{
    [SerializeField] private Transform target;                                   // เว้นว่าง = หา Player ให้เอง
    [SerializeField] private Vector3 offset = new Vector3(0f, 10f, -7f);         // ระยะกล้องจากตัวผู้เล่น
    [SerializeField] private float smoothTime = 0.15f;                           // ยิ่งมากยิ่งตามช้า
    [SerializeField] private float snapDistance = 30f;                           // ไกลกว่านี้ให้วาร์ปตามทันที (ตอนผู้เล่นถูกย้ายไป/กลับจากฉากต่อสู้)

    private Vector3 velocity;

    private void Start()
    {
        if (target == null)
        {
            Player p = FindAnyObjectByType<Player>();
            if (p != null) target = p.transform;
        }
        if (target != null)
        {
            transform.position = target.position + offset;
            transform.LookAt(target.position);
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 desired = target.position + offset;
        if ((transform.position - desired).sqrMagnitude > snapDistance * snapDistance)
        {
            transform.position = desired;
            velocity = Vector3.zero;
            return;
        }
        transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
    }
}
