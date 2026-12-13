using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// 시간이 흐른 걸 보여 주는 검은 화면 카드 ("다음날" / "AM 2:00").
// StoryBeat의 '시간 카드' 칸이 부른다. 씬에 미리 놓을 필요 없이 그때그때 화면 위에 만들어진다.
//   검은 화면(스토리가 검게 끝난 상태에서 바로 덮거나, 맵에서 서서히 어두워짐)
//   → 위 줄이 서서히 → 큰 시간이 한 글자씩 → 잠깐 멈춤 → 글자 사라짐 → 맵으로 밝아짐(keepBlack이면 검은 채로 끝)
public class TimeCard : MonoBehaviour
{
    // 맵용 스토리 화면(950)보다 위, ScreenFader(1000)보다 아래
    const int SortingOrder = 960;

    static readonly Color SubColor = Hex("A3EBD6");
    static readonly Color TimeColor = Hex("EFFFFA");

    CanvasGroup black, texts;
    TMP_Text sub, time;
    string timeText;

    // sub: 위 작은 줄 (비워도 됨), timeLabel: 큰 글씨. instantBlack이면 처음부터 검은 화면(스토리가 검게 끝났을 때)
    public static IEnumerator Play(string subLabel, string timeLabel, float hold, bool instantBlack, bool keepBlack)
    {
        var go = new GameObject("Time Card");
        var card = go.AddComponent<TimeCard>();
        card.Build(subLabel, timeLabel);
        yield return card.Run(hold, instantBlack, keepBlack);
        if (!keepBlack) Destroy(go);
    }

    IEnumerator Run(float hold, bool instantBlack, bool keepBlack)
    {
        black.alpha = instantBlack ? 1f : 0f;
        texts.alpha = 1f;
        sub.alpha = 0f;
        time.maxVisibleCharacters = 0;

        if (!instantBlack) yield return Fade(black, 0f, 1f, 0.6f);
        yield return Wait(0.35f);

        // 위 줄이 서서히
        if (!string.IsNullOrEmpty(sub.text))
        {
            for (float t = 0f; t < 0.5f; t += GamePause.Delta)
            {
                sub.alpha = t / 0.5f;
                yield return null;
            }
            sub.alpha = 1f;
            yield return Wait(0.25f);
        }

        // 큰 시간이 한 글자씩 (글자마다 살짝 깜빡)
        int count = timeText.Length;
        for (int i = 1; i <= count; i++)
        {
            time.maxVisibleCharacters = i;
            time.alpha = 0.55f;
            yield return Wait(0.03f);
            time.alpha = 1f;
            yield return Wait(char.IsWhiteSpace(timeText[i - 1]) ? 0.04f : 0.09f);
        }

        yield return Wait(hold);
        yield return Fade(texts, 1f, 0f, 0.5f);
        if (keepBlack) yield break;
        yield return Wait(0.2f);
        yield return Fade(black, 1f, 0f, 0.8f);
    }

    void Build(string subLabel, string timeLabel)
    {
        timeText = timeLabel ?? "";

        TMP_FontAsset ko = null;
        Font latin = null;
#if UNITY_EDITOR
        ko = UnityEditor.AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Art/Fonts/경기천년제목_Bold SDF.asset");
        latin = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Fonts/IngameV2/Oxanium-Bold.ttf");
#endif
        if (!ko)
        {
            var any = FindAnyObjectByType<TextMeshProUGUI>(FindObjectsInactive.Include);
            ko = any ? any.font : TMP_Settings.defaultFontAsset;
        }
        var en = LatinFont(latin, ko);

        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = SortingOrder;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        var bg = new GameObject("Black", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        bg.transform.SetParent(transform, false);
        Stretch((RectTransform)bg.transform);
        var img = bg.GetComponent<Image>();
        img.color = Color.black;
        img.raycastTarget = true; // 카드가 떠 있는 동안 뒤 클릭 막기
        black = bg.GetComponent<CanvasGroup>();

        var group = new GameObject("Texts", typeof(RectTransform), typeof(CanvasGroup));
        group.transform.SetParent(bg.transform, false);
        Stretch((RectTransform)group.transform);
        texts = group.GetComponent<CanvasGroup>();

        sub = Txt(group.transform, subLabel ?? "", new Vector2(0f, 70f), 40f, SubColor, ko);
        sub.characterSpacing = 8f;
        time = Txt(group.transform, timeText, new Vector2(0f, -20f), 112f, TimeColor, en);
        time.characterSpacing = 6f;

        // 큰 글씨 아래 얇은 선
        var line = new GameObject("Line", typeof(RectTransform), typeof(Image));
        line.transform.SetParent(group.transform, false);
        var lrt = (RectTransform)line.transform;
        lrt.anchorMin = lrt.anchorMax = lrt.pivot = new Vector2(0.5f, 0.5f);
        lrt.sizeDelta = new Vector2(260f, 2f);
        lrt.anchoredPosition = new Vector2(0f, -100f);
        var limg = line.GetComponent<Image>();
        limg.color = new Color(SubColor.r, SubColor.g, SubColor.b, 0.35f);
        limg.raycastTarget = false;
    }

    static IEnumerator Fade(CanvasGroup g, float from, float to, float duration)
    {
        for (float t = 0f; t < duration; t += GamePause.Delta)
        {
            g.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }
        g.alpha = to;
    }

    static IEnumerator Wait(float seconds)
    {
        for (float t = 0f; t < seconds; t += GamePause.Delta) yield return null;
    }

    static TMP_Text Txt(Transform parent, string text, Vector2 pos, float size, Color color, TMP_FontAsset font)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(1600f, size * 1.4f);
        rt.anchoredPosition = pos;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.richText = false;
        t.raycastTarget = false;
        return t;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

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
