using UnityEngine;
using UnityEngine.SceneManagement;

// ทางลงชั้นถัดไป (สร้างโดย DungeonGenerator)
// ชั้นปกติ: แตะแล้วลงชั้นใหม่ (ผังใหม่ ศัตรูแข็งขึ้น) / ชั้นสุดท้าย: แตะแล้วชนะเกม
[RequireComponent(typeof(Collider))]
public class DungeonExit : MonoBehaviour
{
    [SerializeField] private bool isFinalFloor;
    private bool used;

    public void Setup(bool finalFloor)
    {
        isFinalFloor = finalFloor;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (used || !other.CompareTag("Player")) return;
        if (BattleManager.Instance != null && BattleManager.Instance.IsInBattle) return;

        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        used = true;
        if (isFinalFloor)
        {
            gm.EnterWinZone();
        }
        else
        {
            UIManager.Instance?.SetHint("Descending to the next floor...");
            gm.NextFloor(SceneManager.GetActiveScene().name);
        }
    }
}
