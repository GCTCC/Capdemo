using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// 곡 선택 v2 왼쪽의 "기울어진 홀로그램 판" (시안 v9, C-2). SongSelectHoloController가 곡을 고를 때마다 Show()를 부른다.
//
// 만드는 방법 (Play 때 코드로 만든다. 씬에는 이 컴포넌트가 붙은 빈 오브젝트 하나만 있다):
//  - 판 안의 내용(태그·제목·재킷·파형·시간·BPM·주사선·빛 띠)은 화면 밖 작은 카메라로 그림 한 장(RenderTexture)에 그린다.
//  - 그 그림을 원근판(PerspectiveQuadGraphic, 전환 연출과 같은 것)으로 rotateY 14° · rotateX 3° 기울여 띄운다.
//    유니티 UI는 원근이 없어서, 이렇게 해야 시안처럼 판이 비스듬히 보인다.
//  - 판 아래 빛기둥·받침, 곡 목록으로 가는 연결선 시작점, 곡 선택 → 인게임 전환(레코드)이 출발할 재킷 자리도 여기서 만든다.
// 좌표는 시안과 같은 1600 x 900 (왼쪽 위 0,0). 곡 선택 Canvas(1920 x 1080 기준) 안에서 1.2배로 놓는다.
[DisallowMultipleComponent]
public class SongSelectHoloPanel : MonoBehaviour
{
    [Header("글꼴 (TTF) — 메뉴가 채운다")]
    [SerializeField] private Font oxaniumSemiBold;
    [SerializeField] private Font oxaniumBold;
    [Tooltip("큰 숫자 (시안의 Barlow Condensed 대신 Saira Condensed 기울임)")]
    [SerializeField] private Font numberFont;
    [SerializeField] private Font notoSansKr;

    [Header("그림 — 메뉴가 채운다")]
    [SerializeField] private Sprite beamSprite;
    [SerializeField] private Sprite padSprite;
    [SerializeField] private Sprite glowSprite;
    [SerializeField] private Texture2D noCover;

    // ── 시안 값 (1600 x 900) ──
    private const float PanelX = 196, PanelY = 168, PanelW = 470, PanelH = 630;
    private const float Margin = 40;                      // 그림 안에서 판 둘레 여백 (빛·지진파가 판 밖으로 조금 나간다)
    private const float CanvasW = PanelW + Margin * 2;    // 550
    private const float CanvasH = PanelH + Margin * 2;    // 710
    private const float RotY = 14f, RotX = 3f, Persp = 1300f;
    private const float PivotY = 0.6f;                    // transform-origin 50% 60%
    private const int WaveBars = 72;

    // 등장 연출 (초)
    private const float L = 0.09f, O = 0.17f, G = 0.15f;

    private static readonly Color Mint = new Color(127 / 255f, 232 / 255f, 207 / 255f, 1f);
    private static readonly Color Hi = new Color(198 / 255f, 251 / 255f, 236 / 255f, 1f);
    private static readonly Color Dim = new Color(127 / 255f, 159 / 255f, 152 / 255f, 1f);
    private static readonly Color Wash = new Color(212 / 255f, 247 / 255f, 236 / 255f, 1f);

    private RectTransform jacketProxy, linkPoint;
    // 전환 연출이 레코드를 띄울 재킷 자리 (화면 위)
    public RectTransform JacketProxy { get { EnsureBuilt(); return jacketProxy; } }
    // 곡 목록으로 가는 연결선 시작점
    public RectTransform LinkPoint { get { EnsureBuilt(); return linkPoint; } }

    // 화면 위 (곡 선택 Canvas)
    private RectTransform stage;
    private PerspectiveQuadGraphic quad;
    private Material quadMat;
    private Image beam, padGlow;
    private RawImage pad;

    // 그림 안 (화면 밖 카메라)
    private GameObject rig;
    private Camera rigCam;
    // 판 그림은 매 프레임 직접 투명하게 지운 뒤 그린다 (URP 2D에서 카메라가 스스로 안 지워 덧그려지던 문제)
    private CommandBuffer clearCmd;
    private RenderPipeline.StandardRequest renderRequest;
    private RenderTexture rt;
    private bool renderTargetCreationFailed;
    private bool unsupportedRenderRequestReported;
    private RectTransform rtRoot, clip, content;
    private RawImage jacket, sweep, noiseImg;
    private Image jacketBright, whiteOver, washImg;
    private CanvasGroup tagGroup;
    private RectTransform[] eqBars = new RectTransform[4];
    private TextMeshProUGUI title, titleR, titleC, sub, timeNow, timeNowR, timeNowC, timeEnd, timeEndR, timeEndC, bpmText;
    private readonly Image[] bars = new Image[WaveBars];
    private readonly Image[] reflect = new Image[WaveBars];
    private RectTransform playhead;
    private Image edgeTop, edgeBottom, edgeTopGlow, edgeBottomGlow, centerLine;
    private float[] wave = new float[WaveBars];

    // 노이즈 (등장 때만, 반 해상도)
    private const int NW = 275, NH = 355;
    private Texture2D noiseTex;
    private readonly Color32[] noisePx = new Color32[NW * NH];

    private readonly List<Object> created = new List<Object>();
    private readonly Dictionary<string, float[]> waveCache = new Dictionary<string, float[]>();

    private float t = 999f;        // 등장 연출 시간 (Show 뒤 0부터)
    private float life;            // 판이 떠 있는 시간 (둥실·깜빡·빛 띠)
    private bool shown;
    private float progress;
    private float windowLength = 30f;

    private bool built;

    private void Awake()
    {
        EnsureBuilt();
    }

    // 곡 선택 컨트롤러의 Awake가 먼저 Show를 불러도 되게, 처음 쓰일 때 만든다
    private void EnsureBuilt()
    {
        if (built) return;
        built = true;
        Build();
        SetVisible(false);
    }

    private void OnDestroy()
    {
        // 카메라가 해제된 텍스처를 참조하지 않게 먼저 연결을 끊는다.
        if (rigCam)
        {
            rigCam.enabled = false;
            rigCam.targetTexture = null;
        }
        renderRequest = null;
        if (clearCmd != null) { clearCmd.Release(); clearCmd = null; }
        if (rig) Destroy(rig);
        if (rt && rt.IsCreated()) rt.Release();
        foreach (var o in created) if (o) Destroy(o);
    }

    // ───────────────────────── 밖에서 부르는 것 ─────────────────────────

    // 곡을 고를 때마다. 판이 다시 그어지며 열리고, 재킷은 조금 뒤 깜빡이며 들어온다
    public void Show(Texture cover, string songTitle, string subText, string bpm, string length,
        AudioClip clip, float startRatio, float previewLength)
    {
        EnsureBuilt();
        shown = true;
        SetVisible(true);
        t = 0f; // 등장 중에 또 바꾸면 처음부터 다시 (이전 연출은 그대로 멈춘다)
        ClearNoise();

        Texture tex = cover ? cover : noCover;
        jacket.texture = tex;
        jacket.uvRect = SquareCrop(tex);
        SetGlitchText(title, titleR, titleC, songTitle);
        sub.text = subText;
        bpmText.text = "<color=#7F9F98>BPM</color> " + bpm + "      <color=#7F9F98>LENGTH</color> " + length;

        float clipLen = clip ? clip.length : 0f;
        windowLength = clip ? Mathf.Max(0f, Mathf.Min(previewLength, clipLen - clipLen * startRatio)) : previewLength;
        wave = Waveform(clip, startRatio, previewLength);
        progress = 0f;
        shownSec = -1;
        SetGlitchText(timeEnd, timeEndR, timeEndC, Clock(windowLength));
        UpdateBars();
    }

    // 난이도를 바꿀 때 ("TRACK 02 · NORMAL 8")
    public void SetSub(string subText)
    {
        EnsureBuilt();
        if (sub) sub.text = subText;
    }

    // 미리듣기 진행 (0~1) — 파형이 왼쪽부터 밝아지고 시간이 간다
    public void SetPlayback(float p)
    {
        progress = Mathf.Clamp01(p);
    }

    public void Clear()
    {
        EnsureBuilt();
        shown = false;
        SetVisible(false);
    }

    // ───────────────────────── 만들기 ─────────────────────────
    private TMP_FontAsset fOx, fOxB, fNum;

    private void Build()
    {
        IngameV2Art.SetKoreanFallback(notoSansKr);
        var korean = IngameV2Art.MakeFont(notoSansKr, null);
        fOx = IngameV2Art.MakeFont(oxaniumSemiBold, korean);
        fOxB = IngameV2Art.MakeFont(oxaniumBold != null ? oxaniumBold : oxaniumSemiBold, fOx);
        fNum = IngameV2Art.MakeFont(numberFont, fOxB);

        BuildRig();
        BuildStage();
    }

    // 화면 밖: 카메라 + 판 내용 Canvas → RenderTexture
    private void BuildRig()
    {
        // URP Render Graph에는 실제 깊이 버퍼가 필요하다. 24비트는 UI용 스텐실도 포함한다.
        // requiresDepthOption.Off는 깊이 텍스처 복사를 끄는 옵션이며 이 버퍼를 대신하지 않는다.
        rt = new RenderTexture(Mathf.RoundToInt(CanvasW * 2), Mathf.RoundToInt(CanvasH * 2), 24, RenderTextureFormat.ARGB32);
        rt.name = "HoloPanel RT";
        rt.antiAliasing = 1;
        EnsureRenderTarget();
        created.Add(rt);

        rig = new GameObject("Holo Panel Rig (화면 밖)");
        rig.transform.position = new Vector3(0f, -10000f, 0f);
        var camGo = new GameObject("Camera", typeof(Camera));
        camGo.transform.SetParent(rig.transform, false);
        rigCam = camGo.GetComponent<Camera>();
        rigCam.orthographic = true;
        rigCam.clearFlags = CameraClearFlags.SolidColor;
        rigCam.backgroundColor = new Color(0f, 0f, 0f, 0f);
        rigCam.cullingMask = 1 << 5; // UI
        rigCam.depth = -50;
        rigCam.nearClipPlane = 0.1f;
        rigCam.farClipPlane = 100f;
        rigCam.targetTexture = rt;
        rigCam.allowHDR = false;
        rigCam.allowMSAA = false;
        rigCam.enabled = false; // 스스로 그리지 않고, LateUpdate에서 지운 뒤 직접 그린다
        var urp = rigCam.GetUniversalAdditionalCameraData();
        if (urp != null)
        {
            urp.renderType = CameraRenderType.Base;
            urp.renderPostProcessing = false;
            urp.antialiasing = AntialiasingMode.None;
            urp.renderShadows = false;
            urp.requiresColorOption = CameraOverrideOption.Off;
            urp.requiresDepthOption = CameraOverrideOption.Off;
        }
        clearCmd = new CommandBuffer { name = "HoloPanel Clear" };
        clearCmd.SetRenderTarget(rt);
        clearCmd.ClearRenderTarget(true, true, new Color(0f, 0f, 0f, 0f));
        renderRequest = new RenderPipeline.StandardRequest { destination = rt };

        var canvasGo = new GameObject("Panel Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.layer = 5;
        canvasGo.transform.SetParent(rig.transform, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = rigCam;
        canvas.planeDistance = 10f;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        scaler.scaleFactor = 2f; // 그림 1px = 판 0.5px (선명하게)
        rtRoot = (RectTransform)canvasGo.transform;

        // 판 바깥 은은한 빛
        var outer = Img("Outer Glow", rtRoot, glowSprite, A(Mint, 0.10f), Margin - 26, Margin - 26, PanelW + 52, PanelH + 52);
        outer.type = Image.Type.Simple;

        // 열리는 판 (위아래로 잘린다)
        clip = NewRect("Clip", rtRoot);
        Place(clip, Margin, Margin, PanelW, PanelH);
        clip.gameObject.AddComponent<RectMask2D>();
        content = NewRect("Content", clip);
        Place(content, 0, 0, PanelW, PanelH);

        var bg = Raw("Bg", content, GradientV((0f, A(Mint, 0.03f)), (0.7f, A(Mint, 0.09f)), (1f, A(Mint, 0.14f))), Color.white, 0, 0, PanelW, PanelH);
        Raw("Inner Glow", content, InnerGlow(), A(Mint, 1f), 0, 0, PanelW, PanelH);
        Raw("Scan", content, TileY(3, 1), A(Mint, 0.07f), 0, 0, PanelW, PanelH).uvRect = new Rect(0, 0, 1, PanelH / 3f);
        sweep = Raw("Sweep", content, GradientV((0f, Color.clear), (0.5f, A(Hi, 0.12f)), (1f, Color.clear)), Color.white, 0, -60, PanelW, 60);

        // 테두리
        Img("Border T", content, null, A(Mint, 0.28f), 0, 0, PanelW, 1);
        Img("Border L", content, null, A(Mint, 0.28f), 0, 0, 1, PanelH);
        Img("Border R", content, null, A(Mint, 0.28f), PanelW - 1, 0, 1, PanelH);
        Img("Border B", content, null, A(Hi, 0.6f), 0, PanelH - 2, PanelW, 2);
        Raw("Top Line", content, GradientH((0f, Color.clear), (0.5f, A(Hi, 0.8f)), (1f, Color.clear)), Color.white, 0, 0, PanelW, 2);

        // NOW PREVIEWING 태그 (작은 EQ 막대 4개)
        var tag = NewRect("Tag", content);
        // TRACK 정보와 세로 중앙을 맞추고, 긴 곡 제목 아래로 내린다.
        Place(tag, 40, 54, 190, 18);
        tagGroup = tag.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < 4; i++)
        {
            var b = Img("EQ" + i, tag, null, Hi, i * 5, 0, 3, 12);
            b.rectTransform.pivot = new Vector2(0f, 0f);
            b.rectTransform.anchorMin = b.rectTransform.anchorMax = new Vector2(0f, 0f);
            b.rectTransform.anchoredPosition = new Vector2(i * 5, 3);
            eqBars[i] = b.rectTransform;
        }
        var tagText = Text("Label", tag, fOxB, "NOW PREVIEWING", 11, Hi, TextAlignmentOptions.MidlineLeft, 28, 0, 162, 18, 18f);
        IngameV2Art.Glow(tagText, A(Mint, 0.55f), 0.6f);

        // 제목 (오른쪽 위) + TRACK · 난이도
        title = Glitch("Title", content, fOxB, "", 30, Hi, TextAlignmentOptions.TopRight, 30, 16, PanelW - 60 - 160, 40, out titleR, out titleC);
        title.transform.parent.GetComponent<RectTransform>().anchoredPosition = new Vector2(190, -16);
        title.transform.parent.GetComponent<RectTransform>().sizeDelta = new Vector2(PanelW - 30 - 190, 40);
        sub = Text("Sub", content, fOx, "", 10, A(Hi, 0.8f), TextAlignmentOptions.MidlineRight, 240, 56, PanelW - 30 - 240, 14, 14f);

        // 재킷 (선명, 판이 열린 뒤 깜빡이며 들어온다)
        jacket = Raw("Jacket", content, noCover, Color.white, 45, 78, 380, 380);
        Img("Jacket Edge", content, null, A(Mint, 0.35f), 45, 78 + 380, 380, 1);
        jacketBright = Img("Jacket Bright", content, null, new Color(1f, 1f, 1f, 0f), 45, 78, 380, 380);

        // 파형 72칸 + 반사 + 재생 위치선
        float step = 380f / WaveBars;
        for (int i = 0; i < WaveBars; i++)
        {
            var b = Img("Bar" + i, content, null, A(Mint, 0.25f), 45 + i * step + 0.6f, 470, step - 1.4f, 54);
            b.rectTransform.pivot = new Vector2(0f, 0f);
            b.rectTransform.anchoredPosition = new Vector2(45 + i * step + 0.6f, -524f);
            bars[i] = b;
            var r = Img("Reflect" + i, content, null, A(Mint, 0.07f), 45 + i * step + 0.6f, 526, step - 1.4f, 20);
            reflect[i] = r;
        }
        playhead = NewRect("Playhead", content);
        Place(playhead, 45, 462, 2, 66);
        Img("Line", playhead, null, Color.white, 0, 0, 1.5f, 66);
        var diamond = Img("Head", playhead, null, Color.white, -3, -4, 7, 7);
        diamond.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        diamond.rectTransform.anchoredPosition = new Vector2(0.75f, 0f);
        diamond.rectTransform.localEulerAngles = new Vector3(0, 0, 45);

        // 시간줄
        timeNow = Glitch("Time Now", content, fNum, "00:00", 28, Hi, TextAlignmentOptions.MidlineLeft, 45, 568, 120, 34, out timeNowR, out timeNowC, true);
        Text("Preview", content, fOx, "PREVIEW · HIGHLIGHT 30S", 10, Dim, TextAlignmentOptions.Center, 140, 568, 190, 34, 16f);
        timeEnd = Glitch("Time End", content, fNum, "00:30", 28, Hi, TextAlignmentOptions.MidlineRight, 305, 568, 120, 34, out timeEndR, out timeEndC, true);

        // BPM / LENGTH
        bpmText = Text("BPM", content, fOx, "", 13, Hi, TextAlignmentOptions.MidlineLeft, 45, 606, 380, 18, 10f);
        bpmText.richText = true;

        // 판 밝기 (등장 때 1.45 → 1), 흰 빛
        whiteOver = Img("Bright", content, null, new Color(1f, 1f, 1f, 0f), 0, 0, PanelW, PanelH);
        washImg = Img("Wash", content, null, A(Wash, 0f), 0, 0, PanelW, PanelH);

        // 열릴 때 가장자리 발광선 + 가운데 흰 줄 (판 밖에 둔다: 잘리지 않게)
        edgeTopGlow = Img("Edge Top Glow", rtRoot, glowSprite, A(Mint, 0f), Margin - 10, 0, PanelW + 20, 16);
        edgeBottomGlow = Img("Edge Bottom Glow", rtRoot, glowSprite, A(Mint, 0f), Margin - 10, 0, PanelW + 20, 16);
        edgeTop = Img("Edge Top", rtRoot, null, new Color(1f, 1f, 1f, 0f), Margin, 0, PanelW, 2);
        edgeBottom = Img("Edge Bottom", rtRoot, null, new Color(1f, 1f, 1f, 0f), Margin, 0, PanelW, 2);
        centerLine = Img("Center Line", rtRoot, null, new Color(1f, 1f, 1f, 0f), Margin, Margin + PanelH * 0.5f - 1, PanelW, 2);

        // 노이즈 (지진파·가로 줄·점)
        noiseTex = new Texture2D(NW, NH, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "HoloPanel Noise" };
        created.Add(noiseTex);
        noiseImg = Raw("Noise", rtRoot, noiseTex, Color.white, 0, 0, CanvasW, CanvasH);
        noiseImg.enabled = false;

        foreach (var g in rtRoot.GetComponentsInChildren<Transform>(true)) g.gameObject.layer = 5;
    }

    // 화면 위: 빛기둥·받침 + 원근판 + 연결점 + 재킷 자리
    private void BuildStage()
    {
        var host = (RectTransform)transform;
        stage = NewRect("Panel Stage (1600x900)", host);
        stage.anchorMin = stage.anchorMax = new Vector2(0.5f, 0.5f);
        stage.pivot = new Vector2(0.5f, 0.5f);
        stage.sizeDelta = new Vector2(1600, 900);
        stage.localScale = Vector3.one * 1.2f; // 곡 선택 Canvas 기준 1920 x 1080

        // 판 아래 빛기둥 (사다리꼴) + 점선 타원 받침
        beam = Img("Beam", stage, beamSprite, A(Mint, 0.30f), 200, 560, 490, 270);
        padGlow = Img("Pad Glow", stage, glowSprite, A(Mint, 0.30f), 266, 790, 330, 50);
        pad = Raw("Pad", stage, padSprite ? padSprite.texture : null, A(Mint, 0.8f), 286, 800, 290, 30);

        var quadGo = new GameObject("Holo Panel (C-2)", typeof(RectTransform), typeof(CanvasRenderer), typeof(PerspectiveQuadGraphic));
        quadGo.transform.SetParent(stage, false);
        quad = quadGo.GetComponent<PerspectiveQuadGraphic>();
        Place(quad.rectTransform, 0, 0, 1600, 900);
        quad.raycastTarget = false;
        quad.texture = rt;
        // 그림(RenderTexture)은 이미 알파가 곱해진 색이라, 같은 방식으로 얹는다 (전환 연출 셰이더의 블렌드 설정을 빌려 쓴다)
        var shader = Shader.Find("CapDemo/UI/TransitionDisc");
        var st = SongTransitionSettings.Load();
        if (st != null && st.discShader != null) shader = st.discShader;
        if (shader != null)
        {
            quadMat = new Material(shader) { name = "HoloPanel (premultiplied)" };
            quadMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            quadMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            quadMat.SetFloat("_Edge", 0.0015f);
            created.Add(quadMat);
            quad.material = quadMat;
        }
        quad.size = CanvasH;
        quad.localRect = new Rect((CanvasH - CanvasW) * 0.5f / CanvasH, 0f, CanvasW / CanvasH, 1f);
        quad.rotX = RotX;
        quad.rotY = RotY;
        quad.perspective = Persp;
        // 회전 중심 = 판의 (50%, 60%)
        float pivotFromCenter = Margin + PanelH * PivotY - CanvasH * 0.5f;
        quad.offset = new Vector2(0f, -pivotFromCenter);

        linkPoint = NewRect("Link Point", stage);
        Place(linkPoint, 668, 402, 0, 0);
        jacketProxy = NewRect("Jacket Proxy", stage);
        Place(jacketProxy, 241, 246, 380, 380);

        ApplyQuad(0f);
    }

    private void SetVisible(bool on)
    {
        if (quad) quad.enabled = on;
        if (beam) beam.enabled = on;
        if (pad) pad.enabled = on;
        if (padGlow) padGlow.enabled = on;
    }

    // 판 그림: 투명(0,0,0,0)으로 지우고 → 화면 밖 카메라로 한 번 그린다
    private void LateUpdate()
    {
        if (!shown || !rigCam || clearCmd == null || !EnsureRenderTarget()) return;

        // SRP에서 미지원인 요청을 Camera.Render로 우회하지 않는다.
        bool useRenderPipeline = GraphicsSettings.currentRenderPipeline != null;
        if (useRenderPipeline && !RenderPipeline.SupportsRenderRequest(rigCam, renderRequest))
        {
            if (!unsupportedRenderRequestReported)
            {
                unsupportedRenderRequestReported = true;
                Debug.LogError("[SongSelectHoloPanel] 현재 렌더 파이프라인이 홀로그램 패널의 렌더링 요청을 지원하지 않습니다.", this);
            }
            return;
        }
        Graphics.ExecuteCommandBuffer(clearCmd);
        if (useRenderPipeline) RenderPipeline.SubmitRenderRequest(rigCam, renderRequest);
        else rigCam.Render();
    }

    private bool EnsureRenderTarget()
    {
        if (!rt || renderTargetCreationFailed) return false;
        // 화면/그래픽 장치 상태 변경으로 GPU 리소스가 유실된 경우 다시 생성한다.
        if (rt.IsCreated() || rt.Create()) return true;
        renderTargetCreationFailed = true;
        Debug.LogError("[SongSelectHoloPanel] 홀로그램 RenderTexture 생성에 실패했습니다. 씬을 다시 열고 그래픽 설정을 확인하세요.", this);
        return false;
    }

    // ───────────────────────── 매 프레임 ─────────────────────────
    private static readonly float[] EqDelays = { 0f, -0.2f, -0.4f, -0.1f };
    private int shownSec = -1;
    private bool noiseDirty;

    private void Update()
    {
        if (!shown) return;
        float dt = Time.unscaledDeltaTime;
        t += dt;
        life += dt;

        // 둥실 (5초, 위로 6px) + 6초마다 짧게 깜빡
        float floatY = -6f * (0.5f - 0.5f * Mathf.Cos(life / 5f * Mathf.PI * 2f));
        ApplyQuad(floatY);
        float fp = Mathf.Repeat(life, 6f) / 6f;
        float flick = fp >= 0.91f && fp < 0.92f ? 0.7f : fp >= 0.92f && fp < 0.935f ? 0.95f : fp >= 0.935f && fp < 0.95f ? 0.8f : 1f;
        quad.color = new Color(flick, flick, flick, flick); // 알파가 곱해진 그림이라 색도 같이 줄인다

        // 빛 띠 (3.6초 중 70% 동안 위 → 아래)
        float sp = Mathf.Repeat(life, 3.6f) / 3.6f;
        sweep.enabled = sp < 0.7f;
        sweep.rectTransform.anchoredPosition = new Vector2(0f, -Mathf.Lerp(-60f, 660f, sp / 0.7f));

        // 태그 깜빡 (2.8초 중 89~92%) + EQ 막대
        float tp = Mathf.Repeat(life, 2.8f) / 2.8f;
        tagGroup.alpha = tp >= 0.89f && tp < 0.9f ? 0.3f : tp >= 0.91f && tp < 0.92f ? 0.5f : 1f;
        for (int i = 0; i < 4; i++)
        {
            float k = Mathf.PingPong((life - EqDelays[i]) / 0.6f, 1f);
            eqBars[i].sizeDelta = new Vector2(3f, Mathf.Lerp(3f, 12f, k));
        }

        // 파형 차오름 + 시간
        UpdateBars();
        // 시간 글씨는 초가 바뀔 때만 새로 만든다 (매 프레임 문자열을 만들지 않게)
        int sec = Mathf.FloorToInt(progress * windowLength);
        if (sec != shownSec)
        {
            shownSec = sec;
            SetGlitchText(timeNow, timeNowR, timeNowC, Clock(sec));
        }

        RenderEntrance();
    }

    private void ApplyQuad(float floatY)
    {
        if (!quad) return;
        quad.center = new Vector2(PanelX + PanelW * 0.5f, PanelY + PanelH * PivotY + floatY);
        quad.Refresh();
        UpdateProxy();
    }

    // 전환 연출이 레코드를 띄울 자리: 기울어진 재킷의 화면 위 테두리 상자
    private void UpdateProxy()
    {
        if (!jacketProxy || !quad) return;
        float x0 = Margin + 45, y0 = Margin + 78, s = 380f;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            float px = x0 + (i % 2) * s, py = y0 + (i / 2) * s;
            float u = quad.localRect.x + px / CanvasW * quad.localRect.width;
            float v = py / CanvasH;
            Vector2 p = quad.Project(u, v);
            min = Vector2.Min(min, p);
            max = Vector2.Max(max, p);
        }
        Place(jacketProxy, min.x, min.y, max.x - min.x, max.y - min.y);
    }

    private void UpdateBars()
    {
        float played = progress * WaveBars;
        for (int i = 0; i < WaveBars; i++)
        {
            float h = Mathf.Max(3f, wave[i] * 54f);
            bars[i].rectTransform.sizeDelta = new Vector2(bars[i].rectTransform.sizeDelta.x, h);
            bool on = i < played;
            bars[i].color = on ? Hi : A(Mint, 0.25f);
            reflect[i].rectTransform.sizeDelta = new Vector2(reflect[i].rectTransform.sizeDelta.x, h * 0.45f);
            reflect[i].color = on ? A(Hi, 0.28f) : A(Mint, 0.07f);
        }
        playhead.anchoredPosition = new Vector2(45 + progress * 380f - 0.75f, -462f);
    }

    // ───────────────────────── 등장 연출 (약 0.4초) ─────────────────────────
    private void RenderEntrance()
    {
        // 판 열림 (가운데 흰 줄 → 위아래로)
        float open;
        if (t < L) open = 0f;
        else
        {
            float k = Mathf.Clamp01((t - L) / O);
            open = 1f - Mathf.Pow(1f - k, 3f);
            if (k < 1f && Random.value < 0.10f) open *= Random.Range(0.85f, 1f);
        }
        float inset = PanelH * 0.5f * (1f - open);
        clip.anchoredPosition = new Vector2(Margin, -(Margin + inset));
        clip.sizeDelta = new Vector2(PanelW, Mathf.Max(0f, PanelH - inset * 2f));
        content.anchoredPosition = new Vector2(0f, inset);

        // 가운데 흰 줄 (L 동안 옆으로 그어짐)
        if (t < L)
        {
            float k = 1f - Mathf.Pow(1f - t / L, 2f);
            centerLine.color = Color.white;
            centerLine.rectTransform.sizeDelta = new Vector2(PanelW * k, 2f);
            centerLine.rectTransform.anchoredPosition = new Vector2(Margin + PanelW * (1f - k) * 0.5f, -(Margin + PanelH * 0.5f - 1f));
        }
        else centerLine.color = new Color(1f, 1f, 1f, 0f);

        // 열리는 가장자리 두 줄
        bool edges = t >= L && t < L + O + 0.03f;
        float topY = Margin + inset, botY = Margin + PanelH - inset;
        SetEdge(edgeTop, edgeTopGlow, edges, topY);
        SetEdge(edgeBottom, edgeBottomGlow, edges, botY - 2f);

        // 판 밝기 1.45 → 1, 흰 빛 0.55 → 0 (0.4초)
        float gl = t < L ? 1f : Mathf.Max(0f, 1f - (t - L) / (O + G));
        whiteOver.color = new Color(1f, 1f, 1f, gl * 0.45f * 0.5f);
        float w = t / 0.4f;
        float washA = w < 0.16f ? 0.55f : w < 1f ? Mathf.Lerp(0.55f, 0f, 1f - Mathf.Pow(1f - (w - 0.16f) / 0.84f, 3f)) : 0f;
        washImg.color = A(Wash, washA);

        // 빛기둥 0.25초 깜빡 켜짐
        float bk = t / 0.25f;
        float beamA = bk < 0.2f ? 0f : bk < 0.35f ? 0.6f : bk < 0.55f ? 0.15f : bk < 0.7f ? 1f : bk < 1f ? 0.5f : 1f;
        beam.color = A(Mint, 0.30f * beamA);
        padGlow.color = A(Mint, 0.30f * beamA);
        pad.color = A(Mint, 0.8f * beamA);

        // 재킷: 0.42초부터 0.3초 동안 깜빡이며 들어온다
        float jk = (t - 0.42f) / 0.3f;
        float ja, jb;
        if (jk < 0f) { ja = 0f; jb = 1f; }
        else if (jk < 0.1f) { ja = 0f; jb = 1f; }
        else if (jk < 0.22f) { ja = 0.85f; jb = 1.8f; }
        else if (jk < 0.34f) { ja = 0.15f; jb = 1f; }
        else if (jk < 0.48f) { ja = 1f; jb = 1.5f; }
        else if (jk < 0.6f) { ja = 0.5f; jb = 1f; }
        else if (jk < 1f) { ja = 1f; jb = 1.15f; }
        else { ja = 1f; jb = 1f; }
        jacket.color = new Color(1f, 1f, 1f, ja);
        jacketBright.color = new Color(1f, 1f, 1f, ja * Mathf.Clamp01((jb - 1f) * 0.6f));

        // 지진파·노이즈 줄·점
        bool noisy = t < L + O + G;
        noiseImg.enabled = noisy;
        if (noisy) DrawNoise(gl);
        else if (noiseDirty) ClearNoise(); // 등장이 끝나면 여백까지 한 번 깨끗이 지운다
    }

    private void SetEdge(Image line, Image glow, bool on, float y)
    {
        line.color = new Color(1f, 1f, 1f, on ? 1f : 0f);
        line.rectTransform.anchoredPosition = new Vector2(Margin, -y);
        glow.color = A(Mint, on ? 0.8f : 0f);
        glow.rectTransform.anchoredPosition = new Vector2(Margin - 10, -(y - 7f));
    }

    // 반 해상도 그림에 그린다 (1px = 판 2px)
    private void DrawNoise(float gl)
    {
        System.Array.Clear(noisePx, 0, noisePx.Length);
        int px0 = Mathf.RoundToInt(Margin / 2f), pw = Mathf.RoundToInt(PanelW / 2f);
        int py0 = Mathf.RoundToInt(Margin / 2f), ph = Mathf.RoundToInt(PanelH / 2f);
        int midY = py0 + ph / 2;

        if (t < L)
        {
            if (Random.value < 0.65f) Seis(midY, Random.Range(22f, 48f) / 2f, 0.8f);
        }
        else
        {
            int lines = Mathf.RoundToInt(gl * 3f);
            for (int i = 0; i < lines; i++)
            {
                int h = Mathf.Max(1, Mathf.RoundToInt((2f + 6f * gl) / 2f));
                int y = py0 + Random.Range(0, ph - h);
                int jitter = Mathf.RoundToInt(Random.Range(-7f, 7f) * gl);
                byte a = (byte)(255 * Random.Range(0.1f, 0.35f) * gl);
                Color32 c = Random.value < 0.5f ? new Color32(255, 255, 255, a) : new Color32(127, 232, 207, a);
                FillRect(px0 + jitter, y, pw, h, c);
                if (Random.value < 0.12f) FillRect(px0 + jitter + Random.Range(0, pw / 2), y + h + 1, Random.Range(pw / 6, pw / 2), 1, new Color32(255, 90, 120, (byte)(a * 1.5f)));
            }
            if (Random.value < 0.4f * gl + 0.05f) Seis(py0 + Random.Range(ph / 5, ph * 4 / 5), Random.Range(12f, 40f) * (0.4f + gl) / 2f, 0.8f * gl + 0.2f);
            int dots = Mathf.RoundToInt(80f * gl);
            for (int i = 0; i < dots; i++)
                FillRect(px0 + Random.Range(0, pw), py0 + Random.Range(0, ph), 1, 1, new Color32(198, 251, 236, (byte)(200 * gl)));
        }
        noiseTex.SetPixels32(noisePx);
        noiseTex.Apply(false, false);
        noiseDirty = true;
    }

    private void ClearNoise()
    {
        if (!noiseTex) return;
        System.Array.Clear(noisePx, 0, noisePx.Length);
        noiseTex.SetPixels32(noisePx);
        noiseTex.Apply(false, false);
        noiseDirty = false;
    }

    // 지진파 한 줄: 대부분 평평하다가 가끔 날카롭게 튄다 (흰 선 + 민트 선)
    private void Seis(int y, float amp, float alpha)
    {
        byte a = (byte)(255 * Mathf.Clamp01(alpha));
        var white = new Color32(255, 255, 255, a);
        var mint = new Color32(127, 232, 207, (byte)(a * 0.8f));
        int x = 0;
        int prevX = 0, prevY = y;
        while (x < NW)
        {
            float r = Random.value;
            if (r < 0.07f)
            {
                // 날카로운 스파이크: 2px 간격 3점
                for (int s = 0; s < 3; s++)
                {
                    int nx = x + s;
                    int ny = y + Mathf.RoundToInt((Random.value < 0.5f ? -1f : 1f) * amp * Random.Range(0.6f, 2f));
                    Line(prevX, prevY, nx, ny, white);
                    Line(prevX, prevY + 1, nx, ny + 1, mint);
                    prevX = nx; prevY = ny;
                }
                x += 3;
            }
            else
            {
                x += Random.Range(2, 6);
                float k = r < 0.35f ? 0.35f : 0.08f;
                int ny = y + Mathf.RoundToInt(Random.Range(-1f, 1f) * amp * k);
                Line(prevX, prevY, x, ny, white);
                Line(prevX, prevY + 1, x, ny + 1, mint);
                prevX = x; prevY = ny;
            }
        }
    }

    private void Line(int x0, int y0, int x1, int y1, Color32 c)
    {
        int dx = Mathf.Abs(x1 - x0), dy = -Mathf.Abs(y1 - y0);
        int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
        int err = dx + dy;
        for (int guard = 0; guard < 2000; guard++)
        {
            Plot(x0, y0, c);
            if (x0 == x1 && y0 == y1) break;
            int e2 = 2 * err;
            if (e2 >= dy) { err += dy; x0 += sx; }
            if (e2 <= dx) { err += dx; y0 += sy; }
        }
    }

    private void FillRect(int x, int y, int w, int h, Color32 c)
    {
        for (int j = y; j < y + h; j++)
            for (int i = x; i < x + w; i++)
                Plot(i, j, c);
    }

    // (x, y)는 위에서부터. 텍스처는 아래가 0이라 뒤집는다
    private void Plot(int x, int y, Color32 c)
    {
        if (x < 0 || x >= NW || y < 0 || y >= NH) return;
        int idx = (NH - 1 - y) * NW + x;
        if (noisePx[idx].a < c.a) noisePx[idx] = c;
    }

    // ───────────────────────── 파형 ─────────────────────────
    // 미리듣기 구간을 72칸으로 나눠 실제 소리 크기(RMS)로. 소리를 미리 풀어 둔 곡이 아니면 시안의 가짜 파형
    private float[] Waveform(AudioClip clip, float startRatio, float previewLength)
    {
        var values = new float[WaveBars];
        if (!clip)
        {
            FakeWave(values);
            return values;
        }
        if (waveCache.TryGetValue(clip.name, out var cached)) return cached;

        bool ok = false;
        try
        {
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.LoadAudioData() && clip.loadState == AudioDataLoadState.Loaded)
            {
                float start = clip.length * startRatio;
                float len = Mathf.Min(previewLength, clip.length - start);
                int ch = Mathf.Max(1, clip.channels);
                int per = Mathf.Max(256, Mathf.RoundToInt(len / WaveBars * clip.frequency / 4f)); // 칸마다 1/4만 읽는다
                var chunk = new float[per * ch];
                float peak = 0.0001f;
                for (int i = 0; i < WaveBars; i++)
                {
                    int offset = Mathf.Clamp((int)((start + len * i / WaveBars) * clip.frequency), 0, Mathf.Max(0, clip.samples - per));
                    clip.GetData(chunk, offset);
                    double sum = 0;
                    for (int j = 0; j < chunk.Length; j++) sum += chunk[j] * chunk[j];
                    values[i] = Mathf.Sqrt((float)(sum / chunk.Length));
                    peak = Mathf.Max(peak, values[i]);
                }
                for (int i = 0; i < WaveBars; i++) values[i] = Mathf.Clamp01(0.12f + 0.88f * values[i] / peak);
                ok = true;
            }
        }
        catch { ok = false; }

        if (!ok) FakeWave(values);
        waveCache[clip.name] = values;
        return values;
    }

    private static void FakeWave(float[] values)
    {
        for (int i = 0; i < values.Length; i++)
            values[i] = Mathf.Clamp01(0.18f + Mathf.Abs(Mathf.Sin(i * 0.55f) * Mathf.Cos(i * 0.17f + 1f)) * 0.7f + ((i * 37) % 11) / 90f);
    }

    // ───────────────────────── 도우미 ─────────────────────────
    private static string Clock(float seconds)
    {
        int s = Mathf.Max(0, Mathf.FloorToInt(seconds));
        return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    private static Rect SquareCrop(Texture tex)
    {
        if (!tex || tex.width == tex.height) return new Rect(0, 0, 1, 1);
        float a = tex.width / (float)tex.height;
        return a > 1f ? new Rect((1f - 1f / a) * 0.5f, 0f, 1f / a, 1f) : new Rect(0f, (1f - a) * 0.5f, 1f, a);
    }

    private static Color A(Color c, float a)
    {
        c.a = a;
        return c;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    // 부모 왼쪽 위 기준 (x, y 아래로 +)
    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private static Image Img(string name, Transform parent, Sprite sprite, Color color, float x, float y, float w, float h)
    {
        var rt = NewRect(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        Place(rt, x, y, w, h);
        return img;
    }

    private static RawImage Raw(string name, Transform parent, Texture tex, Color color, float x, float y, float w, float h)
    {
        var rt = NewRect(name, parent);
        var img = rt.gameObject.AddComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        Place(rt, x, y, w, h);
        return img;
    }

    private static TextMeshProUGUI Text(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color,
        TextAlignmentOptions align, float x, float y, float w, float h, float spacing = 0f, bool italic = false)
    {
        var t = IngameV2Art.Text(name, parent, font, text, size, color, align, spacing, italic);
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    // 민트 발광 + 좌우 1.5px 빨강·청록 갈라짐
    private static TextMeshProUGUI Glitch(string name, Transform parent, TMP_FontAsset font, string text, float size, Color color,
        TextAlignmentOptions align, float x, float y, float w, float h, out TextMeshProUGUI red, out TextMeshProUGUI cyan, bool italic = false)
    {
        var main = IngameV2Art.GlitchText(name, parent, font, text, size, color, align, 1.5f, italic, 0f, out red, out cyan);
        red.color = new Color(1f, 0.3f, 0.37f, 0.45f);
        cyan.color = new Color(0.35f, 0.91f, 1f, 0.45f);
        Place((RectTransform)main.transform.parent, x, y, w, h);
        IngameV2Art.Glow(main, A(Mint, 0.5f), 0.65f);
        return main;
    }

    private static void SetGlitchText(TextMeshProUGUI main, TextMeshProUGUI red, TextMeshProUGUI cyan, string text)
    {
        main.text = red.text = cyan.text = text;
    }

    private Texture2D Keep(Texture2D tex)
    {
        tex.hideFlags = HideFlags.DontSave;
        created.Add(tex);
        return tex;
    }

    private Texture2D GradientV(params (float pos, Color c)[] stops)
    {
        var tex = new Texture2D(1, 128, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 128; y++) tex.SetPixel(0, 127 - y, Sample(y / 127f, stops));
        tex.Apply();
        return Keep(tex);
    }

    private Texture2D GradientH(params (float pos, Color c)[] stops)
    {
        var tex = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < 128; x++) tex.SetPixel(x, 0, Sample(x / 127f, stops));
        tex.Apply();
        return Keep(tex);
    }

    private Texture2D TileY(int period, int on)
    {
        var tex = new Texture2D(1, period, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
        for (int y = 0; y < period; y++) tex.SetPixel(0, period - 1 - y, y < on ? Color.white : Color.clear);
        tex.Apply();
        return Keep(tex);
    }

    // 안쪽 가장자리가 은은하게 밝은 판 (inset 0 0 40px)
    private Texture2D InnerGlow()
    {
        const int w = 47, h = 63;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Min(Mathf.Min(x, w - 1 - x), Mathf.Min(y, h - 1 - y)) / 4f; // 판 40px ≈ 4칸
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, 0.12f * Mathf.Clamp01(1f - d)));
            }
        tex.Apply();
        return Keep(tex);
    }

    private static Color Sample(float u, (float pos, Color c)[] stops)
    {
        if (u <= stops[0].pos) return stops[0].c;
        for (int i = 1; i < stops.Length; i++)
            if (u <= stops[i].pos)
                return Color.Lerp(stops[i - 1].c, stops[i].c, (u - stops[i - 1].pos) / Mathf.Max(0.0001f, stops[i].pos - stops[i - 1].pos));
        return stops[stops.Length - 1].c;
    }
}
