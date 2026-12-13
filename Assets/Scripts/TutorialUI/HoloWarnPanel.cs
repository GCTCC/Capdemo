using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 튜토리얼 UI 공용 부품 (시안 v6 "주황 경고 홀로그램").
//   WarnColors  : 색 모음
//   WarnPlate   : 모서리 깎인 판 (주황 빛 바탕 + 가는 테두리 + 가로 주사선 + 위쪽 경고 줄무늬)
//   HoloBox     : 네모 창 바탕 (위치 갱신·이름표). 점선 테두리 가능
//   PolyShape   : 마름모·삼각형 같은 작은 도형
//   Brackets    : 모서리 꺾쇠 (이름표 두 모서리 / 위치 갱신 네 모서리)
//   DashedLine  : 주황 점선 (안내가 NPC를 가리킴)
//   WarnOpen    : 켜짐(가운데 한 줄 → 위아래로 펼침)·꺼짐·가끔 지직
//   WarnUI      : 위 부품으로 판·글자·키 모양을 만드는 도우미
// 좌표는 1920 x 1080 화면 기준 픽셀.

public static class WarnColors
{
    public static readonly Color Line = HoloPalette.Hex(0xFF7A50);       // 테두리·점선
    public static readonly Color Light = HoloPalette.Hex(0xFF9A78);      // 코드 글자·마름모
    public static readonly Color Glow = HoloPalette.Hex(0xFF6A3D);
    public static readonly Color Text = HoloPalette.Hex(0xFFE6DC);       // 본문
    public static readonly Color TextSub = HoloPalette.Hex(0xFFD2C2);
    public static readonly Color Cur = HoloPalette.Hex(0xFFB08F);        // 지금 할 일 테두리
    public static readonly Color Done = HoloPalette.Hex(0xFFB7A0);
    public static readonly Color Stripe = new Color(1f, 150 / 255f, 90 / 255f, 0.7f);
    public static readonly Color FillTop = new Color(1f, 90 / 255f, 55 / 255f, 0.30f);
    public static readonly Color FillBottom = new Color(0.30f, 0.08f, 0.05f, 0.55f);
    public static readonly Color Scan = new Color(1f, 140 / 255f, 100 / 255f, 0.10f);
    public static readonly Color SlotLine = new Color(1f, 130 / 255f, 90 / 255f, 0.45f);
    public static readonly Color SlotFill = new Color(1f, 90 / 255f, 55 / 255f, 0.08f);
    public static readonly Color SlotCurFill = new Color(1f, 110 / 255f, 70 / 255f, 0.20f);

    // 맵 위 표시
    public static readonly Color PromptBg = new Color(8 / 255f, 18 / 255f, 20 / 255f, 0.66f);
    public static readonly Color PromptLine = new Color(200 / 255f, 232 / 255f, 226 / 255f, 0.8f);
    public static readonly Color KeyBg = HoloPalette.Hex(0x0F2A27);
    public static readonly Color KeyText = HoloPalette.Hex(0xEAFFF9);
    public static readonly Color Quest = HoloPalette.Hex(0xF2B705);
    public static readonly Color QuestInner = HoloPalette.Hex(0x141414);
    public static readonly Color Talk = HoloPalette.Hex(0xFF3347);
    public static readonly Color TalkDots = HoloPalette.Hex(0xFF8A96);
    public static readonly Color Amber = new Color(1f, 190 / 255f, 110 / 255f, 1f);
}

// ── 그래픽 ──────────────────────────────────────────────

// 모서리 깎인 판. 오른쪽 위·왼쪽 아래 모서리가 cut만큼 깎인다
public class WarnPlate : MaskableGraphic
{
    public float cut = 34f;
    public float stripeHeight = 13f;   // 0이면 줄무늬 없음
    public float border = 1.5f;
    public bool scanlines = true;
    public Color fillTop = WarnColors.FillTop;
    public Color fillBottom = WarnColors.FillBottom;
    public Color lineColor = WarnColors.Line;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        float w = r.width, h = r.height, x0 = r.xMin, y0 = r.yMin;
        float c = Mathf.Min(cut, w * 0.3f, h * 0.45f);
        var pts = new[]
        {
            new Vector2(0, h), new Vector2(w - c, h), new Vector2(w, h - c),
            new Vector2(w, 0), new Vector2(c, 0), new Vector2(0, c),
        };

        // 바탕: 가운데에서 부채꼴, 위→아래 색
        var tint = color;
        Vector2 center = new Vector2(w * 0.5f, h * 0.5f);
        int start = vh.currentVertCount;
        vh.AddVert(new Vector3(x0 + center.x, y0 + center.y), Lerp(0.5f) * tint, Vector4.zero);
        foreach (var p in pts) vh.AddVert(new Vector3(x0 + p.x, y0 + p.y), Lerp(p.y / h) * tint, Vector4.zero);
        for (int i = 0; i < pts.Length; i++) vh.AddTriangle(start, start + 1 + i, start + 1 + (i + 1) % pts.Length);

        // 주사선 (3px마다 1px)
        if (scanlines)
        {
            var sc = WarnColors.Scan * tint;
            for (float y = 1f; y < h - 1f; y += 3f)
            {
                float l = y < c ? c - y : 0f;
                float rr = y > h - c ? w - (y - (h - c)) : w;
                Quad(vh, x0 + l, y0 + y, x0 + rr, y0 + y + 1f, sc);
            }
        }

        // 위쪽 경고 줄무늬 (-45도, 굵기 10 / 간격 30)
        if (stripeHeight > 0f)
        {
            var st = WarnColors.Stripe * tint;
            float sh = stripeHeight, top = h, bottom = h - sh;
            for (float x = -sh; x < w; x += 30f)
            {
                var a = new Vector2(Clamp(x, bottom), bottom);
                var b = new Vector2(Clamp(x + 10f, bottom), bottom);
                var cc = new Vector2(Clamp(x + 10f + sh, top), top);
                var d = new Vector2(Clamp(x + sh, top), top);
                if (b.x - a.x <= 0.01f && cc.x - d.x <= 0.01f) continue;
                int s = vh.currentVertCount;
                vh.AddVert(new Vector3(x0 + a.x, y0 + a.y), st, Vector4.zero);
                vh.AddVert(new Vector3(x0 + b.x, y0 + b.y), st, Vector4.zero);
                vh.AddVert(new Vector3(x0 + cc.x, y0 + cc.y), st, Vector4.zero);
                vh.AddVert(new Vector3(x0 + d.x, y0 + d.y), st, Vector4.zero);
                vh.AddTriangle(s, s + 1, s + 2);
                vh.AddTriangle(s, s + 2, s + 3);
            }

            float Clamp(float x, float y)
            {
                float right = y > h - c ? w - (y - (h - c)) : w;
                return Mathf.Clamp(x, 0f, right);
            }
        }

        // 테두리
        if (border > 0f)
        {
            var lc = lineColor * tint;
            for (int i = 0; i < pts.Length; i++)
                Line(vh, new Vector2(x0, y0) + pts[i], new Vector2(x0, y0) + pts[(i + 1) % pts.Length], border, lc);
        }
    }

    private Color Lerp(float t01) => Color.Lerp(fillBottom, fillTop, t01);

    public static void Quad(VertexHelper vh, float x0, float y0, float x1, float y1, Color c)
    {
        int s = vh.currentVertCount;
        vh.AddVert(new Vector3(x0, y0), c, Vector4.zero);
        vh.AddVert(new Vector3(x0, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y1), c, Vector4.zero);
        vh.AddVert(new Vector3(x1, y0), c, Vector4.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }

    public static void Line(VertexHelper vh, Vector2 a, Vector2 b, float width, Color c)
    {
        var dir = b - a;
        if (dir.sqrMagnitude < 0.0001f) return;
        var n = new Vector2(-dir.y, dir.x).normalized * (width * 0.5f);
        int s = vh.currentVertCount;
        vh.AddVert(a - n, c, Vector4.zero);
        vh.AddVert(a + n, c, Vector4.zero);
        vh.AddVert(b + n, c, Vector4.zero);
        vh.AddVert(b - n, c, Vector4.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }
}

// 네모 창 바탕: 위→아래 색 + 주사선 + 테두리(실선 또는 점선)
public class HoloBox : MaskableGraphic
{
    public Color fillTop = new Color(1f, 1f, 1f, 0.16f);
    public Color fillBottom = new Color(1f, 1f, 1f, 0.06f);
    public Color scanColor = new Color(1f, 1f, 1f, 0.08f);
    public Color lineColor = new Color(1f, 1f, 1f, 0.55f);
    public float border = 1.5f;
    public bool dashed;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        var tint = color;
        int s = vh.currentVertCount;
        vh.AddVert(new Vector3(r.xMin, r.yMin), fillBottom * tint, Vector4.zero);
        vh.AddVert(new Vector3(r.xMin, r.yMax), fillTop * tint, Vector4.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMax), fillTop * tint, Vector4.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMin), fillBottom * tint, Vector4.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);

        if (scanColor.a > 0f)
            for (float y = r.yMin + 1f; y < r.yMax - 1f; y += 3f)
                WarnPlate.Quad(vh, r.xMin, y, r.xMax, y + 1f, scanColor * tint);

        if (border <= 0f || lineColor.a <= 0f) return;
        var lc = lineColor * tint;
        var c = new[] { new Vector2(r.xMin, r.yMin), new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax), new Vector2(r.xMax, r.yMin) };
        for (int i = 0; i < 4; i++)
        {
            var a = c[i];
            var b = c[(i + 1) % 4];
            if (!dashed)
            {
                WarnPlate.Line(vh, a, b, border, lc);
                continue;
            }
            float len = Vector2.Distance(a, b);
            var dir = (b - a) / len;
            for (float d = 0f; d < len; d += 14f)
                WarnPlate.Line(vh, a + dir * d, a + dir * Mathf.Min(len, d + 8f), border, lc);
        }
    }
}

// 0~1 정규 좌표 점들로 만든 볼록 도형 (마름모, 삼각형). outline이면 테두리만
public class PolyShape : MaskableGraphic
{
    public static readonly Vector2[] Diamond = { new Vector2(0.5f, 1f), new Vector2(1f, 0.5f), new Vector2(0.5f, 0f), new Vector2(0f, 0.5f) };
    public static readonly Vector2[] TailDownLeft = { new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 0f) };

    public Vector2[] points = Diamond;
    public bool outline;
    public float thickness = 1.5f;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points == null || points.Length < 3) return;
        var r = GetPixelAdjustedRect();
        var p = new Vector2[points.Length];
        for (int i = 0; i < p.Length; i++) p[i] = new Vector2(r.xMin + points[i].x * r.width, r.yMin + points[i].y * r.height);
        if (outline)
        {
            for (int i = 0; i < p.Length; i++) WarnPlate.Line(vh, p[i], p[(i + 1) % p.Length], thickness, color);
            return;
        }
        int s = vh.currentVertCount;
        foreach (var v in p) vh.AddVert(v, color, Vector4.zero);
        for (int i = 1; i < p.Length - 1; i++) vh.AddTriangle(s, s + i, s + i + 1);
    }

    public void SetPoints(Vector2[] pts)
    {
        points = pts;
        SetVerticesDirty();
    }
}

// 모서리 꺾쇠. four가 꺼져 있으면 왼쪽 위·오른쪽 아래 두 개 (이름표 모양)
public class Brackets : MaskableGraphic
{
    public bool four;
    public float length = 27f;
    public float heightRatio = 0.6f; // 두 모서리일 때 세로 길이 = 높이 × 이 값
    public float thickness = 3f;
    public float outset;              // 바깥으로 내미는 정도

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        float o = outset, t = thickness;
        float lx = r.xMin - o, rx = r.xMax + o, by = r.yMin - o, ty = r.yMax + o;
        float lenV = four ? length : (r.height + 2 * o) * heightRatio;
        // 왼쪽 위
        WarnPlate.Quad(vh, lx, ty - t, lx + length, ty, color);
        WarnPlate.Quad(vh, lx, ty - lenV, lx + t, ty, color);
        // 오른쪽 아래
        WarnPlate.Quad(vh, rx - length, by, rx, by + t, color);
        WarnPlate.Quad(vh, rx - t, by, rx, by + lenV, color);
        if (!four) return;
        // 오른쪽 위
        WarnPlate.Quad(vh, rx - length, ty - t, rx, ty, color);
        WarnPlate.Quad(vh, rx - t, ty - lenV, rx, ty, color);
        // 왼쪽 아래
        WarnPlate.Quad(vh, lx, by, lx + length, by + t, color);
        WarnPlate.Quad(vh, lx, by, lx + t, by + lenV, color);
    }
}

// 점선 (부모 기준 좌표 점들) + 끝점 동그라미 대신 작은 네모
public class DashedLine : MaskableGraphic
{
    private readonly List<Vector2> points = new List<Vector2>();
    public float dash = 11f;
    public float gap = 6f;
    public float width = 3f;
    public float endDot = 9f;

    public void SetPoints(params Vector2[] pts)
    {
        points.Clear();
        points.AddRange(pts);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (points.Count < 2) return;
        float carry = 0f; // 앞 구간에서 이어지는 위치 (점선 박자 유지)
        for (int i = 0; i < points.Count - 1; i++)
        {
            var a = points[i];
            var b = points[i + 1];
            float len = Vector2.Distance(a, b);
            if (len < 0.01f) continue;
            var dir = (b - a) / len;
            float period = dash + gap;
            for (float d = -carry; d < len; d += period)
            {
                float s0 = Mathf.Max(0f, d), s1 = Mathf.Min(len, d + dash);
                if (s1 > s0) WarnPlate.Line(vh, a + dir * s0, a + dir * s1, width, color);
            }
            carry = (carry + len) % period;
        }
        var end = points[points.Count - 1];
        float h = endDot * 0.5f;
        WarnPlate.Quad(vh, end.x - h, end.y - h, end.x + h, end.y + h, color);
    }
}

// 세로 그라데이션 네모 (포탈 빛 기둥)
public class GradientQuad : MaskableGraphic
{
    public Color top = new Color(1f, 1f, 1f, 0f);
    public Color bottom = Color.white;

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = GetPixelAdjustedRect();
        int s = vh.currentVertCount;
        vh.AddVert(new Vector3(r.xMin, r.yMin), bottom * color, Vector4.zero);
        vh.AddVert(new Vector3(r.xMin, r.yMax), top * color, Vector4.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMax), top * color, Vector4.zero);
        vh.AddVert(new Vector3(r.xMax, r.yMin), bottom * color, Vector4.zero);
        vh.AddTriangle(s, s + 1, s + 2);
        vh.AddTriangle(s, s + 2, s + 3);
    }
}

// ── 켜짐·꺼짐 ───────────────────────────────────────────

// 판을 감싼 오브젝트에 붙인다. 안쪽(content)의 크기·위치·투명도만 바꾼다 (자르기 없음)
//   켜짐: 가운데 가는 가로 줄이 좌우로 그어지고 → 위아래로 매끄럽게 펼쳐짐. 사이사이 1~2프레임짜리 짧은 지직
//   꺼짐: 위아래로 접혀 한 줄 → 줄이 가운데로 줄어들며 사라짐
//   켜진 동안: 3.2초마다 한 번 아주 짧게 지직
// 자기 Canvas를 따로 가져서, 움직이는 동안 같은 화면의 다른 UI를 다시 묶지 않는다.
public class WarnOpen : MonoBehaviour
{
    public float openTime = 0.38f;
    public float closeTime = 0.26f;
    public bool idleFlicker = true;

    private CanvasGroup group;
    private RectTransform content;
    private float t;
    private int mode; // 0 닫힘, 1 켜지는 중, 2 켜짐, 3 꺼지는 중
    private Action onClosed;
    private float flickerOffset;
    private Vector3 lastScale = Vector3.one;
    private float lastX, lastAlpha = -1f;

    public bool IsShown => mode == 1 || mode == 2;
    public bool IsClosing => mode == 3;
    public RectTransform Content => content;

    public static WarnOpen Attach(RectTransform root)
    {
        var w = root.gameObject.AddComponent<WarnOpen>();
        root.gameObject.AddComponent<Canvas>(); // 따로 묶기
        w.group = root.gameObject.AddComponent<CanvasGroup>();
        w.group.blocksRaycasts = false;
        w.group.interactable = false;
        var c = new GameObject("Content", typeof(RectTransform));
        c.transform.SetParent(root, false);
        w.content = (RectTransform)c.transform;
        HoloUI.Stretch(w.content);
        w.content.pivot = new Vector2(0.5f, 0.5f);
        w.flickerOffset = UnityEngine.Random.value * 3.2f;
        w.group.alpha = 0f;
        root.gameObject.SetActive(false);
        return w;
    }

    public void Open()
    {
        gameObject.SetActive(true);
        mode = 1;
        t = 0f;
        onClosed = null;
        Apply();
    }

    public void Close(Action done = null)
    {
        if (mode == 0)
        {
            done?.Invoke();
            return;
        }
        if (mode == 3)
        {
            onClosed += done;
            return;
        }
        mode = 3;
        t = 0f;
        onClosed = done;
    }

    public void HideNow()
    {
        mode = 0;
        group.alpha = 0f;
        lastAlpha = 0f;
        gameObject.SetActive(false);
        var cb = onClosed;
        onClosed = null;
        cb?.Invoke();
    }

    private void Update()
    {
        t += Time.unscaledDeltaTime;
        if (mode == 1 && t >= openTime) mode = 2;
        if (mode == 3 && t >= closeTime)
        {
            HideNow();
            return;
        }
        Apply();
    }

    private void Apply()
    {
        float sx = 1f, sy = 1f, alpha = 1f, x = 0f;
        if (mode == 1) OpenShape(t / openTime, out sx, out sy, out alpha, out x);
        else if (mode == 3) CloseShape(t / closeTime, out sx, out sy, out alpha);
        else if (mode == 2 && idleFlicker)
        {
            float ph = (Time.unscaledTime + flickerOffset) % 3.2f;
            if (ph < 0.035f) { alpha = 0.6f; x = 5f; }
            else if (ph < 0.07f) { alpha = 0.85f; x = -3f; }
        }
        if (mode == 0) alpha = 0f;
        var scale = new Vector3(sx, sy, 1f);
        if (scale != lastScale) { content.localScale = scale; lastScale = scale; }
        if (!Mathf.Approximately(x, lastX)) { content.anchoredPosition = new Vector2(x, 0f); lastX = x; }
        if (!Mathf.Approximately(alpha, lastAlpha)) { group.alpha = alpha; lastAlpha = alpha; }
    }

    // 켜짐 모양 (p = 0~1). 위치 갱신도 같이 쓴다
    public static void OpenShape(float p, out float sx, out float sy, out float alpha, out float x)
    {
        p = Mathf.Clamp01(p);
        const float line = 0.3f; // 이 앞부분은 가는 줄이 좌우로 그어지는 시간
        alpha = 1f;
        x = 0f;
        if (p < line)
        {
            sx = EaseOut(p / line);
            sy = 0.025f;
        }
        else
        {
            sx = 1f;
            sy = Mathf.Lerp(0.025f, 1f, EaseOut((p - line) / (1f - line)));
        }
        // 짧은 지직 두 번 (각각 프레임 한두 개 길이)
        if (p > 0.45f && p < 0.53f) { x = 10f; alpha = 0.55f; }
        else if (p > 0.78f && p < 0.84f) { x = -6f; alpha = 0.8f; }
    }

    // 꺼짐 모양 (p = 0~1)
    public static void CloseShape(float p, out float sx, out float sy, out float alpha)
    {
        p = Mathf.Clamp01(p);
        const float fold = 0.55f;
        if (p < fold)
        {
            sx = 1f;
            sy = Mathf.Lerp(1f, 0.025f, EaseIn(p / fold));
            alpha = p > 0.2f && p < 0.3f ? 0.6f : 1f;
        }
        else
        {
            float q = (p - fold) / (1f - fold);
            sx = Mathf.Lerp(1f, 0f, EaseIn(q));
            sy = 0.025f;
            alpha = 1f - q * 0.5f;
        }
    }

    private static float EaseOut(float v) => 1f - (1f - v) * (1f - v) * (1f - v);
    private static float EaseIn(float v) => v * v;
}

// ── 만들기 도우미 ─────────────────────────────────────────

public static class WarnUI
{
    // 문구 속 {F} 같은 토큰 → 키 모양 (TMP mark 태그: 주황 테두리 대신 옅은 주황 바탕 + 흰 글자)
    public static string Keys(string text, bool onDark = false)
    {
        string mark = onDark ? "#0F2A27E6" : "#FF8C6440";
        string fg = onDark ? "#EAFFF9" : "#FFFFFF";
        return KeyIconTable.FormatDefault(text ?? "", (label, entry) =>
            $"<space=0.3em><mark={mark} padding=\"10,10,4,4\"><color={fg}>{label}</color></mark><space=0.3em>");
    }

    public static TextMeshProUGUI Text(Transform parent, TMP_FontAsset font, string text, float size, Color color,
        TextAlignmentOptions align = TextAlignmentOptions.Left, float spacing = 0f)
    {
        var t = HoloUI.Text("Text", parent, font, text, size, color, align, spacing);
        t.richText = true;
        return t;
    }

    // 부모 왼쪽 위 기준 배치
    public static RectTransform Place(Component c, float x, float y, float w, float h)
    {
        var rt = (RectTransform)c.transform;
        HoloUI.Place(rt, x, y, w, h);
        return rt;
    }

    public static T Add<T>(string name, Transform parent) where T : Graphic
    {
        // 파일 이름과 다른 그래픽 클래스는 RequireComponent가 자동으로 붙지 않으므로 CanvasRenderer를 직접 붙인다
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
        go.transform.SetParent(parent, false);
        var g = go.AddComponent<T>();
        g.raycastTarget = false;
        return g;
    }

    public static T AddStretch<T>(string name, Transform parent) where T : Graphic
    {
        var g = Add<T>(name, parent);
        HoloUI.Stretch(g.rectTransform);
        return g;
    }

    // 마름모 표시 (끝남 채움 / 지금 밝게 / 다음 테두리만)
    public static PolyShape Led(Transform parent, float x, float y, float size)
    {
        var d = Add<PolyShape>("Led", parent);
        Place(d, x, y, size, size);
        d.outline = true;
        d.thickness = 1.6f;
        d.color = WarnColors.Light;
        return d;
    }

    public enum LedState { Next, Current, Done }

    public static void SetLed(PolyShape led, LedState state)
    {
        led.outline = state == LedState.Next;
        led.color = state == LedState.Current ? new Color(1f, 0.94f, 0.91f) : WarnColors.Light;
        led.SetVerticesDirty();
    }

    // 앰프 EQ 막대 5개 (Update에서 Animate로 움직인다)
    public static RectTransform[] Eq(Transform parent, float x, float y, float h)
    {
        var bars = new RectTransform[5];
        for (int i = 0; i < 5; i++)
        {
            var img = HoloUI.Image("Eq" + i, parent, null, WarnColors.Light);
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(x + i * 15f, -y - h);
            rt.sizeDelta = new Vector2(10f, h);
            bars[i] = rt;
        }
        return bars;
    }

    private static readonly float[] EqBase = { 0.4f, 0.9f, 0.65f, 1f, 0.5f };
    private static readonly float[] EqDelay = { 0.2f, 0.5f, 0.1f, 0.7f, 0.35f };

    public static void AnimateEq(RectTransform[] bars, float h)
    {
        if (bars == null) return;
        for (int i = 0; i < bars.Length; i++)
        {
            float ph = Mathf.PingPong((Time.unscaledTime + EqDelay[i]) / 0.9f, 1f);
            float s = Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, ph));
            bars[i].sizeDelta = new Vector2(10f, h * EqBase[i] * s);
        }
    }

    // 깜빡임 (1초 2단계)
    public static bool BlinkOn => (Time.unscaledTime % 1f) < 0.5f;
}
