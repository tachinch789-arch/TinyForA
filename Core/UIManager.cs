using TMPro;
using UnityEngine;
using UnityEngine.UI;

// UI ฝั่ง "เดินสำรวจดันเจี้ยน" (HUD) เท่านั้น
// UI ตอนต่อสู้อยู่ใน BattleUI ซึ่งเป็นคนละชุดกัน และจะถูกสร้าง/ทำลายโดย BattleManager
//
// ถ้าไม่ได้ลากช่อง HUD ใดๆ ใน Inspector เลย (autoCreateHud = true) ระบบจะสร้าง HUD พื้นฐานให้เองตอนเริ่มเกม
// (หลอด HP/MP/EXP มุมซ้ายบน, เลเวล/Gold/ชีวิตมุมขวาบน, หน้า YOU WIN / GAME OVER)
public class UIManager : MonoBehaviour
{
    public static UIManager Instance {  get; private set; }

    [Header("Auto HUD")]
    [SerializeField] private bool autoCreateHud = true;

    [Header("Health UI")]
    [SerializeField] private Image healthFillImage; // ตั้ง Image Type = Filled ใน Inspector แล้วปรับ fillAmount (0-1) แทนการใช้ Slider
    [SerializeField] private TMP_Text healthText;

    [Header("Mana UI")]
    [SerializeField] private Image mpFillImage; // ตั้ง Image Type = Filled เช่นเดียวกับหลอดเลือด (ไม่ใส่ก็ได้)
    [SerializeField] private TMP_Text mpText;

    [Header("Exp UI")]
    [SerializeField] private Image expFillImage;
    [SerializeField] private TMP_Text expText;

    [Header("Level UI")]
    [SerializeField] private TMP_Text levelText;

    [Header("Gold UI")]
    [SerializeField] private TMP_Text goldText;

    [Header("Life UI")]
    [SerializeField] private TMP_Text lifeText;

    [Header("Floor UI")]
    [SerializeField] private TMP_Text floorText;

    [Header("Hint UI")]
    [SerializeField] private TMP_Text hintText; // ข้อความแนะนำกลางล่างจอ เช่น "Press E to enter the shop"

    [Header("End Game Panels UI")]
    [SerializeField] private GameObject winPanel;
    [SerializeField] private GameObject losePanel;

    void Awake()
    {
        if(Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        if (autoCreateHud && !HasAnyHud())
        {
            BuildDefaultHud();
        }
    }

    // ---------- Update HUD (เรียกจาก GameManager / Player) ----------
    public void UpdateHealthUI(int currentHp, int maxHp)
    {
        if (healthFillImage != null && maxHp > 0)
        {
            healthFillImage.fillAmount = (float)currentHp / (float)maxHp;
        }
        if (healthText != null)
        {
            healthText.text = $"{currentHp} / {maxHp}";
        }
    }

    public void UpdateMpUI(int currentMp, int maxMp)
    {
        if (mpFillImage != null && maxMp > 0)
        {
            mpFillImage.fillAmount = (float)currentMp / (float)maxMp;
        }
        if (mpText != null)
        {
            mpText.text = $"{currentMp} / {maxMp}";
        }
    }

    public void UpdateExpUI(int currentExp, int expToNextLevel)
    {
        if (expFillImage != null && expToNextLevel > 0)
        {
            expFillImage.fillAmount = (float)currentExp / expToNextLevel;
        }
        if (expText != null)
        {
            expText.text = $"{currentExp} / {expToNextLevel}";
        }
    }

    public void UpdateLevelUI(int level)
    {
        if (levelText != null)
        {
            levelText.text = $"{level}";
        }
    }

    public void UpdateGoldUI(int gold)
    {
        if (goldText != null)
        {
            goldText.text = $"{gold}";
        }
    }

    public void UpdateLifeUI(int life)
    {
        if(lifeText != null)
        {
            lifeText.text = $"{life}";
        }
    }

    public void UpdateFloorUI(int floor)
    {
        if (floorText != null)
        {
            floorText.text = $"{floor}";
        }
    }

    public void SetHint(string message)
    {
        if (hintText != null)
        {
            hintText.text = message;
        }
    }

    public void SetVisibleWinPenel(bool visible)
    {
        if(winPanel != null)
        {
            winPanel.SetActive(visible);
        }
    }
    public void SetVisibleLosePenel(bool visible)
    {
        if (losePanel != null)
        {
            losePanel.SetActive(visible);
        }
    }

    // ---------- Auto HUD ----------
    private bool HasAnyHud()
    {
        return healthFillImage != null || healthText != null
            || mpFillImage != null || mpText != null
            || expFillImage != null || expText != null
            || levelText != null || goldText != null || lifeText != null || hintText != null || floorText != null
            || winPanel != null || losePanel != null;
    }

    private static Sprite whiteSprite;
    private static Sprite GetWhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D tex = new Texture2D(4, 4);
            Color[] px = new Color[16];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            tex.SetPixels(px);
            tex.Apply();
            whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, 4f, 4f), new Vector2(0.5f, 0.5f));
        }
        return whiteSprite;
    }

    private void BuildDefaultHud()
    {
        GameObject canvasGo = new GameObject("AutoHUD_Canvas", typeof(RectTransform));
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        RectTransform root = (RectTransform)canvasGo.transform;

        healthFillImage = MakeBar(root, "HP", 20f, new Color(0.85f, 0.2f, 0.2f), out healthText);
        mpFillImage = MakeBar(root, "MP", 62f, new Color(0.25f, 0.5f, 1f), out mpText);
        expFillImage = MakeBar(root, "EXP", 104f, new Color(0.3f, 0.8f, 0.35f), out expText);

        levelText = MakeRow(root, "LV", 20f);
        goldText = MakeRow(root, "GOLD", 62f);
        lifeText = MakeRow(root, "LIFE", 104f);
        floorText = MakeRow(root, "FLOOR", 146f);

        hintText = NewText(root, "Hint", "", 34f, TextAlignmentOptions.Center, new Color(1f, 0.9f, 0.4f));
        SetBottomCenter(hintText.rectTransform, 90f, 1000f, 50f);

        winPanel = MakeEndPanel(root, "WinPanel", "YOU WIN!", new Color(0.4f, 1f, 0.5f));
        losePanel = MakeEndPanel(root, "LosePanel", "GAME OVER", new Color(1f, 0.4f, 0.4f));
    }

    private Image MakeBar(RectTransform parent, string label, float y, Color color, out TMP_Text valueText)
    {
        RectTransform frame = NewRect(label + "Bar", parent, new Vector2(0f, 1f), new Vector2(0f, 1f),
                                      new Vector2(0f, 1f), new Vector2(20f, -y), new Vector2(380f, 34f));
        frame.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        RectTransform fill = NewRect("Fill", frame, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        fill.offsetMin = new Vector2(3f, 3f);
        fill.offsetMax = new Vector2(-3f, -3f);
        Image fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.sprite = GetWhiteSprite();
        fillImg.color = color;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.fillAmount = 1f;

        TMP_Text labelText = NewText(frame, "Label", label, 22f, TextAlignmentOptions.Left, Color.white);
        Stretch(labelText.rectTransform, 10f, 0f);
        valueText = NewText(frame, "Value", "", 22f, TextAlignmentOptions.Right, Color.white);
        Stretch(valueText.rectTransform, 0f, 10f);
        return fillImg;
    }

    private TMP_Text MakeRow(RectTransform parent, string label, float y)
    {
        TMP_Text l = NewText(parent, label + "Label", label, 26f, TextAlignmentOptions.Right, new Color(0.8f, 0.8f, 0.8f));
        SetTopRight(l.rectTransform, -130f, -y, 110f, 34f);
        TMP_Text v = NewText(parent, label + "Value", "", 30f, TextAlignmentOptions.Left, Color.white);
        SetTopRight(v.rectTransform, -20f, -y, 110f, 34f);
        return v;
    }

    private GameObject MakeEndPanel(RectTransform parent, string panelName, string message, Color color)
    {
        RectTransform panel = NewRect(panelName, parent, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        panel.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);
        TMP_Text t = NewText(panel, "Message", message, 120f, TextAlignmentOptions.Center, color);
        Stretch(t.rectTransform, 0f, 0f);
        t.fontStyle = FontStyles.Bold;
        panel.gameObject.SetActive(false);
        return panel.gameObject;
    }

    private static RectTransform NewRect(string objName, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    private static TMP_Text NewText(Transform parent, string objName, string text, float size, TextAlignmentOptions align, Color color)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, float left, float right)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, 0f);
        rt.offsetMax = new Vector2(-right, 0f);
    }

    private static void SetBottomCenter(RectTransform rt, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static void SetTopRight(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }
}
