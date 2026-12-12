using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 곡 선택 v2 배경: 고른 곡의 재킷을 화면 가득 깔고 흐리게·어둡게 누른다 (시안 v11 "재킷 흐림 · 약하게").
// 곡 선택 씬의 Background(골목 그림 Image) 오브젝트에 붙인다. 켜져 있으면 골목 그림을 끄고, 끄면(Use Jacket 해제) 원래대로.
// 흐림은 셰이더 없이: 재킷을 GPU에서 아주 작게 줄였다가 화면 크기로 늘려 보여 준다. 곡마다 한 번만 만들고 기억해 둔다.
// SongSelectHoloController가 곡을 고를 때 Show(재킷)를 부른다. 곡이 바뀌면 Fade Time 동안 새 재킷이 서서히 덮는다.
public class SongSelectJacketBackground : MonoBehaviour
{
    [Tooltip("끄면 원래 배경 그림(골목)을 그대로 쓴다")]
    [SerializeField] private bool useJacket = true;
    [Tooltip("재킷을 깔 때 끌 원래 배경 그림. 비우면 이 오브젝트의 Image")]
    [SerializeField] private Graphic originalBackground;

    [Header("흐림·밝기 (시안 '약하게')")]
    [Tooltip("재킷을 이 크기(px)까지 줄였다가 늘린다. 작을수록 더 흐리다 (약하게 ≈ 40, 진하게 ≈ 20)")]
    [SerializeField, Range(8, 128)] private int blurSize = 40;
    [Tooltip("재킷 밝기 (1 = 원래 밝기)")]
    [SerializeField, Range(0f, 1f)] private float brightness = 0.55f;
    [Tooltip("화면보다 조금 크게 깔아 가장자리 흐림 경계가 안 보이게")]
    [SerializeField, Range(1f, 1.3f)] private float overscan = 1.08f;

    [Header("덧칠")]
    [Tooltip("옅은 민트 톤 (알파가 세기)")]
    [SerializeField] private Color tint = new Color(0.50f, 0.91f, 0.81f, 0.05f);
    [Tooltip("가장자리를 어둡게 하는 정도")]
    [SerializeField, Range(0f, 1f)] private float vignette = 0.75f;
    [Tooltip("가로 주사선 진하기")]
    [SerializeField, Range(0f, 0.5f)] private float scanlines = 0.18f;

    [Header("바뀔 때")]
    [SerializeField, Min(0f)] private float fadeTime = 0.6f;

    private RawImage layerA, layerB, front;
    private Image tintImg;
    private RawImage vignetteImg, scanImg;
    private Coroutine fade;
    private Texture current;
    private readonly Dictionary<Texture, RenderTexture> cache = new Dictionary<Texture, RenderTexture>();
    private bool built;

    private void Awake()
    {
        if (!originalBackground) originalBackground = GetComponent<Image>();
        if (useJacket) Build();
    }

    private void OnDestroy()
    {
        foreach (var rt in cache.Values)
            if (rt) { rt.Release(); Destroy(rt); }
        cache.Clear();
    }

    // 고른 곡의 재킷. null이면 그대로 둔다
    public void Show(Texture jacket)
    {
        if (!useJacket || !jacket || jacket == current) return;
        if (!built) Build();
        current = jacket;
        var blurred = Blurred(jacket);
        var back = front == layerA ? layerB : layerA;
        back.texture = blurred;
        FitUv(back);
        back.transform.SetSiblingIndex(front ? front.transform.GetSiblingIndex() + 1 : 0);
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeIn(back, front));
        front = back;
    }

    private IEnumerator FadeIn(RawImage incoming, RawImage outgoing)
    {
        bool firstShow = !outgoing || outgoing.color.a <= 0f;
        float time = firstShow ? 0f : fadeTime;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            SetAlpha(incoming, Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        SetAlpha(incoming, 1f);
        if (outgoing && outgoing != incoming) SetAlpha(outgoing, 0f);
        fade = null;
    }

    private void SetAlpha(RawImage img, float a) => img.color = new Color(brightness, brightness, brightness, a);

    // ── 만들기 ──
    private void Build()
    {
        built = true;
        if (originalBackground) originalBackground.enabled = false;

        layerA = NewRaw("Jacket A");
        layerB = NewRaw("Jacket B");
        foreach (var l in new[] { layerA, layerB })
        {
            l.rectTransform.localScale = Vector3.one * overscan;
            SetAlpha(l, 0f);
        }

        var tintGo = new GameObject("Tint", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        tintGo.transform.SetParent(transform, false);
        tintImg = tintGo.GetComponent<Image>();
        tintImg.color = tint;
        tintImg.raycastTarget = false;
        Stretch(tintImg.rectTransform);

        vignetteImg = NewRaw("Vignette");
        vignetteImg.texture = VignetteTexture();
        vignetteImg.color = new Color(0.008f, 0.03f, 0.03f, vignette);

        scanImg = NewRaw("Scanlines");
        scanImg.texture = LinesTexture();
        scanImg.color = new Color(0f, 0f, 0f, scanlines);
    }

    private void LateUpdate()
    {
        if (!built || !scanImg) return;
        // 주사선: 화면 3px마다 1줄
        float h = Mathf.Max(1f, ((RectTransform)transform).rect.height);
        scanImg.uvRect = new Rect(0f, 0f, 1f, h / 3f);
    }

    private RawImage NewRaw(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        Stretch(img.rectTransform);
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
    }

    // 정사각형 재킷을 화면 비율에 맞게 가운데를 잘라 꽉 채운다
    private void FitUv(RawImage img)
    {
        var r = ((RectTransform)transform).rect;
        float aspect = r.height > 0f ? r.width / r.height : 16f / 9f;
        img.uvRect = aspect >= 1f
            ? new Rect(0f, 0.5f - 0.5f / aspect, 1f, 1f / aspect)
            : new Rect(0.5f - 0.5f * aspect, 0f, aspect, 1f);
    }

    // ── 흐림: 4배 → 2배 → 목표 크기로 단계적으로 줄인다 (단계마다 이웃 픽셀이 섞여 부드럽게 흐려진다) ──
    private RenderTexture Blurred(Texture src)
    {
        if (cache.TryGetValue(src, out var done) && done) return done;
        int s = Mathf.Max(8, blurSize);
        var big = RenderTexture.GetTemporary(s * 4, s * 4, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        var mid = RenderTexture.GetTemporary(s * 2, s * 2, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
        big.filterMode = mid.filterMode = FilterMode.Bilinear;
        var result = new RenderTexture(s, s, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "JacketBlur_" + src.name,
        };
        Graphics.Blit(src, big);
        Graphics.Blit(big, mid);
        Graphics.Blit(mid, result);
        RenderTexture.ReleaseTemporary(big);
        RenderTexture.ReleaseTemporary(mid);
        cache[src] = result;
        return result;
    }

    // ── 덧칠 그림 (코드로 한 번 만든다) ──
    private static Texture2D vignetteTex, linesTex;

    private static Texture2D VignetteTexture()
    {
        if (vignetteTex) return vignetteTex;
        const int n = 128;
        vignetteTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var px = new Color32[n * n];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float r = Mathf.Sqrt(dx * dx * 0.7f + dy * dy * 1.1f);
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1.25f, r));
            // 위·아래 띠도 살짝 어둡게 (헤더·키 안내 줄이 잘 읽히게)
            float band = Mathf.Max(Mathf.InverseLerp(0.64f, 1f, dy), Mathf.InverseLerp(-0.6f, -1f, dy)) * 0.7f;
            a = Mathf.Max(a, band);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
        }
        vignetteTex.SetPixels32(px);
        vignetteTex.Apply();
        return vignetteTex;
    }

    private static Texture2D LinesTexture()
    {
        if (linesTex) return linesTex;
        linesTex = new Texture2D(1, 3, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point, hideFlags = HideFlags.DontSave };
        linesTex.SetPixels32(new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 0), new Color32(255, 255, 255, 0) });
        linesTex.Apply();
        return linesTex;
    }
}
