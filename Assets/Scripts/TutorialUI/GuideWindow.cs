using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;

// 조작 안내 창 (시안 v6 01). 화면 가운데, 뒤를 살짝 어둡게.
// 아무 키나 누르면 그 키가 있는 줄의 마름모가 채워지고 한 줄로 접히며 꺼진다 → "본 안내"로 저장 → 퀘스트 시작.
public class ControlsGuideWindow : MonoBehaviour
{
    private const float W = 883f, PadX = 42f, RowH = 60f, RowGap = 14f;

    private TutorialUiStyle style;
    private Action<AudioClip> play;
    private Image shade;
    private WarnOpen open;
    private RectTransform root;
    private TextMeshProUGUI code, title, footer;
    private PolyShape footerLed;
    private RectTransform[] eq;
    private readonly List<Row> rows = new List<Row>();
    private ControlsGuide guide;
    private float shownAt;
    private float closeAt = -1f;
    private float shadeAlpha;

    private class Row
    {
        public RectTransform root;
        public HoloBox box;
        public PolyShape led;
        public TextMeshProUGUI text, label;
        public List<Key> keys = new List<Key>();
    }

    public bool IsShown => guide != null;

    public static ControlsGuideWindow Build(Transform parent, TutorialUiStyle style, Action<AudioClip> play)
    {
        var go = new GameObject("ControlsGuide", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        HoloUI.Stretch((RectTransform)go.transform);
        var w = go.AddComponent<ControlsGuideWindow>();
        w.style = style;
        w.play = play;

        w.shade = HoloUI.Image("Shade", go.transform, null, new Color(0f, 0f, 0f, 0f));
        HoloUI.Stretch(w.shade.rectTransform);

        var panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(go.transform, false);
        w.root = (RectTransform)panel.transform;
        w.root.anchorMin = w.root.anchorMax = w.root.pivot = new Vector2(0.5f, 0.5f);
        w.root.sizeDelta = new Vector2(W, 400f);
        w.open = WarnOpen.Attach(w.root);
        var c = w.open.Content;

        var plate = WarnUI.AddStretch<WarnPlate>("Plate", c);
        plate.stripeHeight = 13f;
        w.code = WarnUI.Text(c, style.monoFont, "", 24f, WarnColors.Light, spacing: 8f);
        WarnUI.Place(w.code, PadX, 30f, W - 2 * PadX - 100f, 28f);
        w.title = WarnUI.Text(c, style.bodyFont, "", 46f, WarnColors.Text);
        WarnUI.Place(w.title, PadX, 58f, W - 2 * PadX - 100f, 52f);
        w.eq = WarnUI.Eq(c, W - PadX - 70f, 64f, 34f);
        var neon = WarnUI.Add<GradientQuad>("Neon", c);
        WarnUI.Place(neon, PadX, 120f, W - 2 * PadX, 2f);
        neon.top = neon.bottom = WarnColors.Line;
        w.footerLed = WarnUI.Led(c, 0f, 0f, 19f);
        w.footer = WarnUI.Text(c, style.bodyFont, "", 31f, WarnColors.TextSub, TextAlignmentOptions.Right);
        go.SetActive(false);
        return w;
    }

    public void Show(ControlsGuide g)
    {
        guide = g;
        gameObject.SetActive(true);
        code.text = g.Code;
        title.text = g.Title;

        foreach (var r in rows) r.root.gameObject.SetActive(false);
        float y = 140f;
        for (int i = 0; i < g.Rows.Count; i++)
        {
            var data = g.Rows[i];
            var r = GetRow(i);
            r.root.gameObject.SetActive(true);
            HoloUI.Place(r.root, PadX, y, W - 2 * PadX, RowH);
            r.text.text = WarnUI.Keys(data.keys) + "<space=0.6em>" + data.description;
            r.label.text = data.label;
            WarnUI.SetLed(r.led, WarnUI.LedState.Next);
            r.box.lineColor = WarnColors.SlotLine;
            r.box.fillTop = r.box.fillBottom = WarnColors.SlotFill;
            r.box.SetVerticesDirty();
            r.keys.Clear();
            ParseKeys(data.keys, r.keys);
            y += RowH + RowGap;
        }

        footer.text = g.Footer;
        float fw = Mathf.Min(footer.GetPreferredValues(footer.text).x, W - 2 * PadX - 40f);
        WarnUI.Place(footer, W - PadX - fw, y + 2f, fw, 38f);
        WarnUI.Place(footerLed, W - PadX - fw - 32f, y + 12f, 19f, 19f);
        WarnUI.SetLed(footerLed, WarnUI.LedState.Current);
        y += 38f + 26f;
        root.sizeDelta = new Vector2(W, y);

        shownAt = Time.unscaledTime;
        closeAt = -1f;
        open.Open();
        play(style.openSfx);
    }

    private Row GetRow(int i)
    {
        while (rows.Count <= i)
        {
            var r = new Row();
            r.root = HoloUI.Node("Row" + rows.Count, open.Content, 0f, 0f, 10f, RowH);
            r.box = WarnUI.AddStretch<HoloBox>("Slot", r.root);
            r.box.scanColor = Color.clear;
            r.box.border = 1f;
            r.led = WarnUI.Led(r.root, 20f, (RowH - 19f) * 0.5f, 19f);
            r.text = WarnUI.Text(r.root, style.bodyFont, "", 33f, WarnColors.Text);
            HoloUI.Stretch(r.text.rectTransform);
            r.text.rectTransform.offsetMin = new Vector2(56f, 0f);
            r.text.rectTransform.offsetMax = new Vector2(-150f, 0f);
            r.text.alignment = TextAlignmentOptions.Left;
            r.label = WarnUI.Text(r.root, style.monoFont, "", 23f, WarnColors.Light, TextAlignmentOptions.Right, 6f);
            HoloUI.Stretch(r.label.rectTransform);
            r.label.rectTransform.offsetMax = new Vector2(-20f, 0f);
            rows.Add(r);
        }
        return rows[i];
    }

    private void Update()
    {
        if (guide == null)
        {
            shadeAlpha = Mathf.MoveTowards(shadeAlpha, 0f, Time.unscaledDeltaTime * 2f);
            shade.color = new Color(0f, 0f, 0f, shadeAlpha);
            if (shadeAlpha <= 0f && !open.IsShown && !open.IsClosing) gameObject.SetActive(false);
            return;
        }

        shadeAlpha = Mathf.MoveTowards(shadeAlpha, 0.5f, Time.unscaledDeltaTime * 2f);
        shade.color = new Color(0f, 0f, 0f, shadeAlpha);
        WarnUI.AnimateEq(eq, 34f);
        footerLed.enabled = WarnUI.BlinkOn;

        if (closeAt >= 0f)
        {
            if (Time.unscaledTime >= closeAt) Finish();
            return;
        }

        // 켜지는 연출이 끝나기 전에 누른 키는 무시한다 (이동하다가 바로 꺼지지 않게)
        if (Time.unscaledTime - shownAt < open.openTime + 0.2f) return;
        if (HoloPopup.AnyOpen || GamePause.IsPaused) return;
        var kb = Keyboard.current;
        if (kb == null || !kb.anyKey.wasPressedThisFrame) return;

        foreach (var r in rows)
        {
            if (!r.root.gameObject.activeSelf) continue;
            foreach (var k in r.keys)
                if (kb[k].wasPressedThisFrame)
                {
                    WarnUI.SetLed(r.led, WarnUI.LedState.Done);
                    r.box.lineColor = WarnColors.Cur;
                    r.box.fillTop = r.box.fillBottom = WarnColors.SlotCurFill;
                    r.box.SetVerticesDirty();
                }
        }
        play(style.tickSfx ? style.tickSfx : style.openSfx);
        closeAt = Time.unscaledTime + 0.3f;
    }

    private void Finish()
    {
        var g = guide;
        guide = null;
        closeAt = -1f;
        play(style.closeSfx);
        open.Close();
        Progress.CloseControlsGuide(g);
    }

    // 씬이 바뀌면 저장하지 않고 바로 숨긴다
    public void HideNow()
    {
        guide = null;
        closeAt = -1f;
        open.HideNow();
        shadeAlpha = 0f;
        shade.color = Color.clear;
        gameObject.SetActive(false);
    }

    // "{A} {D} / {Left}" → 눌렀을 때 그 줄을 채울 키 목록
    private static void ParseKeys(string text, List<Key> into)
    {
        if (string.IsNullOrEmpty(text)) return;
        int i = 0;
        while ((i = text.IndexOf('{', i)) >= 0)
        {
            int close = text.IndexOf('}', i + 1);
            if (close < 0) break;
            var key = TokenToKey(text.Substring(i + 1, close - i - 1).Trim());
            if (key != Key.None) into.Add(key);
            i = close + 1;
        }
    }

    public static Key TokenToKey(string token)
    {
        switch (token.ToLowerInvariant())
        {
            case "up": return Key.UpArrow;
            case "down": return Key.DownArrow;
            case "left": return Key.LeftArrow;
            case "right": return Key.RightArrow;
            case "esc": return Key.Escape;
            case "enter": return Key.Enter;
            case "space": return Key.Space;
        }
        return Enum.TryParse(token, true, out Key k) ? k : Key.None;
    }
}

// 첫 안내 창 (시안 v6 02). 가리킬 NPC가 있으면 그 오른쪽 위에 뜨고 주황 점선으로 이어진다.
// NPC 범위 안내: F로 말을 걸거나 범위를 벗어나면 꺼진다. 그 밖의 안내: Auto Close 시간·Hide When·F/Space/Enter로 꺼진다.
public class GuideWindow : MonoBehaviour
{
    private const float W = 634f, PadX = 38f;

    private TutorialUiStyle style;
    private Action<AudioClip> play;
    private RectTransform layer;
    private RectTransform root;
    private WarnOpen open;
    private TextMeshProUGUI code, body;
    private GradientQuad neon;
    private DashedLine line;
    private GuideData guide;
    private float shownAt;
    private float outOfRangeFor;

    public GuideData Current => guide;

    public static GuideWindow Build(RectTransform layer, TutorialUiStyle style, Action<AudioClip> play)
    {
        var go = new GameObject("Guide", typeof(RectTransform));
        go.transform.SetParent(layer, false);
        HoloUI.Stretch((RectTransform)go.transform);
        var w = go.AddComponent<GuideWindow>();
        w.style = style;
        w.play = play;
        w.layer = layer;

        w.line = WarnUI.AddStretch<DashedLine>("Line", go.transform);
        w.line.color = WarnColors.Line;

        var panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(go.transform, false);
        w.root = (RectTransform)panel.transform;
        w.root.anchorMin = w.root.anchorMax = new Vector2(0.5f, 0.5f);
        w.root.pivot = Vector2.zero;
        w.root.sizeDelta = new Vector2(W, 200f);
        w.open = WarnOpen.Attach(w.root);
        var c = w.open.Content;
        var plate = WarnUI.AddStretch<WarnPlate>("Plate", c);
        plate.stripeHeight = 13f;
        w.code = WarnUI.Text(c, style.monoFont, "", 24f, WarnColors.Light, spacing: 8f);
        WarnUI.Place(w.code, PadX, 28f, W - 2 * PadX, 28f);
        w.body = WarnUI.Text(c, style.bodyFont, "", 42f, WarnColors.Text);
        w.body.textWrappingMode = TextWrappingModes.Normal;
        w.body.lineSpacing = 12f;
        w.neon = WarnUI.Add<GradientQuad>("Neon", c);
        w.neon.top = w.neon.bottom = WarnColors.Line;
        go.SetActive(false);
        return w;
    }

    public void Show(GuideData g)
    {
        guide = g;
        gameObject.SetActive(true);
        code.text = g.Code;
        body.text = WarnUI.Keys(g.Body);
        float bw = W - 2 * PadX;
        float bh = Mathf.Ceil(body.GetPreferredValues(body.text, bw, 0f).y) + 4f;
        WarnUI.Place(body, PadX, 64f, bw, bh);
        WarnUI.Place(neon, PadX, 64f + bh + 14f, bw, 4f);
        root.sizeDelta = new Vector2(W, 64f + bh + 14f + 4f + 22f);
        shownAt = Time.unscaledTime;
        outOfRangeFor = 0f;
        line.enabled = false;
        open.Open();
        play(style.openSfx);
    }

    // 안내를 내린다. save = "본 안내"로 저장할지 (Progress.CloseGuide)
    public void Close(bool save)
    {
        if (guide == null) return;
        var g = guide;
        guide = null;
        line.enabled = false;
        play(style.closeSfx);
        open.Close(() => gameObject.SetActive(false));
        if (save) Progress.CloseGuide(g);
    }

    public void HideNow()
    {
        guide = null;
        open.HideNow();
        gameObject.SetActive(false);
    }

    // HUD가 매 프레임 부른다. npc = 가리킬 NPC (없으면 null), toLocal = 월드 → 이 레이어 좌표
    public void Tick(NpcInteract npc, Vector2? npcPoint, bool talking)
    {
        if (guide == null) return;

        // 꺼질 조건
        if (guide.When == GuideData.Trigger.NpcRange)
        {
            if (talking)
            {
                // F로 말을 걸었다: 대화 화면에 가려지므로 소리 없이 바로 접고 저장
                var g = guide;
                guide = null;
                line.enabled = false;
                open.HideNow();
                gameObject.SetActive(false);
                Progress.CloseGuide(g);
                return;
            }
            bool inRange = npc && npc.CurrentMark == NpcInteract.Mark.Talk;
            outOfRangeFor = inRange ? 0f : outOfRangeFor + Time.unscaledDeltaTime;
            if (outOfRangeFor > 0.4f && Time.unscaledTime - shownAt > 0.8f)
            {
                Close(true);
                return;
            }
        }
        else
        {
            var kb = Keyboard.current;
            bool pressed = kb != null && Time.unscaledTime - shownAt > 1f &&
                           (kb.fKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame);
            if (pressed || talking)
            {
                Close(true);
                return;
            }
        }
        if (guide.AutoCloseSeconds > 0f && Time.unscaledTime - shownAt >= guide.AutoCloseSeconds)
        {
            Close(true);
            return;
        }

        // 자리 잡기: NPC 머리 오른쪽 위 / 없으면 화면 위 가운데
        var half = layer.rect.size * 0.5f;
        var size = root.sizeDelta;
        Vector2 pos;
        if (npcPoint.HasValue)
        {
            var p = npcPoint.Value;
            pos = p + new Vector2(150f, 110f);
            pos.x = Mathf.Clamp(pos.x, -half.x + 30f, half.x - size.x - 30f);
            pos.y = Mathf.Clamp(pos.y, -half.y + 30f, half.y - size.y - 30f);
            var start = new Vector2(pos.x, pos.y + 20f);
            var mid = new Vector2(Mathf.Lerp(p.x, pos.x, 0.45f), p.y);
            line.SetPoints(start, mid, p);
            line.enabled = open.IsShown && Time.unscaledTime - shownAt > open.openTime * 0.7f;
        }
        else
        {
            pos = new Vector2(-size.x * 0.5f, half.y - 150f - size.y);
            line.enabled = false;
        }
        root.anchoredPosition = pos;
    }
}
