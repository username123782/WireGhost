using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class GameFlow : MonoBehaviour
{
    [Header("Music")]
    public AudioClip musicClip;
    [Range(0f, 1f)] public float musicVolume = 0.5f;

    [Header("Start screen")]
    public string gameTitle = "WIRE GHOST";
    public string subtitle = "Run. Jump. Slide. Don't get caught.";
    public Sprite promoImage;   // optional: e.g. the doctor picture

    [Header("End screen")]
    [Tooltip("0 = auto-detect an object whose name contains 'finish'")]
    public float finishZ = 0f;

    Transform player;
    GameObject startPanel, endPanel;
    Text endText;
    AudioSource music;
    Font font;
    bool started, ended;
    float startZ;

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        PlayerRunner pr = FindFirstObjectByType<PlayerRunner>();
        if (pr != null) { player = pr.transform; startZ = player.position.z; }

        if (finishZ <= 0f)
        {
            foreach (Transform t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
                if (t.name.ToLower().Contains("finish") && t.position.z > finishZ) finishZ = t.position.z;
            if (finishZ < startZ + 20f) finishZ = 0f;
        }
        Debug.Log("GameFlow: finishZ = " + finishZ);

        music = gameObject.AddComponent<AudioSource>();
        music.clip = musicClip;
        music.loop = true;
        music.volume = musicVolume;
        music.playOnAwake = false;
        if (musicClip != null) music.Play();

        BuildUI();
        Time.timeScale = 0f;
    }

    void BuildUI()
    {
        GameObject cg = new GameObject("GameFlow_Canvas");
        cg.transform.SetParent(transform);
        Canvas canvas = cg.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        CanvasScaler cs = cg.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1920, 1080);

        startPanel = MakePanel(cg.transform, "StartPanel", new Color(0, 0, 0, 0.75f));
        if (promoImage != null)
        {
            GameObject g = new GameObject("Promo", typeof(RectTransform), typeof(Image));
            g.transform.SetParent(startPanel.transform, false);
            Image im = g.GetComponent<Image>();
            im.sprite = promoImage;
            im.preserveAspect = true;
            RectTransform r = im.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0, 230);
            r.sizeDelta = new Vector2(900, 400);
        }
        MakeText(startPanel.transform, gameTitle, 110, new Vector2(0, -80));
        MakeText(startPanel.transform, subtitle, 40, new Vector2(0, -190));
        MakeText(startPanel.transform, "Press ENTER or click to start", 46, new Vector2(0, -330));
        MakeText(startPanel.transform, "A/D: lanes    Space: jump    S: slide", 30, new Vector2(0, -410));

        endPanel = MakePanel(cg.transform, "EndPanel", new Color(0, 0, 0, 0.8f));
        endText = MakeText(endPanel.transform, "", 70, Vector2.zero);
        endPanel.SetActive(false);
    }

    GameObject MakePanel(Transform parent, string name, Color c)
    {
        GameObject g = new GameObject(name, typeof(RectTransform), typeof(Image));
        g.transform.SetParent(parent, false);
        Image im = g.GetComponent<Image>();
        im.color = c;
        RectTransform r = im.rectTransform;
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
        return g;
    }

    Text MakeText(Transform parent, string content, int size, Vector2 pos)
    {
        GameObject g = new GameObject("Text", typeof(RectTransform), typeof(Text));
        g.transform.SetParent(parent, false);
        Text t = g.GetComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.color = Color.white;
        t.alignment = TextAnchor.MiddleCenter;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = new Vector2(1600, 200);
        return t;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        Mouse ms = Mouse.current;
        bool confirm = (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    || (ms != null && ms.leftButton.wasPressedThisFrame);

        if (!started)
        {
            if (confirm)
            {
                started = true;
                startPanel.SetActive(false);
                Time.timeScale = 1f;
            }
            return;
        }

        if (ended)
        {
            if (confirm || (kb != null && kb.rKey.wasPressedThisFrame)) Restart();
            return;
        }

        if (finishZ > 0f && player != null && player.position.z >= finishZ)
            ShowEnd("YOU MADE IT!");
    }

    // other scripts can call this too: FindFirstObjectByType<GameFlow>().ShowEnd("GAME OVER");
    public void ShowEnd(string title)
    {
        if (ended) return;
        ended = true;
        int dist = player != null ? Mathf.Max(0, Mathf.FloorToInt(player.position.z - startZ)) : 0;
        endText.text = title + "\nDistance: " + dist + " m\n\nPress R or click to play again";
        endPanel.SetActive(true);
        Time.timeScale = 0f;
    }

    void Restart()
    {
        Time.timeScale = 1f;
        int i = SceneManager.GetActiveScene().buildIndex;
        if (i < 0)
        {
            Debug.LogWarning("GameFlow: add this scene to File > Build Profiles > Scene List so restart works.");
            return;
        }
        SceneManager.LoadScene(i);
    }
}