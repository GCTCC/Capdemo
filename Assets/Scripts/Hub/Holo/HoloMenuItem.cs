using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

// 홀로그램 허브 메인 메뉴의 버튼 하나. 마우스를 올리면 HoloMenu에 "나 선택" 을, 클릭하면 "실행" 을 부탁한다.
// 실제 하이라이트(커지고 민트로 바뀜)는 같은 오브젝트의 HoloHover가, 선택 막대·연결선·씬 이동은 HoloMenu가 맡는다.
[RequireComponent(typeof(HoloHover))]
public class HoloMenuItem : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler
{
    [Tooltip("눌렀을 때 넘어갈 씬 이름. 비워 두면 '준비 중' 으로 지직거리기만 한다. 씬은 빌드 프로필 씬 목록에 있어야 한다.")]
    [SerializeField] private string targetScene = "";

    [Tooltip("싱글 플레이처럼 곡 선택 화면으로 갈 때 켠다 (돌아올 씬으로 이 허브를 알려 준다)")]
    [SerializeField] private bool opensSongSelect = false;

    [Tooltip("스토리 모드처럼 이야기로 들어갈 때 켠다 (지직 전환 대신 영화처럼 닫히는 스토리 전환을 쓴다)")]
    [SerializeField] private bool opensStory = false;

    [Tooltip("선택됐을 때 오른쪽 연결선 끝에 뜨는 글")]
    [SerializeField] private string caption = "";

    [Tooltip("씬을 넘기지 않고 지금 화면 위에 띄울 창 프리팹 (예: 설정 = Assets/Prefabs/UI/SettingsPanel.prefab). 넣어 두면 Target Scene보다 먼저 쓴다")]
    [SerializeField] private HoloPopup panelPrefab;

    [Header("잠금 (스토리 진행으로 해금)")]
    [Tooltip("챕터를 이만큼 클리어해야 열린다. 0이면 항상 열림. 싱글 플레이·아카이브 = 1 (튜토리얼 챕터 = 첫 곡까지)\n" +
             "잠겨 있으면 흐려지고 홀로그램 자물쇠가 뜬다. 처음 열리는 순간 로비에서 자물쇠가 깨지는 연출이 한 번 나온다")]
    [SerializeField, Min(0)] private int requiredChapters = 0;
    [Tooltip("잠긴 버튼을 눌렀을 때 연결선 끝에 뜨는 글")]
    [SerializeField] private string lockedText = "LOCKED  ·  스토리 모드를 먼저 진행하세요";
    [Tooltip("자물쇠 위치: 버튼 오른쪽 끝에서 얼마나 떨어질지 (왼쪽이 -)")]
    [SerializeField] private Vector2 lockOffset = new Vector2(-46f, 0f);
    [SerializeField, Min(8f)] private float lockSize = 46f;
    [Tooltip("잠겼을 때 버튼 밝기 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float lockedAlpha = 0.35f;
    [Tooltip("자물쇠가 깨질 때 소리 (비우면 소리 없음)")]
    [SerializeField] private AudioClip unlockSound;

    [Header("스토리 모드 버튼 전용")]
    [Tooltip("챕터별 시작 씬. 위에서부터 Chapter 2, Chapter 3, … (클리어한 챕터 수 + 1 번째 챕터로 들어간다).\n" +
             "비어 있는 챕터는 '준비 중'. 시작 자리는 그 씬의 챕터 묶음(ShowWhen) 안 MapSpawnPoint(Default Arrival)가 정한다")]
    [SerializeField] private string[] chapterStartScenes = new string[0];
    [Tooltip("예전 칸: Chapter Start Scenes의 Chapter 2 칸이 비어 있을 때만 쓴다")]
    [SerializeField] private string afterTutorialScene = "";
    [Tooltip("다음 챕터가 준비 중일 때 연결선 끝에 뜨는 글. {0} 자리에 챕터 번호가 들어간다")]
    [SerializeField] private string afterTutorialText = "CHAPTER {0}  ·  준비 중입니다";

    private HoloMenu menu;

    public string TargetScene => targetScene;
    public bool OpensSongSelect => opensSongSelect;
    public bool OpensStory => opensStory;
    public string Caption => caption;
    public void SetCaption(string text) => caption = text; // HoloStoryProgress가 진행에 맞춰 바꾼다 (씬에는 저장 안 됨)
    public HoloPopup PanelPrefab => panelPrefab;
    public int RequiredChapters => requiredChapters;
    public bool IsLocked => requiredChapters > 0 && SaveData.GetChaptersCleared() < requiredChapters;
    public string LockedText => lockedText;
    public Vector2 LockOffset => lockOffset;
    public float LockSize => lockSize;
    public float LockedAlpha => lockedAlpha;
    public AudioClip UnlockSound => unlockSound;
    public string AfterTutorialScene => afterTutorialScene;
    public string AfterTutorialText => afterTutorialText;

    // 이 챕터(2 이상)를 시작할 씬. 없으면 빈 문자열
    public string StartSceneFor(int chapter)
    {
        int i = chapter - 2;
        if (chapterStartScenes != null && i >= 0 && i < chapterStartScenes.Length && !string.IsNullOrWhiteSpace(chapterStartScenes[i]))
            return chapterStartScenes[i].Trim();
        return chapter == 2 ? afterTutorialScene : "";
    }

    // 이 챕터가 준비 중일 때 뜨는 글
    public string NotReadyText(int chapter)
    {
        string text = string.IsNullOrEmpty(afterTutorialText) ? "CHAPTER {0}  ·  준비 중입니다" : afterTutorialText;
        if (text.Contains("{0}")) return string.Format(text, chapter);
        return chapter == 2 ? text : $"CHAPTER {chapter}  ·  준비 중입니다"; // 예전 문구("CHAPTER 2 …")가 저장돼 있어도 번호가 맞게
    }
    public HoloLockBadge Lock { get; private set; }

    // 처음 누를 때 만들어 두고 다음부터는 다시 연다
    private HoloPopup panelInstance;

    public void OpenPanel()
    {
        if (!panelPrefab) return;
        if (!panelInstance) panelInstance = HoloPopup.Spawn(panelPrefab);
        panelInstance.Open();
    }
    public HoloHover Hover { get; private set; }

    private void Awake()
    {
        Hover = GetComponent<HoloHover>();
        menu = GetComponentInParent<HoloMenu>();
        // 잠금이 걸린 버튼에만 자물쇠를 붙인다 (잠겨 있거나, 막 열려서 깨지는 연출을 아직 안 봤을 때)
        if (requiredChapters > 0) Lock = HoloLockBadge.Attach(this);
    }

    private void OnEnable()
    {
        RefreshSongCount();
    }

    // 기존 씬에 저장된 "8곡 수록"도 플레이 시 실제 곡 선택 목록의 개수로 갱신한다.
    public void RefreshSongCount()
    {
        if (!opensSongSelect) return;
        var tag = transform.Find("Content/Tag/Text");
        var label = tag != null ? tag.GetComponent<TMP_Text>() : null;
        if (label == null) return;
        var loader = GetComponent<ChartAutoLoader>();
        bool temporary = loader == null;
        if (temporary) loader = gameObject.AddComponent<ChartAutoLoader>();
        try { label.text = loader.GetAvailableSongs().Count + "곡 수록"; }
        finally { if (temporary) Destroy(loader); }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (menu) menu.Select(this);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (menu) menu.Submit(this);
    }
}
