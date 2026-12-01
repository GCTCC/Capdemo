using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 맵 위에 붙어 다니는 표시 (시안 v6 03·04·05). 화면 UI로 그리고 매 프레임 월드 위치를 따라간다.
//   NPC 머리 위: 가까이+대화 가능 = [F 대화] / 새 퀘스트 = 노란 마름모 ! / 새 대화 = 빨간 말풍선 •••  (NpcInteract.CurrentMark)
//   목표 지점: ▼ 이름 · 남은 거리 (Progress.TryGetGuidePoint)
//   포탈: 문(↑/W로 들어가는 문)에 앰버 빛, 가까이 가면 행선지 이름표. 잠긴 문은 빛 없이 잠김 문구
public class WorldMarkers : MonoBehaviour
{
    private TutorialUiStyle style;
    private RectTransform layer;
    private Camera cam;
    private readonly List<NpcView> npcs = new List<NpcView>();
    private readonly List<PortalView> portals = new List<PortalView>();
    private RectTransform targetMark;
    private TextMeshProUGUI targetText;
    private float nextScan;
    private string keyLabelF = "F";

    private class NpcView
    {
        public NpcInteract npc;
        public float headOffset; // transform 위치에서 머리 위까지 (유닛)
        public RectTransform talk, quest, chat;
    }

    private class PortalView
    {
        public MapPortal portal;
        public Bounds bounds;
        public GradientQuad beam;
        public RectTransform label;
        public TextMeshProUGUI name, action;
        public CanvasGroup labelGroup;
        public float open; // 이름표 펼침 0~1
    }

    public static WorldMarkers Build(RectTransform layer, TutorialUiStyle style)
    {
        var go = new GameObject("WorldMarkers", typeof(RectTransform));
        go.transform.SetParent(layer, false);
        HoloUI.Stretch((RectTransform)go.transform);
        var m = go.AddComponent<WorldMarkers>();
        m.style = style;
        m.layer = (RectTransform)go.transform;
        m.BuildTargetMark();
        return m;
    }

    // 씬이 바뀌면 다시 찾는다
    public void Clear()
    {
        foreach (var v in npcs)
        {
            if (v.talk) Destroy(v.talk.gameObject);
            if (v.quest) Destroy(v.quest.gameObject);
            if (v.chat) Destroy(v.chat.gameObject);
        }
        npcs.Clear();
        foreach (var p in portals)
        {
            if (p.beam) Destroy(p.beam.gameObject);
            if (p.label) Destroy(p.label.gameObject);
        }
        portals.Clear();
        cam = null;
        nextScan = 0f;
        if (targetMark) targetMark.gameObject.SetActive(false);
        var keys = Progress.Catalog ? Progress.Catalog.KeyIcons : null;
        var f = keys ? keys.Find("F") : null;
        keyLabelF = f != null && !string.IsNullOrEmpty(f.label) ? f.label : "F";
    }

    public void Tick(PlayerController2D player)
    {
        if (!cam || !cam.isActiveAndEnabled) cam = Camera.main;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 1f;
            Scan();
        }
        if (!cam) return;
        float bob = Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.8f) * 6f;

        // NPC
        if (style.npcMarks)
            foreach (var v in npcs)
            {
                if (!v.npc || !v.npc.isActiveAndEnabled)
                {
                    Show(v, NpcInteract.Mark.None, Vector2.zero);
                    continue;
                }
                var mark = v.npc.CurrentMark;
                if (mark == NpcInteract.Mark.None || !ToLocal(v.npc.transform.position + Vector3.up * v.headOffset, out var p))
                {
                    Show(v, NpcInteract.Mark.None, Vector2.zero);
                    continue;
                }
                Show(v, mark, p + new Vector2(0f, bob));
            }

        // 포탈
        foreach (var pv in portals) TickPortal(pv, player);

        // 목표 지점
        Vector3 world = default;
        string text = null;
        Vector2 tp = default;
        bool showTarget = player && Progress.TryGetGuidePoint(player.transform.position, out world, out text)
                          && ToLocal(world, out tp);
        if (showTarget)
        {
            targetMark.gameObject.SetActive(true);
            targetText.text = "▼ " + text;
            float w = targetText.GetPreferredValues(targetText.text).x + 44f;
            targetMark.sizeDelta = new Vector2(w, 50f);
            targetMark.anchoredPosition = tp + new Vector2(0f, 40f + bob);
        }
        else if (targetMark.gameObject.activeSelf) targetMark.gameObject.SetActive(false);
    }

    public void HideAll()
    {
        foreach (var v in npcs) Show(v, NpcInteract.Mark.None, Vector2.zero);
        foreach (var p in portals)
        {
            if (p.beam) p.beam.gameObject.SetActive(false);
            if (p.label) p.label.gameObject.SetActive(false);
        }
        if (targetMark) targetMark.gameObject.SetActive(false);
    }

    private bool ToLocal(Vector3 world, out Vector2 local)
    {
        local = Vector2.zero;
        var sp = cam.WorldToScreenPoint(world);
        if (sp.z < 0f) return false;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, sp, null, out local);
    }

    private void Scan()
    {
        var found = FindObjectsByType<NpcInteract>(FindObjectsSortMode.None);
        foreach (var npc in found)
        {
            bool known = false;
            foreach (var v in npcs) if (v.npc == npc) { known = true; break; }
            if (known) continue;
            npcs.Add(new NpcView { npc = npc, headOffset = HeadOffset(npc.transform) + style.npcMarkHeight });
        }
        foreach (var portal in MapPortal.All)
        {
            bool known = false;
            foreach (var p in portals) if (p.portal == portal) { known = true; break; }
            if (known || !portal) continue;
            portals.Add(BuildPortal(portal));
        }
    }

    // 그림(SpriteRenderer) 윗변까지의 높이. 그림이 없으면 콜라이더
    private static float HeadOffset(Transform t)
    {
        float top = float.MinValue;
        foreach (var r in t.GetComponentsInChildren<SpriteRenderer>())
            if (r.enabled && r.sprite) top = Mathf.Max(top, r.bounds.max.y);
        if (top == float.MinValue)
        {
            var col = t.GetComponent<Collider2D>();
            top = col ? col.bounds.max.y : t.position.y + 2f;
        }
        return top - t.position.y;
    }

    // ── NPC 표시 ──

    private void Show(NpcView v, NpcInteract.Mark mark, Vector2 p)
    {
        Toggle(ref v.talk, mark == NpcInteract.Mark.Talk, BuildTalk, p);
        Toggle(ref v.quest, mark == NpcInteract.Mark.NewQuest, BuildQuest, p);
        Toggle(ref v.chat, mark == NpcInteract.Mark.NewDialogue, BuildChat, p);
    }

    private void Toggle(ref RectTransform rt, bool on, System.Func<RectTransform> build, Vector2 p)
    {
        if (!on)
        {
            if (rt && rt.gameObject.activeSelf) rt.gameObject.SetActive(false);
            return;
        }
        if (!rt) rt = build();
        if (!rt.gameObject.activeSelf) rt.gameObject.SetActive(true);
        rt.anchoredPosition = p;
    }

    private RectTransform NewMarker(string name, float w, float h)
    {
        var rt = HoloUI.Node(name, layer, 0f, 0f, w, h);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0f); // 아래 가운데가 머리 위에 닿는다
        return rt;
    }

    // [F] 대화 : 어두운 이름표 + 두 모서리 꺾쇠 + AUTO 버튼 모양 키
    private RectTransform BuildTalk()
    {
        var label = "대화";
        var text = WarnUI.Text(layer, style.bodyFont, label, 38f, new Color(0.93f, 0.93f, 1f));
        float tw = text.GetPreferredValues(label).x;
        float w = 17f + 50f + 15f + tw + 27f, h = 62f;
        var rt = NewMarker("TalkMark", w, h);
        HoloUI.Image("Bg", rt, null, WarnColors.PromptBg).rectTransform.Fill();
        var br = WarnUI.AddStretch<Brackets>("Corners", rt);
        br.length = 27f;
        br.thickness = 3f;
        br.color = WarnColors.PromptLine;
        var key = HoloUI.Image("Key", rt, null, WarnColors.KeyBg);
        WarnUI.Place(key, 17f, 6f, 50f, 50f);
        var k = WarnUI.Text(key.transform, style.monoFont, keyLabelF, 29f, WarnColors.KeyText, TextAlignmentOptions.Center);
        HoloUI.Stretch(k.rectTransform);
        text.transform.SetParent(rt, false);
        WarnUI.Place(text, 17f + 50f + 15f, 0f, tw + 4f, h);
        text.alignment = TextAlignmentOptions.Left;
        return rt;
    }

    // 새 퀘스트 : 노란 경고 마름모 안에 !
    private RectTransform BuildQuest()
    {
        var rt = NewMarker("QuestMark", 66f, 66f);
        var outer = WarnUI.AddStretch<PolyShape>("Outer", rt);
        outer.color = WarnColors.Quest;
        var inner = WarnUI.AddStretch<PolyShape>("Inner", rt);
        inner.color = WarnColors.QuestInner;
        inner.rectTransform.offsetMin = new Vector2(7f, 7f);
        inner.rectTransform.offsetMax = new Vector2(-7f, -7f);
        var t = WarnUI.Text(rt, style.bodyFont, "!", 42f, WarnColors.Quest, TextAlignmentOptions.Center);
        HoloUI.Stretch(t.rectTransform);
        return rt;
    }

    // 새 대화 : 빨간 말풍선 안에 •••
    private RectTransform BuildChat()
    {
        var rt = NewMarker("ChatMark", 81f, 58f);
        var bg = HoloUI.Image("Bg", rt, null, WarnColors.Talk);
        bg.rectTransform.Fill();
        var inner = HoloUI.Image("Inner", rt, null, WarnColors.QuestInner);
        inner.rectTransform.Fill();
        inner.rectTransform.offsetMin = new Vector2(7f, 7f);
        inner.rectTransform.offsetMax = new Vector2(-7f, -7f);
        var tail = WarnUI.Add<PolyShape>("Tail", rt);
        tail.SetPoints(PolyShape.TailDownLeft);
        tail.color = WarnColors.Talk;
        var trt = tail.rectTransform;
        trt.anchorMin = trt.anchorMax = new Vector2(0f, 0f);
        trt.pivot = new Vector2(0f, 1f);
        trt.anchoredPosition = new Vector2(24f, 0f);
        trt.sizeDelta = new Vector2(19f, 15f);
        var t = WarnUI.Text(rt, style.bodyFont, "•••", 38f, WarnColors.TalkDots, TextAlignmentOptions.Center, -4f);
        HoloUI.Stretch(t.rectTransform);
        return rt;
    }

    // ── 목표 지점 ──

    private void BuildTargetMark()
    {
        targetMark = NewMarker("TargetMark", 200f, 50f);
        HoloUI.Image("Bg", targetMark, null, WarnColors.PromptBg).rectTransform.Fill();
        var br = WarnUI.AddStretch<Brackets>("Corners", targetMark);
        br.length = 24f;
        br.thickness = 3f;
        br.color = WarnColors.PromptLine;
        targetText = WarnUI.Text(targetMark, style.bodyFont, "", 32f, new Color(0.93f, 0.93f, 1f), TextAlignmentOptions.Center);
        HoloUI.Stretch(targetText.rectTransform);
        targetMark.gameObject.SetActive(false);
    }

    // ── 포탈 ──

    private PortalView BuildPortal(MapPortal portal)
    {
        var v = new PortalView { portal = portal };
        var col = portal.GetComponent<Collider2D>();
        v.bounds = col ? col.bounds : new Bounds(portal.transform.position, new Vector3(1.5f, 3f, 0f));

        if (portal.NeedKey)
        {
            v.beam = WarnUI.Add<GradientQuad>("PortalBeam", layer);
            v.beam.top = new Color(1f, 190 / 255f, 110 / 255f, 0f);
            v.beam.bottom = new Color(1f, 190 / 255f, 110 / 255f, 0.42f);
            v.beam.rectTransform.anchorMin = v.beam.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            v.beam.rectTransform.pivot = new Vector2(0.5f, 0f);
            v.beam.transform.SetAsFirstSibling();
        }

        // 이름표: 작은 코드 / 행선지 / 키 + 들어가기
        v.label = HoloUI.Node("PortalLabel", layer, 0f, 0f, 300f, 150f);
        v.label.anchorMin = v.label.anchorMax = new Vector2(0.5f, 0.5f);
        v.label.pivot = new Vector2(0f, 0.5f);
        v.labelGroup = v.label.gameObject.AddComponent<CanvasGroup>();
        HoloUI.Image("Bg", v.label, null, WarnColors.PromptBg).rectTransform.Fill();
        var br = WarnUI.AddStretch<Brackets>("Corners", v.label);
        br.length = 31f;
        br.thickness = 3f;
        br.color = WarnColors.PromptLine;
        var codeText = WarnUI.Text(v.label, style.monoFont, style.portalCode, 23f, WarnColors.PromptLine, spacing: 4f);
        WarnUI.Place(codeText, 27f, 16f, 600f, 28f);
        v.name = WarnUI.Text(v.label, style.bodyFont, portal.Label, 46f, new Color(0.9f, 0.95f, 0.94f));
        WarnUI.Place(v.name, 27f, 44f, 600f, 54f);
        v.action = WarnUI.Text(v.label, style.bodyFont, "", 33f, new Color(0.9f, 0.95f, 0.94f));
        WarnUI.Place(v.action, 27f, 100f, 600f, 40f);
        // 문을 가리키는 짧은 연결선
        var lineImg = WarnUI.Add<DashedLine>("Link", v.label);
        lineImg.rectTransform.anchorMin = lineImg.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        lineImg.rectTransform.sizeDelta = Vector2.zero;
        lineImg.dash = 100f;
        lineImg.gap = 0f;
        lineImg.width = 3f;
        lineImg.endDot = 11f;
        lineImg.color = WarnColors.PromptLine;
        lineImg.SetPoints(Vector2.zero, new Vector2(-56f, -30f));
        v.label.gameObject.SetActive(false);
        return v;
    }

    private void TickPortal(PortalView v, PlayerController2D player)
    {
        if (!v.portal || !v.portal.isActiveAndEnabled)
        {
            if (v.beam) v.beam.gameObject.SetActive(false);
            if (v.label) v.label.gameObject.SetActive(false);
            return;
        }
        bool open = v.portal.IsOpen;

        // 빛 기둥 (열린 문만, 은은하게 숨쉬기)
        if (v.beam)
        {
            Vector2 bl = default, tr = default;
            bool beamOn = open && ToLocal(new Vector3(v.bounds.min.x, v.bounds.min.y), out bl)
                          && ToLocal(new Vector3(v.bounds.max.x, v.bounds.max.y), out tr);
            if (beamOn)
            {
                var rt = v.beam.rectTransform;
                rt.anchoredPosition = new Vector2((bl.x + tr.x) * 0.5f, bl.y);
                rt.sizeDelta = new Vector2(Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y));
                float glow = Mathf.Lerp(0.55f, 1f, (Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / 2.4f) + 1f) * 0.5f);
                v.beam.color = new Color(1f, 1f, 1f, glow);
            }
            if (v.beam.gameObject.activeSelf != beamOn) v.beam.gameObject.SetActive(beamOn);
        }

        // 이름표: 가까이 가면 펼침
        bool near = player && Mathf.Abs(player.transform.position.x - v.portal.transform.position.x) <= style.portalLabelDistance;
        v.open = Mathf.MoveTowards(v.open, near ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        Vector2 lp = default;
        bool show = v.open > 0f && ToLocal(v.portal.MarkerPosition, out lp);
        if (!show)
        {
            if (v.label.gameObject.activeSelf) v.label.gameObject.SetActive(false);
            return;
        }
        if (!v.label.gameObject.activeSelf) v.label.gameObject.SetActive(true);

        v.name.text = v.portal.Label;
        if (!open) v.action.text = "<color=#FF8A8A>" + v.portal.LockedText + "</color>";
        else if (v.portal.NeedKey) v.action.text = WarnUI.Keys("{W} {Up}", true) + "<space=0.4em>" + v.portal.ButtonText;
        else v.action.text = v.portal.ButtonText;
        float w = Mathf.Max(v.name.GetPreferredValues(v.name.text).x, v.action.GetPreferredValues(v.action.text).x, 160f) + 62f;
        v.label.sizeDelta = new Vector2(w, 154f);
        v.label.anchoredPosition = lp + new Vector2(70f, 30f + Mathf.Sin(Time.unscaledTime * Mathf.PI * 2f / 1.8f) * 6f);
        v.labelGroup.alpha = v.open;
        v.label.localScale = new Vector3(1f, Mathf.Lerp(0.05f, 1f, v.open), 1f);
    }
}

static class RectFillExtension
{
    public static void Fill(this RectTransform rt) => HoloUI.Stretch(rt);
}
