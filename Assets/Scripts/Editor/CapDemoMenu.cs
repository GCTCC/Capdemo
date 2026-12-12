using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// 에디터 상단 메뉴 Tools > CapDemo > 플레이 데이터 / 튜토리얼 테스트
// 저장된 진행 상황(클리어한 챕터 수)을 지우거나 바꾸거나 확인하고,
// 맵 씬을 바로 Play할 때 튜토리얼을 몇 단계로 시작할지 고른다.
public static class CapDemoMenu
{
    [MenuItem("Tools/CapDemo/플레이 데이터/초기화")]
    private static void ResetProgress()
    {
        SaveData.ResetProgress();
        Debug.Log("[CapDemo] 플레이 데이터를 초기화했습니다. 다음 시작은 튜토리얼(TutoScene)입니다.");
    }

    [MenuItem("Tools/CapDemo/플레이 데이터/튜토리얼 완료로 표시")]
    private static void MarkTutorialCleared()
    {
        SaveData.MarkTutorialCleared();
        Debug.Log("[CapDemo] 튜토리얼 챕터 완료(챕터 1개 클리어)로 표시했습니다. 다음 시작은 HoloHubScene입니다.");
    }

    [MenuItem("Tools/CapDemo/플레이 데이터/확인")]
    private static void LogProgress()
    {
        string test = (int)TestStep == TutorialRun.UseSavedStep ? "저장된 단계" : TestStep.ToString();
        Debug.Log($"[CapDemo] {SaveData.Summary()}\n맵 바로 Play 시 튜토리얼 단계: {test}");
    }

    // ── 튜토리얼 테스트: 맵 씬을 바로 Play할 때의 시작 단계 (타이틀부터 Play하면 무시된다) ──
    private const string TestMenu = "Tools/CapDemo/튜토리얼 테스트/";

    private static TutorialStep TestStep
    {
        get => (TutorialStep)EditorPrefs.GetInt(TutorialRun.TestStepPrefKey, (int)TutorialStep.Exploring);
        set => EditorPrefs.SetInt(TutorialRun.TestStepPrefKey, (int)value);
    }

    [MenuItem(TestMenu + "프롤로그 (집)", false, 0)]
    private static void TestPrologue() => SetTest(TutorialStep.Prologue);

    [MenuItem(TestMenu + "맵 이동 · NPC 대화 (기본)", false, 1)]
    private static void TestExploring() => SetTest(TutorialStep.Exploring);

    [MenuItem(TestMenu + "첫 곡 끝난 직후 (공연 후 장면)", false, 2)]
    private static void TestAfterSong() => SetTest(TutorialStep.FirstSong);

    [MenuItem(TestMenu + "튜토리얼 끝 (장면 없음)", false, 3)]
    private static void TestDone() => SetTest(TutorialStep.Done);

    [MenuItem(TestMenu + "저장된 단계 그대로 (save.json)", false, 20)]
    private static void TestSaved()
    {
        EditorPrefs.SetInt(TutorialRun.TestStepPrefKey, TutorialRun.UseSavedStep);
        Debug.Log($"[CapDemo] 맵 씬을 바로 Play하면 save.json에 저장된 튜토리얼 단계({SaveData.GetTutorialStep()})로 시작합니다.");
    }

    [MenuItem(TestMenu + "저장된 단계 그대로 (save.json)", true)]
    private static bool CheckSaved()
    {
        Menu.SetChecked(TestMenu + "저장된 단계 그대로 (save.json)", (int)TestStep == TutorialRun.UseSavedStep);
        return true;
    }

    [MenuItem(TestMenu + "프롤로그 (집)", true)]
    private static bool CheckPrologue() => Check(TestMenu + "프롤로그 (집)", TutorialStep.Prologue);

    [MenuItem(TestMenu + "맵 이동 · NPC 대화 (기본)", true)]
    private static bool CheckExploring() => Check(TestMenu + "맵 이동 · NPC 대화 (기본)", TutorialStep.Exploring);

    [MenuItem(TestMenu + "첫 곡 끝난 직후 (공연 후 장면)", true)]
    private static bool CheckAfterSong() => Check(TestMenu + "첫 곡 끝난 직후 (공연 후 장면)", TutorialStep.FirstSong);

    [MenuItem(TestMenu + "튜토리얼 끝 (장면 없음)", true)]
    private static bool CheckDone() => Check(TestMenu + "튜토리얼 끝 (장면 없음)", TutorialStep.Done);

    private static void SetTest(TutorialStep step)
    {
        TestStep = step;
        if (Application.isPlaying) TutorialRun.Step = step; // Play 중이면 바로 바꾼다
        Debug.Log($"[CapDemo] 맵 씬을 바로 Play하면 튜토리얼 '{step}' 단계로 시작합니다.");
    }

    private static bool Check(string path, TutorialStep step)
    {
        Menu.SetChecked(path, TestStep == step);
        return true;
    }

    // ── TutoScene 건너뛰기 (테스트용, 에디터에서만) ──
    // 켜 두면 Play 중 TutoScene이 열리는 순간 프롤로그가 끝난 것처럼 TutoStoryEnd를 불러 첫 맵으로 넘어간다
    private const string SkipTutoPrefKey = "CapDemo.SkipTutoScene";
    private const string SkipTutoMenu = TestMenu + "TutoScene 건너뛰기";
    private const string TutoSceneName = "TutoScene";

    private static bool SkipTuto
    {
        get => EditorPrefs.GetBool(SkipTutoPrefKey, false);
        set => EditorPrefs.SetBool(SkipTutoPrefKey, value);
    }

    [InitializeOnLoadMethod]
    private static void HookSkipTuto()
    {
        SceneManager.sceneLoaded -= OnSceneLoadedSkipTuto;
        SceneManager.sceneLoaded += OnSceneLoadedSkipTuto;
    }

    [MenuItem(SkipTutoMenu, false, 40)]
    private static void ToggleSkipTuto()
    {
        SkipTuto = !SkipTuto;
        Debug.Log(SkipTuto
            ? "[CapDemo] TutoScene 건너뛰기 켬: Play 중 TutoScene이 열리면 바로 첫 맵으로 넘어갑니다."
            : "[CapDemo] TutoScene 건너뛰기 끔.");
        // 이미 TutoScene에 있으면 바로 넘긴다
        if (SkipTuto && Application.isPlaying && SceneManager.GetActiveScene().name == TutoSceneName) SkipNow();
    }

    [MenuItem(SkipTutoMenu, true)]
    private static bool CheckSkipTuto()
    {
        Menu.SetChecked(SkipTutoMenu, SkipTuto);
        return true;
    }

    // ── 스토리 곡 건너뛰기 (StoryBeat가 곡을 시작하려 할 때 리듬게임 없이 클리어로 친다) ──

    private const string SkipSongMenu = TestMenu + "스토리 곡 건너뛰기";

    [MenuItem(SkipSongMenu, false, 41)]
    private static void ToggleSkipSong()
    {
        bool on = !EditorPrefs.GetBool(StoryBeat.SkipSongPrefKey, false);
        EditorPrefs.SetBool(StoryBeat.SkipSongPrefKey, on);
        Debug.Log(on
            ? "[튜토리얼 테스트] 스토리 곡 건너뛰기 켬: 맵에서 곡이 시작될 때 리듬게임 없이 클리어로 치고 다음 씬(로비)으로 갑니다."
            : "[튜토리얼 테스트] 스토리 곡 건너뛰기 끔: 곡을 평소처럼 칩니다.");
    }

    [MenuItem(SkipSongMenu, true)]
    private static bool CheckSkipSong()
    {
        Menu.SetChecked(SkipSongMenu, EditorPrefs.GetBool(StoryBeat.SkipSongPrefKey, false));
        return true;
    }

    private static void OnSceneLoadedSkipTuto(Scene scene, LoadSceneMode mode)
    {
        if (!Application.isPlaying || !SkipTuto || scene.name != TutoSceneName) return;
        SkipNow();
    }

    private static void SkipNow()
    {
        var end = Object.FindAnyObjectByType<TutoStoryEnd>();
        if (!end)
        {
            Debug.LogWarning("[CapDemo] TutoScene 건너뛰기: 씬에 TutoStoryEnd가 없어 넘어가지 못했습니다.");
            return;
        }
        if (string.IsNullOrEmpty(SaveData.GetPlayerName())) SaveData.SetPlayerName("테스트"); // 이름 입력도 건너뛰므로
        Debug.Log("[CapDemo] TutoScene 건너뛰기: 프롤로그를 끝낸 것으로 하고 첫 맵으로 넘어갑니다.");
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying && end) end.OnStoryFinished();
        };
    }
}
