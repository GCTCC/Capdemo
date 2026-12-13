using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 플레이어 이름 입력 창. StoryManager가 이름 입력 줄에서 Ask()를 부르고, 확인될 때까지 기다린다.
// OTONE Style을 켜 두면(기본) 씬의 옛 창 대신 'OTONE 음원 등록 사이트' 화면을 코드로 그려 띄운다 (시안 C v3.4).
//   - 사이트가 0.8초 동안 서서히 나타남 → 이름 입력 → 등록하기(Enter)
//   - ID 카드가 가운데로 확대 → 이름이 찍히고, 반투명 증명사진 위로 스캔 → 사진이 진해짐 → VERIFIED → REGISTERED 도장
//   - 화면이 하얗게 → 사라지고 이야기로 돌아감
// 그림: Resources/UI/NameInput (로고 2장, 증명사진). 글꼴: Korean Font(비면 옛 입력칸 글꼴), Latin Font(Oxanium).
public class NameInputPanel : MonoBehaviour
{
    [SerializeField] private TMP_InputField input;
    [SerializeField] private Button confirmButton;
    [SerializeField, Min(1)] private int maxLength = 8;

    [Header("OTONE 음원 등록 사이트 (새 화면)")]
    [Tooltip("끄면 예전 창(씬에 있는 NameInputPanel)을 그대로 쓴다")]
    [SerializeField] private bool otoneStyle = true;
    [Tooltip("한글 글꼴 (경기천년제목). 비우면 옛 입력칸 글꼴")]
    [SerializeField] private TMP_FontAsset koreanFont;
    [Tooltip("영문·숫자 글꼴 (Oxanium-Bold.ttf). 비우면 한글 글꼴")]
    [SerializeField] private Font latinFont;
    [Tooltip("켜질 때 처음 위치 (화면 1920x1080 가운데 기준, 배경 그림의 모니터 자리). 여기서 가운데로 커진다")]
    [SerializeField] private Vector2 sitePosition = new Vector2(3f, 80f);
    [Tooltip("켜질 때 처음 크기 (모니터 크기쯤). 여기서 화면을 꽉 채울 때까지 커진다")]
    [SerializeField, Range(0.3f, 1.2f)] private float startScale = 0.68f;
    [Tooltip("사이트 크기 (16:9로 두면 화면을 꽉 채운다)")]
    [SerializeField] private Vector2 siteResolution = new Vector2(1366f, 768f);
    [Tooltip("대사창·페이드보다 위")]
    [SerializeField] private int sortingOrder = 950;

    private bool submitted;
    private bool initialized;

    // 창은 꺼진 상태로 시작하므로 Awake 대신 처음 열 때 연결한다
    private void Init()
    {
        if (initialized) return;
        initialized = true;
        input.characterLimit = maxLength;
        input.onSubmit.AddListener(_ => Submit());
        if (confirmButton) confirmButton.onClick.AddListener(Submit);
    }

    public IEnumerator Ask()
    {
        if (otoneStyle)
        {
            var site = new OtoneSite(this);
            yield return site.Run();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            yield break;
        }

        Init();
        submitted = false;
        input.text = SaveData.GetPlayerName();
        gameObject.SetActive(true);
        input.ActivateInputField();

        while (!submitted) yield return null;

        gameObject.SetActive(false);
        if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
    }

    private void Submit()
    {
        string name = input.text.Trim();
        if (name.Length == 0)
        {
            input.ActivateInputField();
            return;
        }
        SaveData.SetPlayerName(name);
        submitted = true;
    }

    // ───────────────────────── OTONE 음원 등록 사이트 ─────────────────────────
    private class OtoneSite
    {
        // 색
        static readonly Color Black = Hex("0b0b0b"), Red = Hex("e0122c"), Page = Hex("f4f5f5"), White = Color.white;
        static readonly Color Line = Hex("e3e6e6"), Gray = Hex("8d9494"), Text2 = Hex("525858"), Light = Hex("a7adad");

        const float UtilH = 28f, HeadH = 62f, TickH = 30f, CrumbH = 34f, FootH = 58f;
        float MainH => siteSize.y - UtilH - HeadH - TickH - CrumbH - FootH;
        const float SideW = 200f, RightW = 290f;
        const float CardW = 246f, CardH = 179f, PhotoW = 78f, PhotoH = 98f;

        readonly NameInputPanel owner;
        TMP_FontAsset ko, en;
        GameObject canvasGo;
        CanvasGroup all, siteGroup;
        RectTransform root, P, web, loadBar, glitch, field, card, scanLine, msgBar, stamp;
        CanvasGroup cardGroup, backGroup, newsGroup, stampGroup, dimGroup, whiteGroup, glitchGroup;
        Graphic recDot, cardShadow;
        RawImage photo, scanStripes, silhouette;
        Image submitBg;
        TMP_Text count, help, submitText, idName, idNo, idState, msgText;
        TMP_InputField nameField;
        readonly List<RectTransform> waveBars = new List<RectTransform>();
        readonly List<(RectTransform rt, CanvasGroup g, float delay, float dy)> layers = new List<(RectTransform, CanvasGroup, float, float)>();
        Vector2 cardStart;

        float openAt, errorAt = -99f, submitAt = -1f;
        string playerName = "";
        string number = "";

        public OtoneSite(NameInputPanel owner) { this.owner = owner; }

        float Now => Time.unscaledTime;

        public IEnumerator Run()
        {
            Build();
            openAt = Now;
            nameField.text = SaveData.GetPlayerName();
            OnChanged(nameField.text);
            yield return null;
            nameField.ActivateInputField();

            while (true)
            {
                float t = Now;
                Tick(t);
                if (submitAt >= 0f && t - submitAt > 6.2f) break;
                yield return null;
            }
            Object.Destroy(canvasGo);
        }

        // ── 입력 ──
        void OnChanged(string v)
        {
            count.text = v.Length + "/" + owner.maxLength;
            bool empty = v.Trim().Length == 0;
            submitBg.color = empty ? Hex("cfd4d4") : Black;
            help.text = "한글·영문 " + owner.maxLength + "자 이내 · 등록 이력은 영구 보관됩니다";
            help.color = Light;
        }

        void Submit()
        {
            if (submitAt >= 0f) return;
            string v = nameField.text.Trim();
            if (v.Length == 0)
            {
                errorAt = Now;
                help.text = "이름을 입력해 주십시오.";
                help.color = Red;
                nameField.ActivateInputField();
                return;
            }
            playerName = v;
            SaveData.SetPlayerName(v);
            submitAt = Now;
            number = "0471-" + Random.Range(1000, 10000);
            submitText.text = "확인 중…";
            submitBg.color = Black;
            nameField.DeactivateInputField();
            nameField.interactable = false;
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
        }

        // ── 매 프레임: 시간에 맞춰 모든 연출을 정한다 ──
        void Tick(float now)
        {
            float to = now - openAt;
            if (submitAt < 0f) card.anchoredPosition = cardStart + new Vector2(0f, -(1f - cardGroup.alpha) * 10f);
            // 모니터 자리에서 화면 가득 커지며 켜짐 → 요소가 살짝 슬라이드
            float zi = EaseOut(Mathf.Clamp01(to / 0.9f), 3f);
            float full = FullScale();
            web.localScale = Vector3.one * Mathf.Lerp(owner.startScale, full, zi);
            web.anchoredPosition = Vector2.Lerp(owner.sitePosition, Vector2.zero, zi);
            siteGroup.alpha = Mathf.Clamp01(to / 0.35f);
            backGroup.alpha = Mathf.Clamp01(to / 0.6f);
            foreach (var l in layers)
            {
                float k = EaseOut(Mathf.Clamp01((to - l.delay) / 0.45f), 3f);
                l.g.alpha = k;
                l.rt.anchoredPosition = new Vector2(0f, -(1f - k) * l.dy);
            }
            cardGroup.alpha = EaseOut(Mathf.Clamp01((to - 0.68f) / 0.45f), 3f);
            loadBar.sizeDelta = new Vector2(siteSize.x * EaseOut(Mathf.Clamp01(to / 1.1f), 3f), 3f);
            loadBar.GetComponent<Graphic>().color = new Color(Red.r, Red.g, Red.b, 1f - Mathf.Clamp01((to - 1.2f) / 0.3f));

            for (int i = 0; i < waveBars.Count; i++)
            {
                float d = (i % 2 == 1 ? 0.3f : 0f) + (i % 3 == 2 ? 0.6f : 0f);
                float k = 0.5f - 0.5f * Mathf.Cos(2f * Mathf.PI * ((now + d) / 1.6f));
                waveBars[i].localScale = new Vector3(1f, Mathf.Lerp(1f, 0.45f, k), 1f);
            }
            recDot.enabled = (now % 1.4f) < 0.7f;

            // 가끔 빨간 줄 지직 (입력 중에만)
            float g = submitAt < 0f && to > 2f ? (to - 2f) % 7f : 0f;
            if (g > 6.72f && g < 6.79f) { glitchGroup.alpha = 1f; glitch.anchoredPosition = new Vector2(-6f, 0f); }
            else if (g >= 6.79f && g < 6.86f) { glitchGroup.alpha = 0.6f; glitch.anchoredPosition = new Vector2(4f, 0f); }
            else glitchGroup.alpha = 0f;

            // 빈칸 Enter → 흔들림
            float te = now - errorAt;
            float shake = 0f;
            if (te >= 0f && te < 0.3f)
            {
                float p = te / 0.3f;
                shake = p < 0.25f ? Mathf.Lerp(0f, -8f, p / 0.25f) : p < 0.5f ? Mathf.Lerp(-8f, 7f, (p - 0.25f) / 0.25f)
                      : p < 0.75f ? Mathf.Lerp(7f, -4f, (p - 0.5f) / 0.25f) : Mathf.Lerp(-4f, 0f, (p - 0.75f) / 0.25f);
            }
            field.anchoredPosition = new Vector2(fieldPos.x + shake, fieldPos.y);

            if (submitAt < 0f) return;
            float ts = now - submitAt;

            // 확대
            float z = EaseOut(Mathf.Clamp01((ts - 0.5f) / 0.7f), 4f);
            dimGroup.alpha = Mathf.Clamp01((ts - 0.5f) / 0.5f);
            newsGroup.alpha = 1f - Mathf.Clamp01((ts - 0.5f) / 0.3f);
            card.anchoredPosition = Vector2.Lerp(cardStart, siteCenter, z);
            card.localScale = Vector3.one * Mathf.Lerp(1f, 2.25f, z);
            cardShadow.color = new Color(0f, 0f, 0f, 0.3f * z);

            // 익명 프로필 → 반투명 증명사진 → 스캔 끝나면 진하게
            silhouette.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((ts - 0.8f) / 0.4f));
            float pa = 0.3f * Mathf.Clamp01((ts - 0.9f) / 0.5f);
            if (ts > 2.8f) pa = Mathf.Lerp(0.3f, 1f, Mathf.Clamp01((ts - 2.8f) / 0.4f));
            photo.color = new Color(1f, 1f, 1f, pa);

            // 스캔
            float s = (ts - 1.25f) / 1.5f;
            scanLine.gameObject.SetActive(s >= 0f && s <= 1f);
            scanLine.anchoredPosition = new Vector2(0f, -PhotoH * Mathf.Clamp01(s));
            float u = (ts - 1.25f) / 1.7f;
            float sa = u < 0f || u > 1f ? 0f : u < 0.1f ? u / 0.1f : u < 0.8f ? 1f : (1f - u) / 0.2f;
            scanStripes.color = new Color(1f, 1f, 1f, sa);
            msgBar.sizeDelta = new Vector2(CardW, 14f * Mathf.Clamp01((ts - 1.25f) / 0.25f));
            msgText.text = ts < 2.85f ? "SCANNING" : "VERIFIED";

            // 이름 타자
            if (ts >= 1.25f)
            {
                int n = Mathf.Clamp(Mathf.FloorToInt((ts - 1.25f) / 0.11f) + 1, 0, playerName.Length);
                bool caret = ts < 2.85f && ((now % 1f) < 0.5f);
                idName.text = playerName.Substring(0, n) + (caret ? "<color=#E0122C>|</color>" : "");
            }
            if (ts >= 1.25f + Mathf.Max(playerName.Length * 0.11f, 0.5f)) idNo.text = number;
            if (ts >= 3.05f) idState.text = "등록 완료";

            // 도장
            float st = Mathf.Clamp01((ts - 3.15f) / 0.3f);
            stampGroup.alpha = 0.92f * Mathf.Clamp01(st * 1.5f);
            stamp.localScale = Vector3.one * Mathf.LerpUnclamped(2f, 1f, BackOut(st));

            // 하얗게 → 사라짐
            whiteGroup.alpha = Mathf.Clamp01((ts - 4.85f) / 0.6f);
            all.alpha = 1f - Mathf.Clamp01((ts - 5.65f) / 0.5f);
        }

        Vector2 siteSize => owner.siteResolution;

        // 화면을 꽉 채우는 배율 (남는 곳 없이 덮기)
        float FullScale()
        {
            var r = root.rect;
            if (r.width <= 0f || r.height <= 0f) return 1f;
            return Mathf.Max(r.width / siteSize.x, r.height / siteSize.y);
        }

        RectTransform Layer(string name, float delay, float dy)
        {
            var rt = Rect(web, name, 0, 0, siteSize.x, siteSize.y);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            layers.Add((rt, g, delay, dy));
            return rt;
        }
        Vector2 siteCenter => new Vector2(siteSize.x * 0.5f, -siteSize.y * 0.5f);
        Vector2 fieldPos;

        // ───────────────────────── 화면 만들기 ─────────────────────────
        void Build()
        {
            ko = owner.koreanFont ? owner.koreanFont : (owner.input ? owner.input.fontAsset : null);
            var latin = owner.latinFont;
#if UNITY_EDITOR
            if (!ko) ko = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/Fonts/경기천년제목_Bold SDF.asset");
            if (!latin) latin = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/IngameV2/Oxanium-Bold.ttf");
#endif
            if (!ko) ko = TMP_Settings.defaultFontAsset;
            en = LatinFont(latin, ko);

            canvasGo = new GameObject("OTONE Name Input", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = owner.sortingOrder;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            all = canvasGo.GetComponent<CanvasGroup>();
            root = (RectTransform)canvasGo.transform;

            // 뒤 이야기 화면 클릭 막기 (투명)
            var block = Img(root, "Backdrop", 0, 0, 0, 0, Color.black);
            backGroup = block.gameObject.AddComponent<CanvasGroup>();
            backGroup.alpha = 0f;
            block.raycastTarget = true;
            Stretch(block.rectTransform);

            web = Rect(root, "Site", 0, 0, siteSize.x, siteSize.y);
            web.anchorMin = web.anchorMax = new Vector2(0.5f, 0.5f);
            web.pivot = new Vector2(0.5f, 0.5f);
            web.anchoredPosition = owner.sitePosition;
            siteGroup = web.gameObject.AddComponent<CanvasGroup>();
            web.gameObject.AddComponent<RectMask2D>();
            var bg = Img(web, "Page", 0, 0, 0, 0, Page);
            Stretch(bg.rectTransform);

            float W = siteSize.x;
            // 요소 묶음: 켜질 때 차례로 살짝 슬라이드 (시작 시각, 이동 거리)
            P = Layer("Util", 0.30f, 6f); BuildUtil(W);
            P = Layer("Header", 0.36f, 6f); BuildHeader(W);
            P = Layer("Notice", 0.44f, 6f); BuildNotice(W);
            P = Layer("Crumb", 0.50f, 6f); BuildCrumb(W);
            float y0 = UtilH + HeadH + TickH + CrumbH;
            P = Layer("Side", 0.56f, 12f); BuildSide(y0);
            P = Layer("Form", 0.62f, 12f); BuildForm(y0, W);
            P = Layer("Right", 0.68f, 12f); BuildRight(y0, W);
            P = Layer("Footer", 0.68f, 6f); BuildFooter(y0 + MainH, W);

            // 지직 줄
            var gl = Raw(web, "Glitch", 0, 0, W, siteSize.y, Stripes(new Color(Red.r, Red.g, Red.b, 0.12f), 2, 7));
            gl.uvRect = new Rect(0, 0, 1, siteSize.y / 7f);
            glitch = gl.rectTransform;
            glitchGroup = gl.gameObject.AddComponent<CanvasGroup>();
            glitchGroup.alpha = 0f;

            // 확대 때 뒤를 어둡게
            var dim = Img(web, "Dim", 0, 0, W, siteSize.y, new Color(0.04f, 0.05f, 0.05f, 0.55f));
            dimGroup = dim.gameObject.AddComponent<CanvasGroup>();
            dimGroup.alpha = 0f;

            BuildCard(y0, W);

            // 로딩 막대
            var lb = Img(web, "Load", 0, 0, 0, 3, Red);
            loadBar = lb.rectTransform;

            var white = Img(web, "White", 0, 0, W, siteSize.y, Hex("d8faff"));
            whiteGroup = white.gameObject.AddComponent<CanvasGroup>();
            whiteGroup.alpha = 0f;

            siteGroup.alpha = 0f;
        }

        void BuildUtil(float W)
        {
            Img(P, "Util", 0, 0, W, UtilH, Black);
            float x = 28f;
            x = Inline(P, "<b>OTONE MUSIC REGISTRY</b>", x, 0, UtilH, 12, Hex("e6e9e9"), en) + 22f;
            x = Inline(P, "음원 등록 센터", x, 0, UtilH, 12, Gray, ko) + 22f;
            Inline(P, "회원 서비스", x, 0, UtilH, 12, Gray, ko);
            float r = W - 28f;
            r = InlineRight(P, "청취 기록 중", r, 0, UtilH, 12, Hex("ff4157"), ko);
            var dot = Txt(P, "●", r - 16f, 0, 14, UtilH, 10, Hex("ff4157"), ko, TextAlignmentOptions.Center);
            recDot = dot;
            r -= 16f + 18f;
            r = InlineRight(P, "단말 T-0731", r, 0, UtilH, 12, Gray, ko) - 18f;
            r = InlineRight(P, "제3구역", r, 0, UtilH, 12, Gray, ko) - 18f;
            InlineRight(P, "2077.11.03 (수) 21:47", r, 0, UtilH, 12, Gray, en);
        }

        void BuildHeader(float W)
        {
            float y = UtilH;
            Img(P, "Header", 0, y, W, HeadH, White);
            Img(P, "HeaderLine", 0, y + HeadH - 1, W, 1, Hex("dfe2e2"));
            float[] hs = { 6, 14, 20, 28, 20, 14, 6 };
            for (int i = 0; i < hs.Length; i++)
            {
                var b = Img(P, "Wave", 28 + i * 6, y + HeadH * 0.5f, 3, hs[i], Red).rectTransform;
                b.pivot = new Vector2(0f, 0.5f);
                b.anchoredPosition = new Vector2(28 + i * 6, -(y + HeadH * 0.5f));
                waveBars.Add(b);
            }
            Img(P, "Sep", 79, y + 18, 1, 26, Hex("c9cdcd"));
            var logo = Resources.Load<Texture2D>("UI/NameInput/otone_logo_black");
            float lw = logo ? 22f * logo.width / logo.height : 139f;
            if (logo) Raw(P, "Logo", 92, y + 20, lw, 22, logo);
            else Txt(P, "OTONE", 92, y, lw, HeadH, 24, Black, en, TextAlignmentOptions.MidlineLeft);

            float x = 92 + lw + 34;
            string[] nav = { "음원 검색", "음원 등록", "허가 심사", "저작권 관리", "신고 센터" };
            for (int i = 0; i < nav.Length; i++)
            {
                bool on = i == 1;
                float end = Inline(P, nav[i], x, y, HeadH, 15, on ? Black : Text2, ko);
                if (on) Img(P, "NavOn", x, y + HeadH - 3, end - x, 3, Red);
                x = end + 26f;
            }
            // 오른쪽: 로그인, 검색
            float r = W - 28f;
            var lg = Box(P, r - 64, y + 15, 64, 32, Hex("d5d9d9"));
            Txt(lg, "로그인", 0, 0, 64, 32, 13, Hex("7a8080"), ko, TextAlignmentOptions.Center);
            float sx = r - 64 - 12 - 190;
            var search = Box(P, sx, y + 15, 190, 32, Hex("d5d9d9"));
            Box(search, 10, 10, 12, 12, Light);
            Txt(search, "등록 음원 검색", 30, 0, 150, 32, 13, Light, ko, TextAlignmentOptions.MidlineLeft);
        }

        void BuildNotice(float W)
        {
            float y = UtilH + HeadH;
            Img(P, "Notice", 0, y, W, TickH, Red);
            Img(P, "NoticeTag", 0, y, 76, TickH, Black);
            Txt(P, "NOTICE", 0, y, 76, TickH, 12, White, en, TextAlignmentOptions.Center).characterSpacing = 12f;
            Txt(P, "귀하의 모든 정보는 OTONE 정보관리부가 안전하게 보호합니다.", 94, y, W - 120, TickH, 13, White, ko, TextAlignmentOptions.MidlineLeft);
        }

        void BuildCrumb(float W)
        {
            float y = UtilH + HeadH + TickH;
            Img(P, "Crumb", 0, y, W, CrumbH, Hex("fafbfb"));
            Img(P, "CrumbLine", 0, y + CrumbH - 1, W, 1, Line);
            Txt(P, "홈  >  음원 검색  >  <color=#0B0B0B>회원 등록</color>", 28, y, 600, CrumbH, 12.5f, Gray, ko, TextAlignmentOptions.MidlineLeft);
        }

        void BuildSide(float y)
        {
            Img(P, "Side", 0, y, SideW, MainH, White);
            Img(P, "SideLine", SideW - 1, y, 1, MainH, Line);
            Txt(P, "REGISTRATION", 20, y + 20, 160, 16, 12, Gray, en, TextAlignmentOptions.MidlineLeft).characterSpacing = 14f;
            string[] steps = { "회원 등록", "본인 확인", "검색 이용" };
            for (int i = 0; i < 3; i++)
            {
                float iy = y + 44 + i * 41;
                bool on = i == 0;
                if (on)
                {
                    Img(P, "StepOn", 0, iy, SideW - 1, 41, Hex("fbeff0"));
                    Img(P, "StepBar", 0, iy, 3, 41, Red);
                }
                Txt(P, "0" + (i + 1), 20, iy, 24, 41, 13, on ? Red : Light, en, TextAlignmentOptions.MidlineLeft);
                Txt(P, steps[i], 52, iy, 110, 41, 14, on ? Black : Light, ko, TextAlignmentOptions.MidlineLeft);
                if (!on)
                {
                    var lk = Box(P, SideW - 20 - 30, iy + 12, 30, 17, Hex("d5d9d9"));
                    Txt(lk, "잠김", 0, 0, 30, 17, 11, Light, ko, TextAlignmentOptions.Center);
                }
            }
            var box = Box(P, 20, y + 44 + 123 + 22, SideW - 40, 104, Line);
            Txt(box, "<color=#0B0B0B>등록 안내</color>\n회원 1인 1계정\n이름 변경 시 사유서 제출\n심사 기간 평균 41일\n문의 1588-0000",
                12, 10, SideW - 64, 90, 12.5f, Hex("6b7171"), ko, TextAlignmentOptions.TopLeft).lineSpacing = 12f;
        }

        void BuildForm(float y, float W)
        {
            float fx = SideW, fw = W - SideW - RightW;
            Img(P, "Form", fx, y, fw, MainH, White);
            float x = fx + 34, w = fw - 68;
            Txt(P, "회원 등록", x, y + 22, 300, 36, 26, Black, ko, TextAlignmentOptions.MidlineLeft);
            Txt(P, "STEP 01 / 03", x + w - 160, y + 26, 160, 30, 13, Red, en, TextAlignmentOptions.MidlineRight).characterSpacing = 10f;
            Img(P, "FormLine", x, y + 62, w, 2, Black);
            Txt(P, "음원 검색을 이용하려면 먼저 회원 이름을 등록해야 합니다. 나머지 항목은 자동으로 확인되었습니다.",
                x, y + 74, w, 24, 15, Text2, ko, TextAlignmentOptions.MidlineLeft);

            float ty = y + 112;
            float[] rowH = { 80, 50, 50, 50 };
            string[] th = { "이름<color=#E0122C> *</color>", "활동 구역", "단말 위치", "음원 감시" };
            float ry = ty;
            for (int i = 0; i < 4; i++)
            {
                Img(P, "Th", x, ry, 112, rowH[i], Hex("f6f7f7"));
                Txt(P, th[i], x + 14, ry, 98, rowH[i], 14, Hex("3b4141"), ko, TextAlignmentOptions.MidlineLeft);
                Img(P, "RowLine", x, ry + rowH[i] - 1, w, 1, Line);
                ry += rowH[i];
            }
            float tx = x + 112 + 14, tw = w - 112 - 28;

            // 이름 입력칸
            var f = Box(P, tx, ty + 10, tw, 42, Black, 1.5f, White);
            field = f;
            fieldPos = f.anchoredPosition;
            nameField = CreateInput(f, tw);
            count = Txt(f, "0/" + owner.maxLength, tw - 60, 0, 48, 42, 13, Hex("9aa0a0"), en, TextAlignmentOptions.MidlineRight);
            help = Txt(P, "", tx, ty + 56, tw, 20, 12.5f, Light, ko, TextAlignmentOptions.MidlineLeft);

            float r2 = ty + rowH[0];
            Lock(tx, r2, 50, "제3구역 · 홈 스트리트 (자동 확인)");
            Txt(P, "확인됨", tx, r2 + 50, 200, 50, 14, Black, ko, TextAlignmentOptions.MidlineLeft);
            Lock(tx, r2 + 100, 50, "작업 파일 열람 동의 · 필수 (해제할 수 없음)");

            // 버튼 줄
            float ay = ry + 22;
            Txt(P, "※ 미허가 음원의 제작·유통은 음악관리법 제12조에 따라 처벌됩니다.", x, ay, 420, 48, 12.5f, Light, ko, TextAlignmentOptions.MidlineLeft);
            float bw = 170;
            float bx = x + w - bw;
            submitBg = Img(P, "Submit", bx, ay, bw, 48, Hex("cfd4d4"));
            submitBg.raycastTarget = true;
            var btn = submitBg.gameObject.AddComponent<Button>();
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(Submit);
            submitText = Txt(submitBg.rectTransform, "등록하기", 22, 0, 90, 48, 16, White, ko, TextAlignmentOptions.MidlineLeft);
            var kb = Box(submitBg.rectTransform, bw - 22 - 46, 16, 46, 16, Hex("3a3f3f"));
            Txt(kb, "ENTER", 0, 0, 46, 16, 10, Hex("8a9090"), en, TextAlignmentOptions.Center);
            var cancel = Box(P, bx - 10 - 70, ay, 70, 48, Hex("d5d9d9"));
            Txt(cancel, "취소", 0, 0, 70, 48, 15, Hex("b9bebe"), ko, TextAlignmentOptions.Center);
        }

        void Lock(float x, float y, float h, string text)
        {
            Box(P, x, y + h * 0.5f - 5, 11, 9, Hex("9aa0a0"), 2f);
            Txt(P, text, x + 18, y, 400, h, 14, Hex("7a8080"), ko, TextAlignmentOptions.MidlineLeft);
        }

        void BuildRight(float y, float W)
        {
            float rx = W - RightW;
            Img(P, "Right", rx, y, RightW, MainH, Page);
            Img(P, "RightLine", rx, y, 1, MainH, Line);
            var news = Rect(P, "News", rx + 22, y + 20 + CardH + 16, RightW - 44, 200);
            newsGroup = news.gameObject.AddComponent<CanvasGroup>();
            float nw = RightW - 44;
            Txt(news, "최근 심사 결과", 0, 0, 150, 18, 13, Black, ko, TextAlignmentOptions.MidlineLeft);
            Txt(news, "더보기 >", nw - 80, 0, 80, 18, 12, Hex("9aa0a0"), ko, TextAlignmentOptions.MidlineRight);
            Box(news, 0, 26, nw, 150, Hex("dcdfdf"), 1f, White);
            string[,] items = {
                { "11.02", "[반려]", "「새벽 골목」 감정 과다 · 재심사 불가" },
                { "10.30", "[삭제]", "출처 불명 선율 포함 음원 57곡" },
                { "10.27", "[승인]", "「모두의 아침 체조」 외 12곡" } };
            for (int i = 0; i < 3; i++)
            {
                float iy = 26 + i * 50;
                if (i > 0) Img(news, "NewsLine", 1, iy, nw - 2, 1, Hex("eceeee"));
                Txt(news, items[i, 0], 10, iy + 8, 36, 16, 11, Hex("9aa0a0"), en, TextAlignmentOptions.TopLeft);
                Txt(news, "<color=#E0122C>" + items[i, 1] + "</color> " + items[i, 2], 50, iy + 7, nw - 60, 40, 12.5f, Hex("3b4141"), ko, TextAlignmentOptions.TopLeft);
            }
        }

        void BuildCard(float y, float W)
        {
            float rx = W - RightW;
            // 가운데 피벗으로 놓고 확대 때 그대로 옮긴다
            card = Rect(web, "CitizenID", 0, 0, CardW, CardH);
            card.pivot = new Vector2(0.5f, 0.5f);
            cardStart = new Vector2(rx + 22 + CardW * 0.5f, -(y + 20 + CardH * 0.5f));
            card.anchoredPosition = cardStart;
            cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            cardGroup.alpha = 0f;

            var sh = Img(card, "Shadow", -10, 4, CardW + 20, CardH + 26, new Color(0, 0, 0, 0));
            cardShadow = sh;
            Box(card, 0, 0, CardW, CardH, Hex("dcdfdf"), 1f, White);
            Img(card, "Top", 0, 0, CardW, 25, Black);
            Txt(card, "CITIZEN ID", 12, 0, 120, 25, 11, Hex("e6e9e9"), en, TextAlignmentOptions.MidlineLeft).characterSpacing = 14f;
            var logoW = Resources.Load<Texture2D>("UI/NameInput/otone_logo_white");
            if (logoW) Raw(card, "Logo", CardW - 12 - 10f * logoW.width / logoW.height, 7.5f, 10f * logoW.width / logoW.height, 10, logoW);

            // 사진 칸
            var ph = Box(card, 12, 37, PhotoW, PhotoH, Hex("e1e4e4"), 1f, Hex("f6f7f7"));
            ph.gameObject.AddComponent<RectMask2D>();
            silhouette = Raw(ph, "Anonymous", 0, 0, PhotoW, PhotoH, Silhouette());
            var tex = Resources.Load<Texture2D>("UI/NameInput/portrait");
            photo = Raw(ph, "Photo", 0, 0, PhotoW, PhotoH, tex);
            if (tex)
            {
                // 위쪽 기준으로 꽉 채우기
                float frac = Mathf.Min(1f, (tex.width / (float)tex.height) / (PhotoW / PhotoH));
                photo.uvRect = new Rect(0f, 1f - frac, 1f, frac);
            }
            photo.color = new Color(1, 1, 1, 0);
            scanStripes = Raw(ph, "ScanStripes", 0, 0, PhotoW, PhotoH, Stripes(new Color(Red.r, Red.g, Red.b, 0.18f), 1, 3));
            scanStripes.uvRect = new Rect(0, 0, 1, PhotoH / 3f);
            scanStripes.color = new Color(1, 1, 1, 0);
            var sl = Img(ph, "ScanLine", -2, 0, PhotoW + 4, 3, Red);
            scanLine = sl.rectTransform;
            scanLine.gameObject.SetActive(false);

            // 정보
            float dx = 12 + PhotoW + 12;
            string[] dt = { "이름", "번호", "구역", "등급", "상태" };
            float[] dy = { 37, 60, 78, 96, 114 };
            for (int i = 0; i < 5; i++)
                Txt(card, dt[i], dx, dy[i], 52, 18, 12, Hex("9aa0a0"), ko, TextAlignmentOptions.MidlineLeft);
            idName = Txt(card, "-", dx + 46, dy[0] - 2, 100, 22, 16, Black, ko, TextAlignmentOptions.MidlineLeft);
            idNo = Txt(card, "-", dx + 46, dy[1], 100, 18, 12, Black, en, TextAlignmentOptions.MidlineLeft);
            Txt(card, "제3구역", dx + 46, dy[2], 100, 18, 12, Black, ko, TextAlignmentOptions.MidlineLeft);
            Txt(card, "미승인", dx + 46, dy[3], 100, 18, 12, Black, ko, TextAlignmentOptions.MidlineLeft);
            idState = Txt(card, "미등록", dx + 46, dy[4], 100, 18, 12, Red, ko, TextAlignmentOptions.MidlineLeft);

            // 바코드
            var bc = Raw(card, "Barcode", 12, 147, CardW - 24, 22, Barcode());
            bc.texture.filterMode = FilterMode.Point;

            // 도장
            var stampBox = Box(card, CardW - 8 - 112, CardH - 20 - 28, 112, 28, Red, 3f, new Color(1, 1, 1, 0.6f));
            stamp = stampBox;
            stamp.pivot = new Vector2(0.5f, 0.5f);
            stamp.anchoredPosition += new Vector2(56f, -14f);
            stamp.localRotation = Quaternion.Euler(0, 0, 12f);
            Txt(stamp, "REGISTERED", 0, 0, 112, 28, 16, Red, en, TextAlignmentOptions.Center).characterSpacing = 12f;
            stampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
            stampGroup.alpha = 0f;

            // 아래 빨간 띠 (SCANNING / VERIFIED)
            var mb = Img(card, "Msg", 0, CardH, CardW, 0, Red).rectTransform;
            mb.pivot = new Vector2(0f, 0f);
            mb.anchoredPosition = new Vector2(0f, -CardH);
            msgBar = mb;
            mb.gameObject.AddComponent<RectMask2D>();
            msgText = Txt(mb, "SCANNING", 0, 0, CardW, 14, 10, White, en, TextAlignmentOptions.Center);
            var mt = msgText.rectTransform;
            mt.anchorMin = mt.anchorMax = new Vector2(0.5f, 0f);
            mt.pivot = new Vector2(0.5f, 0f);
            mt.anchoredPosition = Vector2.zero;
            msgText.characterSpacing = 20f;
        }

        void BuildFooter(float y, float W)
        {
            Img(P, "Footer", 0, y, W, FootH, Hex("1a1c1c"));
            float x = 28;
            var logoW = Resources.Load<Texture2D>("UI/NameInput/otone_logo_white");
            if (logoW)
            {
                float lw = 11f * logoW.width / logoW.height;
                var l = Raw(P, "FootLogo", x, y + (FootH - 11) * 0.5f, lw, 11, logoW);
                l.color = new Color(0.6f, 0.6f, 0.6f, 1f);
                x += lw + 22;
            }
            var c = Hex("7d8484");
            foreach (var s in new[] { "OTONE Corp.", "개인정보처리방침", "음원 감시 정책", "음악관리법" })
                x = Inline(P, s, x, y, FootH, 11.5f, c, ko) + 22;
            InlineRight(P, "Copyright 2077 OTONE. 모든 음원은 허가 후 공개됩니다.", W - 28, y, FootH, 11.5f, c, ko);
        }

        TMP_InputField CreateInput(RectTransform parent, float w)
        {
            var go = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            go.name = "NameField";
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(12f, 0f);
            rt.sizeDelta = new Vector2(w - 84f, 42f);
            var bgImg = go.GetComponent<Image>();
            if (bgImg) bgImg.color = new Color(0, 0, 0, 0);
            var f = go.GetComponent<TMP_InputField>();
            f.characterLimit = owner.maxLength;
            f.lineType = TMP_InputField.LineType.SingleLine;
            f.customCaretColor = true;
            f.caretColor = Red;
            f.caretWidth = 2;
            f.selectionColor = new Color(Red.r, Red.g, Red.b, 0.25f);
            f.transition = Selectable.Transition.None;
            if (f.textViewport) { f.textViewport.offsetMin = Vector2.zero; f.textViewport.offsetMax = Vector2.zero; }
            f.fontAsset = ko;
            f.pointSize = 22;
            if (f.textComponent)
            {
                f.textComponent.color = Black;
                f.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (f.placeholder is TMP_Text ph)
            {
                ph.text = "이름을 입력하세요";
                ph.font = ko;
                ph.fontSize = 16;
                ph.color = Hex("c3c8c8");
                ph.fontStyle = FontStyles.Normal;
                ph.alignment = TextAlignmentOptions.MidlineLeft;
            }
            f.onValueChanged.AddListener(OnChanged);
            f.onSubmit.AddListener(_ => Submit());
            return f;
        }

        // ───────────────────────── 작은 도우미 ─────────────────────────
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        static float EaseOut(float t, float p) => 1f - Mathf.Pow(1f - t, p);
        static float BackOut(float t) { const float s = 2.2f; t -= 1f; return t * t * ((s + 1f) * t + s) + 1f; }

        static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        static Image Img(Transform parent, string name, float x, float y, float w, float h, Color c)
        {
            var rt = Rect(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c;
            img.raycastTarget = false;
            return img;
        }

        static RawImage Raw(Transform parent, string name, float x, float y, float w, float h, Texture tex)
        {
            var rt = Rect(parent, name, x, y, w, h);
            var img = rt.gameObject.AddComponent<RawImage>();
            img.texture = tex;
            img.raycastTarget = false;
            return img;
        }

        // 테두리 상자 (안쪽 채움 선택)
        static RectTransform Box(Transform parent, float x, float y, float w, float h, Color border, float t = 1f, Color? fill = null)
        {
            var rt = Rect(parent, "Box", x, y, w, h);
            if (fill.HasValue) { var f = Img(rt, "Fill", 0, 0, w, h, fill.Value); Stretch(f.rectTransform); }
            Img(rt, "T", 0, 0, w, t, border);
            Img(rt, "B", 0, h - t, w, t, border);
            Img(rt, "L", 0, 0, t, h, border);
            Img(rt, "R", w - t, 0, t, h, border);
            return rt;
        }

        static TMP_Text Txt(Transform parent, string text, float x, float y, float w, float h, float size, Color c, TMP_FontAsset font, TextAlignmentOptions align)
        {
            var rt = Rect(parent, "Text", x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (font) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.textWrappingMode = align == TextAlignmentOptions.TopLeft ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }

        // 왼쪽부터 이어 쓰기: 끝 x를 돌려준다
        static float Inline(Transform parent, string text, float x, float y, float h, float size, Color c, TMP_FontAsset font)
        {
            var t = Txt(parent, text, x, y, 10, h, size, c, font, TextAlignmentOptions.MidlineLeft);
            float w = t.GetPreferredValues(text).x;
            t.rectTransform.sizeDelta = new Vector2(w + 2f, h);
            return x + w;
        }

        // 오른쪽 끝(r)에 붙여 쓰기: 시작 x를 돌려준다
        static float InlineRight(Transform parent, string text, float r, float y, float h, float size, Color c, TMP_FontAsset font)
        {
            var t = Txt(parent, text, r, y, 10, h, size, c, font, TextAlignmentOptions.MidlineRight);
            float w = t.GetPreferredValues(text).x;
            t.rectTransform.anchoredPosition = new Vector2(r - w - 2f, -y);
            t.rectTransform.sizeDelta = new Vector2(w + 2f, h);
            return r - w;
        }

        static Texture2D Stripes(Color c, int on, int period)
        {
            var tex = new Texture2D(1, period, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            for (int i = 0; i < period; i++) tex.SetPixel(0, period - 1 - i, i < on ? c : new Color(0, 0, 0, 0));
            tex.Apply();
            return tex;
        }

        // 익명 프로필 (회색 머리 + 어깨)
        static Texture2D Silhouette()
        {
            const int w = 78 * 2, h = 98 * 2;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var g = Hex("d3d7d7");
            var stripeA = Hex("eef0f0"); var stripeB = Hex("f6f7f7");
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = h - y - 0.5f; // 위에서부터
                    Color c = (Mathf.FloorToInt(fy / 2f) % 5) < 2 ? stripeA : stripeB;
                    float hx = fx - w * 0.5f, hy = fy - 70f;
                    if (hx * hx + hy * hy < 30f * 30f) c = g;
                    float bx = (fx - w * 0.5f) / 56f, by = (fy - (112f + 56f)) / 56f;
                    if (fy > 112f && bx * bx + by * by < 1f) c = g;
                    px[y * w + x] = c;
                }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static Texture2D Barcode()
        {
            const int w = 222;
            var tex = new Texture2D(w, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point };
            int[] pattern = { 2, 2, 1, 3, 3, 1, 2, 2, 1, 1, 3, 2, 1, 2 };
            int x = 0, i = 0;
            bool bar = true;
            while (x < w)
            {
                int n = pattern[i++ % pattern.Length];
                for (int k = 0; k < n && x < w; k++, x++) tex.SetPixel(x, 0, bar ? Black : new Color(0, 0, 0, 0));
                bar = !bar;
            }
            tex.Apply();
            return tex;
        }

        static readonly Dictionary<Font, TMP_FontAsset> latinCache = new Dictionary<Font, TMP_FontAsset>();

        static TMP_FontAsset LatinFont(Font font, TMP_FontAsset fallback)
        {
            if (!font) return fallback;
            if (!latinCache.TryGetValue(font, out var asset) || !asset)
            {
                asset = TMP_FontAsset.CreateFontAsset(font);
                if (asset && fallback) asset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
                latinCache[font] = asset;
            }
            return asset ? asset : fallback;
        }
    }
}
