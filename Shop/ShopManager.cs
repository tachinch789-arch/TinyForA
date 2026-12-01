using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// ตัวคุมซีนร้านค้า (วางใน Scene ชื่อ Shop): สร้างหน้าจอร้านค้าด้วยโค้ด
// ซ้าย = สินค้า (กด Buy), ขวา = กระเป๋าของผู้เล่น (Use / Equip / Unequip), ปุ่ม Leave Shop กลับไปซีนดันเจี้ยน
public class ShopManager : MonoBehaviour
{
    [System.Serializable]
    public class ShopEntry
    {
        public ItemSO item;
        [Tooltip("0 = ใช้ราคาจากไอเทม")] public int priceOverride = 0;
        public int Price { get { return priceOverride > 0 ? priceOverride : (item != null ? item.price : 0); } }
    }

    [Tooltip("ว่าง = ขาย Health Potion, Mana Potion, Iron Armor, Iron Sword")]
    [SerializeField] private List<ShopEntry> stock = new List<ShopEntry>();
    [Tooltip("ชื่อซีนดันเจี้ยนที่จะกลับไป ใช้เฉพาะตอนเปิดซีนร้านโดยตรง (ปกติกลับซีนที่มาจากโดยอัตโนมัติ)")]
    [SerializeField] private string dungeonSceneName = "Dungeon";
    [SerializeField] private TMP_FontAsset uiFont;

    private GameManager gm;
    private TMP_Text goldText, messageText, leaveLabel;
    private RectTransform stockContent;
    private InventoryPanel inventoryPanel;

    private void Start()
    {
        // เปิดซีนร้านโดยตรงเพื่อทดสอบ: ยังไม่มี GameManager ให้สร้างให้
        if (GameManager.Instance == null) new GameObject("GameManager").AddComponent<GameManager>();
        gm = GameManager.Instance;

        if (Camera.main == null && FindAnyObjectByType<Camera>() == null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = Color.black;
        }

        if (!HasValidStock())
        {
            stock = new List<ShopEntry>
            {
                new ShopEntry { item = ItemSO.DefaultHealthPotion },
                new ShopEntry { item = ItemSO.DefaultManaPotion },
                new ShopEntry { item = ItemSO.DefaultIronArmor },
                new ShopEntry { item = ItemSO.DefaultIronSword }
            };
        }

        BuildUi();
        Refresh();
        string runMsg = gm.TakeRunMessage();
        Say(string.IsNullOrEmpty(runMsg) ? "Welcome! What would you like to buy?" : runMsg);
    }

    private bool HasValidStock()
    {
        foreach (ShopEntry e in stock) if (e != null && e.item != null) return true;
        return false;
    }

    private void BuildUi()
    {
        UiKit.Font = uiFont;
        Canvas canvas = UiKit.MakeCanvas("ShopCanvas", 100);
        Transform root = canvas.transform;

        UiKit.MakeImage("Background", root, 0f, 0f, 1f, 1f, new Color(0.07f, 0.06f, 0.09f, 1f));

        TMP_Text title = UiKit.MakeText("Title", root, 0.03f, 0.90f, 0.45f, 0.98f, "SHOP", 64f, TextAlignmentOptions.Left, new Color(1f, 0.85f, 0.3f));
        title.fontStyle = FontStyles.Bold;
        bool hub = gm.HubLoop;
        goldText = UiKit.MakeText("Gold", root, hub ? 0.40f : 0.55f, 0.90f, hub ? 0.78f : 0.97f, 0.98f, "", 44f, TextAlignmentOptions.Right, new Color(1f, 0.85f, 0.3f));
        if (hub)
        {
            TMP_Text menuLabel;
            Button menuBtn = UiKit.MakeButton(root, "Main Menu", new Color(0.35f, 0.35f, 0.40f), () => gm.GoToMenu(), out menuLabel, 28f);
            UiKit.SetAnchors((RectTransform)menuBtn.transform, 0.80f, 0.91f, 0.98f, 0.98f);
        }

        Image stockBg = UiKit.MakeImage("StockPanel", root, 0.02f, 0.12f, 0.49f, 0.89f, new Color(0.10f, 0.10f, 0.15f, 0.97f));
        UiKit.MakeText("StockTitle", stockBg.transform, 0.04f, 0.92f, 0.96f, 0.99f, "FOR SALE", 36f, TextAlignmentOptions.Left, Color.white);
        stockContent = UiKit.MakeScroll(stockBg.transform, "StockList", 0.03f, 0.02f, 0.97f, 0.90f);

        inventoryPanel = new InventoryPanel();
        inventoryPanel.Build(root, 0.51f, 0.12f, 0.98f, 0.89f, null, Say);

        messageText = UiKit.MakeText("Message", root, 0.02f, 0.02f, 0.70f, 0.10f, "", 32f, TextAlignmentOptions.Left, new Color(1f, 0.9f, 0.4f));

        // ปุ่มด้านขวาล่าง: เริ่มรอบดันเจี้ยนใหม่ (หลังเมนู/จบรอบ) หรือกลับไปรอบที่ค้างอยู่ (เข้าร้านกลางทาง)
        bool startRun = gm.HubLoop && !gm.RunActive;
        string leaveText = startRun ? "Enter Dungeon" : (gm.HubLoop ? "Return to Dungeon" : "Leave Shop");
        Color leaveColor = startRun ? new Color(0.20f, 0.60f, 0.30f) : new Color(0.70f, 0.30f, 0.25f);
        Button leave = UiKit.MakeButton(root, leaveText, leaveColor, Leave, out leaveLabel, 36f);
        UiKit.SetAnchors((RectTransform)leave.transform, 0.74f, 0.02f, 0.98f, 0.10f);
    }

    // วาดรายการสินค้า + กระเป๋าใหม่ (ปุ่ม Buy กดได้เมื่อ Gold พอ)
    private void Refresh()
    {
        goldText.text = "GOLD  " + gm.Gold;

        UiKit.Clear(stockContent);
        foreach (ShopEntry e in stock)
        {
            if (e == null || e.item == null) continue;
            ShopEntry entry = e;
            int price = entry.Price;
            string label = "<b>" + entry.item.itemName + "</b>   <color=#FFD700>" + price + " G</color>\n<size=70%>" + entry.item.GetDescription() + "</size>";
            UiKit.AddRow(stockContent, label, "Buy", new Color(0.2f, 0.6f, 0.3f), gm.Gold >= price, () => Buy(entry));
        }

        inventoryPanel.Refresh();
    }

    private void Buy(ShopEntry entry)
    {
        int price = entry.Price;
        if (!gm.TrySpendGold(price))
        {
            Say("Not enough gold!");
            return;
        }

        gm.AddItem(entry.item, 1);
        if (entry.item.itemType == ItemType.Consumable) Say("Bought " + entry.item.itemName + ".");
        else Say("Bought " + entry.item.itemName + ". Equip it from your inventory (right side).");
        Refresh();
    }

    private void Say(string message)
    {
        if (messageText != null) messageText.text = message;
    }

    private void Leave()
    {
        if (gm.HubLoop && !gm.RunActive) gm.StartRun(dungeonSceneName); // เริ่มรอบดันเจี้ยนใหม่
        else gm.ReturnToDungeon(dungeonSceneName);                       // กลับไปรอบที่ค้างอยู่ (ผังเดิม)
    }
}
