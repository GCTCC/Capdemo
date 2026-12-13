using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > CapDemo > 데이터 > 진행 테스트 창
// 테스트용: save.json(진행 저장 파일)을 사람이 읽기 쉽게 보여 주고, 원하는 상태로 바꾸거나 저장해 둔 상태로 되돌린다.
// 게임은 Play를 누를 때 save.json을 새로 읽으므로, 여기서 파일만 바꿔 두면 된다. (Play 중에는 보기·슬롯 저장만)
// 슬롯은 프로젝트 밖 저장 파일 폴더의 test_saves/ 에 둔다 (Assets에는 아무것도 안 생긴다).
public class ProgressTestWindow : EditorWindow
{
    // SaveData의 save.json 묶음과 같은 모양 (칸 이름이 같아야 한다)
    [Serializable]
    private class Bundle
    {
        public int version = 1;
        public int chaptersCleared;
        public string playerName = "";
        public int tutorialStep;
        public List<string> metNpcs = new List<string>();
        public List<string> seenDialogues = new List<string>();
        public List<string> seenGuides = new List<string>();
        public List<string> visitedAreas = new List<string>();
        public string activeQuest = "";
        public int activeQuestStep;
        public List<string> finishedQuests = new List<string>();
    }

    private const string SkipTutoPrefKey = "CapDemo.SkipTutoScene"; // CapDemoMenu의 'TutoScene 건너뛰기'와 같은 키
    private const string HubScene = "Assets/Scenes/HoloHubScene.unity";
    private const string Area2Scene = "Assets/Scenes/Map/Area2_LiveHouse.unity";
    private const string Area3Scene = "Assets/Scenes/Map/Area3_HomeStreet.unity";

    private static string SavePath => SaveData.FilePath;
    private static string SlotFolder => Path.Combine(Application.persistentDataPath, "test_saves");

    private Bundle data;
    private DateTime readTime;
    private Vector2 scroll;
    private string newSlotName = "";
    private string filter = "";
    private bool showStories = true, showGuides, showNpcs;
    private List<QuestData> quests = new List<QuestData>();
    private List<ScriptableObject> dialogues = new List<ScriptableObject>();
    private double nextPoll;

    [MenuItem("Tools/CapDemo/데이터/진행 테스트 창", false, 59)]
    private static void Open()
    {
        var w = GetWindow<ProgressTestWindow>("진행 테스트");
        w.minSize = new Vector2(420, 480);
    }

    private void OnEnable()
    {
        FindAssets();
        Read();
        EditorApplication.update += Poll;
    }

    private void OnDisable() => EditorApplication.update -= Poll;

    private void OnFocus()
    {
        FindAssets();
        Read();
    }

    // Play 중에는 게임이 파일을 바꾸므로 0.5초마다 다시 읽는다
    private void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll) return;
        nextPoll = EditorApplication.timeSinceStartup + 0.5;
        if (File.Exists(SavePath) && File.GetLastWriteTimeUtc(SavePath) != readTime)
        {
            Read();
            Repaint();
        }
    }

    private void FindAssets()
    {
        quests = AssetDatabase.FindAssets("t:QuestData").Select(g => AssetDatabase.LoadAssetAtPath<QuestData>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(q => q).OrderBy(q => q.Chapter).ThenBy(q => q.name).ToList();
        dialogues = AssetDatabase.FindAssets("t:StoryChapter").Concat(AssetDatabase.FindAssets("t:NpcDialogue"))
            .Select(g => AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(g)))
            .Where(a => a).OrderBy(a => a is StoryChapter ? 0 : 1).ThenBy(a => a.name).ToList();
    }

    private void Read()
    {
        data = null;
        if (File.Exists(SavePath))
        {
            try { data = JsonUtility.FromJson<Bundle>(File.ReadAllText(SavePath)); }
            catch (Exception e) { Debug.LogWarning("[진행 테스트] save.json을 읽지 못했어요: " + e.Message); }
            readTime = File.GetLastWriteTimeUtc(SavePath);
        }
        if (data == null) data = new Bundle();
        if (data.metNpcs == null) data.metNpcs = new List<string>();
        if (data.seenDialogues == null) data.seenDialogues = new List<string>();
        if (data.seenGuides == null) data.seenGuides = new List<string>();
        if (data.visitedAreas == null) data.visitedAreas = new List<string>();
        if (data.finishedQuests == null) data.finishedQuests = new List<string>();
        if (data.activeQuest == null) data.activeQuest = "";
    }

    private void Write()
    {
        if (EditorApplication.isPlaying) return;
        Directory.CreateDirectory(Path.GetDirectoryName(SavePath));
        File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        readTime = File.GetLastWriteTimeUtc(SavePath);
    }

    // ───────────────────────── 화면 ─────────────────────────
    private void OnGUI()
    {
        if (data == null) Read();
        bool playing = EditorApplication.isPlaying;
        scroll = EditorGUILayout.BeginScrollView(scroll);

        DrawSummary();
        DrawTestSwitches();
        EditorGUILayout.Space(8);
        DrawSlots(playing);
        EditorGUILayout.Space(8);
        DrawPlayButtons(playing);
        EditorGUILayout.Space(8);

        if (playing)
            EditorGUILayout.HelpBox("Play 중에는 보기와 슬롯 저장만 돼요. 바꾸려면 Play를 멈춰 주세요.", MessageType.Info);
        using (new EditorGUI.DisabledScope(playing))
        {
            DrawPresets();
            EditorGUILayout.Space(8);
            DrawEdit();
        }
        EditorGUILayout.EndScrollView();
    }

    private void DrawSummary()
    {
        EditorGUILayout.LabelField("지금 상태", EditorStyles.boldLabel);
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            int c = data.chaptersCleared;
            string where = c <= 0 ? "Chapter 1 (튜토리얼) 진행 중" : "Chapter " + c + " 클리어 → Chapter " + (c + 1) + " 진행 중";
            EditorGUILayout.LabelField(where, EditorStyles.largeLabel);

            var q = FindQuest(data.activeQuest);
            string questLine;
            if (string.IsNullOrEmpty(data.activeQuest)) questLine = "진행 중 퀘스트 없음";
            else if (!q) questLine = "퀘스트 '" + data.activeQuest + "' (에셋을 못 찾음)";
            else
            {
                var step = q.GetStep(data.activeQuestStep);
                questLine = (string.IsNullOrEmpty(q.PanelTitle) ? q.name : q.PanelTitle) + "  ·  " + (data.activeQuestStep + 1) + "/" + q.Steps.Count +
                            "  " + (step != null ? step.text : "(단계 없음)");
            }
            EditorGUILayout.LabelField("퀘스트: " + questLine, EditorStyles.wordWrappedLabel);
            if (data.finishedQuests.Count > 0)
                EditorGUILayout.LabelField("끝낸 퀘스트: " + string.Join(", ", data.finishedQuests), EditorStyles.wordWrappedMiniLabel);
            var stories = data.seenDialogues.Where(n => dialogues.Any(d => d is StoryChapter && d.name == n)).ToList();
            EditorGUILayout.LabelField("본 컷씬: " + (stories.Count > 0 ? string.Join(", ", stories) : "없음"), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.LabelField("본 대화·스토리 " + data.seenDialogues.Count + " · 안내·한 번 장면 " + data.seenGuides.Count +
                                       " · 만난 NPC " + data.metNpcs.Count + " · 튜토리얼 단계 " + (TutorialStep)data.tutorialStep +
                                       " · 이름 '" + data.playerName + "'", EditorStyles.wordWrappedMiniLabel);
        }
    }

    // ── 에디터 테스트 스위치 (켜 두면 저장 상태와 상관없이 동작이 바뀐다) ──
    private void DrawTestSwitches()
    {
        bool replay = EditorPrefs.GetBool(HubUnlockGuide.ReplayPrefKey, false);
        bool skip = EditorPrefs.GetBool(StoryBeat.SkipSongPrefKey, false);
        bool skipTuto = EditorPrefs.GetBool(SkipTutoPrefKey, false);
        if (skipTuto)
            EditorGUILayout.HelpBox("'TutoScene 건너뛰기'가 켜져 있어요: 스토리 모드로 들어가면 프롤로그 컷씬 없이 바로 첫 맵(Area3)으로 가요.", MessageType.Warning);
        if (replay || skip)
            EditorGUILayout.HelpBox((replay ? "'로비 해금 안내 매번 보기'가 켜져 있어요: 챕터 1 클리어 상태면 로비에 올 때마다 안내가 나와요.\n" : "") +
                                    (skip ? "'스토리 곡 건너뛰기'가 켜져 있어요: 스토리 곡을 치지 않고 클리어한 것으로 넘어가요." : ""), MessageType.Warning);
        bool r = EditorGUILayout.ToggleLeft("테스트: 로비 해금 안내 매번 보기", replay);
        if (r != replay) EditorPrefs.SetBool(HubUnlockGuide.ReplayPrefKey, r);
        bool k = EditorGUILayout.ToggleLeft("테스트: 스토리 곡 건너뛰기", skip);
        if (k != skip) EditorPrefs.SetBool(StoryBeat.SkipSongPrefKey, k);
        bool t = EditorGUILayout.ToggleLeft("테스트: TutoScene(프롤로그) 건너뛰기", skipTuto);
        if (t != skipTuto) EditorPrefs.SetBool(SkipTutoPrefKey, t);
    }

    // ── 슬롯 ──
    private void DrawSlots(bool playing)
    {
        EditorGUILayout.LabelField("상태 저장 슬롯", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            newSlotName = EditorGUILayout.TextField(newSlotName);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(newSlotName) || !File.Exists(SavePath)))
                if (GUILayout.Button("지금 상태 저장", GUILayout.Width(110))) SaveSlot(newSlotName.Trim());
        }
        EditorGUILayout.LabelField("예: Ch2 시작 직전, 바텐더 대화 후", EditorStyles.miniLabel);

        if (!Directory.Exists(SlotFolder)) return;
        foreach (var file in Directory.GetFiles(SlotFolder, "*.json").OrderBy(f => File.GetCreationTimeUtc(f)))
        {
            string name = Path.GetFileNameWithoutExtension(file);
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(name, File.GetLastWriteTime(file).ToString("MM-dd HH:mm"));
                using (new EditorGUI.DisabledScope(playing))
                {
                    if (GUILayout.Button("불러오기", GUILayout.Width(70)))
                    {
                        File.Copy(file, SavePath, true);
                        Read();
                        Debug.Log("[진행 테스트] '" + name + "' 상태로 되돌렸어요.");
                    }
                }
                if (GUILayout.Button("X", GUILayout.Width(22)) &&
                    EditorUtility.DisplayDialog("슬롯 지우기", "'" + name + "' 슬롯을 지울까요?", "지우기", "취소"))
                    File.Delete(file);
            }
        }
    }

    private void SaveSlot(string name)
    {
        foreach (char ch in Path.GetInvalidFileNameChars()) name = name.Replace(ch, '_');
        Directory.CreateDirectory(SlotFolder);
        File.Copy(SavePath, Path.Combine(SlotFolder, name + ".json"), true);
        newSlotName = "";
        GUI.FocusControl(null);
        Debug.Log("[진행 테스트] 지금 상태를 '" + name + "' 슬롯에 저장했어요.");
    }

    // ── 바로 시작 ──
    private void DrawPlayButtons(bool playing)
    {
        EditorGUILayout.LabelField("바로 시작", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(playing))
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("로비에서 Play")) PlayFrom(HubScene);
            if (GUILayout.Button("Area2에서 Play")) PlayFrom(Area2Scene);
            if (GUILayout.Button("Area3에서 Play")) PlayFrom(Area3Scene);
        }
    }

    private static void PlayFrom(string scenePath)
    {
        if (!File.Exists(scenePath)) { EditorUtility.DisplayDialog("바로 시작", scenePath + " 씬이 없어요.", "확인"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
        EditorApplication.isPlaying = true;
    }

    // ── 빠른 설정 ──
    private void DrawPresets()
    {
        EditorGUILayout.LabelField("빠른 설정", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("처음부터 (진행 없음)") &&
                EditorUtility.DisplayDialog("처음부터", "진행 기록을 모두 지울까요? (이름은 남겨요. 슬롯은 그대로)", "지우기", "취소"))
            {
                string keep = data.playerName;
                data = new Bundle { playerName = keep };
                Write();
            }
            if (GUILayout.Button("Ch1 클리어 · Ch2 시작 전")) ChapterOneCleared();
        }
    }

    // 첫 곡을 깨고 로비 해금·안내까지 본 상태. Ch2 기록(Ch2 퀘스트·Ch2 이후 컷씬 '봄')은 지운다
    private void ChapterOneCleared()
    {
        data.chaptersCleared = 1;
        data.tutorialStep = (int)TutorialStep.Done;
        foreach (var q in quests)
        {
            if (q.Chapter <= 1) AddUnique(data.finishedQuests, q.Id);
            else data.finishedQuests.Remove(q.Id);
        }
        data.activeQuest = "";
        data.activeQuestStep = 0;
        foreach (var key in new[] { "guide.hub.unlock", "hub_unlock:Item_SINGLEPLAY", "hub_unlock:Item_ARCHIVE" })
            AddUnique(data.seenGuides, key);
        Write();
        // Ch1 밖 컷씬(이름이 Story1·Tuto로 시작하지 않는 StoryChapter)은 '안 봄'으로 되돌린다 (Ch2 시작 전이니까)
        var later = dialogues.Where(d => d is StoryChapter && !d.name.StartsWith("Story1") && !d.name.StartsWith("Tuto") && !d.name.StartsWith("Story_"))
            .Select(d => d.name).Where(n => data.seenDialogues.Contains(n) || data.metNpcs.Contains(n)).ToList();
        foreach (var n in later) { data.seenDialogues.Remove(n); data.metNpcs.Remove(n); }
        data.seenGuides.RemoveAll(g => g.StartsWith("beat:") && !g.Contains("첫공연") && !g.Contains("해금"));
        Write();
        Debug.Log("[진행 테스트] Ch1 클리어 · Ch2 시작 전 상태로 맞췄어요." +
                  (later.Count > 0 ? " '안 봄'으로 되돌린 컷씬: " + string.Join(", ", later) + "." : "") +
                  " NPC 대화 기록은 그대로라 필요하면 아래 목록에서 끄세요.");
    }

    // ── 직접 바꾸기 ──
    private void DrawEdit()
    {
        EditorGUILayout.LabelField("직접 바꾸기", EditorStyles.boldLabel);

        int c = EditorGUILayout.IntSlider("클리어한 챕터 수", data.chaptersCleared, 0, 5);
        if (c != data.chaptersCleared) { data.chaptersCleared = c; Write(); }

        var step = (TutorialStep)EditorGUILayout.EnumPopup("튜토리얼 단계 (Ch1)", (TutorialStep)data.tutorialStep);
        if ((int)step != data.tutorialStep) { data.tutorialStep = (int)step; Write(); }

        // 퀘스트
        var labels = new List<string> { "(없음)" };
        labels.AddRange(quests.Select(q => "CH" + q.Chapter + " · " + q.name + " (" + q.Id + ")"));
        int cur = quests.FindIndex(q => q.Id == data.activeQuest) + 1;
        int pick = EditorGUILayout.Popup("진행 중 퀘스트", cur, labels.ToArray());
        if (pick != cur)
        {
            data.activeQuest = pick == 0 ? "" : quests[pick - 1].Id;
            data.activeQuestStep = 0;
            if (pick > 0) data.finishedQuests.Remove(data.activeQuest);
            Write();
        }
        var active = FindQuest(data.activeQuest);
        if (active && active.Steps.Count > 0)
        {
            var steps = active.Steps.Select((s, i) => (i + 1) + ". " + s.text).ToArray();
            int si = EditorGUILayout.Popup("  단계", Mathf.Clamp(data.activeQuestStep, 0, steps.Length - 1), steps);
            if (si != data.activeQuestStep) { data.activeQuestStep = si; Write(); }
        }

        EditorGUILayout.Space(4);
        filter = EditorGUILayout.TextField("이름으로 찾기", filter);

        showStories = EditorGUILayout.Foldout(showStories, "본 컷씬·대화 (체크 = 봄)", true);
        if (showStories)
        {
            EditorGUI.indentLevel++;
            foreach (var d in dialogues)
            {
                if (!Match(d.name)) continue;
                // NPC 첫 만남 스토리·대사는 '만난 NPC'에도 같은 이름으로 기록된다 (NpcInteract가 그걸로 다시 안 띄운다)
                bool seen = data.seenDialogues.Contains(d.name) || data.metNpcs.Contains(d.name);
                bool now = EditorGUILayout.ToggleLeft((d is StoryChapter ? "[컷씬] " : "[대화] ") + d.name, seen);
                if (now != seen)
                {
                    if (now) AddUnique(data.seenDialogues, d.name);
                    else { data.seenDialogues.Remove(d.name); data.metNpcs.Remove(d.name); }
                    Write();
                }
            }
            EditorGUI.indentLevel--;
        }

        showGuides = EditorGUILayout.Foldout(showGuides, "본 안내·한 번만 나오는 장면 (" + data.seenGuides.Count + ")", true);
        if (showGuides) DrawRemovableList(data.seenGuides, "beat: = StoryBeat Once, hub_unlock: = 로비 자물쇠, 나머지 = 안내");

        showNpcs = EditorGUILayout.Foldout(showNpcs, "만난 NPC (" + data.metNpcs.Count + ")", true);
        if (showNpcs) DrawRemovableList(data.metNpcs, "첫 만남 대사·스토리를 다시 보려면 지우세요");
    }

    private void DrawRemovableList(List<string> list, string help)
    {
        EditorGUI.indentLevel++;
        EditorGUILayout.LabelField(help, EditorStyles.miniLabel);
        string remove = null;
        foreach (var id in list)
        {
            if (!Match(id)) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(id);
                if (GUILayout.Button("지우기", GUILayout.Width(56))) remove = id;
            }
        }
        if (remove != null) { list.Remove(remove); Write(); }
        if (list.Count > 0 && GUILayout.Button("전부 지우기") &&
            EditorUtility.DisplayDialog("전부 지우기", "이 목록을 전부 지울까요?", "지우기", "취소"))
        {
            list.Clear();
            Write();
        }
        EditorGUI.indentLevel--;
    }

    private bool Match(string name) =>
        string.IsNullOrEmpty(filter) || (name ?? "").IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;

    private QuestData FindQuest(string id) => string.IsNullOrEmpty(id) ? null : quests.FirstOrDefault(q => q.Id == id);

    private static void AddUnique(List<string> list, string id)
    {
        if (!string.IsNullOrEmpty(id) && !list.Contains(id)) list.Add(id);
    }
}
