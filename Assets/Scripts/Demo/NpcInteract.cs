using System;
using System.Collections.Generic;
using UnityEngine;

// 대화할 수 있는 NPC. 트리거 콜라이더 안에 플레이어가 들어오면 머리 위에 안내 표시를 띄운다.
// 대사는 NPC 대화 에셋(NpcDialogue)을 넣어 쓰고, 비워 두면 아래 Lines에 직접 적은 대사를 쓴다.
// 형식은 스토리와 같다(StoryLine). 이름 입력(Pause) 설정은 무시한다.
// First Meet Dialogue를 넣으면, 처음 First Meet Distance 안으로 들어왔을 때 F 없이 그 대사가 강제로 나온다.
// 끝까지 보면 SaveData에 기록되어(게임을 껐다 켜도 유지) 그 뒤로는 F로 평소 대사(Dialogue)가 나온다.
// First Meet Story를 넣으면, 처음 범위 안으로 들어왔을 때 일러스트와 함께 그 스토리가 맵 위에 재생된다(씬은 그대로).
// 스토리와 첫 만남 대사를 둘 다 넣으면 First Meet Order에서 고른 순서대로 이어서 나온다(기본: 대사 먼저).
// New Dialogues에 조건 달린 대화를 넣으면, 조건이 맞고 아직 안 본 동안 F로 그 대화가 먼저 나온다(새 대화 표시).
[RequireComponent(typeof(Collider2D))]
public class NpcInteract : MonoBehaviour
{
    // 머리 위 표시 상태 (UI가 읽는다)
    public enum Mark
    {
        None,        // 표시 없음
        Talk,        // 가까이 · [F 대화]
        NewQuest,    // 노란 ! (퀘스트 대상, 첫 만남 전)
        NewDialogue, // 빨간 말풍선 ••• (조건 맞는 새 대화)
    }

    [Serializable]
    public class ConditionalDialogue
    {
        [Tooltip("조건이 맞을 때 나올 대화")]
        public NpcDialogue dialogue;
        [Tooltip("이 조건이 모두 맞을 때만")]
        public List<Condition> when = new List<Condition>();
        [Tooltip("켜면 한 번 끝까지 보면 다시 안 나온다 (평소 대사로 돌아감)")]
        public bool once = true;
    }

    [Tooltip("진행 기록에 쓰는 NPC 이름. 영문 소문자와 점 (예: npc.bouncer). 퀘스트·안내 조건에서 이 ID로 이 NPC를 가리킨다.\n" +
             "비워 두면 예전처럼 첫 만남 에셋 이름으로만 기록한다")]
    [SerializeField] private string npcId = "";
    [Tooltip("이 NPC의 대사 파일 (Create > CapDemo > NPC 대화)")]
    [SerializeField] private NpcDialogue dialogue;
    [Tooltip("Dialogue가 비어 있을 때만 쓰는 대사")]
    [SerializeField] private List<StoryLine> lines = new List<StoryLine>();
    [Tooltip("플레이어가 가까이 오면 보일 안내 표시 (예: \"F\")")]
    [SerializeField] private GameObject prompt;

    [Header("첫 만남")]
    [Tooltip("처음 만났을 때 한 번만 강제로 나오는 대사 파일. 비워 두면 첫 만남 대화 없이 F로만 말을 건다.\n" +
             "이 파일 이름으로 '봤음'을 기록하므로, NPC마다 다른 파일을 쓰고 이름을 바꾸지 않는다.")]
    [SerializeField] private NpcDialogue firstMeetDialogue;
    [Tooltip("NPC 중심에서 이 가로 거리(유닛) 안으로 들어오면 첫 만남 대화가 시작된다. 씬 화면의 주황 선이 범위다.")]
    [SerializeField, Min(0f)] private float firstMeetDistance = 4f;
    [Tooltip("처음 만났을 때 한 번만 일러스트와 함께 재생할 스토리 (Create > CapDemo > Story Chapter).\n" +
             "씬에 맵용 StoryCanvas(StoryOverlay)가 있어야 한다. 이 파일 이름으로 '봤음'을 기록하므로 이름을 바꾸지 않는다.")]
    [SerializeField] private StoryChapter firstMeetStory;
    [Tooltip("첫 만남 대사와 첫 만남 스토리를 둘 다 넣었을 때 어느 쪽을 먼저 보여 줄지")]
    [SerializeField] private FirstMeetOrder firstMeetOrder = FirstMeetOrder.DialogueFirst;

    [Header("새 대화")]
    [Tooltip("조건이 맞으면 평소 대사 대신 나오는 대화들. 위에 있는 것이 먼저. 조건이 맞고 아직 안 봤으면 머리 위에 빨간 말풍선이 뜬다")]
    [SerializeField] private List<ConditionalDialogue> newDialogues = new List<ConditionalDialogue>();

    private PlayerController2D playerInRange; // 상호작용 가능하게 할 범위
    private bool talking; // 대화중에는 이동 제어. 제어를 위한 bool
    private bool playingFirstMeet; // 지금 하는 대화가 첫 만남 대화인지. 끝나면 기록한다
    private ConditionalDialogue playingNew; // 지금 하는 대화가 새 대화인지
    private PlayerController2D player; // 첫 만남 거리를 재기 위한 씬의 플레이어
    private StoryOverlay storyOverlay; // 첫 만남 스토리를 띄울 맵용 스토리 화면

    [Tooltip("끄면 말을 걸 수 없는 NPC가 된다(F 표시가 안 뜬다).")]
    [SerializeField] private bool canTalk = true;
    [Tooltip("머리 위 표시([F 대화]·노란 !·빨간 •••)를 띄울지. 끄면 표시가 없고 말 걸기 안내도 이 NPC로는 뜨지 않는다.\n" +
             "대화·첫 만남 스토리는 그대로 동작한다 (트리거 역할만 하는 더미 NPC 등)")]
    [SerializeField] private bool showMarks = true;

    public string NpcId => npcId;

    // 첫 만남 대화가 아직 남아 있으면 그것을, 다음으로 조건 맞는 새 대화를, 아니면 평소 대사를 쓴다 (F로 말을 걸어도 같다)
    public IReadOnlyList<StoryLine> Lines
    {
        get
        {
            if (FirstMeetPending) return firstMeetDialogue.Lines;
            var pending = PendingNewDialogue();
            if (pending != null) return pending.dialogue.Lines;
            return dialogue ? dialogue.Lines : lines;
        }
    }

    // 머리 위에 띄울 표시
    public Mark CurrentMark
    {
        get
        {
            if (!canTalk || !showMarks) return Mark.None;
            if (talking) return Mark.None;
            if (playerInRange && Talkable) return Mark.Talk;
            if (Progress.IsQuestTalkTarget(npcId) || FirstMeetPending || FirstStoryPending) return Mark.NewQuest;
            if (PendingNewDialogue() != null) return Mark.NewDialogue;
            return Mark.None;
        }
    }

    // 첫 만남 대사가 있고 아직 끝까지 본 적이 없는지
    private bool FirstMeetPending =>
        firstMeetDialogue && firstMeetDialogue.Lines.Count > 0 && !SaveData.HasMetNpc(firstMeetDialogue.name);

    // 첫 만남 스토리가 있고 아직 끝까지 본 적이 없는지
    private bool FirstStoryPending => firstMeetStory && !SaveData.HasMetNpc(firstMeetStory.name);

    // 대사가 하나도 없으면 말을 걸 수 없는 것으로 친다
    private bool Talkable => canTalk && Lines.Count > 0;

    // 조건이 맞고 아직 안 본 새 대화 (없으면 null)
    private ConditionalDialogue PendingNewDialogue()
    {
        foreach (var d in newDialogues)
        {
            if (d == null || !d.dialogue || d.dialogue.Lines.Count == 0) continue;
            if (d.once && SaveData.HasSeenDialogue(d.dialogue.name)) continue;
            if (Condition.AllMet(d.when)) return d;
        }
        return null;
    }

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
        RefreshPrompt();
    }

    private void Start()
    {
        player = FindAnyObjectByType<PlayerController2D>();
        storyOverlay = FindAnyObjectByType<StoryOverlay>();
        if (firstMeetStory && !storyOverlay)
            Debug.LogWarning($"[NpcInteract] {name}: First Meet Story를 띄울 맵용 StoryCanvas가 씬에 없습니다. " +
                             "Tools > CapDemo > 스토리 > 맵용 스토리 UI 만들기로 만들거나 프리팹을 넣어 주세요.", this);
    }

    // 첫 만남 스토리·대화가 남아 있으면 플레이어와의 가로 거리를 재서 범위 안이면 시작한다
    private void Update()
    {
        if (talking || !canTalk || !player) return;
        if (storyOverlay && storyOverlay.IsPlaying) return;
        if (Mathf.Abs(player.transform.position.x - transform.position.x) > firstMeetDistance) return;

        // 고른 순서대로 남은 것 하나를 시작한다. 그것이 끝나면 다음 프레임에 나머지가 이어서 시작된다
        bool storyPending = FirstStoryPending && storyOverlay;
        bool dialoguePending = FirstMeetPending;
        bool storyNow = storyPending && (firstMeetOrder == FirstMeetOrder.StoryFirst || !dialoguePending);

        if (storyNow) PlayFirstMeetStory();
        else if (dialoguePending) player.StartTalk(this);
    }

    private void PlayFirstMeetStory()
    {
        if (player.IsTalking) return; // 다른 NPC와 대화 중이면 그 대화가 끝난 뒤에 시작한다
        // 끝까지 보고 맵으로 돌아오면 기록한다
        var story = firstMeetStory;
        storyOverlay.Play(story, () =>
        {
            SaveData.MarkNpcMet(story.name);
            SaveData.MarkDialogueSeen(story.name);
            SaveData.MarkNpcMet(npcId);
            RefreshPrompt();
            Progress.NotifyDialogueFinished(story);
            if (Talkable && showMarks) Progress.NotifyNpcInRangeWhenFree(npcId);
        });
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        var player = FindPlayer(other);
        if (!player || !Talkable) return;
        playerInRange = player;
        player.SetNearbyNpc(this);
        RefreshPrompt();
        // 첫 안내(말 걸기 안내 등) 검사. 첫 만남 대화·스토리가 남아 있으면 그게 끝난 뒤에 검사한다
        if (showMarks && !talking && !FirstMeetPending && !FirstStoryPending) Progress.NotifyNpcInRange(npcId);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        var player = FindPlayer(other);
        if (!player || player != playerInRange) return;
        player.ClearNearbyNpc(this);
        playerInRange = null;
        RefreshPrompt();
    }

    // DemoDialogue가 대화 시작·종료 때 부른다
    public void SetTalking(bool value)
    {
        talking = value;
        if (value)
        {
            playingFirstMeet = FirstMeetPending;
            playingNew = playingFirstMeet ? null : PendingNewDialogue();
        }
        else
        {
            ScriptableObject finished;
            bool wasFirstMeet = playingFirstMeet;
            if (playingFirstMeet)
            {
                // 첫 만남 대화를 끝까지 봤으니 기록한다. 이제부터 Lines는 평소 대사가 된다
                SaveData.MarkNpcMet(firstMeetDialogue.name); // 예전 방식 기록 (StoryBeat의 Must Have Seen이 읽는다)
                SaveData.MarkNpcMet(npcId);
                finished = firstMeetDialogue;
            }
            else if (playingNew != null) finished = playingNew.dialogue;
            else finished = dialogue;

            if (finished) SaveData.MarkDialogueSeen(finished.name);
            playingFirstMeet = false;
            playingNew = null;
            RefreshPrompt();
            Progress.NotifyDialogueFinished(finished);
            // 첫 만남이 끝났으면 말 걸기 안내 검사 (대화창이 완전히 닫힌 뒤)
            if (wasFirstMeet && Talkable && showMarks) Progress.NotifyNpcInRangeWhenFree(npcId);
            return;
        }
        RefreshPrompt();
    }

    private void RefreshPrompt()
    {
        // 첫 만남이 끝나고 평소 대사가 비어 있으면 F 표시를 띄우지 않는다.
        // 튜토리얼 UI가 머리 위 표시([F 대화])를 그리면 예전 Prompt는 끈다
        if (prompt) prompt.SetActive(playerInRange && !talking && Talkable && showMarks && !TutorialHud.DrawsNpcMarks);
    }

    private static PlayerController2D FindPlayer(Collider2D other) =>
        other.attachedRigidbody ? other.attachedRigidbody.GetComponent<PlayerController2D>() : null;

    // NPC를 선택하면 첫 만남 범위를 주황 세로선 두 개로 보여 준다
    private void OnDrawGizmosSelected()
    {
        if (!firstMeetDialogue && !firstMeetStory) return;
        Gizmos.color = new Color(1f, 0.6f, 0.1f, 0.9f);
        var center = transform.position;
        foreach (float side in new[] { -1f, 1f })
        {
            var x = center.x + side * firstMeetDistance;
            Gizmos.DrawLine(new Vector3(x, center.y - 1f, 0f), new Vector3(x, center.y + 4f, 0f));
        }
    }
}

// 첫 만남 대사와 첫 만남 스토리를 둘 다 넣었을 때의 순서
public enum FirstMeetOrder
{
    [InspectorName("대사 먼저 → 스토리")] DialogueFirst,
    [InspectorName("스토리 먼저 → 대사")] StoryFirst,
}
