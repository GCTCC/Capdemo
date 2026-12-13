using System.Linq;
using UnityEditor;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

// 에디터 상단 메뉴 Tools > CapDemo > 튜토리얼 흐름
// 프롤로그(Tuto_0)를 TutoScene 대신 Area3_HomeStreet 맵 위에서 재생하도록 한 번에 바꿔 준다.
public static class TutorialFlowMenu
{
    private const string Area3Path = "Assets/Scenes/Map/Area3_HomeStreet.unity";
    private const string Area3Name = "Area3_HomeStreet";
    private const string MainScenePath = "Assets/Scenes/MainScene.unity";
    private const string ProloguePath = "Assets/Story/Tuto_0.asset";
    private const string MapStoryPrefabPath = "Assets/Prefabs/MapStoryCanvas.prefab";
    private const string RhythmV2Path = "Assets/Scenes/RhythmIngame_v2/RhythmScene_v2.unity";

    [MenuItem("Tools/CapDemo/옛 도구/튜토리얼 흐름/프롤로그를 Area3 맵 위에서 재생하기")]
    private static void MovePrologueToArea3()
    {
        var prologue = AssetDatabase.LoadAssetAtPath<StoryChapter>(ProloguePath);
        var storyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapStoryPrefabPath);
        if (!prologue || !storyPrefab)
        {
            EditorUtility.DisplayDialog("튜토리얼 흐름", $"{ProloguePath} 또는 {MapStoryPrefabPath}를 찾지 못했어요.", "확인");
            return;
        }
        if (!EditorUtility.DisplayDialog("튜토리얼 흐름",
                "다음을 바꾸고 저장해요.\n\n" +
                "1. Area3_HomeStreet: 맵용 StoryCanvas와 프롤로그 StoryBeat 추가\n" +
                "2. MainScene: 타이틀이 TutoScene 대신 Area3_HomeStreet로 가게\n" +
                "3. 지금 빌드 프로필 씬 목록에 Area3_HomeStreet, RhythmScene_v2 추가\n\n" +
                "TutoScene 파일은 지우지 않아요.", "진행", "취소"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // 1. Area3에 스토리 화면과 프롤로그 장치를 놓는다
        var area3 = EditorSceneManager.OpenScene(Area3Path, OpenSceneMode.Single);
        if (!Object.FindAnyObjectByType<StoryOverlay>(FindObjectsInactive.Include))
            PrefabUtility.InstantiatePrefab(storyPrefab);
        if (!Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include))
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));

        bool hasBeat = Object.FindObjectsByType<StoryBeat>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Any(b => new SerializedObject(b).FindProperty("requiredStep").intValue == (int)TutorialStep.Prologue);
        if (!hasBeat)
        {
            var beat = new GameObject("StoryBeat_프롤로그").AddComponent<StoryBeat>();
            var so = new SerializedObject(beat);
            so.FindProperty("requiredStep").intValue = (int)TutorialStep.Prologue;
            so.FindProperty("trigger").intValue = (int)StoryBeat.Trigger.Auto;
            so.FindProperty("story").objectReferenceValue = prologue;
            so.FindProperty("nextStep").intValue = (int)TutorialStep.Exploring;
            so.FindProperty("after").intValue = (int)StoryBeat.AfterAction.Stay;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(area3);
        EditorSceneManager.SaveScene(area3);

        // 2. 타이틀이 Area3로 가게
        var main = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
        var title = Object.FindAnyObjectByType<TitleScreen>(FindObjectsInactive.Include);
        if (title)
        {
            var so = new SerializedObject(title);
            so.FindProperty("tutorialSceneName").stringValue = Area3Name;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(main);
            EditorSceneManager.SaveScene(main);
        }
        else Debug.LogWarning("[CapDemo] MainScene에서 TitleScreen을 찾지 못했어요. Tutorial Scene Name을 직접 Area3_HomeStreet로 바꿔 주세요.");

        // 3. 씬 목록
        AddToSceneList(Area3Path);
        AddToSceneList(RhythmV2Path);

        // 테스트 단계도 프롤로그로 맞춰 두면 Area3를 바로 Play했을 때 프롤로그부터 나온다
        EditorPrefs.SetInt(TutorialRun.TestStepPrefKey, (int)TutorialStep.Prologue);

        EditorSceneManager.OpenScene(Area3Path, OpenSceneMode.Single);
        Debug.Log("[CapDemo] 프롤로그를 Area3_HomeStreet 맵 위에서 재생하도록 바꿨어요. " +
                  "Area3를 바로 Play하면 프롤로그부터 나와요 (Tools > CapDemo > 튜토리얼 테스트에서 바꿀 수 있어요).");
    }

    private const string Area2Path = "Assets/Scenes/Map/Area2_LiveHouse.unity";
    private const string LastStoryBeforeShowPath = "Assets/Story/Story1_1.asset"; // 공연 직전 마지막 스토리 (바뀌면 StoryBeat의 Must Have Seen만 바꾸면 된다)
    private const string FirstSongName = "Unite"; // 튜토리얼 곡(Suno)이 나오면 여기만 바꾸고 메뉴를 다시 누른다

    // 이미 놓여 있으면 새로 만들지 않고 값만 다시 맞춘다 (곡 이름 등을 바꿨을 때 다시 눌러도 된다)
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/첫 공연·해금 스위치 놓기 (Area2 + 로비)")]
    private static void PlaceFirstShowBeats()
    {
        var lastStory = AssetDatabase.LoadAssetAtPath<StoryChapter>(LastStoryBeforeShowPath);
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // ① Area2: Story1_1을 끝까지 보면 → 스토리 모드로 첫 곡 (곡 시작 전환 A). 곡이 끝나면 결과창 → 바로 로비
        var area2 = EditorSceneManager.OpenScene(Area2Path, OpenSceneMode.Single);
        {
            var so = new SerializedObject(FindOrMakeBeat(TutorialStep.Exploring, "StoryBeat_첫공연"));
            so.FindProperty("requiredStep").intValue = (int)TutorialStep.Exploring;
            var seen = so.FindProperty("mustHaveSeen");
            seen.arraySize = lastStory ? 1 : 0;
            if (lastStory) seen.GetArrayElementAtIndex(0).objectReferenceValue = lastStory;
            so.FindProperty("requireStorySongCleared").boolValue = false;
            so.FindProperty("trigger").intValue = (int)StoryBeat.Trigger.Auto;
            so.FindProperty("nextStep").intValue = (int)TutorialStep.FirstSong;
            so.FindProperty("after").intValue = (int)StoryBeat.AfterAction.PlaySong;
            so.FindProperty("rhythmSceneName").stringValue = "RhythmScene_v2";
            so.FindProperty("songName").stringValue = FirstSongName;
            so.FindProperty("songReturnScene").stringValue = HubName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(area2);
        EditorSceneManager.SaveScene(area2);

        // ② 로비: 첫 곡을 끝까지 마치고 왔으면 → 챕터 1 클리어 저장 (자물쇠가 보고 파캉 깨진다)
        //    곡 도중 일시정지 '나가기'로 왔을 때는 동작하지 않는다 (Require Story Song Cleared)
        var hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
        {
            var so = new SerializedObject(FindOrMakeBeat(TutorialStep.FirstSong, "StoryBeat_해금"));
            so.FindProperty("requiredStep").intValue = (int)TutorialStep.FirstSong;
            so.FindProperty("requireStorySongCleared").boolValue = true;
            so.FindProperty("trigger").intValue = (int)StoryBeat.Trigger.Auto;
            so.FindProperty("delay").floatValue = 0f;
            so.FindProperty("nextStep").intValue = (int)TutorialStep.Done;
            so.FindProperty("clearChapters").intValue = 1;
            so.FindProperty("after").intValue = (int)StoryBeat.AfterAction.Stay;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorSceneManager.MarkSceneDirty(hub);
        EditorSceneManager.SaveScene(hub);

        AddToSceneList(HubPath);
        AddToSceneList(RhythmV2Path);
        if (!lastStory) Debug.LogWarning($"[CapDemo] {LastStoryBeforeShowPath}를 찾지 못해 첫 공연 스위치의 Must Have Seen이 비어 있어요. 직접 넣어 주세요.");
        Debug.Log($"[CapDemo] Area2에 StoryBeat_첫공연(곡 {FirstSongName}, 끝나면 로비), 로비에 StoryBeat_해금을 놓고 저장했어요.");
    }

    private static StoryBeat FindOrMakeBeat(TutorialStep step, string name)
    {
        var found = Object.FindObjectsByType<StoryBeat>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(b => new SerializedObject(b).FindProperty("requiredStep").intValue == (int)step);
        return found ? found : new GameObject(name).AddComponent<StoryBeat>();
    }

    private const string HubName = "HoloHubScene";
    private const string HubPath = "Assets/Scenes/HoloHubScene.unity";
    private const string UnlockSoundPath = "Assets/Audio/SFX/Hologram_Off.mp3"; // 자물쇠 깨질 때 (전용 소리가 생기면 바꾼다)

    // 로비: 싱글 플레이·아카이브 = 챕터 1 클리어 후 열림, 스토리 모드 = 튜토리얼 후 다음 챕터는 '준비 중'
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/로비 잠금 적용 (싱글 플레이·아카이브)")]
    private static void ApplyHubLocks()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
        var sound = AssetDatabase.LoadAssetAtPath<AudioClip>(UnlockSoundPath);
        var changed = new System.Collections.Generic.List<string>();

        foreach (var item in Object.FindObjectsByType<HoloMenuItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(item);
            string caption = so.FindProperty("caption").stringValue ?? "";
            bool single = so.FindProperty("opensSongSelect").boolValue;
            bool archive = item.name.ToUpperInvariant().Contains("ARCHIVE") || caption.StartsWith("ARCHIVE");
            if (single || archive)
            {
                so.FindProperty("requiredChapters").intValue = 1;
                so.FindProperty("unlockSound").objectReferenceValue = sound;
                changed.Add(item.name);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(hub);
        EditorSceneManager.SaveScene(hub);
        if (!sound) Debug.LogWarning($"[CapDemo] {UnlockSoundPath}를 찾지 못해 자물쇠 소리가 비어 있어요. 버튼의 Unlock Sound에 직접 넣어 주세요.");
        Debug.Log("[CapDemo] 로비 잠금 적용: " + (changed.Count > 0 ? string.Join(", ", changed) : "대상 버튼을 찾지 못했어요") +
                  " → 챕터 1 클리어 후 열림. Inspector의 HoloMenuItem > 잠금에서 바꿀 수 있어요.");
    }

    // ── 로비 해금 안내: 첫 챕터 클리어 후 자물쇠가 깨지면 싱글 플레이·스토리 모드·아카이브·설정을 하나씩 비추며 안내 ──
    private const string HubGuidePath = "Assets/Data/Guides/안내_로비해금.asset";
    private const string GuideKoreanFontPath = "Assets/Art/Fonts/경기천년제목_Bold SDF.asset";
    private const string GuideLatinFontPath = "Assets/Art/Fonts/IngameV2/Oxanium-Bold.ttf";

    // 문구 에셋이 없으면 만들고(이미 있으면 문구는 그대로 둔다), 로비에 HubUnlockGuide를 놓아 연결한다
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/로비 해금 안내 놓기")]
    private static void PlaceHubUnlockGuide()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // 씬을 먼저 연다 (씬을 열 때 메모리에서 내려간 에셋을 참조하면 연결이 빈 칸으로 저장된다)
        var hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);
        var data = AssetDatabase.LoadAssetAtPath<HubUnlockGuideData>(HubGuidePath);
        bool created = false;
        if (!data)
        {
            data = ScriptableObject.CreateInstance<HubUnlockGuideData>();
            data.EditorSetId(HubUnlockGuideData.DefaultId);
            var so = new SerializedObject(data);
            so.FindProperty("koreanFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(GuideKoreanFontPath);
            so.FindProperty("latinFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(GuideLatinFontPath);
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(data, HubGuidePath);
            AssetDatabase.SaveAssets();
            created = true;
        }

        var guide = Object.FindAnyObjectByType<HubUnlockGuide>(FindObjectsInactive.Include);
        if (!guide) guide = new GameObject("HubUnlockGuide").AddComponent<HubUnlockGuide>();
        var gso = new SerializedObject(guide);
        gso.FindProperty("data").objectReferenceValue = data;
        gso.ApplyModifiedPropertiesWithoutUndo();
        if (!gso.FindProperty("data").objectReferenceValue)
            Debug.LogError("[CapDemo] HubUnlockGuide의 Data 칸 연결에 실패했어요. " + HubGuidePath + "를 직접 끌어다 넣어 주세요.");
        EditorSceneManager.MarkSceneDirty(hub);
        EditorSceneManager.SaveScene(hub);

        Selection.activeObject = data;
        EditorGUIUtility.PingObject(data);
        Debug.Log($"[CapDemo] 로비에 HubUnlockGuide를 놓고 {HubGuidePath}{(created ? "를 새로 만들어" : "에")} 연결했어요. " +
                  "문구는 그 에셋의 Inspector에서 고치면 돼요. 다시 보려면 Tools > CapDemo > 튜토리얼 테스트 > 로비 해금 안내 매번 보기.");
    }

    // 로비 스토리 진행도 카드(StoryProgress)에 HoloStoryProgress를 붙인다. 비어 있을 때만: Ch1·Ch2 챕터 카드, 스토리 버튼 Ch2 시작 씬
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/로비 스토리 진행도 연결")]
    private static void LinkStoryProgress()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var hub = EditorSceneManager.OpenScene(HubPath, OpenSceneMode.Single);

        GameObject card = null;
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include))
            if (t.name == "StoryProgress" && t.gameObject.scene == hub) { card = t.gameObject; break; }
        if (!card)
        {
            EditorUtility.DisplayDialog("로비 스토리 진행도", "HoloHubScene에서 StoryProgress(스토리 진행도 카드)를 찾지 못했어요.", "확인");
            return;
        }
        if (!card.GetComponent<HoloStoryProgress>()) Undo.AddComponent<HoloStoryProgress>(card);

        var notes = new System.Collections.Generic.List<string>();
        // 스토리 버튼: Ch2 시작 씬이 비어 있으면 Area2
        foreach (var item in Object.FindObjectsByType<HoloMenuItem>(FindObjectsInactive.Include))
        {
            if (!item.OpensStory) continue;
            var so = new SerializedObject(item);
            var arr = so.FindProperty("chapterStartScenes");
            if (arr != null && (arr.arraySize == 0 || string.IsNullOrWhiteSpace(arr.GetArrayElementAtIndex(0).stringValue)))
            {
                if (arr.arraySize == 0) arr.arraySize = 1;
                arr.GetArrayElementAtIndex(0).stringValue = "Area2_LiveHouse";
                so.ApplyModifiedProperties();
                notes.Add(item.name + " Chapter 2 시작 씬 = Area2_LiveHouse");
            }
        }
        EditorSceneManager.MarkSceneDirty(hub);
        EditorSceneManager.SaveScene(hub);

        // 챕터 카드: 1·2번이 없으면 추가 (있으면 그대로)
        var settings = Resources.Load<HoloTransitionSettings>("HoloTransitionSettings");
        if (settings)
        {
            var list = new System.Collections.Generic.List<HoloTransitionSettings.ChapterCard>(settings.chapterCards ?? new HoloTransitionSettings.ChapterCard[0]);
            bool changed = false;
            if (settings.CardFor(1) == null)
            {
                list.Insert(0, new HoloTransitionSettings.ChapterCard { chapter = 1, label = settings.storyLabel, title = settings.storyTitle, subtitle = settings.storySubtitle });
                changed = true;
                notes.Add("챕터 카드 1 (" + settings.storyTitle + ")");
            }
            if (settings.CardFor(2) == null)
            {
                list.Add(new HoloTransitionSettings.ChapterCard { chapter = 2, label = "STORY MODE  ·  CHAPTER 2", title = "원래의 소리", subtitle = "" });
                changed = true;
                notes.Add("챕터 카드 2 (원래의 소리)");
            }
            if (changed)
            {
                Undo.RecordObject(settings, "챕터 카드");
                settings.chapterCards = list.ToArray();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }
        }

        Selection.activeObject = card;
        Debug.Log("[CapDemo] 로비 스토리 진행도 카드에 HoloStoryProgress를 붙였어요. 챕터 이름은 Resources/HoloTransitionSettings > Chapter Cards의 Title에서 가져와요." +
                  (notes.Count > 0 ? " 비어 있어서 채운 것: " + string.Join(", ", notes) : ""));
    }

    private const string ReplayGuideMenu = "Tools/CapDemo/튜토리얼 테스트/로비 해금 안내 매번 보기";

    // 켜 두면 에디터에서는 '본 기록'과 상관없이 로비에 들어올 때마다 안내가 나온다 (챕터 1 클리어 상태일 때)
    [MenuItem(ReplayGuideMenu, false, 42)]
    private static void ToggleReplayGuide()
    {
        bool on = !EditorPrefs.GetBool(HubUnlockGuide.ReplayPrefKey, false);
        EditorPrefs.SetBool(HubUnlockGuide.ReplayPrefKey, on);
        Debug.Log(on
            ? "[튜토리얼 테스트] 로비 해금 안내 매번 보기 켬: 챕터 1 클리어 상태로 로비에 들어올 때마다 안내가 나와요 (에디터에서만)."
            : "[튜토리얼 테스트] 로비 해금 안내 매번 보기 끔: 한 번 보면 다시 안 나와요.");
    }

    [MenuItem(ReplayGuideMenu, true)]
    private static bool CheckReplayGuide()
    {
        Menu.SetChecked(ReplayGuideMenu, EditorPrefs.GetBool(HubUnlockGuide.ReplayPrefKey, false));
        return true;
    }

    // ── 챕터별 묶음: 같은 맵에서 챕터마다 다른 NPC·장면을 Ch1 / Ch2 아래에 두고 ShowWhen으로 켜고 끈다 ──
    // Ch1 = 챕터 1을 아직 안 깸 / Ch2 = 챕터 1을 깸 + 챕터 2는 아직. 묶음 밖은 모든 챕터에 공통으로 나온다
    private static readonly string[] Area2Ch1Only = { "NPC_BandCrew1", "NPC_BandCrew2", "Trigger2", "StoryBeat_첫공연" };

    [MenuItem("Tools/CapDemo/튜토리얼 흐름/Area2 챕터 묶음 만들기 (Ch1·Ch2)")]
    private static void MakeArea2ChapterGroups()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.OpenScene(Area2Path, OpenSceneMode.Single);

        var ch1 = FindOrMakeGroup(scene, "Ch1", (1, true));
        var ch2 = FindOrMakeGroup(scene, "Ch2", (1, false), (2, true));

        var moved = new System.Collections.Generic.List<string>();
        var missing = new System.Collections.Generic.List<string>();
        foreach (var n in Area2Ch1Only)
        {
            var t = FindInScene(scene, n);
            if (!t) { missing.Add(n); continue; }
            if (t.parent == ch1) continue;
            if (PrefabUtility.IsPartOfPrefabInstance(t.gameObject) && !PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject))
            {
                Debug.LogWarning($"[CapDemo] '{n}'은(는) 프리팹 안쪽 오브젝트라 옮기지 못했어요. 직접 Ch1 아래로 옮겨 주세요.", t);
                continue;
            }
            t.SetParent(ch1, true); // 화면 위치는 그대로
            moved.Add(n);
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeTransform = ch2;
        Debug.Log("[CapDemo] Area2에 Ch1·Ch2 묶음을 만들었어요. Ch1으로 옮김: " + (moved.Count > 0 ? string.Join(", ", moved) : "없음") +
                  (missing.Count > 0 ? " / 씬에서 못 찾음: " + string.Join(", ", missing) + " (이름을 확인해서 직접 Ch1 아래로 옮겨 주세요)" : "") +
                  ". Chapter 2 전용 NPC·StoryBeat는 Ch2 아래에 넣으면 돼요.");
    }

    // Area1·Area2·Area3 모두에 Ch1·Ch2 묶음을 만든다 (있으면 조건만 맞춘다). 오브젝트는 옮기지 않는다
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/챕터 묶음 만들기 (Area1·Area2·Area3)")]
    private static void MakeChapterGroupsAllAreas()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var done = new System.Collections.Generic.List<string>();
        foreach (var path in new[] { "Assets/Scenes/Map/Area1_.unity", Area2Path, Area3Path })
        {
            if (!System.IO.File.Exists(path)) { Debug.LogWarning("[CapDemo] 씬을 못 찾음: " + path); continue; }
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            FindOrMakeGroup(scene, "Ch1", (1, true));
            FindOrMakeGroup(scene, "Ch2", (1, false), (2, true));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            done.Add(scene.name);
        }
        Debug.Log("[CapDemo] Ch1·Ch2 묶음을 만들었어요: " + string.Join(", ", done) +
                  ". Chapter 1에만 나올 NPC·StoryBeat는 Ch1 아래, Chapter 2에만 나올 것은 Ch2 아래로 끌어다 넣으면 돼요. 묶음 밖은 모든 챕터에 공통으로 나와요.");
    }

    // 묶음(빈 오브젝트 + ShowWhen)을 찾거나 만들고 조건을 '챕터 클리어 n (아님)' 줄들로 맞춘다
    private static Transform FindOrMakeGroup(UnityEngine.SceneManagement.Scene scene, string name, params (int chapters, bool not)[] rules)
    {
        var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
        if (!go)
        {
            go = new GameObject(name);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene);
        }
        var show = go.GetComponent<ShowWhen>();
        if (!show) show = go.AddComponent<ShowWhen>();
        var so = new SerializedObject(show);
        var list = so.FindProperty("when");
        list.arraySize = rules.Length;
        for (int i = 0; i < rules.Length; i++)
        {
            var e = list.GetArrayElementAtIndex(i);
            e.FindPropertyRelative("kind").enumValueIndex = (int)Condition.Kind.ChaptersCleared;
            e.FindPropertyRelative("chapters").intValue = rules[i].chapters;
            e.FindPropertyRelative("not").boolValue = rules[i].not;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        return go.transform;
    }

    private static Transform FindInScene(UnityEngine.SceneManagement.Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
        return null;
    }

    // 빌드 프로필이 자기 씬 목록을 쓰고 있으면 그 목록에, 아니면 기본 목록에 넣는다
    internal static void AddToSceneList(string path)
    {
        var profile = BuildProfile.GetActiveBuildProfile();
        if (profile && profile.overrideGlobalScenes)
        {
            var scenes = profile.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            profile.scenes = scenes.ToArray();
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssetIfDirty(profile);
        }
        else
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        Debug.Log($"[CapDemo] 씬 목록에 추가: {path}");
    }

    // TutoScene의 이름 입력 창(NameInputPanel)에 OTONE 사이트용 글꼴을 넣는다 (빌드에서도 Oxanium이 나오게)
    [MenuItem("Tools/CapDemo/튜토리얼 흐름/이름 입력 창 글꼴 연결 (TutoScene)")]
    private static void LinkNameInputFonts()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        // 씬을 먼저 열고 에셋을 불러온다
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/TutoScene.unity", OpenSceneMode.Single);
        var panel = Object.FindAnyObjectByType<NameInputPanel>(FindObjectsInactive.Include);
        if (!panel)
        {
            EditorUtility.DisplayDialog("이름 입력 창", "TutoScene에서 NameInputPanel을 찾지 못했어요.", "확인");
            return;
        }
        var so = new SerializedObject(panel);
        so.FindProperty("koreanFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(GuideKoreanFontPath);
        so.FindProperty("latinFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(GuideLatinFontPath);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeObject = panel;
        Debug.Log("[CapDemo] TutoScene 이름 입력 창에 글꼴(경기천년제목·Oxanium)을 연결했어요. 사이트 위치는 NameInputPanel의 Site Position 칸에서 맞춰요.");
    }
}
