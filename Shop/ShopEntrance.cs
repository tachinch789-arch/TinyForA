using UnityEngine;

// ประตูเข้าร้านค้าในซีนดันเจี้ยน
// วิธีใช้: สร้างวัตถุที่มี Collider ติ๊ก Is Trigger ครอบพื้นที่หน้าประตู แล้วแปะสคริปต์นี้
// ผู้เล่นเดินเข้าไปในพื้นที่นั้น จะมีข้อความ "Press E to enter the shop" กด E เพื่อเข้าร้าน
[RequireComponent(typeof(Collider))]
public class ShopEntrance : MonoBehaviour
{
    [SerializeField] private string shopSceneName = "Shop";
    [SerializeField] private string hintMessage = "Press E to enter the shop";

    private bool playerInside;

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = true;
        UIManager.Instance?.SetHint(hintMessage);
    }

    private void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        UIManager.Instance?.SetHint("");
    }

    private void Update()
    {
        if (!playerInside || !Input.GetKeyDown(KeyCode.E)) return;
        if (InventoryWindow.IsOpen) return;
        if (BattleManager.Instance != null && BattleManager.Instance.IsInBattle) return;

        UIManager.Instance?.SetHint("");
        if (GameManager.Instance != null) GameManager.Instance.EnterShop(shopSceneName);
    }

    private void OnDisable()
    {
        playerInside = false;
    }
}
