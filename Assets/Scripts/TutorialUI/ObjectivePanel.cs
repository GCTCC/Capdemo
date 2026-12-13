using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 좌상단 목표 패널 (시안 v6 04, 2026-12-13 퀘스트 HUD 시안 "작게"로 줄임). 주황 경고 홀로그램.
//   끝난 단계: 마름모 채움 + 줄 그음 (최근 2개까지)
//   지금 단계: 밝은 마름모 깜빡
//   다음 단계: 흐린 "???" (퀘스트의 Unknown Text)
// 퀘스트·단계가 바뀌면 접혔다가 다시 켜진다. 진행 중인 퀘스트가 없으면 꺼진다.
public class ObjectivePanel : MonoBehaviour
{
    private const float W = 375f, PadX = 18f, RowH = 30f, RowGap = 6f, Top = 58f;
    private const int MaxDone = 2;

    private TutorialUiStyle style;
    private Action<AudioClip> play;
    private RectTransform root;
    private WarnOpen open;
    private TextMeshProUGUI title;
    private RectTransform[] eq;
    private readonly List<Row> rows = new List<Row>();
    private PolyShape currentLed;
    private string shownKey = "";
    private bool pendingReopen;

    private class Row
    {
        public RectTransform root;
        public HoloBox box;
        public PolyShape led;
        public TextMeshProUGUI text;
    }

    public static ObjectivePanel Build(Transform parent, TutorialUiStyle style, Action<AudioClip> play)
    {
        var go = new GameObject("Objective", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var p = go.AddComponent<ObjectivePanel>();
        p.style = style;
        p.play = play;
        p.root = (RectTransform)go.transform;
        HoloUI.Place(p.root, 40f, 36f, W, 140f);
        p.open = WarnOpen.Attach(p.root);
        var c = p.open.Content;
        var plate = WarnUI.AddStretch<WarnPlate>("Plate", c);
        plate.stripeHeight = 7f;
        plate.cut = 17f;
        p.title = WarnUI.Text(c, style.bodyFont, "", 23f, WarnColors.Text);
        WarnUI.Place(p.title, PadX, 15f, W - 2 * PadX - 50f, 28f);
        // EQ 막대는 원래 크기로 만들고 묶음째 줄인다
        var eqRoot = HoloUI.Node("EqRoot", c, W - PadX - 39f, 17f, 70f, 30f);
        eqRoot.localScale = new Vector3(0.55f, 0.55f, 1f);
        p.eq = WarnUI.Eq(eqRoot, 0f, 0f, 30f);
        var neon = WarnUI.Add<GradientQuad>("Neon", c);
        WarnUI.Place(neon, PadX, 48f, W - 2 * PadX, 2f);
        neon.top = neon.bottom = WarnColors.Line;
        return p;
    }

    // 지금 퀘스트를 다시 그린다. reopen = 단계가 바뀌어 지직 다시 켜질지
    public void Refresh(bool reopen)
    {
        var quest = Progress.ActiveQuest;
        string key = quest ? quest.Id + "#" + Progress.ActiveStepIndex : "";
        if (!quest)
        {
            shownKey = "";
            if (open.IsShown) open.Close();
            return;
        }

        bool changed = key != shownKey;
        if (open.IsShown && changed && reopen)
        {
            // 끝난 단계 마름모를 먼저 채운 것처럼 보이게 소리 → 접기 → 새 내용으로 켜기
            pendingReopen = true;
            play(style.tickSfx ? style.tickSfx : style.openSfx);
            open.Close(() =>
            {
                pendingReopen = false;
                Fill(Progress.ActiveQuest);
                if (Progress.ActiveQuest) Open();
            });
            shownKey = key;
            return;
        }
        if (pendingReopen) return;
        Fill(quest);
        shownKey = key;
        if (!open.IsShown) Open();
    }

    private void Open()
    {
        open.Open();
        play(style.openSfx);
    }

    public void HideNow()
    {
        pendingReopen = false;
        open.HideNow();
        shownKey = "";
    }

    private void Fill(QuestData quest)
    {
        if (!quest) return;
        title.text = string.IsNullOrEmpty(quest.PanelTitle) ? "현재 목표" : quest.PanelTitle;
        int cur = Progress.ActiveStepIndex;
        int n = 0;
        currentLed = null;
        for (int i = Mathf.Max(0, cur - MaxDone); i < cur; i++)
            SetRow(n++, Strike(Fmt(quest.GetStep(i)?.text)), WarnUI.LedState.Done);
        var step = quest.GetStep(cur);
        if (step != null)
        {
            var r = SetRow(n++, Fmt(step.text), WarnUI.LedState.Current);
            currentLed = r.led;
        }
        if (quest.GetStep(cur + 1) != null)
            SetRow(n++, string.IsNullOrEmpty(quest.UnknownText) ? "???" : quest.UnknownText, WarnUI.LedState.Next);
        for (int i = n; i < rows.Count; i++) rows[i].root.gameObject.SetActive(false);
        root.sizeDelta = new Vector2(W, Top + n * (RowH + RowGap) - RowGap + 14f);
    }

    private static string Fmt(string s) => WarnUI.Keys(s ?? "");
    private static string Strike(string s) => "<s>" + s + "</s>";

    private Row SetRow(int i, string text, WarnUI.LedState state)
    {
        while (rows.Count <= i)
        {
            var nr = new Row();
            nr.root = HoloUI.Node("Row" + rows.Count, open.Content, 0f, 0f, 10f, RowH);
            nr.box = WarnUI.AddStretch<HoloBox>("Slot", nr.root);
            nr.box.scanColor = Color.clear;
            nr.box.border = 1f;
            nr.led = WarnUI.Led(nr.root, 11f, (RowH - 10f) * 0.5f, 10f);
            nr.text = WarnUI.Text(nr.root, style.bodyFont, "", 18f, WarnColors.Text);
            HoloUI.Stretch(nr.text.rectTransform);
            nr.text.rectTransform.offsetMin = new Vector2(30f, 0f);
            nr.text.rectTransform.offsetMax = new Vector2(-8f, 0f);
            nr.text.overflowMode = TextOverflowModes.Ellipsis;
            rows.Add(nr);
        }
        var r = rows[i];
        r.root.gameObject.SetActive(true);
        HoloUI.Place(r.root, PadX, Top + i * (RowH + RowGap), W - 2 * PadX, RowH);
        r.text.text = text;
        WarnUI.SetLed(r.led, state);
        r.led.enabled = true;
        bool cur = state == WarnUI.LedState.Current;
        r.text.fontSize = cur ? 19.5f : 18f;
        r.text.color = state == WarnUI.LedState.Done ? new Color(WarnColors.Done.r, WarnColors.Done.g, WarnColors.Done.b, 0.75f) : WarnColors.Text;
        r.box.lineColor = cur ? WarnColors.Cur : WarnColors.SlotLine;
        r.box.fillTop = r.box.fillBottom = cur ? WarnColors.SlotCurFill : WarnColors.SlotFill;
        r.box.color = state == WarnUI.LedState.Next ? new Color(1f, 1f, 1f, 0.45f) : Color.white;
        if (state == WarnUI.LedState.Next) r.text.color = new Color(WarnColors.Text.r, WarnColors.Text.g, WarnColors.Text.b, 0.45f);
        r.box.SetVerticesDirty();
        return r;
    }

    private void Update()
    {
        if (!open.IsShown) return;
        WarnUI.AnimateEq(eq, 30f);
        if (currentLed) currentLed.enabled = WarnUI.BlinkOn;
    }
}
