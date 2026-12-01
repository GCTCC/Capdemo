using TMPro;
using UnityEngine;

// 튜토리얼 UI(주황 경고 홀로그램, 목표, 위치 갱신, NPC·포탈 표시)의 글꼴·소리·시간 묶음. 게임에 하나.
// Tools > CapDemo > 데이터 > 기본 에셋 만들기 가 Assets/Data/UI/튜토리얼UI모양.asset 으로 만든다.
// 이 에셋이 목록(DataCatalog)에 없으면 튜토리얼 UI는 켜지지 않는다.
[CreateAssetMenu(menuName = "CapDemo/데이터/튜토리얼 UI 모양", fileName = "튜토리얼UI모양", order = 20)]
public class TutorialUiStyle : ScriptableObject
{
    [Header("글꼴")]
    [Tooltip("본문·제목 (시안의 Do Hyeon = BMDOHYEON)")]
    public TMP_FontAsset bodyFont;
    [Tooltip("작은 코드·라벨·키 글자 (neodgm)")]
    public TMP_FontAsset monoFont;
    [Tooltip("낙서 문구 (지하 구역 위치 갱신)")]
    public TMP_FontAsset graffitiFont;

    [Header("소리")]
    [Tooltip("홀로그램이 켜질 때")]
    public AudioClip openSfx;
    [Tooltip("홀로그램이 꺼질 때")]
    public AudioClip closeSfx;
    [Tooltip("목표 하나가 끝났을 때·조작 안내 키를 눌렀을 때 (비우면 켜짐 소리)")]
    public AudioClip tickSfx;
    [Range(0f, 1f)] public float volume = 0.7f;

    [Header("위치 갱신")]
    [Tooltip("씬이 열리고(전환 연출이 끝나고) 이만큼 뒤에 켜진다 (초)")]
    [Min(0f)] public float bannerDelay = 0.3f;
    [Tooltip("다 켜진 뒤 떠 있는 시간 (초)")]
    [Min(0.5f)] public float bannerHold = 2.2f;

    [Header("맵 위 표시")]
    [Tooltip("끄면 NPC 머리 위 표시([F 대화]·!·•••)를 그리지 않고 NPC의 예전 Prompt를 쓴다")]
    public bool npcMarks = true;
    [Tooltip("NPC 표시를 머리(그림 윗변) 위로 띄울 높이 (유닛)")]
    public float npcMarkHeight = 0.35f;
    [Tooltip("포탈 이름표가 펼쳐지는 가로 거리 (유닛)")]
    [Min(0f)] public float portalLabelDistance = 4f;
    [Tooltip("포탈 이름표 위 작은 글자")]
    public string portalCode = "AREA · 이동";

    [Header("화면")]
    [Tooltip("다른 화면과 겹칠 때의 순서. 스토리·대화 화면보다 낮게")]
    public int sortingOrder = 30;
}
