using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// 로비(HoloHubScene)에 놓는다. 챕터를 클리어해 메뉴가 처음 열린 뒤, 자물쇠 파캉이 끝나면 한 번만 나오는 안내.
//   - 주변이 어두워지고, 안내할 버튼에 핀 조명(모서리 괄호 + 빛 스캔)이 비춘다
//   - 버튼 오른쪽으로 점선이 그어지고, 민트 홀로그램 패널이 가운데 한 줄에서 위아래로 펼쳐진다
//   - Enter·Space·클릭 = 다음, Esc = 건너뛰기. 다음으로 가면 조명이 미끄러져 가고 패널이 한 번 지직거린 뒤 바뀐다
//   - 끝나면(건너뛰어도) save.json의 seenGuides에 저장되어 다시 안 나온다. 안내 중에는 로비 메뉴가 입력을 받지 않는다
// 문구·순서·색은 HubUnlockGuideData 에셋에서 고친다. 그림은 코드로 그린다 (이미지 파일 없음).
public class HubUnlockGuide : MonoBehaviour
{
    [Tooltip("문구 에셋 (Assets/Data/Guides/안내_로비해금)")]
    [SerializeField] private HubUnlockGuideData data;
    [Tooltip("화면 전환(1100)·페이드(1000)보다 아래, 로비 UI보다 위")]
    [SerializeField] private int sortingOrder = 900;

    public const string ReplayPrefKey = "CapDemo.ReplayHubUnlockGuide";

    private static bool showing;
    private static int blockUntilFrame = -1;

    // 안내가 떠 있는 동안(+끝난 프레임 다음까지) true. HoloMenu가 보고 입력을 막는다
    public static bool IsShowing => showing || Time.frameCount <= blockUntilFrame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        showing = false;
        blockUntilFrame = -1;
    }

    private void OnDestroy()
    {
        if (canvasGo) Destroy(canvasGo);
        if (built) showing = false;
    }

    // ───────────────────────── 시작 조건 ─────────────────────────
    private IEnumerator Start()
    {
        if (!data || data.Steps.Count == 0)
        {
            Debug.LogWarning("[HubUnlockGuide] 문구 에셋(Data)이 비어 있어서 해금 안내를 띄우지 않아요. Tools > CapDemo > 튜토리얼 흐름 > 로비 해금 안내 놓기를 다시 눌러 주세요.");
            yield break;
        }

        bool replay = false;
#if UNITY_EDITOR
        replay = UnityEditor.EditorPrefs.GetBool(ReplayPrefKey, false); // Tools > CapDemo > 튜토리얼 테스트 > 로비 해금 안내 매번 보기
#endif
        while (true)
        {
            if (!replay && SaveData.HasSeenGuide(data.GuideId)) yield break;
            if (SaveData.GetChaptersCleared() >= data.RequiredChapters && !Busy()) break;
            yield return null;
        }
        for (float t = data.StartDelay; t > 0f || Busy(); t -= Time.unscaledDeltaTime)
            yield return null;

        steps.Clear();
        var items = new Dictionary<string, HoloMenuItem>();
        foreach (var it in FindObjectsByType<HoloMenuItem>(FindObjectsInactive.Exclude))
            items[it.gameObject.name] = it;
        foreach (var s in data.Steps)
        {
            if (s != null && items.TryGetValue(s.button ?? "", out var it)) steps.Add((s, it));
            else Debug.LogWarning($"[HubUnlockGuide] 로비에서 '{s?.button}' 버튼을 찾지 못해 이 단계는 건너뛰어요. 문구 에셋의 Button 칸을 확인하세요.");
        }
        if (steps.Count == 0) yield break;
        if (data.SelectAfter != null) items.TryGetValue(data.SelectAfter, out selectAfter);

        Build();
        showing = true;
        PlaySound(data.OpenSound);
        ShowStep(0, true);
    }

    // 화면 전환 중, 창이 떠 있을 때, 자물쇠가 아직 깨지는 중일 때는 기다린다
    private static bool Busy()
    {
        if (HoloTransition.IsBusy || HoloPopup.AnyOpen || HoloQuitDialog.IsOpen) return true;
        foreach (var b in FindObjectsByType<HoloLockBadge>(FindObjectsInactive.Exclude))
        {
            var it = b.GetComponentInParent<HoloMenuItem>();
            if (it && !it.IsLocked) return true;
        }
        return false;
    }

    // ───────────────────────── 진행 ─────────────────────────
    private readonly List<(HubUnlockGuideData.Step step, HoloMenuItem item)> steps = new List<(HubUnlockGuideData.Step, HoloMenuItem)>();
    private HoloMenuItem selectAfter;
    private int index = -1, pending = -1;
    private bool built, finishing;
    private float stepTime, flickLeft, inputGuard;
    private float dimK, dimTarget;
    private Rect spotRect, panelRect;
    private const float CloseTime = 0.28f;
    private bool switched;      // 두 번째 단계부터: 양옆으로 지직 펼침 (첫 단계는 가운데 한 줄에서 위아래로)
    private float spotVis = 1f; // 조명이 사라졌다 켜지는 정도
    private Image holeCover;    // 조명이 꺼진 동안 그 자리도 어둡게
    private float nextGlitch, glitchLeft;
    private Vector2 glitchOffset;
    private float glitchAlpha = 1f;
    private float panelHeight;

    private void ShowStep(int i, bool first)
    {
        dimTarget = 1f;
        inputGuard = 0.25f;
        if (first)
        {
            SetContent(i);
        }
        else
        {
            PlaySound(data.NextSound);
            pending = i;
            flickLeft = CloseTime; // 패널은 양옆으로 지직 접히고 조명도 꺼진 뒤, 새 버튼에서 다시 켜진다
        }
    }

    private void Next()
    {
        if (index + 1 >= steps.Count) Finish();
        else ShowStep(index + 1, false);
    }

    private void Finish()
    {
        if (finishing) return;
        finishing = true;
        SaveData.MarkGuideSeen(data.GuideId);
        StartCoroutine(FinishRoutine());
    }

    private IEnumerator FinishRoutine()
    {
        dimTarget = 0f;
        bool hasEnd = !string.IsNullOrEmpty(data.EndText);
        if (hasEnd) endLabel.text = data.EndText;
        float total = hasEnd ? 1.6f : 0.45f;
        for (float t = 0f; t < total; t += Time.unscaledDeltaTime)
        {
            panelGroup.alpha = Mathf.Max(0f, panelGroup.alpha - Time.unscaledDeltaTime * 6f);
            if (hasEnd)
            {
                float a = Mathf.Min(Mathf.Clamp01(t / 0.25f), Mathf.Clamp01((total - t) / 0.35f));
                endGroup.alpha = a * (Random.value < 0.04f ? 0.4f : 1f);
            }
            yield return null;
        }
        if (selectAfter)
        {
            var menu = FindAnyObjectByType<HoloMenu>();
            if (menu) menu.Select(selectAfter);
        }
        showing = false;
        blockUntilFrame = Time.frameCount + 1; // 같은 프레임의 Enter가 메뉴 실행으로 이어지지 않게
        Destroy(canvasGo);
        built = false;
    }

    private void Update()
    {
        if (!built) return;
        float dt = Time.unscaledDeltaTime;
        float now = Time.unscaledTime;

        // 입력
        if (!finishing)
        {
            if (inputGuard > 0f) inputGuard -= dt;
            else
            {
                var kb = Keyboard.current;
                var mouse = Mouse.current;
                if (kb != null && kb.escapeKey.wasPressedThisFrame) Finish();
                else if ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame))
                         || (mouse != null && mouse.leftButton.wasPressedThisFrame))
                    Next();
            }
        }

        // 어둠
        dimK = Mathf.MoveTowards(dimK, dimTarget, dt / 0.45f);

        // 지직 후 내용 바꾸기
        if (flickLeft > 0f)
        {
            flickLeft -= dt;
            if (flickLeft <= 0f && pending >= 0)
            {
                SetContent(pending);
                pending = -1;
            }
        }
        stepTime += dt;

        // 조명 위치 (버튼이 움직여도 따라간다)
        if (index >= 0)
        {
            // 미끄러지지 않는다: 지금 단계 버튼에 붙어 있다가, 꺼진 뒤 다음 버튼에서 켜진다
            spotRect = panelRect = Padded(ItemRect(steps[index].item));

            float vis = 1f;
            if (flickLeft > 0f) vis = flickLeft / CloseTime;
            else if (switched && stepTime < 0.3f) vis = stepTime / 0.3f;
            if (vis < 1f && Random.value < 0.35f) vis *= 0.3f; // 홀로그램처럼 깜빡이며
            spotVis = vis;
        }

        LayoutDim();
        LayoutSpot(now);
        if (!finishing) LayoutPanel(now, dt);
        else wireGroup.alpha = 0f;
    }

    // ───────────────────────── 배치 ─────────────────────────
    private Rect ItemRect(HoloMenuItem item)
    {
        var rt = (RectTransform)item.transform;
        var canvas = item.GetComponentInParent<Canvas>();
        Camera cam = canvas && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        var corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        foreach (var c in corners)
        {
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, c);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(stage, screen, null, out var local);
            min = Vector2.Min(min, local);
            max = Vector2.Max(max, local);
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    private static Rect Padded(Rect r) => new Rect(r.x - 10f, r.y - 10f, r.width + 20f, r.height + 20f);

    private void LayoutDim()
    {
        Vector2 size = stage.rect.size;
        Rect s = spotRect;
        Place(dims[0], 0f, s.yMax, size.x, size.y);        // 위
        Place(dims[1], 0f, 0f, size.x, s.yMin);             // 아래
        Place(dims[2], 0f, s.yMin, s.xMin, s.yMax);         // 왼쪽
        Place(dims[3], s.xMax, s.yMin, size.x, s.yMax);     // 오른쪽
        var c = new Color(0.004f, 0.03f, 0.03f, data.DimAlpha * dimK);
        foreach (var d in dims) d.color = c;
        Place(holeCover, s.xMin, s.yMin, s.xMax, s.yMax);
        holeCover.color = new Color(c.r, c.g, c.b, c.a * (1f - spotVis));
    }

    private static void Place(Graphic g, float x0, float y0, float x1, float y1)
    {
        var rt = g.rectTransform;
        rt.anchoredPosition = new Vector2(x0, y0);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
    }

    private void LayoutSpot(float now)
    {
        spot.anchoredPosition = spotRect.position;
        spot.sizeDelta = spotRect.size;
        spotGroup.alpha = dimK * spotVis * (Mathf.Repeat(now, 5f) > 4.72f && Mathf.Repeat(now, 5f) < 4.8f ? 0.5f : 1f);

        // 빛 스캔: 왼쪽 밖에서 오른쪽 밖으로
        float w = spotRect.width;
        float p = Mathf.SmoothStep(0f, 1f, Mathf.Repeat(now, 1.6f) / 1.6f);
        sweep.sizeDelta = new Vector2(w * 0.3f, 0f);
        sweep.anchoredPosition = new Vector2(Mathf.Lerp(-w * 0.3f, w * 1.1f, p), 0f);
        spotLines.uvRect = new Rect(0f, now * 2f, 1f, spotRect.height / 4f);
    }

    private void LayoutPanel(float now, float dt)
    {
        if (index < 0) return;
        Vector2 size = stage.rect.size;
        float cy = panelRect.center.y;
        float wx = panelRect.xMax + 6f;
        const float wireLen = 90f;

        // 연결선: 0.25초 뒤 0.3초 동안 그어진다
        float wk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((stepTime - 0.25f) / 0.3f));
        float close = flickLeft > 0f ? flickLeft / CloseTime : -1f; // 1 → 0 접히는 중
        if (close >= 0f) wk = close;
        wire.anchoredPosition = new Vector2(wx, cy);
        wire.sizeDelta = new Vector2(wireLen * wk, 3f);
        wireImg.uvRect = new Rect(-now * 1.6f, 0f, wireLen * wk / 20f, 1f);
        wireEnd.anchoredPosition = new Vector2(wx + wireLen * wk, cy);
        wireGroup.alpha = dimK * (wk > 0.01f ? 1f : 0f);

        // 패널 자리: 연결선 끝, 버튼 가운데보다 조금 위
        float px = wx + wireLen;
        float top = Mathf.Min(size.y - 40f, cy + 120f);
        if (top - panelHeight < 40f) top = 40f + panelHeight;

        // 펼침: 첫 단계는 0.35초 뒤 가운데 한 줄로 나타났다가 위아래로,
        //       다음 단계부터는 크기는 그대로, 홀로그램처럼 깜빡이며 살짝 사라졌다가 다시 나타난다
        float t = (stepTime - 0.35f) / 0.5f;
        float sx = 1f, sy = 1f, a;
        bool blink = Random.value < 0.3f;
        if (close >= 0f) a = close * (blink ? 0.3f : 1f);
        else if (t <= 0f) { if (!switched) sy = 0.02f; a = 0f; }
        else if (switched)
        {
            float e = Mathf.Clamp01(t / 0.5f);
            a = e < 1f ? e * (blink ? 0.35f : 1f) : 1f;
        }
        else if (t < 0.4f) { sy = 0.02f; a = Mathf.Lerp(0.2f, 1f, t / 0.4f); }
        else { float e = Mathf.Clamp01((t - 0.4f) / 0.6f); sy = Mathf.Lerp(0.02f, 1f, 1f - (1f - e) * (1f - e) * (1f - e)); a = 1f; }

        // 가끔 지직 (4.5초마다)
        if (t >= 1f)
        {
            if (nextGlitch <= 0f) nextGlitch = now + 3.5f;
            if (now >= nextGlitch)
            {
                glitchLeft = 0.2f;
                nextGlitch = now + 4.5f;
            }
        }
        if (glitchLeft > 0f)
        {
            glitchLeft -= dt;
            float g = glitchLeft;
            glitchOffset = new Vector2(g > 0.15f ? -7f : g > 0.1f ? 5f : 0f, 0f);
            glitchAlpha = g > 0.15f ? 0.55f : g > 0.1f ? 1f : 0.7f;
        }
        else { glitchOffset = Vector2.zero; glitchAlpha = 1f; }
        Vector2 flick = close > 0.7f ? new Vector2(Random.Range(-4f, 4f), 0f) : Vector2.zero; // 접히기 직전 한 번 지직
        float centerShift = data.PanelWidth * (1f - sx) * 0.5f; // 양옆으로 접힐 때 가운데를 기준으로

        panel.anchoredPosition = new Vector2(px + centerShift, top - panelHeight * 0.5f) + glitchOffset + flick;
        panel.localScale = new Vector3(sx, sy, 1f);
        panelGroup.alpha = a * glitchAlpha * dimK;

        // 패널 속 움직임
        plateLines.uvRect = new Rect(0f, now * 5f, 1f, panelHeight / 4f);
        float bp = Mathf.Repeat(now, 2.6f) / 2.6f;
        band.anchoredPosition = new Vector2(0f, 60f - (panelHeight + 120f) * bp);
        float gp = Mathf.Repeat(now, 3f) / 3f;
        bool jump = gp >= 0.70f && gp < 0.74f;
        ghost.anchoredPosition = jump ? new Vector2(-8f, -2f) : new Vector2(6f, -4f);
        ghostImg.color = WithA(data.Accent, gp < 0.70f ? 0.35f * 0.5f : jump ? 0f : 0.35f * 0.6f);
        for (int i = 0; i < dots.Length; i++)
        {
            if (i < index) { dots[i].sprite = null; dots[i].color = WithA(data.Accent, 0.8f); }
            else if (i == index) { dots[i].sprite = null; dots[i].color = WithA(data.Accent, Mathf.Repeat(now, 1f) < 0.5f ? 1f : 0.35f); }
            else { dots[i].sprite = Sprites.Outline; dots[i].color = WithA(data.Accent, 0.5f); }
        }
        float lp = Mathf.Repeat(now - 1.2f, 2.4f) / 2.4f;
        float lk = lp < 0.6f ? 0f : (lp - 0.6f) / 0.4f;
        glint.anchoredPosition = new Vector2(Mathf.Lerp(-1.2f, 1.2f, lk) * nextKey.width, 0f);
    }

    // ───────────────────────── 내용 ─────────────────────────
    private void SetContent(int i)
    {
        index = i;
        switched = index > 0 || switched;
        stepTime = 0f;
        nextGlitch = 0f;
        var s = steps[i].step;
        bool last = i == steps.Count - 1;
        float w = data.PanelWidth;
        const float padX = 30f, padTop = 26f, padBottom = 22f;

        // 태그 줄
        tagLabel.text = data.TagText;
        float tagW = tagLabel.GetPreferredValues(data.TagText).x + 22f;
        SetBox(tagBox, padX, -padTop, tagW, 26f);
        codeText.text = s.code;
        SetBox(codeText.rectTransform, padX + tagW + 10f, -padTop, w - padX * 2f - tagW - 10f, 26f);

        // 제목
        float y = -padTop - 26f - 12f;
        foreach (var tt in new[] { titleR, titleC, titleText }) tt.text = s.title;
        float titleW = titleText.GetPreferredValues(s.title).x;
        SetBox(titleR.rectTransform, padX - 2f, y, titleW + 8f, 52f);
        SetBox(titleC.rectTransform, padX + 2f, y, titleW + 8f, 52f);
        SetBox(titleText.rectTransform, padX, y, titleW + 8f, 52f);
        enText.text = s.english;
        SetBox(enText.rectTransform, padX + titleW + 14f, y - 6f, Mathf.Max(10f, w - padX * 2f - titleW - 14f), 44f);
        y -= 52f + 6f;

        // 설명
        string body = (s.body ?? "").Replace("\r", "");
        bodyText.text = body;
        float bodyH = Mathf.Max(bodyText.GetPreferredValues(body, w - padX * 2f, 0f).y, 21f * 1.55f * 2f);
        SetBox(bodyText.rectTransform, padX, y, w - padX * 2f, bodyH);
        y -= bodyH + 18f;

        // 아래 줄: 단계 마름모 + 키
        LayoutDots(padX, y - 20f);
        nextKey.SetLabel(last ? data.ConfirmText : data.NextText);
        skipKey.SetLabel(data.SkipText);
        float right = w - padX;
        SetBox(nextKey.root, right - nextKey.width, y, nextKey.width, 40f);
        SetBox(skipKey.root, right - nextKey.width - 12f - skipKey.width, y, skipKey.width, 40f);
        y -= 40f;

        panelHeight = -y + padBottom;
        panel.sizeDelta = new Vector2(w, panelHeight);
    }

    private void LayoutDots(float x, float centerY)
    {
        for (int i = 0; i < dots.Length; i++)
        {
            var rt = dots[i].rectTransform;
            rt.gameObject.SetActive(i < steps.Count);
            rt.anchoredPosition = new Vector2(x + 7f + i * 24f, centerY);
        }
    }

    // 왼쪽 위 기준 (y는 아래로 음수)
    private static void SetBox(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(w, h);
    }

    // ───────────────────────── 만들기 ─────────────────────────
    private GameObject canvasGo;
    private RectTransform stage, spot, sweep, wire, wireEnd, panel, ghost, band, tagBox, glint;
    private CanvasGroup spotGroup, wireGroup, panelGroup, endGroup;
    private RawImage spotLines, wireImg, plateLines;
    private Image ghostImg;
    private readonly Image[] dims = new Image[4];
    private Image[] dots;
    private TMP_Text tagLabel, codeText, titleText, titleR, titleC, enText, bodyText, endLabel;
    private KeyCap skipKey, nextKey;
    private TMP_FontAsset kr, latin;

    private void Build()
    {
        kr = data.KoreanFont ? data.KoreanFont : TMP_Settings.defaultFontAsset;
        latin = LatinFont(data.LatinFont, kr);
        Color acc = data.Accent;
        Color deep = new Color32(0x02, 0x14, 0x12, 0xFF);

        canvasGo = new GameObject("Hub Unlock Guide", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        stage = NewRect("Stage", canvasGo.transform);
        stage.anchorMin = Vector2.zero;
        stage.anchorMax = Vector2.one;
        stage.pivot = Vector2.zero;
        stage.offsetMin = stage.offsetMax = Vector2.zero;

        // 클릭 막이 (로비 버튼에 마우스가 닿지 않게)
        var blocker = NewImage("Blocker", stage, null, new Color(0f, 0f, 0f, 0f));
        blocker.raycastTarget = true;
        Stretch(blocker.rectTransform);

        for (int i = 0; i < 4; i++)
        {
            dims[i] = NewImage("Dim", stage, null, Color.clear);
            BottomLeft(dims[i].rectTransform);
        }
        holeCover = NewImage("Dim Hole", stage, null, Color.clear);
        BottomLeft(holeCover.rectTransform);

        // 핀 조명
        spot = NewRect("Spot", stage);
        BottomLeft(spot);
        spotGroup = spot.gameObject.AddComponent<CanvasGroup>();
        var glow = NewImage("Glow", spot, Sprites.Soft, WithA(acc, 0.35f));
        glow.type = Image.Type.Sliced;
        Stretch(glow.rectTransform, -30f);
        var fill = NewRect("Fill", spot);
        Stretch(fill);
        fill.gameObject.AddComponent<RectMask2D>();
        spotLines = NewRaw("Lines", fill, Sprites.Lines, WithA(acc, 0.08f));
        Stretch(spotLines.rectTransform);
        var sweepImg = NewImage("Sweep", fill, Sprites.HGradient, WithA(acc, 0.22f));
        sweep = sweepImg.rectTransform;
        sweep.anchorMin = new Vector2(0f, 0f);
        sweep.anchorMax = new Vector2(0f, 1f);
        sweep.pivot = new Vector2(0f, 0.5f);
        var edge = WithA(acc, 0.6f);
        EdgeLine(spot, edge, new Vector2(0, 1), new Vector2(1, 1), 1f);   // 위
        EdgeLine(spot, edge, new Vector2(0, 0), new Vector2(1, 0), 1f);   // 아래
        EdgeLine(spot, edge, new Vector2(0, 0), new Vector2(0, 1), 1f);   // 왼쪽
        EdgeLine(spot, edge, new Vector2(1, 0), new Vector2(1, 1), 1f);   // 오른쪽
        Bracket(spot, acc, true);
        Bracket(spot, acc, false);

        // 연결선
        var wireGo = NewRect("Wire Root", stage);
        Stretch(wireGo);
        wireGroup = wireGo.gameObject.AddComponent<CanvasGroup>();
        wireImg = NewRaw("Wire", wireGo, Sprites.Dash, acc);
        wire = wireImg.rectTransform;
        wire.anchorMin = wire.anchorMax = Vector2.zero;
        wire.pivot = new Vector2(0f, 0.5f);
        var endImg = NewImage("Wire End", wireGo, null, acc);
        wireEnd = endImg.rectTransform;
        wireEnd.anchorMin = wireEnd.anchorMax = Vector2.zero;
        wireEnd.sizeDelta = new Vector2(10f, 10f);
        wireEnd.localEulerAngles = new Vector3(0f, 0f, 45f);

        // 패널
        panel = NewRect("Panel", stage);
        panel.anchorMin = panel.anchorMax = Vector2.zero;
        panel.pivot = new Vector2(0f, 0.5f);
        panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        panelGroup.alpha = 0f;

        var outerGlow = NewImage("Glow", panel, Sprites.Soft, WithA(acc, 0.28f));
        outerGlow.type = Image.Type.Sliced;
        Stretch(outerGlow.rectTransform, -22f);

        ghostImg = NewImage("Ghost", panel, Sprites.PlateOutline, WithA(acc, 0.18f));
        ghostImg.type = Image.Type.Sliced;
        ghost = ghostImg.rectTransform;
        ghost.anchorMin = Vector2.zero;
        ghost.anchorMax = Vector2.one;
        ghost.sizeDelta = Vector2.zero;

        var plate = NewImage("Plate", panel, Sprites.PlateFill, data.PlateColor);
        plate.type = Image.Type.Sliced;
        Stretch(plate.rectTransform);
        plate.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        plateLines = NewRaw("Lines", plate.rectTransform, Sprites.Lines, WithA(acc, 0.10f));
        Stretch(plateLines.rectTransform);
        var bandImg = NewImage("Band", plate.rectTransform, Sprites.VGradient, WithA(acc, 0.14f));
        band = bandImg.rectTransform;
        band.anchorMin = new Vector2(0f, 1f);
        band.anchorMax = new Vector2(1f, 1f);
        band.pivot = new Vector2(0.5f, 1f);
        band.sizeDelta = new Vector2(0f, 60f);

        var border = NewImage("Border", panel, Sprites.PlateOutline, acc);
        border.type = Image.Type.Sliced;
        Stretch(border.rectTransform);

        var emit = NewImage("Emit", panel, Sprites.HGradient, WithA(acc, 0.9f));
        var er = emit.rectTransform;
        er.anchorMin = new Vector2(0f, 0f);
        er.anchorMax = new Vector2(1f, 0f);
        er.pivot = new Vector2(0.5f, 0.5f);
        er.sizeDelta = new Vector2(28f, 6f);
        er.anchoredPosition = new Vector2(0f, -14f);

        var content = NewRect("Content", panel);
        Stretch(content);

        // 태그 (UNLOCKED) + 코드
        var tagImg = NewImage("Tag", content, Sprites.Pill, acc);
        tagImg.type = Image.Type.Sliced;
        tagBox = tagImg.rectTransform;
        tagLabel = NewText("Tag Text", tagBox, latin, 18f, deep, TextAlignmentOptions.Center);
        Stretch(tagLabel.rectTransform);
        codeText = NewText("Code", content, latin, 18f, Color.Lerp(acc, new Color32(0x5D, 0x8A, 0x82, 0xFF), 0.3f), TextAlignmentOptions.MidlineLeft);

        // 제목: 색 번짐(빨강·민트) 두 장 + 본문
        titleR = NewText("Title R", content, kr, 46f, new Color(1f, 0.24f, 0.43f, 0.45f), TextAlignmentOptions.BottomLeft);
        titleC = NewText("Title C", content, kr, 46f, WithA(acc, 0.55f), TextAlignmentOptions.BottomLeft);
        titleText = NewText("Title", content, kr, 46f, data.TitleColor, TextAlignmentOptions.BottomLeft);
        enText = NewText("English", content, latin, 18f, Color.Lerp(acc, new Color32(0x5D, 0x8A, 0x82, 0xFF), 0.3f), TextAlignmentOptions.BottomLeft);
        bodyText = NewText("Body", content, kr, 21f, data.BodyColor, TextAlignmentOptions.TopLeft);
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        bodyText.lineSpacing = 18f;

        // 단계 마름모
        dots = new Image[Mathf.Max(1, steps.Count)];
        for (int i = 0; i < dots.Length; i++)
        {
            dots[i] = NewImage("Dot", content, null, acc);
            var rt = dots[i].rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(12f, 12f);
            rt.localEulerAngles = new Vector3(0f, 0f, 45f);
        }

        // 키
        skipKey = new KeyCap(content, false, latin, acc, data.TitleColor, deep, "ESC");
        nextKey = new KeyCap(content, true, latin, acc, data.TitleColor, deep, "ENTER");
        glint = nextKey.glint;

        // 끝 문구
        var endRt = NewRect("End", stage);
        endRt.anchorMin = endRt.anchorMax = endRt.pivot = new Vector2(0.5f, 0.5f);
        endRt.sizeDelta = new Vector2(720f, 76f);
        endGroup = endRt.gameObject.AddComponent<CanvasGroup>();
        endGroup.alpha = 0f;
        var endPlate = NewImage("Plate", endRt, Sprites.KeyFill, new Color(0.01f, 0.07f, 0.06f, 0.95f));
        endPlate.type = Image.Type.Sliced;
        Stretch(endPlate.rectTransform);
        var endBorder = NewImage("Border", endRt, Sprites.KeyOutline, acc);
        endBorder.type = Image.Type.Sliced;
        Stretch(endBorder.rectTransform);
        endLabel = NewText("Text", endRt, kr, 26f, data.TitleColor, TextAlignmentOptions.Center);
        Stretch(endLabel.rectTransform);

        built = true;
    }

    // 키 버튼: 깎인 모서리 + 괄호 키캡. main은 민트로 채우고 왼쪽 사선 줄무늬 + 빛이 스친다
    private class KeyCap
    {
        public RectTransform root, glint;
        public float width;
        private readonly TMP_Text label, kbd;
        private readonly RectTransform kbdRt, bracketL, bracketR;
        private readonly bool main;

        public KeyCap(RectTransform parent, bool main, TMP_FontAsset font, Color acc, Color ink, Color deep, string key)
        {
            this.main = main;
            root = NewRect(main ? "Next Key" : "Skip Key", parent);
            var outer = NewImage("Edge", root, Sprites.KeyFill, main ? acc : WithA(acc, 0.65f));
            outer.type = Image.Type.Sliced;
            Stretch(outer.rectTransform);
            if (main)
            {
                outer.gameObject.AddComponent<Mask>().showMaskGraphic = true;
                var hatch = NewRaw("Hatch", outer.rectTransform, Sprites.Hatch, WithA(deep, 0.55f));
                var hr = hatch.rectTransform;
                hr.anchorMin = Vector2.zero;
                hr.anchorMax = new Vector2(0f, 1f);
                hr.pivot = new Vector2(0f, 0.5f);
                hr.sizeDelta = new Vector2(16f, 0f);
                hatch.uvRect = new Rect(0f, 0f, 2f, 5f);
                var g = NewImage("Glint", outer.rectTransform, Sprites.HGradient, new Color(1f, 1f, 1f, 0.45f));
                glint = g.rectTransform;
                glint.anchorMin = new Vector2(0f, 0f);
                glint.anchorMax = new Vector2(1f, 1f);
                glint.sizeDelta = Vector2.zero;
            }
            else
            {
                var inner = NewImage("Fill", root, Sprites.KeyFill, new Color32(0x04, 0x22, 0x1E, 0xFF));
                inner.type = Image.Type.Sliced;
                Stretch(inner.rectTransform, 1.5f);
            }
            Color text = main ? deep : ink;
            Color keyColor = main ? deep : acc;
            label = NewText("Label", root, font, 16f, text, TextAlignmentOptions.MidlineLeft);
            label.characterSpacing = 6f;
            kbd = NewText("Key", root, font, 14f, keyColor, TextAlignmentOptions.Center);
            kbd.text = key;
            kbdRt = kbd.rectTransform;
            bracketL = NewImage("[", root, null, keyColor).rectTransform;
            bracketR = NewImage("]", root, null, keyColor).rectTransform;
        }

        public void SetLabel(string text)
        {
            label.text = main ? text + "  >" : text;
            float padL = main ? 30f : 16f, padR = 18f;
            float lw = label.GetPreferredValues(label.text).x;
            float kw = kbd.GetPreferredValues(kbd.text).x + 16f;
            width = padL + lw + 10f + kw + padR;
            SetBox(label.rectTransform, padL, 0f, lw + 4f, 40f);
            float kx = padL + lw + 10f;
            SetBox(kbdRt, kx, -9f, kw, 22f);
            SetBox(bracketL, kx, -9f, 2f, 22f);
            SetBox(bracketR, kx + kw - 2f, -9f, 2f, 22f);
        }
    }

    // ───────────────────────── 작은 도우미 ─────────────────────────
    private static Color WithA(Color c, float a) => new Color(c.r, c.g, c.b, a);

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        return rt;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var rt = NewRect(name, parent);
        rt.gameObject.AddComponent<CanvasRenderer>();
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static RawImage NewRaw(string name, Transform parent, Texture tex, Color color)
    {
        var rt = NewRect(name, parent);
        rt.gameObject.AddComponent<CanvasRenderer>();
        var img = rt.gameObject.AddComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TMP_Text NewText(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
    {
        var rt = NewRect(name, parent);
        rt.gameObject.AddComponent<CanvasRenderer>();
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.fontSize = size;
        t.color = color;
        t.alignment = align;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Overflow;
        t.raycastTarget = false;
        return t;
    }

    private static void Stretch(RectTransform rt, float inset = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
    }

    private static void BottomLeft(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
    }

    // 조명 테두리 한 줄 (from~to는 0~1 앵커)
    private static void EdgeLine(RectTransform parent, Color c, Vector2 from, Vector2 to, float thick)
    {
        var rt = NewImage("Edge", parent, null, c).rectTransform;
        rt.anchorMin = from;
        rt.anchorMax = to;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = from.x == to.x ? new Vector2(thick, 0f) : new Vector2(0f, thick);
        rt.anchoredPosition = Vector2.zero;
    }

    // 모서리 괄호: 왼쪽 위 / 오른쪽 아래, 버튼 밖으로 10 나간 자리
    private static void Bracket(RectTransform parent, Color c, bool topLeft)
    {
        Vector2 anchor = topLeft ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
        Vector2 dir = topLeft ? new Vector2(1f, -1f) : new Vector2(-1f, 1f);
        Vector2 corner = -dir * 10f;
        var h = NewImage("Bracket H", parent, null, c).rectTransform;
        var v = NewImage("Bracket V", parent, null, c).rectTransform;
        foreach (var rt in new[] { h, v }) { rt.anchorMin = rt.anchorMax = anchor; }
        h.pivot = v.pivot = new Vector2(topLeft ? 0f : 1f, topLeft ? 1f : 0f);
        h.sizeDelta = new Vector2(26f, 3f);
        v.sizeDelta = new Vector2(3f, 26f);
        h.anchoredPosition = v.anchoredPosition = corner;
    }

    private static readonly Dictionary<Font, TMP_FontAsset> latinCache = new Dictionary<Font, TMP_FontAsset>();

    private static TMP_FontAsset LatinFont(Font font, TMP_FontAsset fallback)
    {
        if (!font) return fallback;
        if (!latinCache.TryGetValue(font, out var asset) || !asset)
        {
            asset = TMP_FontAsset.CreateFontAsset(font);
            if (asset && fallback)
                asset.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
            latinCache[font] = asset;
        }
        return asset ? asset : fallback;
    }

    private void PlaySound(AudioClip clip)
    {
        if (!clip) return;
        var go = new GameObject("Guide Sound");
        var src = go.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        src.PlayOneShot(clip);
        Destroy(go, clip.length + 0.1f);
    }

    // ───────────────────────── 그림 (코드로 그림, 한 번 만들어 같이 씀) ─────────────────────────
    private static class Sprites
    {
        private const int TL = 1, TR = 2, BR = 4, BL = 8;
        private static Sprite plateFill, plateOutline, keyFill, keyOutline, pill, outline, soft, hGrad, vGrad;
        private static Texture2D lines, dash, hatch;

        // 패널: 오른쪽 위·왼쪽 아래를 28 깎음
        public static Sprite PlateFill => plateFill ? plateFill : plateFill = Chamfer(96, 28f, TR | BL, 0f);
        public static Sprite PlateOutline => plateOutline ? plateOutline : plateOutline = Chamfer(96, 28f, TR | BL, 2f);
        // 키·끝 문구: 왼쪽 위·오른쪽 아래를 10 깎음
        public static Sprite KeyFill => keyFill ? keyFill : keyFill = Chamfer(32, 10f, TL | BR, 0f);
        public static Sprite KeyOutline => keyOutline ? keyOutline : keyOutline = Chamfer(32, 10f, TL | BR, 2f);
        public static Sprite Pill => pill ? pill : pill = Chamfer(32, 8f, TL | BR, 0f);
        public static Sprite Outline => outline ? outline : outline = Chamfer(32, 0f, 0, 4f);
        public static Sprite Soft => soft ? soft : soft = MakeSoft();
        public static Sprite HGradient => hGrad ? hGrad : hGrad = MakeGradient(true);
        public static Sprite VGradient => vGrad ? vGrad : vGrad = MakeGradient(false);
        public static Texture2D Lines => lines ? lines : lines = MakeLines();
        public static Texture2D Dash => dash ? dash : dash = MakeDash();
        public static Texture2D Hatch => hatch ? hatch : hatch = MakeHatch();

        private static Texture2D NewTex(int w, int h, bool repeat)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.hideFlags = HideFlags.DontSave;
            return tex;
        }

        // 깎인 모서리 사각형 (outline이 0이면 채움, 아니면 그 두께의 테두리). 9-slice로 늘린다
        private static Sprite Chamfer(int n, float cut, int corners, float outline)
        {
            var tex = NewTex(n, n, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                float d = Mathf.Min(Mathf.Min(fx, n - fx), Mathf.Min(fy, n - fy));
                if ((corners & TL) != 0) d = Mathf.Min(d, (fx + (n - fy) - cut) * 0.7071f);
                if ((corners & TR) != 0) d = Mathf.Min(d, ((n - fx) + (n - fy) - cut) * 0.7071f);
                if ((corners & BR) != 0) d = Mathf.Min(d, ((n - fx) + fy - cut) * 0.7071f);
                if ((corners & BL) != 0) d = Mathf.Min(d, (fx + fy - cut) * 0.7071f);
                float a = Mathf.Clamp01(d);
                if (outline > 0f) a *= Mathf.Clamp01(outline - d + 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            float b = Mathf.Min(n * 0.5f - 1f, cut + 4f);
            if (cut <= 0f) b = Mathf.Min(n * 0.5f - 1f, outline + 2f);
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // 가장자리로 갈수록 옅어지는 빛 (가운데는 비어 있음 → 테두리 빛)
        private static Sprite MakeSoft()
        {
            const int n = 64, m = 24;
            var tex = NewTex(n, n, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Max(m - (x + 0.5f), (x + 0.5f) - (n - m)));
                float dy = Mathf.Max(0f, Mathf.Max(m - (y + 0.5f), (y + 0.5f) - (n - m)));
                float t = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / m);
                float a = (1f - t) * (1f - t);
                if (dx == 0f && dy == 0f) a = 0f; // 가운데는 비운다 (버튼·패널을 가리지 않게)
                px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(m, m, m, m));
        }

        private static Sprite MakeGradient(bool horizontal)
        {
            int w = horizontal ? 64 : 4, h = horizontal ? 4 : 64;
            var tex = NewTex(w, h, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = horizontal ? (x + 0.5f) / w : (y + 0.5f) / h;
                float a = 1f - Mathf.Abs(u * 2f - 1f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        }

        // 주사선: 4px마다 1px
        private static Texture2D MakeLines()
        {
            var tex = NewTex(1, 4, true);
            tex.filterMode = FilterMode.Point;
            tex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) });
            tex.Apply();
            return tex;
        }

        // 점선: 20px마다 14px
        private static Texture2D MakeDash()
        {
            var tex = NewTex(20, 1, true);
            tex.filterMode = FilterMode.Point;
            var px = new Color32[20];
            for (int x = 0; x < 20; x++) px[x] = new Color32(255, 255, 255, (byte)(x < 14 ? 255 : 0));
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        // 사선 줄무늬
        private static Texture2D MakeHatch()
        {
            const int n = 8;
            var tex = NewTex(n, n, true);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                px[y * n + x] = new Color32(255, 255, 255, (byte)(((x + y) % n) < n / 2 ? 255 : 0));
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }
    }
}
