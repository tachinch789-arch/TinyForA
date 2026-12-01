using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// UI ฝั่งต่อสู้ทั้งหมด (แยกจาก UIManager ซึ่งเป็น HUD ตอนเดินสำรวจ)
// สร้างด้วยโค้ดเมื่อเริ่มต่อสู้ และถูกทำลายเมื่อจบ ไม่ต้องลากอะไรใน Inspector
// ข้อความเป็นภาษาอังกฤษเพราะฟอนต์ TMP เริ่มต้นไม่มีอักษรไทย (ใส่ฟอนต์ไทยที่ BattleManager.uiFont ได้)
public class BattleUI : MonoBehaviour
{
    public event Action<BattleCommand> CommandChosen;
    public event Action SummaryContinue;

    private class UnitPanel
    {
        public TMP_Text nameText, hpText, mpText;
        public RectTransform hpFill, mpFill;
        public float shownHp = 1f, shownMp = 1f;
        public BattleUnit unit;
    }

    private TMP_FontAsset font;
    private RectTransform canvasRect;
    private GameObject createdEventSystem;

    private UnitPanel playerPanel, enemyPanel;
    private TMP_Text turnText, logText;

    private GameObject commandArea, mainMenu, subMenu;
    private RectTransform subContent;
    private TMP_Text subHint;
    private Button magicBtn, itemBtn;

    private GameObject summaryPanel;
    private TMP_Text summaryTitle, summaryBody;

    // ข้อมูลที่ใช้สร้างเมนูย่อยของเทิร์นปัจจุบัน
    private BattleUnit curPlayer;
    private IReadOnlyList<SpellSO> curSpells;
    private IReadOnlyList<ItemStack> curItems;

    public static BattleUI Create(TMP_FontAsset font)
    {
        GameObject go = new GameObject("BattleUI", typeof(RectTransform));
        BattleUI ui = go.AddComponent<BattleUI>();
        ui.font = font;
        ui.Build();
        return ui;
    }

    // ---------- Public API ----------
    public void Setup(BattleUnit player, BattleUnit enemy)
    {
        playerPanel.unit = player; enemyPanel.unit = enemy;
        playerPanel.shownHp = player.HpRatio; playerPanel.shownMp = player.MpRatio;
        enemyPanel.shownHp = enemy.HpRatio;
        playerPanel.nameText.text = player.Name;
        enemyPanel.nameText.text = enemy.Name;
        RefreshUnits();
    }

    public void RefreshUnits()
    {
        if (playerPanel.unit != null)
        {
            playerPanel.hpText.text = $"HP {playerPanel.unit.Hp} / {playerPanel.unit.MaxHp}";
            playerPanel.mpText.text = $"MP {playerPanel.unit.Mp} / {playerPanel.unit.MaxMp}";
        }
        if (enemyPanel.unit != null)
            enemyPanel.hpText.text = $"HP {enemyPanel.unit.Hp} / {enemyPanel.unit.MaxHp}";
    }

    public void SetTurn(int turn) { turnText.text = $"TURN {turn}"; }
    public void SetLog(string msg) { logText.text = msg; }

    // แสดงเมนูหลัก Fight / Magic / Item / Run
    public void ShowCommands(BattleUnit player, IReadOnlyList<SpellSO> spells, IReadOnlyList<ItemStack> items)
    {
        curPlayer = player; curSpells = spells; curItems = items;
        magicBtn.interactable = spells != null && spells.Count > 0;
        itemBtn.interactable = HasAnyItem();
        commandArea.SetActive(true);
        OpenMainMenu();
    }

    public void HideCommands() { commandArea.SetActive(false); }

    public void Floating(Vector3 worldPos, Camera cam, string text, Color color)
    {
        if (cam == null) return;
        Vector3 sp = cam.WorldToScreenPoint(worldPos);
        if (sp.z < 0f) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, sp, null, out Vector2 local);
        TMP_Text t = NewText("Float", transform, 0.5f, 0.5f, 0.5f, 0.5f, text, 64, TextAlignmentOptions.Center, color);
        t.fontStyle = FontStyles.Bold;
        t.rectTransform.sizeDelta = new Vector2(500f, 100f);
        t.rectTransform.anchoredPosition = local;
        StartCoroutine(FloatRoutine(t, local));
    }

    public void ShowSummary(BattleResult r, string footer)
    {
        string title; Color col;
        switch (r.Outcome)
        {
            case BattleOutcome.Victory: title = "VICTORY!"; col = new Color(1f, 0.84f, 0.2f); break;
            case BattleOutcome.Defeat: title = "DEFEATED"; col = new Color(0.95f, 0.3f, 0.3f); break;
            default: title = "ESCAPED"; col = new Color(0.5f, 0.8f, 1f); break;
        }
        summaryTitle.text = title;
        summaryTitle.color = col;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"Enemy: {r.EnemyName}");
        sb.AppendLine($"Turns: {r.Turns}");
        sb.AppendLine($"Damage dealt: {r.DamageDealt}");
        sb.AppendLine($"Damage taken: {r.DamageTaken}");
        sb.AppendLine($"Spells cast: {r.SpellsCast}");
        sb.AppendLine($"Items used: {r.ItemsUsed}");
        if (r.Outcome == BattleOutcome.Victory)
        {
            sb.AppendLine();
            sb.AppendLine($"<color=#7CFC00>EXP +{r.Exp}</color>");
            sb.AppendLine($"<color=#FFD700>Gold +{r.Gold}</color>");
            if (r.LevelAfter > r.LevelBefore)
                sb.AppendLine($"<color=#00E5FF>LEVEL UP!  {r.LevelBefore} -> {r.LevelAfter}</color>");
            if (!string.IsNullOrEmpty(r.StatGains))
                sb.AppendLine($"<color=#00E5FF>{r.StatGains}</color>");
        }
        if (!string.IsNullOrEmpty(footer))
        {
            sb.AppendLine();
            sb.AppendLine(footer);
        }
        summaryBody.text = sb.ToString();
        commandArea.SetActive(false);
        summaryPanel.SetActive(true);
    }

    public void Close()
    {
        if (createdEventSystem != null) Destroy(createdEventSystem);
        Destroy(gameObject);
    }

    // ---------- Menu logic ----------
    private bool HasAnyItem()
    {
        if (curItems == null) return false;
        foreach (ItemStack s in curItems)
            if (s != null && s.item != null && s.count > 0 && s.item.itemType == ItemType.Consumable) return true;
        return false;
    }

    private void OpenMainMenu()
    {
        mainMenu.SetActive(true);
        subMenu.SetActive(false);
    }

    private void OpenMagicMenu()
    {
        ClearSubMenu();
        foreach (SpellSO s in curSpells)
        {
            if (s == null) continue;
            SpellSO spell = s;
            string info = string.IsNullOrEmpty(spell.description)
                ? (spell.type == SpellType.Heal ? $"Heal {spell.power * 100f:0}% HP" : $"Magic damage x{spell.power:0.0}")
                : spell.description;
            string label = $"{spell.spellName}\n<size=70%>MP {spell.mpCost}  |  {info}</size>";
            AddEntry(label, new Color(0.5f, 0.3f, 0.8f), curPlayer.Mp >= spell.mpCost,
                () => Choose(new BattleCommand { Action = BattleAction.Magic, Spell = spell }));
        }
        subHint.text = $"Choose a spell   (MP {curPlayer.Mp}/{curPlayer.MaxMp})";
        mainMenu.SetActive(false);
        subMenu.SetActive(true);
    }

    private void OpenItemMenu()
    {
        ClearSubMenu();
        foreach (ItemStack st in curItems)
        {
            if (st == null || st.item == null || st.count <= 0 || st.item.itemType != ItemType.Consumable) continue; // อุปกรณ์ใช้ในการต่อสู้ไม่ได้
            ItemSO item = st.item;
            string label = $"{item.itemName}  x{st.count}\n<size=70%>{item.GetDescription()}</size>";
            AddEntry(label, new Color(0.2f, 0.6f, 0.3f), true,
                () => Choose(new BattleCommand { Action = BattleAction.Item, Item = item }));
        }
        subHint.text = "Choose an item";
        mainMenu.SetActive(false);
        subMenu.SetActive(true);
    }

    private void Choose(BattleCommand cmd) { CommandChosen?.Invoke(cmd); }

    private void ClearSubMenu()
    {
        for (int i = subContent.childCount - 1; i >= 0; i--)
        {
            Transform c = subContent.GetChild(i);
            c.SetParent(null);
            Destroy(c.gameObject);
        }
        subContent.anchoredPosition = Vector2.zero;
    }

    private void AddEntry(string label, Color color, bool interactable, Action onClick)
    {
        Button b = MakeButton(subContent, label, color, onClick, out TMP_Text t);
        t.enableAutoSizing = true;
        t.fontSizeMin = 14f;
        t.fontSizeMax = 30f;
        b.interactable = interactable;
    }

    // ---------- Build ----------
    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();
        canvasRect = (RectTransform)transform;

        if (EventSystem.current == null)
            createdEventSystem = new GameObject("BattleEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        playerPanel = BuildUnitPanel("PlayerPanel", 0.03f, 0.78f, 0.31f, 0.97f, new Color(0.25f, 0.65f, 1f), true);
        enemyPanel = BuildUnitPanel("EnemyPanel", 0.69f, 0.78f, 0.97f, 0.97f, new Color(0.9f, 0.25f, 0.25f), false);

        turnText = NewText("Turn", transform, 0.38f, 0.90f, 0.62f, 0.97f, "TURN 1", 46, TextAlignmentOptions.Center, Color.white);
        turnText.fontStyle = FontStyles.Bold;

        // แถบด้านล่าง: ซ้าย = ข้อความบอกเหตุการณ์, ขวา = เมนูคำสั่ง
        Image bar = NewImage("BottomBar", transform, 0f, 0f, 1f, 0.27f, new Color(0.05f, 0.05f, 0.08f, 0.92f));
        logText = NewText("Log", bar.transform, 0.02f, 0.08f, 0.47f, 0.92f, "", 34, TextAlignmentOptions.TopLeft, Color.white);

        BuildCommandArea(bar.transform);
        BuildSummaryPanel();
    }

    private UnitPanel BuildUnitPanel(string panelName, float x0, float y0, float x1, float y1, Color hpColor, bool hasMp)
    {
        UnitPanel p = new UnitPanel();
        Image bg = NewImage(panelName, transform, x0, y0, x1, y1, new Color(0f, 0f, 0f, 0.6f));
        p.nameText = NewText("Name", bg.transform, 0.04f, 0.64f, 0.96f, 0.97f, "", 38, TextAlignmentOptions.Left, Color.white);
        Image hpBg = NewImage("HpBg", bg.transform, 0.04f, 0.46f, 0.96f, 0.62f, new Color(0.15f, 0.15f, 0.15f, 1f));
        p.hpFill = NewImage("Fill", hpBg.transform, 0f, 0f, 1f, 1f, hpColor).rectTransform;
        p.hpText = NewText("Hp", bg.transform, 0.04f, 0.26f, 0.96f, 0.44f, "", 26, TextAlignmentOptions.Right, Color.white);
        if (hasMp)
        {
            p.mpText = NewText("Mp", bg.transform, 0.04f, 0.26f, 0.96f, 0.44f, "", 26, TextAlignmentOptions.Left, new Color(0.6f, 0.8f, 1f));
            Image mpBg = NewImage("MpBg", bg.transform, 0.04f, 0.08f, 0.96f, 0.20f, new Color(0.15f, 0.15f, 0.15f, 1f));
            p.mpFill = NewImage("Fill", mpBg.transform, 0f, 0f, 1f, 1f, new Color(0.3f, 0.5f, 1f)).rectTransform;
        }
        else
        {
            p.mpText = NewText("Mp", bg.transform, 0f, 0f, 0f, 0f, "", 1, TextAlignmentOptions.Left, Color.clear);
        }
        return p;
    }

    private void BuildCommandArea(Transform barTransform)
    {
        commandArea = NewRect("Commands", barTransform, 0.50f, 0.08f, 0.98f, 0.92f).gameObject;

        // เมนูหลัก 4 ปุ่ม จัดเป็นตาราง 2x2
        mainMenu = NewRect("MainMenu", commandArea.transform, 0f, 0f, 1f, 1f).gameObject;
        Button fight = MakeButton(mainMenu.transform, "Fight", new Color(0.75f, 0.25f, 0.2f),
            () => Choose(new BattleCommand { Action = BattleAction.Fight }), out _);
        magicBtn = MakeButton(mainMenu.transform, "Magic", new Color(0.5f, 0.3f, 0.8f), OpenMagicMenu, out _);
        itemBtn = MakeButton(mainMenu.transform, "Item", new Color(0.2f, 0.6f, 0.3f), OpenItemMenu, out _);
        Button run = MakeButton(mainMenu.transform, "Run", new Color(0.4f, 0.4f, 0.45f),
            () => Choose(new BattleCommand { Action = BattleAction.Run }), out _);
        Anchor(fight, 0f, 0.52f, 0.49f, 1f);
        Anchor(magicBtn, 0.51f, 0.52f, 1f, 1f);
        Anchor(itemBtn, 0f, 0f, 0.49f, 0.48f);
        Anchor(run, 0.51f, 0f, 1f, 0.48f);

        // เมนูย่อย (Magic / Item) เป็นรายการเลื่อนได้ + ปุ่ม Back
        subMenu = NewRect("SubMenu", commandArea.transform, 0f, 0f, 1f, 1f).gameObject;
        RectTransform viewport = NewRect("Viewport", subMenu.transform, 0f, 0.22f, 1f, 1f);
        viewport.gameObject.AddComponent<RectMask2D>();

        GameObject contentGo = new GameObject("Content", typeof(RectTransform));
        subContent = (RectTransform)contentGo.transform;
        subContent.SetParent(viewport, false);
        subContent.anchorMin = new Vector2(0f, 1f);
        subContent.anchorMax = new Vector2(1f, 1f);
        subContent.pivot = new Vector2(0.5f, 1f);
        subContent.offsetMin = subContent.offsetMax = Vector2.zero;
        GridLayoutGroup grid = contentGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(440f, 72f);
        grid.spacing = new Vector2(10f, 8f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;
        contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect scroll = subMenu.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = subContent;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        subHint = NewText("Hint", subMenu.transform, 0f, 0f, 0.65f, 0.2f, "", 26, TextAlignmentOptions.Left, new Color(0.8f, 0.8f, 0.8f));
        Button back = MakeButton(subMenu.transform, "Back", new Color(0.35f, 0.35f, 0.4f), OpenMainMenu, out _);
        Anchor(back, 0.72f, 0f, 1f, 0.2f);

        commandArea.SetActive(false);
    }

    private void BuildSummaryPanel()
    {
        Image dim = NewImage("Summary", transform, 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0.75f));
        summaryPanel = dim.gameObject;
        Image box = NewImage("Box", dim.transform, 0.28f, 0.10f, 0.72f, 0.90f, new Color(0.12f, 0.10f, 0.10f, 0.97f));
        summaryTitle = NewText("Title", box.transform, 0.05f, 0.84f, 0.95f, 0.97f, "", 64, TextAlignmentOptions.Center, Color.white);
        summaryTitle.fontStyle = FontStyles.Bold;
        summaryBody = NewText("Body", box.transform, 0.10f, 0.22f, 0.90f, 0.82f, "", 30, TextAlignmentOptions.TopLeft, Color.white);

        Button cont = MakeButton(box.transform, "Continue", new Color(0.2f, 0.55f, 0.3f), () => SummaryContinue?.Invoke(), out _);
        Anchor(cont, 0.3f, 0.04f, 0.7f, 0.15f);
        summaryPanel.SetActive(false);
    }

    // ---------- Helpers ----------
    private static void Anchor(Button b, float x0, float y0, float x1, float y1)
    {
        RectTransform rt = (RectTransform)b.transform;
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private RectTransform NewRect(string objName, Transform parent, float x0, float y0, float x1, float y1)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    private Image NewImage(string objName, Transform parent, float x0, float y0, float x1, float y1, Color c)
    {
        Image img = NewRect(objName, parent, x0, y0, x1, y1).gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    private TMP_Text NewText(string objName, Transform parent, float x0, float y0, float x1, float y1,
                             string text, float size, TextAlignmentOptions align, Color c)
    {
        TextMeshProUGUI t = NewRect(objName, parent, x0, y0, x1, y1).gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.raycastTarget = false;
        return t;
    }

    private Button MakeButton(Transform parent, string label, Color color, Action onClick, out TMP_Text labelText)
    {
        GameObject go = new GameObject(label + "Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(() => onClick());
        labelText = NewText("Label", go.transform, 0.03f, 0f, 0.97f, 1f, label, 40, TextAlignmentOptions.Center, Color.white);
        return btn;
    }

    private IEnumerator FloatRoutine(TMP_Text t, Vector2 start)
    {
        float e = 0f, dur = 1f;
        while (e < dur && t != null)
        {
            e += Time.deltaTime;
            float k = e / dur;
            t.rectTransform.anchoredPosition = start + Vector2.up * (120f * k);
            Color c = t.color; c.a = 1f - k * k; t.color = c;
            yield return null;
        }
        if (t != null) Destroy(t.gameObject);
    }

    private void Update()
    {
        // หลอด HP / MP ค่อยๆ ลด/เพิ่มอย่างนุ่มนวล
        if (playerPanel != null && playerPanel.unit != null)
        {
            playerPanel.shownHp = Mathf.MoveTowards(playerPanel.shownHp, playerPanel.unit.HpRatio, Time.deltaTime * 1.2f);
            playerPanel.hpFill.anchorMax = new Vector2(playerPanel.shownHp, 1f);
            playerPanel.shownMp = Mathf.MoveTowards(playerPanel.shownMp, playerPanel.unit.MpRatio, Time.deltaTime * 1.2f);
            if (playerPanel.mpFill != null) playerPanel.mpFill.anchorMax = new Vector2(playerPanel.shownMp, 1f);
        }
        if (enemyPanel != null && enemyPanel.unit != null)
        {
            enemyPanel.shownHp = Mathf.MoveTowards(enemyPanel.shownHp, enemyPanel.unit.HpRatio, Time.deltaTime * 1.2f);
            enemyPanel.hpFill.anchorMax = new Vector2(enemyPanel.shownHp, 1f);
        }
    }
}
