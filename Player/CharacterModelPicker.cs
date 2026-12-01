using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

// เลือกโมเดลใน Inspector (ใช้ตอนแก้ไขใน Unity Editor เท่านั้น ไม่มีโค้ดสลับตอนเล่นเกม)
// ใช้ได้ทั้งกับ Player และ Enemy ที่วางในซีนเอง (ศัตรูที่ DungeonGenerator สุ่มสร้าง ให้ใส่ Prefab ที่ DungeonGenerator แทน)
// วิธีใช้:
//  1) ติดสคริปนี้ที่ GameObject ผู้เล่น (ตัวเดียวกับ Player)
//  2) ใส่โมเดลทุกแบบเป็นลูกของ Player แล้วลากมาใส่ลิสต์ Models
//  3) เลือกโมเดลจากเมนู "Selected Model" ใน Inspector โมเดลที่เลือกจะเปิด ที่เหลือจะปิดทันที
//     แล้วกด Ctrl+S เพื่อบันทึก Scene
public class CharacterModelPicker : MonoBehaviour
{
    [SerializeField] private GameObject[] models;           // โมเดลทุกแบบ (เป็นลูกของ Player)
    [SerializeField] private int selectedIndex = 0;         // โมเดลที่เลือกอยู่
    [SerializeField] private bool setupAnimator = true;     // ตั้ง Animator ของโมเดลที่เลือกให้เล่นท่าได้ (ใส่ Controller + ปิด Root Motion)
    [SerializeField] private RuntimeAnimatorController controllerOverride; // Controller ที่จะใส่ให้โมเดลที่ยังไม่มี (ว่าง = ยืมจาก Animator บน Player/Enemy)
    [SerializeField] private bool alignToGround = true;     // ปรับความสูงอัตโนมัติ ให้เท้าของโมเดลอยู่ที่พื้นของ Collider (แก้โมเดลจม/ลอย)
    [SerializeField] private bool hideRootMesh = false;     // ติ๊กสำหรับ Enemy ที่เป็นแคปซูล: ซ่อนแคปซูลเมื่อมีโมเดลถูกเลือก (Collider ยังอยู่)

#if UNITY_EDITOR
    public void ApplyInEditor()
    {
        if (models == null || models.Length == 0) return;
        selectedIndex = Mathf.Clamp(selectedIndex, 0, models.Length - 1);

        for (int i = 0; i < models.Length; i++)
        {
            if (models[i] == null) continue;
            Undo.RecordObject(models[i], "Change Character Model");
            models[i].SetActive(i == selectedIndex);
            EditorUtility.SetDirty(models[i]);
        }

        GameObject chosen = models[selectedIndex];
        if (alignToGround && chosen != null) AlignToGround(chosen);

        MeshRenderer rootMesh = GetComponent<MeshRenderer>();
        if (hideRootMesh && rootMesh != null)
        {
            Undo.RecordObject(rootMesh, "Toggle Root Mesh");
            rootMesh.enabled = chosen == null;
            EditorUtility.SetDirty(rootMesh);
        }

        Animator childAnimator = chosen != null ? chosen.GetComponent<Animator>() : null;
        if (setupAnimator && childAnimator != null)
        {
            Animator rootAnimator = GetComponent<Animator>();
            Undo.RecordObject(childAnimator, "Setup Model Animator");
            if (childAnimator.runtimeAnimatorController == null)
            {
                if (controllerOverride != null) childAnimator.runtimeAnimatorController = controllerOverride;
                else if (rootAnimator != null) childAnimator.runtimeAnimatorController = rootAnimator.runtimeAnimatorController;
            }
            childAnimator.applyRootMotion = false;
            childAnimator.enabled = true;
            EditorUtility.SetDirty(childAnimator);
        }
    }

    // ขยับโมเดลขึ้น/ลง (เฉพาะแกน Y) ให้จุดต่ำสุดของโมเดลตรงกับพื้นของ Collider ตัวหลัก
    [ContextMenu("Align Selected Model To Ground")]
    public void AlignSelectedToGround()
    {
        if (models != null && models.Length > 0) AlignToGround(models[Mathf.Clamp(selectedIndex, 0, models.Length - 1)]);
    }

    private void AlignToGround(GameObject model)
    {
        if (model == null) return;

        float lowest = float.MaxValue;
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
        {
            if (r is MeshRenderer || r is SkinnedMeshRenderer) lowest = Mathf.Min(lowest, r.bounds.min.y);
        }
        if (lowest == float.MaxValue) return;

        // หาพื้นของ Collider ตัวหลัก (ไม่มี = ใช้ตำแหน่ง Y ของ Player/Enemy)
        float ground = transform.position.y;
        float scaleY = transform.lossyScale.y;
        CharacterController cc = GetComponent<CharacterController>();
        CapsuleCollider cap = GetComponent<CapsuleCollider>();
        if (cc != null) ground += (cc.center.y - cc.height * 0.5f) * scaleY;
        else if (cap != null) ground += (cap.center.y - Mathf.Max(cap.height * 0.5f, cap.radius)) * scaleY;

        Undo.RecordObject(model.transform, "Align Model To Ground");
        model.transform.position += Vector3.up * (ground - lowest);
        EditorUtility.SetDirty(model.transform);
    }

    [CustomEditor(typeof(CharacterModelPicker))]
    private class PickerEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty list = serializedObject.FindProperty("models");
            SerializedProperty index = serializedObject.FindProperty("selectedIndex");
            SerializedProperty copy = serializedObject.FindProperty("setupAnimator");
            SerializedProperty ctrl = serializedObject.FindProperty("controllerOverride");
            SerializedProperty align = serializedObject.FindProperty("alignToGround");
            SerializedProperty hideMesh = serializedObject.FindProperty("hideRootMesh");

            EditorGUILayout.PropertyField(list, true);
            EditorGUILayout.PropertyField(copy);
            EditorGUILayout.PropertyField(ctrl);
            EditorGUILayout.PropertyField(align);
            EditorGUILayout.PropertyField(hideMesh);

            if (list.arraySize > 0)
            {
                string[] names = new string[list.arraySize];
                for (int i = 0; i < names.Length; i++)
                {
                    Object o = list.GetArrayElementAtIndex(i).objectReferenceValue;
                    names[i] = i + ": " + (o != null ? o.name : "(empty)");
                }

                EditorGUI.BeginChangeCheck();
                int newIndex = EditorGUILayout.Popup("Selected Model", Mathf.Clamp(index.intValue, 0, names.Length - 1), names);
                if (EditorGUI.EndChangeCheck()) index.intValue = newIndex;
            }

            bool changed = serializedObject.ApplyModifiedProperties();
            if (changed) ((CharacterModelPicker)target).ApplyInEditor();
        }
    }
#endif
}
