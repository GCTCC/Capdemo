using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// 로비 메뉴 버튼 위의 홀로그램 자물쇠. HoloMenuItem의 Required Chapters가 1 이상이면 실행할 때 저절로 붙는다
// (씬에 직접 놓을 필요 없음). 그림은 코드로 그린다 (이미지 파일 없음).
//   - 잠겨 있으면: 버튼이 흐려지고(Locked Alpha) 붉은 홀로그램 자물쇠가 가끔 지직거린다. 누르면 흔들린다 (Shake)
//   - 처음 열린 뒤 로비에 들어오면: 잠깐 충전되듯 빛나다가 "파캉" — 고리가 튀어 오르고 몸통이 두 쪽으로 갈라져 날아가며
//     버튼이 원래 밝기로 돌아온다. 본 기록은 save.json(seenGuides "hub_unlock:버튼이름")에 남아서 한 번만 나온다
public class HoloLockBadge : MonoBehaviour
{
    private const string SeenPrefix = "hub_unlock:";

    // 색: 잠김 = 경고 빨강, 깨질 때 = 흰빛 → 민트
    private static readonly Color LockColor = HoloPalette.Red;
    private static readonly Color GlowColor = new Color(1f, 0.30f, 0.37f, 0.30f);
    private static readonly Color BreakColor = HoloPalette.Teal;

    [Tooltip("로비에 들어온 뒤 깨지는 연출을 시작하기까지 기다리는 시간(초). 메뉴가 다 나타난 뒤에 깨지게")]
    [SerializeField, Min(0f)] private float breakDelay = 1.1f;

    private HoloMenuItem item;
    private float size;
    private RectTransform root, shackle, bodyL, bodyR, glow, ring;
    private Image shackleImg, bodyLImg, bodyRImg, glowImg, ringImg;
    private readonly List<CanvasGroup> dimGroups = new List<CanvasGroup>();
    private float lockedAlpha;
    private float shakeLeft;
    private float flickerLeft, nextFlicker;
    private bool breaking;

    // HoloMenuItem.Awake가 부른다. 이미 열렸고 깨지는 연출도 봤으면 아무것도 붙이지 않는다
    public static HoloLockBadge Attach(HoloMenuItem item)
    {
        bool locked = item.IsLocked;
        if (!locked && SaveData.HasSeenGuide(Key(item))) return null;

        var go = new GameObject("Holo Lock", typeof(RectTransform));
        go.transform.SetParent(item.transform, false);
        var badge = go.AddComponent<HoloLockBadge>();
        badge.Build(item);
        return badge; // 열리는 순간(지금 이미 열렸거나, 로비에 있는 동안 해금 스위치가 저장하면)을 Update가 보고 깨진다
    }

    private static string Key(HoloMenuItem item) => SeenPrefix + item.gameObject.name;

    // 잠긴 버튼을 눌렀을 때
    public void Shake()
    {
        if (!breaking) shakeLeft = 0.32f;
    }

    // ───────────────────────── 만들기 ─────────────────────────
    private void Build(HoloMenuItem owner)
    {
        item = owner;
        size = owner.LockSize;
        lockedAlpha = owner.LockedAlpha;

        root = (RectTransform)transform;
        root.anchorMin = root.anchorMax = new Vector2(1f, 0.5f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.sizeDelta = new Vector2(size, size);
        root.anchoredPosition = owner.LockOffset;
        root.SetAsLastSibling();

        glow = MakeImage("Glow", GlowSprite(), GlowColor, out glowImg);
        glow.sizeDelta = new Vector2(size * 1.9f, size * 1.9f);

        ring = MakeImage("Ring", RingSprite(), new Color(1f, 1f, 1f, 0f), out ringImg);
        ring.sizeDelta = new Vector2(size * 1.2f, size * 1.2f);

        // 고리: 왼쪽 다리 아래를 축으로 돌아가며 열린다
        float bodyW = size * 0.80f, bodyH = size * 0.60f;
        float shackleW = size * 0.80f, shackleH = size * 0.50f;
        float bodyTop = -size * 0.5f + bodyH;
        shackle = MakeImage("Shackle", ShackleSprite(), LockColor, out shackleImg);
        shackle.pivot = new Vector2(ShackleLeftLegX, 0f);
        shackle.sizeDelta = new Vector2(shackleW, shackleH);
        shackle.anchoredPosition = new Vector2(-shackleW * 0.5f + shackleW * ShackleLeftLegX, bodyTop - size * 0.10f);

        // 몸통: 왼쪽·오른쪽 반쪽 (깨질 때 따로 날아간다)
        bodyL = MakeImage("Body L", BodyHalf(true), LockColor, out bodyLImg);
        bodyR = MakeImage("Body R", BodyHalf(false), LockColor, out bodyRImg);
        foreach (var half in new[] { bodyL, bodyR })
            half.sizeDelta = new Vector2(bodyW * 0.5f, bodyH);
        bodyL.anchoredPosition = new Vector2(-bodyW * 0.25f, -size * 0.5f + bodyH * 0.5f);
        bodyR.anchoredPosition = new Vector2(bodyW * 0.25f, -size * 0.5f + bodyH * 0.5f);

        CollectDimGroups(owner.transform);
        SetDim(lockedAlpha);
        nextFlicker = Time.unscaledTime + Random.Range(0.8f, 2.5f);
    }

    private RectTransform MakeImage(string name, Sprite sprite, Color color, out Image image)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return rt;
    }

    // 버튼을 흐리게: 버튼 안의 그림마다 CanvasGroup을 붙여 투명도를 낮춘다.
    // 이미 CanvasGroup이 있는 것(등장 연출·지직·호버 태그가 쓰는 것)은 건드리지 않고 그 안쪽에 붙인다
    private void CollectDimGroups(Transform parent)
    {
        foreach (Transform child in parent)
        {
            if (child == transform) continue;
            if (child.GetComponent<CanvasGroup>()) CollectDimGroups(child);
            else dimGroups.Add(child.gameObject.AddComponent<CanvasGroup>());
        }
    }

    private void SetDim(float alpha)
    {
        foreach (var g in dimGroups)
            if (g) g.alpha = alpha;
    }

    // ───────────────────────── 잠김 상태 ─────────────────────────
    private void Update()
    {
        if (breaking) return;
        if (!item.IsLocked)
        {
            breaking = true;
            StartCoroutine(BreakRoutine());
            return;
        }
        float now = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;

        // 가끔 짧게 지직 (홀로그램 느낌)
        if (now >= nextFlicker)
        {
            flickerLeft = Random.Range(0.06f, 0.16f);
            nextFlicker = now + Random.Range(1.2f, 3.5f);
        }
        float a = 1f;
        float x = 0f;
        if (flickerLeft > 0f)
        {
            flickerLeft -= dt;
            a = Random.value < 0.5f ? 0.35f : 1f;
            x = Random.Range(-2f, 2f);
        }
        if (shakeLeft > 0f)
        {
            shakeLeft -= dt;
            float k = shakeLeft / 0.32f;
            x = Mathf.Sin(now * 70f) * size * 0.12f * k;
            a = 1f;
        }
        root.anchoredPosition = item.LockOffset + new Vector2(x, 0f);
        SetLockAlpha(a * (0.85f + 0.15f * Mathf.Sin(now * 3.1f)));
        glowImg.color = new Color(GlowColor.r, GlowColor.g, GlowColor.b, GlowColor.a * (shakeLeft > 0f ? 2f : 1f) * a);
    }

    private void SetLockAlpha(float a)
    {
        foreach (var img in new[] { shackleImg, bodyLImg, bodyRImg })
        {
            var c = img.color;
            c.a = a;
            img.color = c;
        }
    }

    // ───────────────────────── 파캉 ─────────────────────────
    private IEnumerator BreakRoutine()
    {
        // 메뉴가 다 나타나고 화면 전환이 끝난 뒤에
        float wait = breakDelay;
        while (wait > 0f || HoloTransition.IsBusy)
        {
            wait -= Time.unscaledDeltaTime;
            yield return null;
        }
        SaveData.MarkGuideSeen(Key(item));

        // 1) 충전: 점점 세게 떨리며 흰빛으로 달아오른다
        const float charge = 0.45f;
        for (float t = 0f; t < charge; t += Time.unscaledDeltaTime)
        {
            float k = t / charge;
            root.anchoredPosition = item.LockOffset + Random.insideUnitCircle * size * 0.07f * k;
            Color c = Color.Lerp(LockColor, Color.white, k * k);
            shackleImg.color = bodyLImg.color = bodyRImg.color = c;
            glowImg.color = Color.Lerp(GlowColor, new Color(1f, 1f, 1f, 0.55f), k);
            glow.localScale = Vector3.one * (1f + 0.4f * k);
            yield return null;
        }
        root.anchoredPosition = item.LockOffset;

        // 2) 파캉: 소리, 고리 튀어 오름, 몸통 두 쪽, 빛 고리, 파편
        PlaySound(item.UnlockSound);
        if (item.Hover) item.Hover.Glitch(0.25f);
        var shards = SpawnShards(9);

        Vector2 shackleFrom = shackle.anchoredPosition;
        Vector2 lFrom = bodyL.anchoredPosition, rFrom = bodyR.anchoredPosition;
        const float burst = 0.6f;
        for (float t = 0f; t < burst; t += Time.unscaledDeltaTime)
        {
            float k = t / burst;
            float e = 1f - (1f - k) * (1f - k); // 빠르게 시작해 느려진다
            float fade = 1f - Mathf.SmoothStep(0.35f, 1f, k);
            Color c = Color.Lerp(Color.white, BreakColor, Mathf.Clamp01(k * 3f));

            // 고리: 위로 튀었다가 살짝 떨어지며 돌아간다
            shackle.anchoredPosition = shackleFrom + new Vector2(0f, size * (0.55f * e - 0.25f * k * k));
            shackle.localEulerAngles = new Vector3(0f, 0f, 38f * e);
            // 몸통: 양옆 아래로 갈라져 날아간다
            bodyL.anchoredPosition = lFrom + new Vector2(-size * 0.55f * e, -size * 0.35f * k * k);
            bodyR.anchoredPosition = rFrom + new Vector2(size * 0.6f * e, -size * 0.4f * k * k);
            bodyL.localEulerAngles = new Vector3(0f, 0f, 28f * e);
            bodyR.localEulerAngles = new Vector3(0f, 0f, -34f * e);
            c.a = fade;
            shackleImg.color = bodyLImg.color = bodyRImg.color = c;

            // 빛 고리: 퍼지며 사라진다
            ring.localScale = Vector3.one * Mathf.Lerp(0.4f, 2.4f, e);
            ringImg.color = new Color(1f, 1f, 1f, (1f - k) * (1f - k));
            glow.localScale = Vector3.one * Mathf.Lerp(1.4f, 2.2f, e);
            glowImg.color = new Color(BreakColor.r, BreakColor.g, BreakColor.b, 0.55f * (1f - k));

            foreach (var s in shards) s.Step(k, size);

            // 버튼이 원래 밝기로
            SetDim(Mathf.Lerp(lockedAlpha, 1f, Mathf.SmoothStep(0f, 1f, k * 1.6f)));
            yield return null;
        }

        SetDim(1f);
        Destroy(gameObject);
    }

    private void PlaySound(AudioClip clip)
    {
        if (!clip) return;
        var go = new GameObject("Unlock Sound");
        var src = go.AddComponent<AudioSource>();
        src.spatialBlend = 0f;
        src.ignoreListenerPause = true;
        src.PlayOneShot(clip);
        Destroy(go, clip.length + 0.1f);
    }

    // 작은 파편: 가운데서 사방으로 튀며 사라진다
    private class Shard
    {
        public RectTransform rt;
        public Image img;
        public Vector2 dir;
        public float spin, dist;

        public void Step(float k, float size)
        {
            float e = 1f - (1f - k) * (1f - k);
            rt.anchoredPosition = dir * size * dist * e + new Vector2(0f, -size * 0.3f * k * k);
            rt.localEulerAngles = new Vector3(0f, 0f, spin * e);
            var c = img.color;
            c.a = 1f - k;
            img.color = c;
        }
    }

    private List<Shard> SpawnShards(int count)
    {
        var list = new List<Shard>();
        for (int i = 0; i < count; i++)
        {
            Image img;
            var rt = MakeImage("Shard", null, i % 3 == 0 ? Color.white : BreakColor, out img);
            float s = size * Random.Range(0.06f, 0.13f);
            rt.sizeDelta = new Vector2(s, s * Random.Range(0.3f, 1f));
            float ang = (i / (float)count) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            list.Add(new Shard
            {
                rt = rt,
                img = img,
                dir = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)),
                spin = Random.Range(-260f, 260f),
                dist = Random.Range(0.7f, 1.25f),
            });
        }
        return list;
    }

    // ───────────────────────── 그림 (코드로 그림, 한 번 만들어 같이 씀) ─────────────────────────
    private const int Res = 128;
    private const float ShackleLeftLegX = 0.20f; // 고리 왼쪽 다리의 가로 위치 (0~1)
    private static Sprite bodyLeft, bodyRight, shackleSprite, ringSprite, glowSprite;

    private static Texture2D NewTex(int w, int h)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;
        return tex;
    }

    private static Sprite ToSprite(Texture2D tex, Rect rect) =>
        Sprite.Create(tex, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

    // 몸통: 모서리를 깎은 철판 + 테두리 + 가로 주사선 + 열쇠 구멍
    private static Sprite BodyHalf(bool left)
    {
        if (bodyLeft == null)
        {
            const int w = Res, h = 96;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            const float cut = 16f, edge = 6f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = x + 0.5f, fy = y + 0.5f;
                // 깎인 모서리 사각형 안쪽까지의 거리
                float d = Mathf.Min(Mathf.Min(fx, w - fx), Mathf.Min(fy, h - fy));
                float dc = Mathf.Min(Mathf.Min(fx + fy, (w - fx) + fy), Mathf.Min(fx + (h - fy), (w - fx) + (h - fy))) - cut;
                d = Mathf.Min(d, dc * 0.7071f);
                float a = 0f;
                if (d > 0f)
                {
                    a = d < edge ? 1f : 0.22f * ((y / 2) % 2 == 0 ? 1f : 0.45f); // 테두리 / 주사선 채움
                    a *= Mathf.Clamp01(d);
                }
                // 열쇠 구멍: 동그라미 + 아래로 좁은 기둥
                float kx = fx - w * 0.5f, ky = fy - h * 0.56f;
                bool hole = kx * kx + ky * ky < 11f * 11f || (Mathf.Abs(kx) < 4.5f + (ky < 0 ? -ky * 0.08f : 0f) && ky < 0f && ky > -26f);
                if (hole && d > edge) a = 1f;
                // 가운데 갈라지는 금 (깨질 때 두 쪽이 되는 자리)
                if (Mathf.Abs(fx - w * 0.5f) < 1f && !hole && d > edge) a *= 0.2f;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(a) * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            bodyLeft = ToSprite(tex, new Rect(0, 0, w / 2, h));
            bodyRight = ToSprite(tex, new Rect(w / 2, 0, w / 2, h));
        }
        return left ? bodyLeft : bodyRight;
    }

    // 고리: 위는 반원, 아래는 두 다리 (아래쪽이 몸통 속으로 들어간다)
    private static Sprite ShackleSprite()
    {
        if (shackleSprite == null)
        {
            const int w = Res, h = 80;
            var tex = NewTex(w, h);
            var px = new Color32[w * h];
            float cx = w * 0.5f, cy = h - 40f;  // 반원 중심
            float rOut = 39f, rIn = 28f;
            float mid = (rOut + rIn) * 0.5f, half = (rOut - rIn) * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float fx = x + 0.5f - cx, fy = y + 0.5f - cy;
                float d;
                if (fy >= 0f) d = half - Mathf.Abs(Mathf.Sqrt(fx * fx + fy * fy) - mid);
                else d = half - Mathf.Abs(Mathf.Abs(fx) - mid);
                float a = Mathf.Clamp01(d);
                // 가운데 줄은 조금 어둡게 (홀로그램 선 느낌)
                if (d > 2.5f) a *= 0.55f;
                px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            shackleSprite = ToSprite(tex, new Rect(0, 0, w, h));
        }
        return shackleSprite;
    }

    private static Sprite RingSprite()
    {
        if (ringSprite == null)
        {
            var tex = NewTex(Res, Res);
            var px = new Color32[Res * Res];
            float c = Res * 0.5f;
            for (int y = 0; y < Res; y++)
            for (int x = 0; x < Res; x++)
            {
                float r = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                float a = Mathf.Clamp01(3f - Mathf.Abs(r - 58f));
                px[y * Res + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            ringSprite = ToSprite(tex, new Rect(0, 0, Res, Res));
        }
        return ringSprite;
    }

    private static Sprite GlowSprite()
    {
        if (glowSprite == null)
        {
            var tex = NewTex(64, 64);
            var px = new Color32[64 * 64];
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(32f, 32f)) / 32f;
                float a = Mathf.Clamp01(1f - r);
                px[y * 64 + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            tex.SetPixels32(px);
            tex.Apply();
            glowSprite = ToSprite(tex, new Rect(0, 0, 64, 64));
        }
        return glowSprite;
    }
}
