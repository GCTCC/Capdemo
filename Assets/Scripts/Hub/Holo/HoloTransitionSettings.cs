using TMPro;
using UnityEngine;

// 지직 전환(HoloTransition)의 재료와 시간 설정.
// Assets/Resources/HoloTransitionSettings.asset 하나만 있으면 된다 (허브 만들기 메뉴가 자동으로 만든다).
// 시간·문구·소리를 바꾸고 싶으면 그 파일을 선택해서 Inspector에서 고치면 된다.
[CreateAssetMenu(menuName = "CapDemo/Holo Transition Settings", fileName = "HoloTransitionSettings")]
public class HoloTransitionSettings : ScriptableObject
{
    [Header("재료")]
    [Tooltip("CapDemo/UI/HoloTransition 셰이더로 만든 머티리얼")]
    public Material screenMaterial;
    [Tooltip("로고 큰 글자 폰트")]
    public TMP_FontAsset titleFont;
    [Tooltip("로고 아래 작은 글자 폰트")]
    public TMP_FontAsset monoFont;
    [Tooltip("꺼질 때 소리")]
    public AudioClip offSound;
    [Tooltip("켜질 때 소리")]
    public AudioClip onSound;
    [Range(0f, 1f)] public float volume = 0.8f;

    [Header("로고 문구")]
    public string logoTitle = "RE:WRITE";
    public string logoSub = "TUNING SIGNAL  ·  FM 77.7";
    [Tooltip("로고 그림 (배경 투명 PNG). 넣어 두면 Logo Title 글자 대신 이 그림을 띄운다. 예: Assets/Art/UI/Logo/OTONE_Wordmark.png")]
    public Sprite logoImage;

    [Header("꺼질 때 (초) - 파밧! 하고 빠르게")]
    [Min(0f)] public float offGlitchTime = 0.17f;   // 지직거리며 흔들리는 시간
    [Min(0f)] public float offCollapseTime = 0.17f; // 가로줄로 접히는 시간
    [Min(0f)] public float offShrinkTime = 0.11f;   // 줄이 점으로 줄어드는 시간 (셋 합쳐 약 0.45초)
    [Tooltip("꺼질 때 화면이 흔들리는 세기(픽셀)")]
    [Min(0f)] public float shakeStrength = 55f;
    [Tooltip("접히는 순간 번쩍이는 세기")]
    [Range(0f, 1f)] public float flashStrength = 0.55f;

    [Header("로고 (초)")]
    [Min(0f)] public float logoInTime = 0.30f;
    [Min(0f)] public float logoHoldTime = 0.75f; // 로딩이 빨라도 최소 이만큼은 보여준다
    [Min(0f)] public float logoOutTime = 0.22f;

    [Header("켜질 때 (초)")]
    [Min(0f)] public float lineTime = 0.14f;     // 가운데 가로줄이 양옆으로 뻗는 시간
    [Min(0f)] public float openTime = 0.28f;     // 위아래로 벌어지는 시간
    [Min(0f)] public float settleTime = 0.45f;   // 남은 지직거림이 잦아드는 시간

    [Header("스토리 모드로 들어갈 때 (HoloTransition.LoadStory)")]
    public string storyLabel = "STORY MODE  ·  MEMORY PLAYBACK";
    public string storyTitle = "프롤로그";
    public string storySubtitle = "나의 음악이, 우리의 음악이 되기까지";
    [System.Serializable]
    public class ChapterCard
    {
        [Tooltip("몇 번째 챕터 카드인지 (1 = 프롤로그/튜토리얼, 2 = Chapter 2 …)")]
        [Min(1)] public int chapter = 2;
        public string label = "STORY MODE  ·  CHAPTER 2";
        public string title = "";
        public string subtitle = "";
    }
    [Tooltip("챕터별 검은 화면 카드. 들어가는 챕터 번호와 같은 칸이 있으면 그걸 쓰고, 없으면 위 Story Label/Title/Subtitle을 쓴다")]
    public ChapterCard[] chapterCards = new ChapterCard[0];

    // 이 챕터에 쓸 카드 (없으면 null)
    public ChapterCard CardFor(int chapter)
    {
        if (chapterCards == null) return null;
        foreach (var c in chapterCards)
            if (c != null && c.chapter == chapter) return c;
        return null;
    }

    [Min(0f)] public float storyCloseTime = 0.9f;   // 위아래 검은 막이 닫히는 시간
    [Min(0f)] public float storyTypeSpeed = 0.06f;  // 부제 한 글자씩 찍히는 간격
    [Min(0f)] public float storyHoldTime = 0.9f;    // 다 찍힌 뒤 머무는 시간
    [Min(0f)] public float storyOpenTime = 1.1f;    // 새 씬에서 막이 열리는 시간
}
