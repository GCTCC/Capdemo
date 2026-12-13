using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 스토리 컷 일러스트의 모니터 안에 그려지는 '집 컴퓨터 화면' (시안: 집 컴퓨터 화면 연출 v2, 밝은 회백색).
// StoryManager가 대사 줄의 "화면" 칸(PcScreen)과 "ReadMe 줄" 칸을 보고 부른다. 씬에 붙여 두지 않아도
// 처음 쓰일 때 StoryManager 오브젝트에 자동으로 붙는다. 파일 이름·창 제목·모니터 자리를 바꾸려면
// StoryManager 오브젝트에 이 컴포넌트를 직접 붙이고 아래 칸을 고친다.
// 화면은 일러스트 바로 위, 대화창보다 아래에 그려지고, 지금 보이는 일러스트 그림의 모니터 칸(Monitor Rect)에 맞춰진다.
public class ComputerScreen : MonoBehaviour
{
    [Header("모니터 자리 (일러스트 그림 기준 비율)")]
    [Tooltip("일러스트 그림 안에서 모니터 화면이 차지하는 칸. 그림 왼쪽 위가 0,0, 오른쪽 아래가 1,1.\n" +
             "X=왼쪽 끝, Y=위쪽 끝, W=너비, H=높이. 기본값은 Chapter0 컴퓨터 일러스트(Anima_00442_, download)에 맞춤.\n" +
             "일러스트의 맞춤 방식·확대·이동을 따라가므로 컷 연출을 바꿔도 모니터에 붙어 있다")]
    [SerializeField] private Rect monitorRect = new Rect(0.2f, 0.1178f, 0.5996f, 0.6204f);

    [Header("글꼴")]
    [Tooltip("한글 글꼴 (경기천년제목 SDF). 비우면 대화창 글꼴")]
    [SerializeField] private TMP_FontAsset koreanFont;
    [Tooltip("영문·숫자 글꼴 (Oxanium-Bold.ttf). 비우면 한글 글꼴")]
    [SerializeField] private Font latinFont;

    [Header("화면 글자")]
    [SerializeField] private string driveLabel = "USB · TAPE_B";
    [SerializeField] private string songFileName = "노래 파일";
    [SerializeField] private string readMeFileName = "ReadMe";
    [Tooltip("노래 재생 창 제목")]
    [SerializeField] private string trackTitle = "track_01.wav";
    [Tooltip("노래 재생 창 오른쪽 끝 길이 표시")]
    [SerializeField] private string trackLength = "3:12";
    [Tooltip("메모장 창 제목")]
    [SerializeField] private string readMeTitle = "ReadMe.txt";
    [SerializeField] private string pcName = "HOME-PC";
    [SerializeField] private string usbText = "USB 연결됨";
    [SerializeField] private string clockText = "02:14";
    [Tooltip("ReadMe 클릭을 기다릴 때 화면 오른쪽 아래에 깜빡이는 안내")]
    [SerializeField] private string clickHint = "ReadMe를 클릭";

    [Header("ReadMe 메모장")]
    [SerializeField, Min(10f)] private float readMeFontSize = 26f;
    [Tooltip("한 글자가 나오는 시간(초)")]
    [SerializeField, Min(0.005f)] private float readMeCharTime = 0.045f;

    // ── 색 (시안 v2) ──
    static readonly Color Ink = Hex("1d2328");
    static readonly Color Mute = Hex("6c757b");
    static readonly Color Rule = Hex("c4cacd");
    static readonly Color Red = Hex("C93A46");
    static readonly Color Panel = Hex("eef0f0");
    static readonly Color IconLine = Hex("3a4247");
    static readonly Color WinBg = Hex("f2f3f3");
    static readonly Color WinBorder = Hex("9aa2a6");
    static readonly Color TitleText = Hex("e9ecec");

    const int Bars = 48;
    const float DesignW = 1302f, DesignH = 757f;

    IllustrationView illustration;
    Transform host;
    RectTransform root, screen;
    CanvasGroup screenGroup, filesGroup, hintGroup;
    Fader drive, file1, file2, player, note, usb, cursor;
    Image flash, hlGlow, playerGlow;
    Image[] icon1Border, icon2Border, playerBorder;
    TMP_Text file2Name, timeText, noteText, hintText;
    Image file2NameBg, progress;
    RawImage[] bars;
    Texture2D loudTex;
    RectTransform file2Icon;
    TMP_FontAsset ko, en;

    // 상태
    bool on, files, highlight, waiting, playing, loud, noteOpen;
    float onAlpha, flashT = 9f, playT, clock, loudMix;
    readonly List<string> lines = new List<string>();
    string typingLine = "";
    float typed;

    public bool IsTyping { get; private set; }
    public int VisibleCharacters => IsTyping ? Mathf.Min((int)typed, typingLine.Length) : typingLine.Length;
    public int FindText(string text) => string.IsNullOrEmpty(text) ? -1 : typingLine.IndexOf(text, StringComparison.Ordinal);

    // StoryManager가 일러스트를 알려 준다 (화면을 일러스트 바로 위에 두려고)
    public void Bind(IllustrationView view)
    {
        if (illustration == view && root) return;
        illustration = view;
        if (root) Destroy(root.gameObject);
        Build();
        ResetNow();
    }

    // 장면 시작·끝: 모두 끈다
    public void ResetNow()
    {
        on = files = highlight = waiting = playing = loud = noteOpen = false;
        onAlpha = 0f; flashT = 9f; playT = 0f; loudMix = 0f;
        lines.Clear(); typingLine = ""; IsTyping = false;
        if (!root) return;
        foreach (var f in AllFaders()) f?.Snap(false);
        RefreshNote();
        LateUpdate();
    }

    // 대사 줄의 "화면" 칸. instant면 연출 없이 바로 (중간 컷부터 재생할 때)
    public void Apply(PcScreen state, bool instant = false)
    {
        switch (state)
        {
            case PcScreen.Keep: return;
            case PcScreen.Off:
                on = files = highlight = waiting = playing = loud = noteOpen = false;
                lines.Clear(); typingLine = ""; IsTyping = false;
                RefreshNote();
                break;
            case PcScreen.On: TurnOn(instant); break;
            case PcScreen.ShowFiles: TurnOn(instant); files = true; break;
            case PcScreen.PlaySong:
                TurnOn(instant); files = true;
                if (!playing) playT = 0f;
                playing = true;
                break;
            case PcScreen.SongLoud:
                TurnOn(instant); files = true;
                if (!playing) playT = 0f;
                playing = loud = true;
                break;
            case PcScreen.HighlightReadMe:
            case PcScreen.WaitReadMeClick:
                TurnOn(instant); files = true; highlight = true;
                break;
            case PcScreen.OpenReadMe:
                TurnOn(instant); files = true;
                OpenNote();
                break;
        }
        Push(instant);
    }

    // ReadMe 줄: 메모장에 한 줄을 더해 타자로 쓴다
    public void AddReadMeLine(string text, bool instant = false)
    {
        if (!noteOpen) { TurnOn(instant); files = true; OpenNote(); Push(instant); }
        if (IsTyping) Complete();
        if (!string.IsNullOrEmpty(typingLine)) lines.Add(typingLine);
        typingLine = text ?? "";
        typed = 0f;
        IsTyping = !instant && typingLine.Length > 0;
        if (instant) { lines.Add(typingLine); typingLine = ""; }
        RefreshNote();
    }

    public void Complete()
    {
        typed = typingLine.Length;
        IsTyping = false;
        RefreshNote();
    }

    // ReadMe 아이콘을 누르거나 Enter·Space를 누를 때까지 기다린다 (AUTO여도 넘어가지 않는다)
    public IEnumerator WaitReadMeClick()
    {
        TurnOn(false); files = true; highlight = true; waiting = true;
        Push(false);
        yield return null;
        while (true)
        {
            if (!StoryControls.BlocksAdvance)
            {
                var kb = Keyboard.current;
                if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
                    break;
                var mouse = Mouse.current;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && OverReadMe(mouse.position.ReadValue()))
                    break;
            }
            yield return null;
        }
        waiting = false;
        Push(false);
    }

    void TurnOn(bool instant)
    {
        if (!on && !instant) flashT = 0f;
        on = true;
        if (instant) onAlpha = 1f;
    }

    void OpenNote()
    {
        noteOpen = true;
        playing = loud = false;
        highlight = false;
    }

    // 상태 → 각 요소의 목표
    void Push(bool instant)
    {
        if (!root) return;
        drive.Set(files, instant);
        file1.Set(files, instant);
        file2.Set(files, instant, 0.25f);
        player.Set(playing, instant);
        note.Set(noteOpen, instant);
        usb.Set(on, instant);
        cursor.Set(waiting, instant);
    }

    IEnumerable<Fader> AllFaders() => new[] { drive, file1, file2, player, note, usb, cursor };

    bool OverReadMe(Vector2 screenPos)
    {
        if (!file2Icon) return false;
        var canvas = file2Icon.GetComponentInParent<Canvas>();
        var cam = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        // 아이콘과 이름 둘레를 넉넉히
        var corners = new Vector3[4];
        file2Icon.GetWorldCorners(corners);
        Vector2 a = RectTransformUtility.WorldToScreenPoint(cam, corners[0]);
        Vector2 b = RectTransformUtility.WorldToScreenPoint(cam, corners[2]);
        float pad = (b.x - a.x) * 0.35f;
        return screenPos.x >= a.x - pad && screenPos.x <= b.x + pad && screenPos.y >= a.y - pad * 1.6f && screenPos.y <= b.y + pad * 0.5f;
    }

    // ───────────────────────── 매 프레임 ─────────────────────────
    void LateUpdate()
    {
        if (!root) return;
        float dt = GamePause.Delta;
        clock += dt;

        KeepPlacement();

        onAlpha = Mathf.MoveTowards(onAlpha, on ? 1f : 0f, dt / 0.5f);
        screenGroup.alpha = onAlpha;
        screenGroup.gameObject.SetActive(onAlpha > 0.001f);

        flashT += dt;
        float fa = 0f;
        if (flashT < 0.45f)
        {
            float k = flashT / 0.45f; // 지직 켜짐 (시안 flk 키프레임)
            fa = k < .2f ? Mathf.Lerp(.9f, 0f, k / .2f)
               : k < .35f ? Mathf.Lerp(0f, .5f, (k - .2f) / .15f)
               : k < .55f ? Mathf.Lerp(.5f, 0f, (k - .35f) / .2f)
               : k < .7f ? Mathf.Lerp(0f, .25f, (k - .55f) / .15f)
               : Mathf.Lerp(.25f, 0f, (k - .7f) / .3f);
        }
        flash.color = new Color(1f, 1f, 1f, fa);

        foreach (var f in AllFaders()) f.Tick(dt);

        // 노래 파일: 재생 중이면 빨간 테두리
        SetBorder(icon1Border, playing ? Red : IconLine);

        // ReadMe 강조 (맥박)
        float pulse = 0.5f - 0.5f * Mathf.Cos(clock * Mathf.PI * 2f);
        bool hl = highlight && !noteOpen;
        SetBorder(icon2Border, hl ? Red : IconLine);
        hlGlow.enabled = hl;
        if (hl)
        {
            float grow = Mathf.Lerp(4f, 10f, pulse);
            hlGlow.rectTransform.sizeDelta = new Vector2(110f + grow * 2f, 130f + grow * 2f);
            hlGlow.color = new Color(Red.r, Red.g, Red.b, Mathf.Lerp(.2f, .09f, pulse));
        }
        file2NameBg.enabled = hl;
        file2Name.color = hl ? Color.white : Ink;

        // 플레이어: 파형·진행
        loudMix = Mathf.MoveTowards(loudMix, loud ? 1f : 0f, dt / 0.6f);
        if (playing) playT += dt;
        float amp = Mathf.Lerp(0.55f, 1f, loudMix);
        for (int i = 0; i < Bars; i++)
        {
            float n = Mathf.PerlinNoise(i * 0.37f, clock * (2.2f + loudMix * 1.6f));
            float wobble = 0.5f + 0.5f * Mathf.Sin(clock * 7f + i * 0.9f);
            float h = playing ? Mathf.Clamp01((0.18f + 0.82f * n * (0.75f + 0.25f * wobble)) * amp) : 0.1f;
            var rt = bars[i].rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, 150f * h);
            bars[i].texture = loudMix > 0.5f ? loudTex : null;
            bars[i].color = loudMix > 0.5f ? Color.white : Ink;
        }
        SetBorder(playerBorder, Color.Lerp(WinBorder, Red, loudMix));
        playerGlow.color = new Color(Red.r, Red.g, Red.b, 0.2f * loudMix);
        int sec = Mathf.FloorToInt(playT);
        timeText.text = (sec / 60) + ":" + (sec % 60).ToString("00");
        progress.rectTransform.sizeDelta = new Vector2(Mathf.Min(1f, playT / 192f) * ProgW, 4f);

        // 메모장 타자
        if (IsTyping)
        {
            typed += dt / readMeCharTime;
            if (typed >= typingLine.Length) { typed = typingLine.Length; IsTyping = false; }
            RefreshNote();
        }

        // 클릭 안내 (깜빡)
        hintGroup.alpha = waiting && (clock % 1f) < 0.5f ? 1f : 0f;
    }

    // 일러스트 바로 위에 두고, 지금 보이는 일러스트 그림의 모니터 칸에 화면을 맞춘다
    readonly Vector3[] corners = new Vector3[4];

    void KeepPlacement()
    {
        if (!host || !illustration) return;

        // 지금 보이는 일러스트 Image (맨 위에 그려지는 것)
        Image shown = null;
        int top = -1;
        if (host == illustration.transform)
        {
            for (int i = 0; i < host.childCount; i++)
            {
                var child = host.GetChild(i);
                if (child == root) continue;
                var img = child.GetComponent<Image>();
                if (!img) continue;
                top = i;
                if (img.enabled && img.sprite && img.color.a > 0.01f) shown = img;
            }
        }
        else
        {
            top = illustration.transform.GetSiblingIndex();
            foreach (var img in illustration.GetComponentsInChildren<Image>())
                if (img.enabled && img.sprite && img.color.a > 0.01f) shown = img;
        }

        if (top >= 0)
        {
            int mine = root.GetSiblingIndex();
            int want = mine < top ? top : top + 1; // 내가 앞에 있으면 빠지면서 한 칸 당겨진다
            if (mine != want) root.SetSiblingIndex(want);
        }

        if (!shown) return;

        // 그림이 실제로 그려진 칸 (Fit이면 비율 맞춰 안쪽에)
        var rt = shown.rectTransform;
        var r = rt.rect;
        if (shown.preserveAspect && r.height > 0f)
        {
            float spriteAspect = shown.sprite.rect.width / shown.sprite.rect.height;
            float boxAspect = r.width / r.height;
            if (spriteAspect > boxAspect) { float h = r.width / spriteAspect; r = new Rect(r.x, r.center.y - h * 0.5f, r.width, h); }
            else { float w = r.height * spriteAspect; r = new Rect(r.center.x - w * 0.5f, r.y, w, r.height); }
        }
        // 모니터 칸 (그림 왼쪽 위 기준 비율 → 로컬 좌표, y는 위가 +)
        var m = monitorRect;
        Vector2 tl = new Vector2(r.xMin + r.width * m.x, r.yMax - r.height * m.y);
        Vector2 br = new Vector2(r.xMin + r.width * (m.x + m.width), r.yMax - r.height * (m.y + m.height));
        Vector3 a = root.InverseTransformPoint(rt.TransformPoint(tl));
        Vector3 b = root.InverseTransformPoint(rt.TransformPoint(br));
        screen.localPosition = new Vector3((a.x + b.x) * 0.5f, (a.y + b.y) * 0.5f, 0f);
        float sx = Mathf.Abs(b.x - a.x) / DesignW, sy = Mathf.Abs(a.y - b.y) / DesignH;
        if (sx > 0f && sy > 0f) screen.localScale = new Vector3(sx, sy, 1f);
    }

    // ───────────────────────── 만들기 ─────────────────────────
    void Build()
    {
        // 일러스트 Image들이 있는 곳 (IllustrationView의 자식이 Image면 그 안, 아니면 IllustrationView 옆)
        host = illustration ? illustration.transform : transform;
        bool imagesInside = false;
        if (illustration)
            for (int i = 0; i < illustration.transform.childCount; i++)
                if (illustration.transform.GetChild(i).GetComponent<Image>()) { imagesInside = true; break; }
        if (illustration && !imagesInside && illustration.transform.parent) host = illustration.transform.parent;

        ko = koreanFont;
        var latin = latinFont;
#if UNITY_EDITOR
        if (!ko) ko = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/Fonts/경기천년제목_Bold SDF.asset");
        if (!latin) latin = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/IngameV2/Oxanium-Bold.ttf");
#endif
        if (!ko)
        {
            var anyText = GetComponentInChildren<TMP_Text>(true);
            ko = anyText ? anyText.font : TMP_Settings.defaultFontAsset;
        }
        en = LatinFont(latin, ko);

        var go = new GameObject("Computer Screen", typeof(RectTransform));
        root = (RectTransform)go.transform;
        root.SetParent(host, false);
        Stretch(root);

        // 모니터 화면 (1302x757 크기로 그리고, 매 프레임 일러스트의 모니터 칸에 맞춰 늘린다)
        screen = Rect(root, "Screen", 0, 0, DesignW, DesignH);
        screen.anchorMin = screen.anchorMax = screen.pivot = new Vector2(0.5f, 0.5f);
        screen.anchoredPosition = Vector2.zero;
        screenGroup = screen.gameObject.AddComponent<CanvasGroup>();
        screenGroup.blocksRaycasts = false;
        screen.gameObject.AddComponent<RectMask2D>();
        const float W = DesignW, H = DesignH;

        var paper = Raw(screen, "Desk", 0, 0, W, H, Gradient(Hex("e6e8e9"), Hex("d6dadc")));
        Stretch(paper.rectTransform);
        var glow = Raw(screen, "Glow", 0, 0, W, H, RadialGlow());
        Stretch(glow.rectTransform);
        var scan = Raw(screen, "Scan", 0, 0, W, H, Stripes(new Color(0, 0, 0, .018f * 2.5f), 2, 4));
        Stretch(scan.rectTransform);
        scan.uvRect = new Rect(0, 0, 1, H / 4f);
        scan.color = new Color(1, 1, 1, .4f);

        // 드라이브 이름
        var driveRt = Rect(screen, "Drive", 60, 46, 300, 30);
        Txt(driveRt, driveLabel, 0, 0, 300, 20, 15, Mute, en, TextAlignmentOptions.MidlineLeft).characterSpacing = 14f;
        Img(driveRt, "Rule", 0, 26, 240, 1, Rule);
        drive = new Fader(driveRt, 0f, 1f, 0.3f);

        // 파일 아이콘
        var f1 = FileIcon("Song", 60, songFileName, false, out icon1Border, out _, out _);
        file1 = new Fader(f1, 0f, 0.9f, 0.25f);
        var f2 = FileIcon("ReadMe", 260, readMeFileName, true, out icon2Border, out file2Name, out file2NameBg);
        file2 = new Fader(f2, 0f, 0.9f, 0.25f);

        // 노래 재생 창
        var pl = Window("Player", 520, 120, 700, 300, "▶ " + trackTitle, out playerBorder, out playerGlow);
        float bx = 26f, bw = 648f, gap = 4f, barW = (bw - gap * (Bars - 1)) / Bars;
        bars = new RawImage[Bars];
        for (int i = 0; i < Bars; i++)
        {
            var b = Raw(pl, "Bar", 0, 0, barW, 15f, null);
            var rt = b.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(bx + i * (barW + gap) + barW * 0.5f, -(38f + 22f + 75f));
            b.color = Ink;
            bars[i] = b;
        }
        loudTex = Gradient(Red, Ink);
        float rowY = 38f + 22f + 150f + 18f;
        Raw(pl, "Play", 26, rowY + 2, 16, 20, Triangle()).color = Red;
        timeText = Txt(pl, "0:00", 54, rowY, 50, 24, 15, Mute, en, TextAlignmentOptions.MidlineLeft);
        Img(pl, "Track", ProgX, rowY + 10, ProgW, 4, Hex("cdd2d4"));
        progress = Img(pl, "Progress", ProgX, rowY + 10, 0, 4, Red);
        Txt(pl, trackLength, 674 - 60, rowY, 60, 24, 15, Mute, en, TextAlignmentOptions.MidlineRight);
        player = new Fader(pl, 14f, 0.98f, 0.3f);

        // 메모장 창
        var nt = Window("ReadMe", 420, 70, 780, 560, readMeTitle, out _, out _);
        noteText = Txt(nt, "", 34, 38 + 26, 780 - 68, 560 - 38 - 52, readMeFontSize, Ink, ko, TextAlignmentOptions.TopLeft);
        noteText.lineSpacing = 30f;
        note = new Fader(nt, 14f, 0.98f, 0.3f);

        // 커서
        var cur = Raw(screen, "Cursor", 0, 0, 26, 36, CursorArrow());
        var curRt = cur.rectTransform;
        cursor = new Fader(curRt, 0f, 1f, 0.3f) { moveFrom = new Vector2(640, -420), moveTo = new Vector2(345, -200), moveTime = 1f };

        // 작업 표시줄
        var bar = Rect(screen, "Taskbar", 0, H - 44, W, 44);
        Img(bar, "Bg", 0, 0, W, 44, new Color(Panel.r, Panel.g, Panel.b, .94f));
        Img(bar, "Top", 0, 0, W, 1, Rule);
        Img(bar, "Hi", 0, 1, W, 1, new Color(1, 1, 1, .8f));
        float x = Inline(bar, pcName, 18, 0, 44, 15, Ink, en);
        var usbRt = Rect(bar, "USB", x + 18, 0, 200, 44);
        var plug = Rect(usbRt, "Plug", 0, 16, 22, 12);
        Box(plug, 0, 0, 22, 12, Red, 2f);
        Img(plug, "Tip", 24, 4, 5, 4, Red);
        Inline(usbRt, usbText, 30, 0, 44, 15, Red, ko);
        usb = new Fader(usbRt, 0f, 1f, 0.3f);
        InlineRight(bar, clockText, W - 18, 0, 44, 15, Mute, en);

        // 지직 켜짐 섬광
        flash = Img(screen, "Flash", 0, 0, W, H, new Color(1, 1, 1, 0));
        Stretch(flash.rectTransform);

        // 클릭 안내 (1920 화면 오른쪽 아래, 모니터 밖)
        var hint = Rect(root, "Click Hint", 0, 0, 400, 40);
        hint.anchorMin = hint.anchorMax = hint.pivot = new Vector2(1f, 0f);
        hint.anchoredPosition = new Vector2(-60f, 28f);
        hintGroup = hint.gameObject.AddComponent<CanvasGroup>();
        hintText = Txt(hint, clickHint, 0, 0, 400, 40, 22, Red, ko, TextAlignmentOptions.MidlineRight);
        hintGroup.alpha = 0f;
    }

    const float ProgX = 110f, ProgW = 674f - 60f - 14f - 110f;

    RectTransform FileIcon(string name, float left, string label, bool readMe, out Image[] border, out TMP_Text nameText, out Image nameBg)
    {
        var f = Rect(screen, name, left, 110, 170, 175);
        var iconRt = Rect(f, "Icon", 30, 0, 110, 130);
        if (readMe)
        {
            file2Icon = iconRt;
            hlGlow = Img(f, "Glow", 0, 0, 118, 138, new Color(Red.r, Red.g, Red.b, 0f));
            var g = hlGlow.rectTransform;
            g.anchorMin = g.anchorMax = new Vector2(0f, 1f);
            g.pivot = new Vector2(0.5f, 0.5f);
            g.anchoredPosition = new Vector2(30f + 55f, -65f);
            g.SetAsFirstSibling();
            hlGlow.enabled = false;
        }
        Img(iconRt, "Fill", 0, 0, 110, 130, Panel);
        border = BorderLines(iconRt, 110, 130, IconLine, 3f);
        // 접힌 모서리
        Img(iconRt, "Ear", 84, 0, 26, 26, Hex("dfe2e3"));
        var earL = Img(iconRt, "EarL", 84, 0, 3, 26, IconLine);
        var earB = Img(iconRt, "EarB", 84, 23, 26, 3, IconLine);
        border = new[] { border[0], border[1], border[2], border[3], earL, earB };
        if (readMe)
            for (int i = 0; i < 4; i++) Img(iconRt, "Line", 22, 42 + 9 + i * 13, 66, 4, Hex("7d868b"));
        else
        {
            Raw(iconRt, "Head", 30, 38 + 56 - 16, 22, 16, Ellipse()).color = Ink;
            Img(iconRt, "Stem", 48, 38, 4, 48, Ink);
            Img(iconRt, "Stem2", 62, 42, 3, 40, Ink);
        }
        nameBg = Img(f, "NameBg", 0, 142, 170, 30, Red);
        nameText = Txt(f, label, 0, 142, 170, 30, 20, Ink, ko, TextAlignmentOptions.Center);
        // 이름 길이에 맞춘 빨간 띠
        float w = nameText.GetPreferredValues(label).x + 16f;
        nameBg.rectTransform.anchoredPosition = new Vector2((170f - w) * 0.5f, -142f);
        nameBg.rectTransform.sizeDelta = new Vector2(w, 30f);
        nameBg.enabled = false;
        return f;
    }

    RectTransform Window(string name, float x, float y, float w, float h, string title, out Image[] border, out Image glow)
    {
        var win = Rect(screen, name, x, y, w, h);
        // 그림자
        var shadow = Img(win, "Shadow", -12, 6, w + 24, h + 24, new Color(.08f, .11f, .13f, .14f));
        shadow.rectTransform.SetAsFirstSibling();
        glow = Img(win, "Glow", -3, -3, w + 6, h + 6, new Color(Red.r, Red.g, Red.b, 0f));
        Img(win, "Bg", 0, 0, w, h, new Color(WinBg.r, WinBg.g, WinBg.b, .98f));
        Img(win, "Title", 0, 0, w, 38, Ink);
        Img(win, "TitleLine", 0, 35, w, 3, Red);
        Txt(win, title, 14, 0, w - 80, 35, 16, TitleText, en, TextAlignmentOptions.MidlineLeft);
        Box(win, w - 46, 12, 12, 12, WinBorder, 2f);
        Box(win, w - 26, 12, 12, 12, WinBorder, 2f);
        border = BorderLines(win, w, h, WinBorder, 1f);
        return win;
    }

    void RefreshNote()
    {
        if (!noteText) return;
        var sb = new System.Text.StringBuilder();
        foreach (var l in lines) sb.Append(l).Append("\n\n");
        sb.Append(typingLine, 0, VisibleCharacters);
        noteText.text = sb.ToString();
    }

    static void SetBorder(Image[] parts, Color c)
    {
        if (parts == null) return;
        foreach (var p in parts) if (p) p.color = c;
    }

    // 나타남·사라짐 (투명도 + 살짝 아래에서 올라오기 + 살짝 커지기, 커서는 자리 이동)
    class Fader
    {
        readonly RectTransform rt;
        readonly CanvasGroup g;
        readonly Vector2 basePos;
        readonly float slide, scaleFrom, dur;
        public Vector2? moveFrom, moveTo;
        public float moveTime = 1f;
        bool target;
        float a, wait, moveT;

        public Fader(RectTransform rt, float slide, float scaleFrom, float dur)
        {
            this.rt = rt; this.slide = slide; this.scaleFrom = scaleFrom; this.dur = dur;
            basePos = rt.anchoredPosition;
            g = rt.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            Snap(false);
        }

        public void Set(bool show, bool instant, float delay = 0f)
        {
            if (show && !target) { wait = instant ? 0f : delay; moveT = instant ? moveTime : 0f; }
            target = show;
            if (instant) Snap(show);
        }

        public void Snap(bool show)
        {
            target = show; a = show ? 1f : 0f; wait = 0f; moveT = show ? moveTime : 0f;
            Apply();
        }

        public void Tick(float dt)
        {
            if (target && wait > 0f) wait -= dt;
            else a = Mathf.MoveTowards(a, target ? 1f : 0f, dt / dur);
            if (target && a > 0f) moveT += dt;
            Apply();
        }

        void Apply()
        {
            float e = 1f - (1f - a) * (1f - a);
            g.alpha = a;
            rt.gameObject.SetActive(a > 0.001f);
            if (moveFrom.HasValue && moveTo.HasValue)
            {
                float k = Mathf.Clamp01(moveT / moveTime);
                k = 1f - Mathf.Pow(1f - k, 3f);
                rt.anchoredPosition = Vector2.Lerp(moveFrom.Value, moveTo.Value, k);
                return;
            }
            rt.anchoredPosition = basePos + new Vector2(0f, -slide * (1f - e));
            float s = Mathf.Lerp(scaleFrom, 1f, e);
            rt.localScale = new Vector3(s, s, 1f);
        }
    }

    // ───────────────────────── 도우미 ─────────────────────────
    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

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

    static Image[] BorderLines(Transform parent, float w, float h, Color c, float t)
    {
        return new[]
        {
            Img(parent, "T", 0, 0, w, t, c),
            Img(parent, "B", 0, h - t, w, t, c),
            Img(parent, "L", 0, 0, t, h, c),
            Img(parent, "R", w - t, 0, t, h, c),
        };
    }

    static void Box(Transform parent, float x, float y, float w, float h, Color c, float t)
    {
        var rt = Rect(parent, "Box", x, y, w, h);
        BorderLines(rt, w, h, c, t);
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
        t.richText = false;
        t.raycastTarget = false;
        return t;
    }

    static float Inline(Transform parent, string text, float x, float y, float h, float size, Color c, TMP_FontAsset font)
    {
        var t = Txt(parent, text, x, y, 10, h, size, c, font, TextAlignmentOptions.MidlineLeft);
        float w = t.GetPreferredValues(text).x;
        t.rectTransform.sizeDelta = new Vector2(w + 2f, h);
        return x + w;
    }

    static void InlineRight(Transform parent, string text, float r, float y, float h, float size, Color c, TMP_FontAsset font)
    {
        var t = Txt(parent, text, r, y, 10, h, size, c, font, TextAlignmentOptions.MidlineRight);
        float w = t.GetPreferredValues(text).x;
        t.rectTransform.anchoredPosition = new Vector2(r - w - 2f, -y);
        t.rectTransform.sizeDelta = new Vector2(w + 2f, h);
    }

    // 위→아래 세로 그라데이션 (RawImage용)
    static Texture2D Gradient(Color top, Color bottom)
    {
        const int n = 64;
        var tex = new Texture2D(1, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int i = 0; i < n; i++) tex.SetPixel(0, i, Color.Lerp(bottom, top, i / (n - 1f)));
        tex.Apply();
        return tex;
    }

    static Texture2D RadialGlow()
    {
        const int w = 64, h = 40;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + .5f) / w - .5f, dy = (y + .5f) / h - .62f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) / .5f;
                tex.SetPixel(x, y, new Color(1, 1, 1, .35f * Mathf.Clamp01(1f - d / 1.3f)));
            }
        tex.Apply();
        return tex;
    }

    static Texture2D Stripes(Color c, int on, int period)
    {
        var tex = new Texture2D(1, period, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        for (int i = 0; i < period; i++) tex.SetPixel(0, period - 1 - i, i < on ? c : new Color(0, 0, 0, 0));
        tex.Apply();
        return tex;
    }

    static Texture2D Ellipse()
    {
        const int w = 44, h = 32;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = (x + .5f - w / 2f) / (w / 2f), dy = (y + .5f - h / 2f) / (h / 2f);
                float d = dx * dx + dy * dy;
                tex.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01((1f - d) * 8f)));
            }
        tex.Apply();
        return tex;
    }

    static Texture2D Triangle()
    {
        const int w = 32, h = 40;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fy = Mathf.Abs(y + .5f - h / 2f) / (h / 2f);
                bool inside = (x + .5f) / w <= 1f - fy;
                tex.SetPixel(x, y, inside ? Color.white : new Color(1, 1, 1, 0));
            }
        tex.Apply();
        return tex;
    }

    // 시안 커서 (먹색 화살표 + 흰 테두리), 2배 해상도
    static Texture2D CursorArrow()
    {
        Vector2[] poly = { new Vector2(2, 2), new Vector2(2, 30), new Vector2(9, 23), new Vector2(14, 34), new Vector2(19, 32), new Vector2(14, 21), new Vector2(24, 21) };
        const int s = 2, w = 26 * s, h = 36 * s;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        bool In(float px, float py)
        {
            bool c = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                if ((poly[i].y > py) != (poly[j].y > py) &&
                    px < (poly[j].x - poly[i].x) * (py - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x) c = !c;
            return c;
        }
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = (x + .5f) / s, py = 36f - (y + .5f) / s; // SVG는 위에서부터
                Color col = new Color(0, 0, 0, 0);
                if (In(px, py))
                {
                    bool edge = !In(px - 1.4f, py) || !In(px + 1.4f, py) || !In(px, py - 1.4f) || !In(px, py + 1.4f);
                    col = edge ? Color.white : Ink;
                }
                else if (In(px - 1f, py) || In(px + 1f, py) || In(px, py - 1f) || In(px, py + 1f)) col = Color.white;
                tex.SetPixel(x, y, col);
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

    private void OnDestroy()
    {
        if (root) Destroy(root.gameObject);
    }
}
