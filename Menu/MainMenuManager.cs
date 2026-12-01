using TMPro;
using UnityEngine;
using UnityEngine.UI;

// หน้าเมนูหลักของเกม (วางในซีนชื่อ MainMenu เป็นซีนแรก) สร้างหน้าจอด้วยโค้ด
// วงจรเกม: เมนูหลัก > ร้านค้า (มีเงินเริ่มต้น) > ดันเจี้ยน > กลับร้านค้า > ดันเจี้ยน ...
public class MainMenuManager : MonoBehaviour
{
    [SerializeField] private string gameTitle = "DUNGEON QUEST";
    [Tooltip("เงินที่ผู้เล่นมีตอนเริ่มเกมใหม่ เอาไปซื้อของในร้านก่อนลงดันเจี้ยน")]
    [SerializeField] private int startingGold = 300;
    [Tooltip("ชื่อซีนร้านค้า (ต้องอยู่ใน Build Settings)")]
    [SerializeField] private string shopSceneName = "Shop";
    [SerializeField] private TMP_FontAsset uiFont;

    private GameObject controlsPanel;

    private void Start()
    {
        if (GameManager.Instance == null) new GameObject("GameManager").AddComponent<GameManager>();
        Time.timeScale = 1f;

        if (Camera.main == null && FindAnyObjectByType<Camera>() == null)
        {
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.AddComponent<Camera>().backgroundColor = Color.black;
        }

        BuildUi();
    }

    private void BuildUi()
    {
        UiKit.Font = uiFont;
        Canvas canvas = UiKit.MakeCanvas("MainMenuCanvas", 100);
        Transform root = canvas.transform;

        UiKit.MakeImage("Background", root, 0f, 0f, 1f, 1f, new Color(0.07f, 0.06f, 0.09f, 1f));

        TMP_Text title = UiKit.MakeText("Title", root, 0.05f, 0.64f, 0.95f, 0.84f, gameTitle, 110f, TextAlignmentOptions.Center, new Color(1f, 0.85f, 0.3f));
        title.fontStyle = FontStyles.Bold;
        UiKit.MakeText("Subtitle", root, 0.05f, 0.55f, 0.95f, 0.63f, "Explore  -  Fight  -  Shop  -  Repeat", 38f, TextAlignmentOptions.Center, new Color(0.75f, 0.78f, 0.88f));

        TMP_Text unused;
        Button start = UiKit.MakeButton(root, "Start Game", new Color(0.20f, 0.60f, 0.30f), StartGame, out unused, 44f);
        UiKit.SetAnchors((RectTransform)start.transform, 0.36f, 0.38f, 0.64f, 0.49f);

        Button controls = UiKit.MakeButton(root, "How to Play", new Color(0.25f, 0.45f, 0.80f), () => controlsPanel.SetActive(true), out unused, 40f);
        UiKit.SetAnchors((RectTransform)controls.transform, 0.36f, 0.25f, 0.64f, 0.35f);

        Button quit = UiKit.MakeButton(root, "Quit", new Color(0.70f, 0.30f, 0.25f), Quit, out unused, 40f);
        UiKit.SetAnchors((RectTransform)quit.transform, 0.36f, 0.12f, 0.64f, 0.22f);

        UiKit.MakeText("StartInfo", root, 0.05f, 0.03f, 0.95f, 0.09f, "New game starts with " + startingGold + " gold to spend in the shop",
                       28f, TextAlignmentOptions.Center, new Color(0.65f, 0.68f, 0.78f));

        BuildControlsPanel(root);
    }

    private void BuildControlsPanel(Transform root)
    {
        controlsPanel = UiKit.MakeImage("ControlsDim", root, 0f, 0f, 1f, 1f, new Color(0f, 0f, 0f, 0.8f)).gameObject;
        Image box = UiKit.MakeImage("ControlsBox", controlsPanel.transform, 0.14f, 0.10f, 0.86f, 0.92f, new Color(0.10f, 0.10f, 0.15f, 0.98f));

        TMP_Text head = UiKit.MakeText("Head", box.transform, 0.04f, 0.88f, 0.96f, 0.98f, "HOW TO PLAY", 52f, TextAlignmentOptions.Left, new Color(1f, 0.85f, 0.3f));
        head.fontStyle = FontStyles.Bold;

        string k = "<color=#FFD35A>";
        string e = "</color>";
        string body =
            k + "W A S D" + e + "  -  Move\n" +
            k + "E" + e + "  -  Interact (save point, shop door)\n" +
            k + "I" + e + "  -  Inventory (use potions, equip gear)\n" +
            k + "Left click" + e + "  -  Attack an enemy in front of you (you strike first)\n\n" +
            "<b>Battle</b>  -  turn based: " + k + "Fight" + e + " / " + k + "Magic" + e + " / " + k + "Item" + e + " / " + k + "Run" + e + "\n\n" +
            "<b>Goal</b>\n" +
            "1. Spend your starting gold in the shop.\n" +
            "2. Enter the dungeon. Find the exit stairs on each floor.\n" +
            "3. Clear floor 3 to win the run. Then return to the shop and go again.\n" +
            "4. If you run out of lives you return to the shop. You keep your level, gold and items.";
        UiKit.MakeText("Body", box.transform, 0.05f, 0.18f, 0.95f, 0.86f, body, 30f, TextAlignmentOptions.TopLeft, Color.white);

        TMP_Text unused;
        Button close = UiKit.MakeButton(box.transform, "Close", new Color(0.4f, 0.4f, 0.45f), () => controlsPanel.SetActive(false), out unused, 34f);
        UiKit.SetAnchors((RectTransform)close.transform, 0.38f, 0.03f, 0.62f, 0.13f);

        controlsPanel.SetActive(false);
    }

    private void StartGame()
    {
        GameManager.Instance.StartNewGame(startingGold, shopSceneName);
    }

    private void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
