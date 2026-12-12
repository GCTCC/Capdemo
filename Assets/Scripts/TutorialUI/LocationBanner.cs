using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 위치 갱신 (시안 v6 06). 화면 위 가운데 네모 홀로그램이 가는 줄에서 펼쳐지며 켜졌다가 잠시 뒤 접히며 꺼진다.
// 구역 에셋의 Controlled By Otone으로 두 모양:
//   통제구역: 흰 창 + 빨간 위 줄 + "감시 중" 빨간 점
//   지하:     앰버·마젠타 창, 점선 테두리, 기울어진 이름, 분홍 낙서
public class LocationBanner : MonoBehaviour
{
    private const float W = 883f, Pad = 31f;

    private TutorialUiStyle style;
    private Action<AudioClip> play;
    private RectTransform root, content;
    private CanvasGroup group;
    private HoloBox box;
    private Brackets corners;
    private TextMeshProUGUI zone, title, meta, rec, graffiti;
    private Image recDot;
    private GradientQuad line;
    private float t = -1f;
    private float hold;
    private Vector3 lastScale = Vector3.one;
    private float lastX, lastAlpha = -1f;

    public bool IsPlaying => t >= 0f;

    public static LocationBanner Build(Transform parent, TutorialUiStyle style, Action<AudioClip> play)
    {
        var go = new GameObject("LocationBanner", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var b = go.AddComponent<LocationBanner>();
        b.style = style;
        b.play = play;
        b.root = (RectTransform)go.transform;
        b.root.anchorMin = b.root.anchorMax = new Vector2(0.5f, 1f);
        b.root.pivot = new Vector2(0.5f, 1f);
        b.root.anchoredPosition = new Vector2(0f, -97f);
        b.root.sizeDelta = new Vector2(W, 260f);
        go.AddComponent<Canvas>(); // 따로 묶기: 움직이는 동안 목표 패널·NPC 표시를 다시 묶지 않는다
        b.group = go.AddComponent<CanvasGroup>();
        b.group.blocksRaycasts = false;

        var c = new GameObject("Content", typeof(RectTransform));
        c.transform.SetParent(go.transform, false);
        b.content = (RectTransform)c.transform;
        HoloUI.Stretch(b.content);
        b.content.pivot = new Vector2(0.5f, 0.5f);

        b.box = WarnUI.AddStretch<HoloBox>("Box", b.content);
        b.corners = WarnUI.AddStretch<Brackets>("Corners", b.content);
        b.corners.four = true;
        b.corners.length = 35f;
        b.corners.thickness = 5f;
        b.zone = WarnUI.Text(b.content, style.monoFont, "", 27f, Color.white, TextAlignmentOptions.Center, 10f);
        b.title = WarnUI.Text(b.content, style.bodyFont, "", 96f, Color.white, TextAlignmentOptions.Center);
        b.line = WarnUI.Add<GradientQuad>("Line", b.content);
        b.meta = WarnUI.Text(b.content, style.bodyFont, "", 31f, Color.white, TextAlignmentOptions.Center);
        b.rec = WarnUI.Text(b.content, style.bodyFont, "감시 중", 31f, HoloPalette.Hex(0xFF4A55), TextAlignmentOptions.Left);
        b.recDot = HoloUI.Image("RecDot", b.content, null, HoloPalette.Hex(0xFF3340));
        b.graffiti = WarnUI.Text(b.content, style.graffitiFont ? style.graffitiFont : style.bodyFont, "", 52f,
            HoloPalette.Hex(0xFF6FB8), TextAlignmentOptions.Center);
        b.graffiti.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 5f);
        b.group.alpha = 0f;
        go.SetActive(false);
        Prewarm(style);
        return b;
    }

    // 구역 이름 글자를 게임 시작할 때 미리 글꼴 그림에 넣어 둔다 (처음 뜰 때 멈칫하지 않게)
    private static void Prewarm(TutorialUiStyle style)
    {
        var cat = Progress.Catalog;
        if (!cat) return;
        var sb = new System.Text.StringBuilder("감시 중");
        var mono = new System.Text.StringBuilder();
        foreach (var a in cat.Areas)
        {
            if (!a) continue;
            sb.Append(a.DisplayName).Append(a.BottomLine);
            mono.Append(a.TopLine);
        }
        if (style.bodyFont) style.bodyFont.TryAddCharacters(sb.ToString() + mono);
        if (style.monoFont) style.monoFont.TryAddCharacters(mono.ToString());
    }

    public void Show(AreaData area)
    {
        if (!area) return;
        gameObject.SetActive(true);
        bool otone = area.ControlledByOtone;
        float y = Pad;

        // 창 바탕
        if (otone)
        {
            box.fillTop = new Color(1f, 1f, 1f, 0.16f);
            box.fillBottom = new Color(1f, 1f, 1f, 0.06f);
            box.scanColor = new Color(1f, 1f, 1f, 0.08f);
            box.lineColor = new Color(1f, 1f, 1f, 0.55f);
            box.dashed = false;
            corners.color = Color.white;
        }
        else
        {
            box.fillTop = new Color(1f, 150 / 255f, 60 / 255f, 0.16f);
            box.fillBottom = new Color(1f, 60 / 255f, 160 / 255f, 0.08f);
            box.scanColor = new Color(1f, 180 / 255f, 90 / 255f, 0.10f);
            box.lineColor = new Color(1f, 180 / 255f, 90 / 255f, 0.7f);
            box.dashed = true;
            corners.color = HoloPalette.Hex(0xFFD59A);
        }
        box.SetVerticesDirty();
        corners.SetVerticesDirty();

        Color ink = otone ? Color.white : HoloPalette.Hex(0xFFD59A);

        // 위 작은 줄
        zone.gameObject.SetActive(!string.IsNullOrEmpty(area.TopLine));
        if (zone.gameObject.activeSelf)
        {
            zone.text = area.TopLine;
            zone.color = otone ? HoloPalette.Hex(0xFF4A55) : HoloPalette.Hex(0xFF6FB8);
            WarnUI.Place(zone, Pad, y, W - 2 * Pad, 34f);
            y += 34f + 8f;
        }

        // 큰 이름
        title.text = area.DisplayName;
        title.color = ink;
        title.fontStyle = otone ? FontStyles.Normal : FontStyles.Italic;
        WarnUI.Place(title, Pad, y, W - 2 * Pad, 104f);
        y += 104f + 10f;

        // 가는 선
        WarnUI.Place(line, W * 0.1f, y, W * 0.8f, 1.5f);
        line.top = line.bottom = otone ? Color.white : HoloPalette.Hex(0xFFB347);
        line.color = new Color(1f, 1f, 1f, 0.8f);
        line.SetVerticesDirty();
        y += 12f;

        // 아래 정보 줄 (+ 통제구역은 감시 중)
        meta.text = area.BottomLine;
        meta.color = ink;
        rec.gameObject.SetActive(otone);
        recDot.gameObject.SetActive(otone);
        float metaW = string.IsNullOrEmpty(area.BottomLine) ? 0f : meta.GetPreferredValues(meta.text).x;
        float recW = otone ? 22f + rec.GetPreferredValues(rec.text).x : 0f;
        float gap = metaW > 0f && recW > 0f ? 31f : 0f;
        float total = metaW + gap + recW;
        float x0 = (W - total) * 0.5f;
        WarnUI.Place(meta, x0, y, metaW + 2f, 40f);
        meta.alignment = TextAlignmentOptions.Left;
        if (otone)
        {
            float rx = x0 + metaW + gap;
            WarnUI.Place(recDot, rx, y + 12f, 18f, 18f);
            WarnUI.Place(rec, rx + 26f, y, recW, 40f);
        }
        bool hasMeta = total > 0f;
        if (hasMeta) y += 40f;

        // 낙서 (지하만)
        bool spray = !otone && !string.IsNullOrEmpty(area.Graffiti);
        graffiti.gameObject.SetActive(spray);
        if (spray)
        {
            graffiti.text = area.Graffiti;
            WarnUI.Place(graffiti, Pad, y + 4f, W - 2 * Pad, 60f);
            y += 64f;
        }
        y += Pad;
        root.sizeDelta = new Vector2(W, y);

        hold = style.bannerHold;
        t = 0f;
        Apply();
    }

    public void HideNow()
    {
        t = -1f;
        group.alpha = 0f;
        lastAlpha = 0f;
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (t < 0f) return;
        t += Time.unscaledDeltaTime;
        if (recDot.gameObject.activeSelf) recDot.enabled = (Time.unscaledTime % 1.2f) < 0.6f;
        Apply();
    }

    // 켜짐 0.4초(가는 줄 → 위아래로 펼침, 짧은 지직 두 번) → 유지 → 꺼짐 0.3초(접힘 → 줄이 줄어듦). 모두 매끄럽게
    private void Apply()
    {
        const float on = 0.4f, off = 0.3f;
        float offStart = on + hold;
        float sx = 1f, sy = 1f, alpha = 1f, x = 0f;
        if (t < on) WarnOpen.OpenShape(t / on, out sx, out sy, out alpha, out x);
        else if (t < offStart)
        {
            // 떠 있는 동안 한가운데쯤 한 번만 아주 짧게 지직
            float mid = on + hold * 0.55f;
            if (t > mid && t < mid + 0.04f) { x = 8f; alpha = 0.7f; }
        }
        else if (t < offStart + off) WarnOpen.CloseShape((t - offStart) / off, out sx, out sy, out alpha);
        else
        {
            HideNow();
            return;
        }
        var scale = new Vector3(sx, sy, 1f);
        if (scale != lastScale) { content.localScale = scale; lastScale = scale; }
        if (!Mathf.Approximately(x, lastX)) { content.anchoredPosition = new Vector2(x, 0f); lastX = x; }
        if (!Mathf.Approximately(alpha, lastAlpha)) { group.alpha = alpha; lastAlpha = alpha; }
    }
}
