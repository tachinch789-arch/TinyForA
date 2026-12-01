using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// แผงแสดงกระเป๋า: สเตตัส, อุปกรณ์ที่สวมอยู่, รายการไอเทม (ใช้ยา / สวมอุปกรณ์ / ถอดอุปกรณ์)
// ใช้ซ้ำได้ทั้งในหน้าต่างกระเป๋าตอนเดินสำรวจ (กด I) และในซีนร้านค้า
public class InventoryPanel
{
    private TMP_Text statusText;
    private RectTransform listContent;
    private Action onChanged;
    private Action<string> onMessage;

    public void Build(Transform parent, float x0, float y0, float x1, float y1, Action changed, Action<string> message)
    {
        onChanged = changed;
        onMessage = message;

        Image bg = UiKit.MakeImage("InventoryPanel", parent, x0, y0, x1, y1, new Color(0.10f, 0.10f, 0.15f, 0.97f));
        UiKit.MakeText("Title", bg.transform, 0.04f, 0.92f, 0.96f, 0.99f, "INVENTORY", 36f, TextAlignmentOptions.Left, Color.white);
        statusText = UiKit.MakeText("Status", bg.transform, 0.04f, 0.68f, 0.96f, 0.92f, "", 26f, TextAlignmentOptions.TopLeft, new Color(0.85f, 0.9f, 1f));
        listContent = UiKit.MakeScroll(bg.transform, "ItemList", 0.03f, 0.02f, 0.97f, 0.66f);
    }

    public void Refresh()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || listContent == null) return;

        statusText.text = gm.BuildStatusText();
        UiKit.Clear(listContent);

        int rows = 0;
        if (gm.EquippedWeapon != null)
        {
            ItemSO w = gm.EquippedWeapon;
            UiKit.AddRow(listContent, "<b>[Equipped] " + w.itemName + "</b>\n<size=70%>" + w.GetDescription() + "</size>",
                "Unequip", new Color(0.4f, 0.4f, 0.45f), true, () => { gm.Unequip(ItemType.Weapon); Say("Unequipped " + w.itemName + "."); Changed(); });
            rows++;
        }
        if (gm.EquippedArmor != null)
        {
            ItemSO a = gm.EquippedArmor;
            UiKit.AddRow(listContent, "<b>[Equipped] " + a.itemName + "</b>\n<size=70%>" + a.GetDescription() + "</size>",
                "Unequip", new Color(0.4f, 0.4f, 0.45f), true, () => { gm.Unequip(ItemType.Armor); Say("Unequipped " + a.itemName + "."); Changed(); });
            rows++;
        }

        foreach (ItemStack st in gm.Inventory)
        {
            if (st == null || st.item == null || st.count <= 0) continue;
            ItemSO it = st.item;
            string label = "<b>" + it.itemName + "</b>  x" + st.count + "\n<size=70%>" + it.GetDescription() + "</size>";
            if (it.itemType == ItemType.Consumable)
            {
                UiKit.AddRow(listContent, label, "Use", new Color(0.2f, 0.6f, 0.3f), true, () => { Say(gm.UseConsumableOutsideBattle(it)); Changed(); });
            }
            else
            {
                UiKit.AddRow(listContent, label, "Equip", new Color(0.25f, 0.45f, 0.8f), true, () => { if (gm.EquipItem(it)) Say("Equipped " + it.itemName + "."); Changed(); });
            }
            rows++;
        }

        if (rows == 0)
        {
            UiKit.AddRow(listContent, "(empty)", "-", new Color(0.3f, 0.3f, 0.3f), false, null);
        }
    }

    private void Say(string message) { if (onMessage != null) onMessage(message); }

    private void Changed()
    {
        Refresh();
        if (onChanged != null) onChanged();
    }
}

// หน้าต่างกระเป๋าตอนเดินสำรวจ: กด I เปิด/ปิด (เกมหยุดชั่วคราวตอนเปิด) กด Esc ปิดได้เช่นกัน
public class InventoryWindow : MonoBehaviour
{
    private static InventoryWindow instance;
    public static bool IsOpen { get { return instance != null && instance.isOpen; } }

    private bool isOpen;
    private GameObject root;
    private InventoryPanel panel;
    private TMP_Text messageText;

    public static void Toggle()
    {
        if (BattleManager.Instance != null && BattleManager.Instance.IsInBattle) return;

        if (instance == null)
        {
            GameObject go = new GameObject("InventoryWindow");
            instance = go.AddComponent<InventoryWindow>();
            instance.Build();
        }
        instance.SetOpen(!instance.isOpen);
    }

    private void Build()
    {
        Canvas canvas = UiKit.MakeCanvas("InventoryCanvas", 400);
        canvas.transform.SetParent(transform, false);

        root = UiKit.MakeImage("Dim", canvas.transform, 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0.65f)).gameObject;

        panel = new InventoryPanel();
        panel.Build(root.transform, 0.22f, 0.12f, 0.78f, 0.90f, null, msg => { if (messageText != null) messageText.text = msg; });

        messageText = UiKit.MakeText("Message", root.transform, 0.22f, 0.05f, 0.62f, 0.11f, "", 28f, TextAlignmentOptions.Left, new Color(1f, 0.9f, 0.4f));

        TMP_Text unused;
        Button close = UiKit.MakeButton(root.transform, "Close (I)", new Color(0.4f, 0.4f, 0.45f), () => SetOpen(false), out unused, 30f);
        UiKit.SetAnchors((RectTransform)close.transform, 0.66f, 0.05f, 0.78f, 0.11f);

        root.SetActive(false);
    }

    private void SetOpen(bool open)
    {
        isOpen = open;
        root.SetActive(open);
        Time.timeScale = open ? 0f : 1f;
        if (open)
        {
            messageText.text = "";
            panel.Refresh();
        }
    }

    private void Update()
    {
        if (isOpen && Input.GetKeyDown(KeyCode.Escape)) SetOpen(false);
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            if (isOpen) Time.timeScale = 1f;
            instance = null;
        }
    }
}
