using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Пробковая доска улик в 3D: карточки фактов и красные нити несостыковок.
/// </summary>
public class BoardScreen : MonoBehaviour
{
    public Camera cam;
    [Tooltip("Сюда создаются карточки; локальная плоскость XY - поверхность доски, -Z - к зрителю")]
    public Transform cardRoot;
    public Transform stringRoot;
    public Material cardMaterial;
    public Material pinMaterial;
    public Material stringMaterial;

    [Header("Панель интерфейса доски")]
    public GameObject hudRoot;
    public TMP_Text hudTitleText;
    public TMP_Text linksCountText;
    public TMP_Text resultText;
    public TMP_Text confidenceLabel;
    public RectTransform confidenceFill;
    public Button closeBoardButton;

    static readonly Vector2 cardSize = new Vector2(0.62f, 0.24f);
    static readonly Vector2 spacing = new Vector2(0.75f, 0.42f);
    static readonly Vector2 gridTopLeft = new Vector2(-1.14f, 0.52f);
    const int columns = 4;
    static readonly float[] columnShift = { 0.02f, -0.07f, 0.05f, -0.04f };
    const float jitterX = 0.045f;
    const float jitterY = 0.025f;
    const float maxTilt = 5f;

    static readonly Color CardColor = new Color(0.92f, 0.88f, 0.78f);
    static readonly Color CardHover = new Color(0.98f, 0.94f, 0.84f);
    static readonly Color CardSelected = new Color(0.96f, 0.80f, 0.48f);
    static readonly Color CardRelic = new Color(0.86f, 0.76f, 0.58f);
    static readonly Color CardTextColor = new Color(0.11f, 0.10f, 0.09f);
    static readonly Color PinRed = new Color(0.74f, 0.14f, 0.12f);
    static readonly Color YarnRed = new Color(0.76f, 0.11f, 0.10f);

    const string RelicPlaceholderId = "__relic_autobase";

    class Card
    {
        public string id;
        public Transform root;
        public Renderer body;
        public Transform pin;
        public bool isRelic;
    }

    class Thread
    {
        public Transform t;
        public string a;
        public string b;
    }

    const float CardPlaneZ = -0.02f;
    const float ThreadPlaneZ = -0.045f;
    const float ThreadThickness = 0.014f;
    const float ThreadThick = 0.026f;
    const float ThreadThin = 0.009f;

    readonly List<Card> cards = new List<Card>();
    readonly List<Thread> threads = new List<Thread>();
    readonly List<string> selected = new List<string>();
    string lastMessage = "";
    string newlyLinkedId;
    string flashBadA;
    string flashBadB;
    bool active;
    bool prevLeftButton;
    Card hovered;

    Vector3 cardBasePos;
    Vector3 stringBasePos;
    bool basesCached;

    void Awake()
    {
        CacheBases();
        EnsureBoardHudComplete();
    }

    void CacheBases()
    {
        if (basesCached) return;
        if (cardRoot != null) cardBasePos = cardRoot.localPosition;
        if (stringRoot != null) stringBasePos = stringRoot.localPosition;
        basesCached = true;
    }

    public void SetVisible(bool visible)
    {
        CacheBases();
        EnsureBoardHudComplete();
        active = visible;
        if (hudRoot != null) hudRoot.SetActive(visible);
        if (visible)
        {
            selected.Clear();
            lastMessage = "";
            newlyLinkedId = null;
            Refresh();
        }
        else
        {
            SetHovered(null);
        }
    }

    public void EnsureBoardHudComplete()
    {
        if (hudRoot == null) return;
        Transform body = hudRoot.transform.Find("Body");
        if (body == null) body = hudRoot.transform;
        var legacyBtn = body.Find("ClearThreadsButton");
        if (legacyBtn != null)
        {
            legacyBtn.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(legacyBtn.gameObject);
            else DestroyImmediate(legacyBtn.gameObject);
        }

        var oldBackBtn = body.Find("BackToDeskButton");
        if (oldBackBtn != null)
        {
            oldBackBtn.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldBackBtn.gameObject);
            else DestroyImmediate(oldBackBtn.gameObject);
        }

        if (hudTitleText == null)
        {
            var existingTitle = body.Find("BoardHudTitle");
            hudTitleText = existingTitle != null
                ? existingTitle.GetComponent<TMP_Text>()
                : UIFactory.MakeLabel("BoardHudTitle", body, "ДОСКА УЛИК · СВЯЗИ", 0f, 0.93f, 0.85f, 1f, 22);
        }
        if (hudTitleText != null)
        {
            hudTitleText.text = "ДОСКА УЛИК · СВЯЗИ";
            hudTitleText.fontStyle = FontStyles.Bold;
            hudTitleText.color = UIFactory.Accent;
            UIFactory.Place(hudTitleText.rectTransform, 0f, 0.93f, 0.85f, 1f);
            UIFactory.ApplyUnifiedFont(hudTitleText);
        }

        if (closeBoardButton == null)
        {
            var existingClose = body.Find("BoardCloseButton");
            if (existingClose != null)
            {
                closeBoardButton = existingClose.GetComponent<Button>();
            }
            else
            {
                var cImg = UIFactory.MakePanel("BoardCloseButton", body, new Color(0f, 0f, 0f, 0f));
                UIFactory.Place(cImg.rectTransform, 0.86f, 0.93f, 1f, 1f);
                closeBoardButton = cImg.gameObject.AddComponent<Button>();
                closeBoardButton.targetGraphic = cImg;
                var clblNew = UIFactory.MakeText("Label", cImg.transform, "×", 26, TextAlignmentOptions.Center, UIFactory.Accent);
                UIFactory.Pad(clblNew.rectTransform, 2, 0, 2, 0);
            }
        }
        if (closeBoardButton != null)
        {
            UIFactory.Place((RectTransform)closeBoardButton.transform, 0.86f, 0.93f, 1f, 1f);
            var oldBorder = closeBoardButton.transform.Find("HoverBorder");
            if (oldBorder != null)
            {
                oldBorder.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(oldBorder.gameObject);
                else DestroyImmediate(oldBorder.gameObject);
            }
            var cImg = closeBoardButton.GetComponent<Image>();
            if (cImg != null)
            {
                closeBoardButton.targetGraphic = cImg;
                cImg.sprite = null;
                cImg.color = new Color(0f, 0f, 0f, 0f);
                cImg.raycastTarget = true;
            }
            closeBoardButton.transition = Selectable.Transition.None;
            var nav = closeBoardButton.navigation;
            nav.mode = Navigation.Mode.None;
            closeBoardButton.navigation = nav;
            if (closeBoardButton.GetComponent<UIHoverCursor>() == null)
                closeBoardButton.gameObject.AddComponent<UIHoverCursor>();
            var polish = closeBoardButton.GetComponent<UIButtonPolish>();
            if (polish == null) polish = closeBoardButton.gameObject.AddComponent<UIButtonPolish>();
            polish.hoverBorder = null;
            polish.customHoverBorderOnly = false;
            polish.hoverTooltipTitle = "Закрыть доску";
            polish.hoverTooltipDesc = "Вернуться к рабочему столу (Esc)";

            var clbl = closeBoardButton.GetComponentInChildren<TMP_Text>(true);
            if (clbl != null)
            {
                clbl.text = "×";
                clbl.fontStyle = FontStyles.Bold;
                clbl.textWrappingMode = TextWrappingModes.NoWrap;
                clbl.enableAutoSizing = true;
                clbl.fontSizeMin = 18;
                clbl.fontSizeMax = 28;
                clbl.raycastTarget = false;
                UIFactory.ApplyUnifiedFont(clbl);
            }
            closeBoardButton.onClick.RemoveAllListeners();
            closeBoardButton.onClick.AddListener(() =>
            {
                SoundManager.Play(Sfx.Click);
                if (ScreenManager.Instance != null) ScreenManager.Instance.GoTo(GameScreen.Desk);
            });
        }

        if (linksCountText == null)
        {
            var existingCount = body.Find("LinksCountLabel");
            linksCountText = existingCount != null
                ? existingCount.GetComponent<TMP_Text>()
                : UIFactory.MakeText("LinksCountLabel", body, "Найдено связей: 0", 19, TextAlignmentOptions.Left, UIFactory.TextColor);
        }
        if (linksCountText != null)
        {
            UIFactory.Place(linksCountText.rectTransform, 0f, 0.865f, 1f, 0.925f);
            UIFactory.ApplyUnifiedFont(linksCountText);
        }

        if (confidenceLabel != null)
            UIFactory.Place(confidenceLabel.rectTransform, 0f, 0.80f, 1f, 0.86f);
        var barTr = body.Find("ConfidenceBar") as RectTransform;
        if (barTr != null)
            UIFactory.Place(barTr, 0f, 0.755f, 1f, 0.795f);

        var hintTr = body.Find("Hint") as RectTransform;
        if (hintTr != null) UIFactory.Place(hintTr, 0f, 0.015f, 1f, 0.735f);

        UIFactory.ApplyObjectTheme(hudRoot.transform, UIFactory.ObjectTheme.Board);
        if (closeBoardButton != null)
        {
            var clbl = closeBoardButton.GetComponentInChildren<TMP_Text>(true);
            if (clbl != null)
                clbl.color = UIFactory.GetPalette(UIFactory.ObjectTheme.Board).TitleColor;
        }
    }

    void Update()
    {
        bool left = Input.GetMouseButton(0);
        bool pressed = left && !prevLeftButton;
        prevLeftButton = left;

        if (!active || UIManager.Instance.AnyPanelOpen || ScreenManager.Instance.IsTransitioning)
        {
            SetHovered(null);
            return;
        }

        Card hit = null;
        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        if (!overUi)
        {
            RaycastHit info;
            if (Physics.Raycast(cam.ScreenPointToRay(Input.mousePosition), out info, 20f)) hit = FindCard(info.collider.transform);
        }
        if (!GameManager.Instance.CanLink && (hit == null || !hit.isRelic)) hit = null;
        SetHovered(hit);

        if (pressed && hovered != null)
        {
            SoundManager.Play(Sfx.Click);
            if (hovered.isRelic && hovered.id == RelicPlaceholderId)
                ShowRelicHint();
            else
                Toggle(hovered.id);
        }
    }

    void ShowRelicHint()
    {
        if (Progress.NoInnocentsFramed)
        {
            lastMessage = "<color=#F0D8A6>Улика из прошлых дел (Автобаза №2).</color>\nОсмотрите подшивку «Зареченской правды» на краю стола, чтобы узнать фамилию диспетчера и соединить её на доске!";
        }
        else
        {
            lastMessage = "<color=#D46A5A>Улика из прошлых дел (Автобаза №2).</color>\nВ прошлых делах вы допустили осуждение невиновных - цензура вычеркнула имя диспетчера из архивных заметок.";
        }
        RefreshHintOnly();
    }

    Card FindCard(Transform t)
    {
        foreach (var c in cards)
            if (t.IsChildOf(c.root)) return c;
        return null;
    }

    void SetHovered(Card card)
    {
        if (card == hovered) return;
        hovered = card;
        CursorManager.SetHover(card != null);
        ApplyColors();
    }

    void ApplyColors()
    {
        foreach (var c in cards)
        {
            if (c.body == null) continue;
            Color baseCol = c.isRelic ? CardRelic : CardColor;
            c.body.material.color = selected.Contains(c.id) ? CardSelected : (c == hovered ? CardHover : baseCol);
            c.root.localScale = Vector3.one * (c == hovered ? 1.05f : 1f);
        }

        string focus = hovered != null ? hovered.id : (selected.Count > 0 ? selected[0] : null);
        foreach (var th in threads)
        {
            if (th.t == null) continue;
            float w = ThreadThickness;
            if (focus != null) w = (th.a == focus || th.b == focus) ? ThreadThick : ThreadThin;
            var s = th.t.localScale;
            th.t.localScale = new Vector3(s.x, w, w);
        }
    }

    void Refresh()
    {
        CacheBases();
        var gm = GameManager.Instance;
        Clear(cardRoot);
        Clear(stringRoot);
        cards.Clear();
        threads.Clear();
        hovered = null;
        cardRoot.localPosition = cardBasePos + new Vector3(0f, 0f, CardPlaneZ);
        stringRoot.localPosition = stringBasePos + new Vector3(0f, 0f, ThreadPlaneZ);

        string cornerFactId = (Progress.CaseIndex == 2 && gm.Case != null) ? gm.Case.oldNewspaperFactId : null;
        var gridFacts = new List<string>();
        foreach (var id in gm.KnownFacts)
        {
            if (!string.IsNullOrEmpty(cornerFactId) && id == cornerFactId) continue;
            gridFacts.Add(id);
        }

        int rows = Mathf.Max(1, (gridFacts.Count + columns - 1) / columns);
        float stepY = rows > 3 ? 0.30f : spacing.y;
        float shiftScale = rows > 3 ? 0.45f : 1f;
        for (int i = 0; i < gridFacts.Count; i++)
        {
            int col = i % columns, row = i / columns;
            string id = gridFacts[i];
            var rnd = new System.Random(StableHash(id));
            float dx = Range(rnd, -jitterX, jitterX);
            float dy = columnShift[col % columnShift.Length] * shiftScale + Range(rnd, -jitterY, jitterY);
            float tilt = Range(rnd, -maxTilt, maxTilt);
            var pos = new Vector3(gridTopLeft.x + col * spacing.x + dx, gridTopLeft.y - row * stepY + dy, 0f);
            cards.Add(BuildCard(id, gm.LabelFor(id), pos, tilt, false));
        }

        if (Progress.CaseIndex == 2)
        {
            var cornerPos = new Vector3(1.16f, -0.56f, 0f);
            if (!string.IsNullOrEmpty(cornerFactId) && gm.HasFact(cornerFactId))
            {
                cards.Add(BuildCard(cornerFactId, "★ ИЗ ДЕЛ №1-2:\n" + gm.LabelFor(cornerFactId), cornerPos, -5.5f, true));
            }
            else
            {
                cards.Add(BuildCard(RelicPlaceholderId,
                    "УЛИКА ИЗ ДЕЛ №1-2\nШтамп «Автобаза Горсовета №2»\n(изучите старые газеты на столе)",
                    cornerPos, -5.5f, true));
            }
        }

        foreach (var id in gm.FoundContradictions)
        {
            var rule = gm.Case.GetContradiction(id);
            if (rule == null) continue;
            var a = cards.Find(c => c.id == rule.factA);
            var b = cards.Find(c => c.id == rule.factB);
            if (a != null && b != null) BuildString(a, b, id == newlyLinkedId, id == gm.Case.secretTrapContradictionId);
        }
        newlyLinkedId = null;

        if (!string.IsNullOrEmpty(flashBadA) && !string.IsNullOrEmpty(flashBadB))
        {
            var ba = cards.Find(c => c.id == flashBadA);
            var bb = cards.Find(c => c.id == flashBadB);
            if (ba != null && bb != null)
            {
                StartCoroutine(FlashCardPair(ba, bb, new Color(0.88f, 0.25f, 0.22f)));
                StartCoroutine(AnimateInvalidThreadSnapBack(ba, bb));
            }
            flashBadA = null;
            flashBadB = null;
        }

        ApplyColors();
        RefreshConfidence();
        RefreshHintOnly();
    }

    void RefreshHintOnly()
    {
        var gm = GameManager.Instance;
        string text = gm.KnownFacts.Count == 0
            ? "Фактов пока нет. Осмотрите улики и позвоните по телефону на экране «Стол»."
            : "Нажмите на два факта, чтобы соединить их красной нитью. Каждая ошибка снижает уверенность.";
        if (lastMessage != "") text = lastMessage;
        if (!gm.CanLink) text = "Уверенность исчерпана: новые связи проверить больше нельзя. Работайте с тем, что уже найдено.";
        if (gm.FoundContradictions.Count > 0)
        {
            text += "\n\n<b><color=#F0D8A6>Найденные несостыковки</color></b>";
            foreach (var id in gm.FoundContradictions) text += "\n\n• " + gm.LabelFor(id);
        }
        if (resultText != null) resultText.text = text;
    }

    void RefreshConfidence()
    {
        var gm = GameManager.Instance;
        int c = gm.Confidence;
        if (confidenceLabel != null) confidenceLabel.text = "Уверенность: " + c + "%";
        if (confidenceFill != null)
        {
            confidenceFill.anchorMax = new Vector2(c / 100f, 1f);
            confidenceFill.offsetMin = Vector2.zero;
            confidenceFill.offsetMax = Vector2.zero;
        }
        if (linksCountText != null && gm.Case != null)
        {
            int found = gm.FoundContradictions.Count;
            int total = gm.Case.Contradictions != null ? gm.Case.Contradictions.Count : 0;
            linksCountText.text = "Найдено связей: <color=#F0D8A6>" + found + " из " + total + "</color>";
        }
    }

    static int StableHash(string s)
    {
        unchecked
        {
            int h = 17;
            foreach (char c in s) h = h * 31 + c;
            return h;
        }
    }

    static float Range(System.Random rnd, float min, float max)
    {
        return min + (float)rnd.NextDouble() * (max - min);
    }

    Card BuildCard(string id, string label, Vector3 localPos, float tilt, bool isRelic)
    {
        int layer = cardRoot.gameObject.layer;
        var root = new GameObject("Card").transform;
        root.gameObject.layer = layer;
        root.SetParent(cardRoot, false);
        root.localPosition = localPos;
        root.localRotation = Quaternion.Euler(0, 0, tilt);

        var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = "Body";
        body.layer = layer;
        body.transform.SetParent(root, false);
        body.transform.localScale = new Vector3(cardSize.x, cardSize.y, 0.02f);
        var bodyRenderer = body.GetComponent<Renderer>();
        bodyRenderer.sharedMaterial = cardMaterial;

        var textGo = new GameObject("Label");
        textGo.layer = layer;
        textGo.transform.SetParent(root, false);
        textGo.transform.localPosition = new Vector3(0, -0.012f, -0.012f);
        var t = textGo.AddComponent<TextMeshPro>();
        UIFactory.ApplyUnifiedFont(t);
        t.rectTransform.sizeDelta = new Vector2(cardSize.x - 0.06f, cardSize.y - 0.07f);
        t.text = label;
        t.alignment = TextAlignmentOptions.Center;
        t.color = CardTextColor;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.19f;
        t.fontSizeMax = 0.56f;

        var pin = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        pin.name = "Pin";
        pin.layer = layer;
        Destroy(pin.GetComponent<Collider>());
        pin.transform.SetParent(root, false);
        pin.transform.localPosition = new Vector3(0, cardSize.y / 2f, -0.03f);
        pin.transform.localScale = Vector3.one * 0.052f;
        var pinRend = pin.GetComponent<Renderer>();
        pinRend.sharedMaterial = pinMaterial;
        pinRend.material.color = isRelic ? new Color(0.85f, 0.62f, 0.18f) : PinRed;

        return new Card { id = id, root = root, body = bodyRenderer, pin = pin.transform, isRelic = isRelic };
    }

    void BuildString(Card from, Card to, bool animate, bool isSecret)
    {
        Vector3 a = stringRoot.InverseTransformPoint(from.pin.position);
        Vector3 b = stringRoot.InverseTransformPoint(to.pin.position);
        a.z = 0f;
        b.z = 0f;
        Vector3 d = b - a;
        var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
        s.name = "String";
        s.layer = stringRoot.gameObject.layer;
        Destroy(s.GetComponent<Collider>());
        s.transform.SetParent(stringRoot, false);
        s.transform.localPosition = (a + b) / 2f;
        s.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        float len = d.magnitude;
        s.transform.localScale = new Vector3(len, ThreadThickness, ThreadThickness);
        var rend = s.GetComponent<Renderer>();
        rend.sharedMaterial = stringMaterial;
        rend.material.color = isSecret ? new Color(0.92f, 0.56f, 0.14f) : YarnRed;

        threads.Add(new Thread { t = s.transform, a = from.id, b = to.id });
        if (animate)
        {
            SoundManager.Play(Sfx.ThreadStretch, 0.85f);
            CameraShaker.Shake(0.14f, 0.018f);
            StartCoroutine(AnimateStringStretch(s.transform, a, b, len));
            StartCoroutine(FlashCardPair(from, to, isSecret ? new Color(1.0f, 0.78f, 0.30f) : new Color(0.65f, 0.94f, 0.62f)));
        }
    }

    IEnumerator AnimateInvalidThreadSnapBack(Card from, Card to)
    {
        if (from == null || to == null || from.pin == null || to.pin == null || stringRoot == null)
            yield break;

        Vector3 a = stringRoot.InverseTransformPoint(from.pin.position);
        Vector3 b = stringRoot.InverseTransformPoint(to.pin.position);
        a.z = 0f;
        b.z = 0f;
        Vector3 d = b - a;
        float fullLen = d.magnitude;
        if (fullLen < 0.001f) yield break;

        var s = GameObject.CreatePrimitive(PrimitiveType.Cube);
        s.name = "SnapThread";
        s.layer = stringRoot.gameObject.layer;
        Destroy(s.GetComponent<Collider>());
        s.transform.SetParent(stringRoot, false);
        s.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        var rend = s.GetComponent<Renderer>();
        rend.sharedMaterial = stringMaterial;
        rend.material.color = new Color(0.92f, 0.24f, 0.20f);

        float t = 0f;
        while (t < 1f && s != null)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.13f;
            float k = Ease.OutCubic(Mathf.Clamp01(t));
            Vector3 curB = Vector3.Lerp(a, b, k);
            s.transform.localPosition = (a + curB) / 2f;
            s.transform.localScale = new Vector3(Mathf.Max(0.01f, fullLen * k), ThreadThickness, ThreadThickness);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.06f);

        t = 0f;
        while (t < 1f && s != null)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.20f;
            float u = Mathf.Clamp01(t);
            float k = 1f - Ease.InCubic(u);
            float wobble = Mathf.Sin(u * Mathf.PI * 3f) * (1f - u) * 0.018f;
            Vector3 perp = new Vector3(-d.y, d.x, 0f).normalized * wobble;
            Vector3 curB = Vector3.Lerp(a, b, k) + perp;
            s.transform.localPosition = (a + curB) / 2f;
            s.transform.localScale = new Vector3(Mathf.Max(0.005f, fullLen * k), ThreadThin, ThreadThin);
            yield return null;
        }

        if (s != null) Destroy(s);
    }

    IEnumerator FlashCardPair(Card a, Card b, Color flashCol)
    {
        float dur = 0.45f;
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / dur;
            float env = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            if (a != null && a.body != null)
            {
                Color baseA = a.isRelic ? CardRelic : CardColor;
                a.body.material.color = Color.Lerp(baseA, flashCol, env * 0.85f);
                a.root.localScale = Vector3.one * (1f + 0.07f * env);
            }
            if (b != null && b.body != null)
            {
                Color baseB = b.isRelic ? CardRelic : CardColor;
                b.body.material.color = Color.Lerp(baseB, flashCol, env * 0.85f);
                b.root.localScale = Vector3.one * (1f + 0.07f * env);
            }
            yield return null;
        }
        ApplyColors();
    }

    IEnumerator AnimateStringStretch(Transform st, Vector3 a, Vector3 b, float fullLen)
    {
        float t = 0f;
        while (t < 1f && st != null)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.34f;
            float k = Ease.OutCubic(t);
            Vector3 curB = Vector3.Lerp(a, b, k);
            st.localPosition = (a + curB) / 2f;
            var sc = st.localScale;
            st.localScale = new Vector3(Mathf.Max(0.01f, fullLen * k), sc.y, sc.z);
            yield return null;
        }
        if (st != null)
        {
            st.localPosition = (a + b) / 2f;
            var sc = st.localScale;
            st.localScale = new Vector3(fullLen, sc.y, sc.z);
        }
    }

    static void Clear(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
    }

    void Toggle(string id)
    {
        if (selected.Contains(id))
        {
            selected.Remove(id);
            ApplyColors();
            return;
        }
        selected.Add(id);
        if (selected.Count == 2)
        {
            var rule = GameManager.Instance.TryLink(selected[0], selected[1]);
            newlyLinkedId = rule != null ? rule.id : null;
            if (rule != null)
            {
                bool isSecret = rule.id == GameManager.Instance.Case.secretTrapContradictionId;
                lastMessage = isSecret
                    ? "<color=#F0D8A6>★ СЕКРЕТНАЯ НИТЬ НАЙДЕНА!</color> Вы открыли скрытый вопрос-ловушку на финальном допросе!"
                    : "<color=#F0D8A6>Есть несостыковка!</color> Её можно предъявить на допросе и в вердикте.";
            }
            else
            {
                flashBadA = selected[0];
                flashBadB = selected[1];
                lastMessage = "Эти два факта друг другу не противоречат. Уверенность -" + GameManager.Instance.Config.confidencePenalty + "%.";
            }
            selected.Clear();
            Refresh();
            return;
        }
        ApplyColors();
    }
}
