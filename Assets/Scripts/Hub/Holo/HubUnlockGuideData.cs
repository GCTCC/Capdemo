using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// 로비 메뉴가 처음 해금된 뒤 한 번 나오는 안내 (주변이 어두워지고 버튼을 하나씩 비추며 민트 홀로그램 패널로 설명).
// 문구·순서·비출 버튼은 모두 여기서 고친다. 화면 연출은 HubUnlockGuide.cs (HoloHubScene에 놓인다).
// Tools > CapDemo > 튜토리얼 흐름 > "로비 해금 안내 놓기" 가 이 에셋을 만들고 로비에 연결한다.
[CreateAssetMenu(menuName = "CapDemo/데이터/로비 해금 안내", fileName = "안내_로비해금", order = 4)]
public class HubUnlockGuideData : ContentAsset
{
    [Serializable]
    public class Step
    {
        [Tooltip("비출 로비 버튼의 오브젝트 이름 (Item_SINGLEPLAY, Item_STORYMODE, Item_ARCHIVE, Item_SETTINGS)")]
        public string button = "";
        [Tooltip("패널 위 작은 코드 (예: ACCESS 01)")]
        public string code = "ACCESS 01";
        [Tooltip("큰 제목 (한글)")]
        public string title = "";
        [Tooltip("제목 옆 작은 영문")]
        public string english = "";
        [Tooltip("설명. 엔터로 줄을 바꾸면 그대로 나온다")]
        [TextArea(2, 5)] public string body = "";
    }

    [Header("언제")]
    [Tooltip("클리어한 챕터 수가 이 값 이상이면 로비에서 한 번 나온다 (자물쇠 파캉이 끝난 뒤)")]
    [SerializeField, Min(1)] private int requiredChapters = 1;
    [Tooltip("자물쇠가 다 깨진 뒤 안내가 시작되기까지 기다리는 시간(초)")]
    [SerializeField, Min(0f)] private float startDelay = 0.6f;

    [Header("단계 (위에서부터 차례로)")]
    [SerializeField] private List<Step> steps = new List<Step>
    {
        new Step { button = "Item_SINGLEPLAY", code = "ACCESS 01", title = "싱글 플레이", english = "SINGLE PLAY",
                   body = "연 곡을 언제든 골라서 연주할 수 있어요.\n스토리에서 연주한 곡도 여기서 다시 칠 수 있어요." },
        new Step { button = "Item_STORYMODE", code = "ACCESS 02", title = "스토리 모드", english = "STORY MODE",
                   body = "이야기는 여기서 이어져요.\n다음은 CHAPTER 2 · 원래의 소리." },
        new Step { button = "Item_ARCHIVE", code = "ACCESS 03", title = "아카이브", english = "ARCHIVE",
                   body = "스토리에서 모은 테이프와 기록,\n일러스트를 다시 볼 수 있어요." },
        new Step { button = "Item_SETTINGS", code = "ACCESS 04", title = "설정", english = "SETTINGS",
                   body = "소리 크기, 노트 속도와 싱크,\n화면 설정을 여기서 바꿀 수 있어요." },
    };

    [Header("공통 문구")]
    [SerializeField] private string tagText = "UNLOCKED";
    [SerializeField] private string skipText = "SKIP";
    [SerializeField] private string nextText = "NEXT";
    [Tooltip("마지막 단계의 버튼 글자")]
    [SerializeField] private string confirmText = "CONFIRM";
    [Tooltip("안내가 끝나고 화면 가운데 잠깐 뜨는 한 줄. 비우면 안 뜬다")]
    [SerializeField] private string endText = "로비 메뉴를 자유롭게 이용할 수 있어요";
    [Tooltip("안내가 끝나면 선택해 둘 버튼 이름. 비우면 그대로")]
    [SerializeField] private string selectAfter = "Item_STORYMODE";

    [Header("모양")]
    [Tooltip("한글 글꼴 (경기천년제목_Bold SDF)")]
    [SerializeField] private TMP_FontAsset koreanFont;
    [Tooltip("영문·숫자 글꼴 (Oxanium-Bold.ttf). 비우면 한글 글꼴로")]
    [SerializeField] private Font latinFont;
    [SerializeField] private Color accent = new Color32(0x2F, 0xE3, 0xBE, 0xFF);
    [SerializeField] private Color titleColor = new Color32(0xA3, 0xEB, 0xD6, 0xFF);
    [SerializeField] private Color bodyColor = new Color32(0x8F, 0xCF, 0xC1, 0xFF);
    [SerializeField] private Color plateColor = new Color32(0x05, 0x26, 0x21, 0xF2);
    [Tooltip("주변이 어두워지는 정도 (0~1)")]
    [SerializeField, Range(0f, 1f)] private float dimAlpha = 0.7f;
    [SerializeField, Min(300f)] private float panelWidth = 560f;

    [Header("소리 (비워도 됨)")]
    [SerializeField] private AudioClip openSound;
    [SerializeField] private AudioClip nextSound;

    public const string DefaultId = "guide.hub.unlock";
    public string GuideId => string.IsNullOrEmpty(Id) ? DefaultId : Id;
    public int RequiredChapters => requiredChapters;
    public float StartDelay => startDelay;
    public IReadOnlyList<Step> Steps => steps;
    public string TagText => tagText;
    public string SkipText => skipText;
    public string NextText => nextText;
    public string ConfirmText => confirmText;
    public string EndText => endText;
    public string SelectAfter => selectAfter;
    public TMP_FontAsset KoreanFont => koreanFont;
    public Font LatinFont => latinFont;
    public Color Accent => accent;
    public Color TitleColor => titleColor;
    public Color BodyColor => bodyColor;
    public Color PlateColor => plateColor;
    public float DimAlpha => dimAlpha;
    public float PanelWidth => panelWidth;
    public AudioClip OpenSound => openSound;
    public AudioClip NextSound => nextSound;
}
