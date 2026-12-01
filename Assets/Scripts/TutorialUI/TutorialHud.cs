using UnityEngine;
using UnityEngine.SceneManagement;

// 튜토리얼 UI 관리자 (2단계). 씬에 놓을 것 없음: 게임이 시작되면 저절로 생겨 씬이 바뀌어도 남는다.
// 진행 관리자(Progress)의 신호를 듣고 화면을 켜고 끈다. 저장 데이터는 직접 고치지 않는다(닫힘만 Progress에 알림).
//   위치 갱신   ← Progress.AreaEntered
//   조작 안내   ← Progress.ControlsGuideRequested (위치 갱신이 꺼진 뒤)
//   첫 안내     ← Progress.GuideRequested / GuideHidden
//   목표 패널   ← Progress.QuestChanged / Changed
//   NPC·포탈·목표 지점 표시 ← 매 프레임 (WorldMarkers)
// 구역 에셋이 있는 씬(맵)에서만 보이고, 대화·스토리·일시정지·씬 전환 중에는 숨는다.
// 글꼴·소리: Assets/Data/UI/튜토리얼UI모양 (없으면 켜지지 않는다)
public class TutorialHud : MonoBehaviour
{
    private static TutorialHud instance;

    // NPC 머리 위 표시를 이 UI가 그리는지 (그러면 NpcInteract의 예전 Prompt는 끈다)
    public static bool DrawsNpcMarks => instance && instance.style && instance.style.npcMarks;

    private TutorialUiStyle style;
    private CanvasGroup rootGroup;
    private RectTransform layer;
    private WorldMarkers markers;
    private ObjectivePanel objective;
    private LocationBanner banner;
    private GuideWindow guide;
    private ControlsGuideWindow controls;
    private AudioSource sfx;

    private StoryOverlay overlay;
    private PlayerController2D player;
    private float nextFind;

    private AreaData pendingBanner;
    private float bannerReadyAt;
    private float lastBusyAt;
    private ControlsGuide pendingControls;
    private GuideData pendingGuide;
    private float visible;
    private AreaData shownArea;
    private NpcInteract guideNpc;
    private GuideData guideNpcFor;
    private float guideNpcAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Boot()
    {
        var cat = Progress.Catalog;
        var style = cat ? cat.UiStyle : null;
        if (!style)
        {
            if (cat) Debug.Log("[TutorialHud] 튜토리얼 UI 모양 에셋이 없어 튜토리얼 UI를 켜지 않습니다. " +
                               "Tools > CapDemo > 데이터 > 기본 에셋 만들기 로 만들 수 있어요.");
            return;
        }
        var go = new GameObject("[TutorialHud]");
        DontDestroyOnLoad(go);
        var hud = go.AddComponent<TutorialHud>();
        hud.style = style;
        hud.Build();
        instance = hud;
    }

    private void Build()
    {
        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;

        var canvas = HoloUI.CreateOverlayCanvas("TutorialHudCanvas", style.sortingOrder);
        canvas.transform.SetParent(transform, false);
        rootGroup = canvas.GetComponent<CanvasGroup>();
        rootGroup.blocksRaycasts = false;
        rootGroup.interactable = false;
        rootGroup.alpha = 0f;
        var raycaster = canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>();
        if (raycaster) raycaster.enabled = false;

        layer = (RectTransform)canvas.transform;
        markers = WorldMarkers.Build(layer, style);
        objective = ObjectivePanel.Build(layer, style, Play);
        guide = GuideWindow.Build(layer, style, Play);
        banner = LocationBanner.Build(layer, style, Play);
        controls = ControlsGuideWindow.Build(layer, style, Play);

        Progress.AreaEntered += OnAreaEntered;
        Progress.ControlsGuideRequested += OnControlsRequested;
        Progress.GuideRequested += OnGuideRequested;
        Progress.GuideHidden += OnGuideHidden;
        Progress.QuestChanged += OnQuestChanged;
        Progress.Changed += OnChanged;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        Progress.AreaEntered -= OnAreaEntered;
        Progress.ControlsGuideRequested -= OnControlsRequested;
        Progress.GuideRequested -= OnGuideRequested;
        Progress.GuideHidden -= OnGuideHidden;
        Progress.QuestChanged -= OnQuestChanged;
        Progress.Changed -= OnChanged;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void Play(AudioClip clip)
    {
        if (!clip || !sfx) return;
        sfx.PlayOneShot(clip, GameSettings.SfxVolume * style.volume);
    }

    // ── 신호 ──

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        // 구역·안내는 Progress가 같은 이벤트에서 보내므로(순서가 정해져 있지 않음) 여기서는 씬 물건만 다시 찾는다.
        // 구역이 바뀐 것은 Update에서 Progress.CurrentArea를 보고 처리한다
        overlay = null;
        player = null;
        nextFind = 0f;
        guideNpc = null;
        markers.Clear();
        controls.HideNow();
    }

    private void OnAreaEntered(AreaData area, bool showBanner)
    {
        banner.HideNow();
        pendingBanner = showBanner ? area : null;
        bannerReadyAt = Time.unscaledTime + style.bannerDelay;
    }

    private void OnControlsRequested(ControlsGuide g) => pendingControls = g;

    private void OnGuideRequested(GuideData g)
    {
        if (guide.Current) guide.HideNow();
        pendingGuide = g;
    }

    private void OnGuideHidden(GuideData g)
    {
        if (guide.Current == g) guide.Close(false);
        if (pendingGuide == g) pendingGuide = null;
    }

    private void OnQuestChanged()
    {
        if (Progress.CurrentArea) objective.Refresh(true);
    }

    private void OnChanged()
    {
        if (Progress.CurrentArea) objective.Refresh(false);
    }

    // ── 매 프레임 ──

    private void Update()
    {
        if (Time.unscaledTime >= nextFind)
        {
            nextFind = Time.unscaledTime + 1f;
            if (!overlay) overlay = FindAnyObjectByType<StoryOverlay>();
            if (!player) player = FindAnyObjectByType<PlayerController2D>();
        }

        // 구역이 바뀜: 맵 밖으로 나가면 모두 내리고, 맵이면 목표를 다시 그린다
        if (Progress.CurrentArea != shownArea)
        {
            shownArea = Progress.CurrentArea;
            if (!shownArea)
            {
                pendingBanner = null;
                pendingControls = null;
                banner.HideNow();
                objective.HideNow();
                controls.HideNow();
            }
            else objective.Refresh(false);
        }

        bool inMap = Progress.CurrentArea;
        bool talking = player && player.IsTalking;
        bool story = overlay && overlay.IsPlaying;
        bool transition = HoloTransition.IsBusy || ScreenFader.IsBusy;
        bool busy = talking || story || GamePause.IsPaused || transition || HoloPopup.AnyOpen;

        visible = Mathf.MoveTowards(visible, inMap && !busy ? 1f : 0f, Time.unscaledDeltaTime * 8f);
        rootGroup.alpha = visible;
        if (!inMap)
        {
            markers.HideAll();
            return;
        }

        // 첫 안내는 대화가 시작되면 꺼진다 (보이는지와 상관없이 매 프레임 검사)
        if (guide.Current != guideNpcFor || Time.unscaledTime >= guideNpcAt)
        {
            guideNpcFor = guide.Current;
            guideNpcAt = Time.unscaledTime + 0.25f;
            guideNpc = guide.Current ? FindGuideNpc(guide.Current) : null;
        }
        NpcInteract target = guideNpc;
        Vector2? point = null;
        if (target && markers && Camera.main)
        {
            var sp = Camera.main.WorldToScreenPoint(target.transform.position + Vector3.up * NpcHead(target));
            if (sp.z >= 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, sp, null, out var lp)) point = lp;
        }
        guide.Tick(target, point, talking || story);

        if (busy)
        {
            lastBusyAt = Time.unscaledTime;
            return;
        }
        markers.Tick(player);

        // 위치 갱신 → (꺼진 뒤) 조작 안내 → 첫 안내 순서로 하나씩
        // (씬 전환 연출이 끝나고 Banner Delay만큼 뒤)
        if (pendingBanner && Time.unscaledTime >= bannerReadyAt && Time.unscaledTime >= lastBusyAt + style.bannerDelay)
        {
            banner.Show(pendingBanner);
            pendingBanner = null;
            return;
        }
        if (banner.IsPlaying || pendingBanner) return;
        if (pendingControls && !controls.IsShown)
        {
            controls.Show(pendingControls);
            pendingControls = null;
            return;
        }
        if (controls.IsShown) return;
        if (pendingGuide)
        {
            guide.Show(pendingGuide);
            pendingGuide = null;
        }
    }

    // 안내가 가리킬 NPC: Point At Npc Id가 있으면 그 NPC, NPC 범위 안내면 지금 가까이 있는 대화 가능 NPC
    private NpcInteract FindGuideNpc(GuideData g)
    {
        string id = !string.IsNullOrEmpty(g.PointAtNpcId) ? g.PointAtNpcId
                  : g.When == GuideData.Trigger.NpcRange && !string.IsNullOrEmpty(g.TriggerId) ? g.TriggerId : null;
        NpcInteract best = null;
        float bestDist = float.MaxValue;
        foreach (var npc in FindObjectsByType<NpcInteract>(FindObjectsSortMode.None))
        {
            if (id != null)
            {
                if (npc.NpcId == id) return npc;
                continue;
            }
            if (g.When != GuideData.Trigger.NpcRange || npc.CurrentMark != NpcInteract.Mark.Talk) continue;
            float d = player ? Mathf.Abs(npc.transform.position.x - player.transform.position.x) : 0f;
            if (d < bestDist)
            {
                bestDist = d;
                best = npc;
            }
        }
        return best;
    }

    private float NpcHead(NpcInteract npc)
    {
        float top = float.MinValue;
        foreach (var r in npc.GetComponentsInChildren<SpriteRenderer>())
            if (r.enabled && r.sprite) top = Mathf.Max(top, r.bounds.max.y);
        return top == float.MinValue ? 2f : top - npc.transform.position.y + style.npcMarkHeight + 0.6f;
    }
}
