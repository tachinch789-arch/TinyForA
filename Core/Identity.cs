using UnityEngine;

// คลาสฐานสุดของ object ในเกมที่มีชื่อเรียก (Character, CheckPoint ฯลฯ)
// หมายเหตุ: ห้ามประกาศ Start() ที่นี่ เพราะ Character เป็นคนประกาศ (protected virtual Start)
public class Identity : MonoBehaviour
{
    [SerializeField] private string identityName;

    // ถ้าไม่ได้ตั้งชื่อใน Inspector จะใช้ชื่อ GameObject แทน
    public string IdentityName => string.IsNullOrEmpty(identityName) ? gameObject.name : identityName;
}
