using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// เครื่องมือช่วยสร้าง UI ด้วยโค้ด ใช้ร่วมกันในหน้าร้านค้าและหน้ากระเป๋า
public static class UiKit
{
    public static TMP_FontAsset Font; // ตั้งเป็นฟอนต์ไทยได้ (ว่าง = ฟอนต์เริ่มต้นของ TMP)

    public static Canvas MakeCanvas(string objName, int sortingOrder)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        CanvasScaler scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        EnsureEventSystem();
        return canvas;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        }
    }

    public static void SetAnchors(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    public static RectTransform MakeRect(string objName, Transform parent, float x0, float y0, float x1, float y1)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        SetAnchors(rt, x0, y0, x1, y1);
        return rt;
    }

    public static Image MakeImage(string objName, Transform parent, float x0, float y0, float x1, float y1, Color c)
    {
        Image img = MakeRect(objName, parent, x0, y0, x1, y1).gameObject.AddComponent<Image>();
        img.color = c;
        return img;
    }

    public static TMP_Text MakeText(string objName, Transform parent, float x0, float y0, float x1, float y1,
                                    string text, float size, TextAlignmentOptions align, Color c)
    {
        TextMeshProUGUI t = MakeRect(objName, parent, x0, y0, x1, y1).gameObject.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.raycastTarget = false;
        return t;
    }

    public static Button MakeButton(Transform parent, string label, Color color, Action onClick, out TMP_Text labelText, float fontSize = 32f)
    {
        GameObject go = new GameObject(label + "Btn", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        Button btn = go.GetComponent<Button>();
        btn.targetGraphic = img;
        if (onClick != null) btn.onClick.AddListener(() => onClick());
        labelText = MakeText("Label", go.transform, 0.03f, 0f, 0.97f, 1f, label, fontSize, TextAlignmentOptions.Center, Color.white);
        return btn;
    }

    // รายการเลื่อนได้ (Scroll View) คืนค่า Content ที่ใช้ใส่แถว
    public static RectTransform MakeScroll(Transform parent, string objName, float x0, float y0, float x1, float y1)
    {
        RectTransform root = MakeRect(objName, parent, x0, y0, x1, y1);
        root.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.25f);
        ScrollRect scroll = root.gameObject.AddComponent<ScrollRect>();

        RectTransform viewport = MakeRect("Viewport", root, 0f, 0f, 1f, 1f);
        viewport.gameObject.AddComponent<RectMask2D>();

        GameObject contentGo = new GameObject("Content", typeof(RectTransform));
        RectTransform content = (RectTransform)contentGo.transform;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;

        VerticalLayoutGroup v = contentGo.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.padding = new RectOffset(8, 8, 8, 8);
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        contentGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;
        return content;
    }

    // แถวหนึ่งแถวในรายการ: ข้อความทางซ้าย + ปุ่มทางขวา
    public static void AddRow(RectTransform content, string label, string buttonText, Color btnColor, bool interactable, Action onClick)
    {
        GameObject row = new GameObject("Row", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        row.transform.SetParent(content, false);
        row.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.06f);
        row.GetComponent<LayoutElement>().minHeight = 92f;

        HorizontalLayoutGroup h = row.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 16, 8, 8);
        h.spacing = 16f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = true;

        GameObject labelGo = new GameObject("Label", typeof(RectTransform));
        labelGo.transform.SetParent(row.transform, false);
        TextMeshProUGUI t = labelGo.AddComponent<TextMeshProUGUI>();
        if (Font != null) t.font = Font;
        t.text = label;
        t.fontSize = 28f;
        t.alignment = TextAlignmentOptions.MidlineLeft;
        t.color = Color.white;
        t.raycastTarget = false;
        LayoutElement tl = labelGo.AddComponent<LayoutElement>();
        tl.flexibleWidth = 1f;
        tl.minWidth = 120f;

        TMP_Text unused;
        Button b = MakeButton(row.transform, buttonText, btnColor, onClick, out unused, 28f);
        LayoutElement bl = b.gameObject.AddComponent<LayoutElement>();
        bl.preferredWidth = 190f;
        bl.minWidth = 150f;
        b.interactable = interactable;
    }

    public static void Clear(Transform t)
    {
        for (int i = t.childCount - 1; i >= 0; i--)
        {
            Transform c = t.GetChild(i);
            c.SetParent(null);
            UnityEngine.Object.Destroy(c.gameObject);
        }
    }
}
