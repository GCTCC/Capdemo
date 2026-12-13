using TMPro;
using UnityEngine;

// 로비 스토리 진행도 카드(StoryProgress)와 스토리 모드 버튼 캡션을 저장된 진행에 맞춰 채운다.
// 챕터 이름은 Resources/HoloTransitionSettings 의 Chapter Cards(Title)에서 가져온다 (검은 화면 카드와 같은 곳).
//   - 지금 챕터 = 클리어한 챕터 수 + 1
//   - 칸: 클리어한 챕터만큼 채우고, 지금 챕터 칸은 깜빡인다
//   - NEXT: 진행 중인 퀘스트 단계 문구 (없으면 Next Default)
// Tools > CapDemo > 튜토리얼 흐름 > 로비 스토리 진행도 연결 로 StoryProgress에 붙인다.
[DefaultExecutionOrder(-100)] // HoloMenu가 처음 캡션을 띄우기 전에, HoloSegments가 칸을 채우기 전에
public class HoloStoryProgress : MonoBehaviour
{
    [Tooltip("전체 챕터 수 (n/전체). 0이면 진행도 칸 수를 쓴다")]
    [SerializeField, Min(0)] private int totalChapters = 0;

    [Header("문구 ({0} = 챕터 번호, {1} = 챕터 이름)")]
    [SerializeField] private string chapterFormat = "CHAPTER {0}";
    [SerializeField] private string captionFormat = "CHAPTER {0}  ·  {1}";
    [Tooltip("다음 챕터 시작 씬이 아직 없을 때 캡션")]
    [SerializeField] private string notReadyCaption = "CHAPTER {0}  ·  준비 중";
    [Tooltip("챕터 이름이 비어 있을 때 쓸 이름")]
    [SerializeField] private string untitled = "???";

    [Header("NEXT 줄")]
    [Tooltip("진행 중인 퀘스트가 없을 때")]
    [SerializeField] private string nextDefault = "새 이야기가 기다리고 있다";
    [Tooltip("다음 챕터가 준비 중일 때")]
    [SerializeField] private string nextNotReady = "다음 이야기를 준비하고 있다";

    [Header("연결 (비우면 이름으로 찾는다)")]
    [SerializeField] private TMP_Text chapterText;   // Content/Chapter
    [SerializeField] private TMP_Text titleText;     // Content/Title
    [SerializeField] private TMP_Text nextText;      // Content/Next
    [SerializeField] private HoloSegments segments;  // Content
    [SerializeField] private HoloMenuItem storyItem; // 스토리 모드 버튼 (Opens Story)

    private void Awake()
    {
        if (!chapterText) chapterText = FindText("Chapter");
        if (!titleText) titleText = FindText("Title");
        if (!nextText) nextText = FindText("Next");
        if (!segments) segments = GetComponentInChildren<HoloSegments>(true);
        if (!storyItem)
            foreach (var item in FindObjectsByType<HoloMenuItem>(FindObjectsInactive.Include))
                if (item.OpensStory) { storyItem = item; break; }
        Refresh();
    }

    private void OnEnable() => SaveData.Changed += Refresh;
    private void OnDisable() => SaveData.Changed -= Refresh;

    public void Refresh()
    {
        int cleared = SaveData.GetChaptersCleared();
        int chapter = cleared + 1;
        int total = totalChapters > 0 ? totalChapters : (segments ? Mathf.Max(1, segments.Count) : 6);
        bool ready = chapter <= 1 || (storyItem && !string.IsNullOrEmpty(storyItem.StartSceneFor(chapter)));
        string name = ChapterName(chapter);

        if (chapterText) chapterText.text = Format(chapterFormat, chapter, name);
        if (titleText)
            titleText.text = name + "<size=62%><color=#A8C2BD>  ·  " + Mathf.Min(chapter, total) + "/" + total + "</color></size>";
        if (nextText) nextText.text = ready ? NextLine() : nextNotReady;
        if (segments) segments.Filled = Mathf.Min(total, cleared + (ready ? 0.5f : 0f));
        if (storyItem) storyItem.SetCaption(Format(ready ? captionFormat : notReadyCaption, chapter, name));
    }

    private string ChapterName(int chapter)
    {
        var settings = Resources.Load<HoloTransitionSettings>("HoloTransitionSettings");
        var card = settings ? settings.CardFor(chapter) : null;
        if (card != null && !string.IsNullOrWhiteSpace(card.title)) return card.title.Trim();
        if (chapter <= 1 && settings && !string.IsNullOrWhiteSpace(settings.storyTitle)) return settings.storyTitle.Trim();
        return untitled;
    }

    private string NextLine()
    {
        var step = Progress.ActiveStep;
        if (step != null && !string.IsNullOrWhiteSpace(step.text))
            return System.Text.RegularExpressions.Regex.Replace(step.text, @"\{[A-Za-z0-9_]+\}", "").Trim();
        return nextDefault;
    }

    private static string Format(string format, int chapter, string name)
    {
        try { return string.Format(format ?? "", chapter, name); }
        catch (System.FormatException) { return format; }
    }

    private TMP_Text FindText(string objectName)
    {
        foreach (var t in GetComponentsInChildren<TMP_Text>(true))
            if (t.name == objectName) return t;
        return null;
    }
}
