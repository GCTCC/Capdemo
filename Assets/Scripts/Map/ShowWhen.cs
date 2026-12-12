using System.Collections.Generic;
using UnityEngine;

// 맵 씬에서 챕터마다 다른 것(NPC·StoryBeat·도착 지점 등)을 묶어 둔 빈 오브젝트(예: Ch1, Ch2)에 붙인다.
// When의 조건이 모두 맞을 때만 자식들을 켜고, 아니면 끈다. 배경·바닥·포탈처럼 늘 같은 것은 묶음 밖에 둔다.
//   예) Ch1 묶음: 챕터 클리어 1 + 아님(= 아직 챕터 1을 안 깸) / Ch2 묶음: 챕터 클리어 1 + 챕터 클리어 2 아님
// 이 오브젝트 자체는 늘 켜 둔다 (끄면 이 스크립트도 멈춰서 자식을 다시 켤 수 없다).
[DefaultExecutionOrder(-1000)] // 자식 NPC·StoryBeat가 시작하기 전에 먼저 켜고 끈다
public class ShowWhen : MonoBehaviour
{
    [Tooltip("이 조건이 모두 맞을 때만 자식들이 켜진다. 비우면 늘 켜짐")]
    [SerializeField] private List<Condition> when = new List<Condition>();
    [Tooltip("켜면 씬에 있는 동안 저장이 바뀔 때마다(스토리를 봄, 챕터 클리어 등) 다시 확인해서 바로 켜고 끈다.\n" +
             "끄면 씬에 들어올 때 한 번만 확인한다")]
    [SerializeField] private bool recheckOnSave = true;

    private int shown = -1; // -1 아직 모름, 0 꺼짐, 1 켜짐

    public bool IsShown => shown == 1;

    private void Awake()
    {
        Apply();
        if (recheckOnSave) SaveData.Changed += Apply;
    }

    private void OnDestroy()
    {
        SaveData.Changed -= Apply;
    }

    private void Apply()
    {
        if (!this) return;
        int on = Condition.AllMet(when) ? 1 : 0;
        if (on == shown) return;
        shown = on;
        foreach (Transform child in transform)
            child.gameObject.SetActive(on == 1);
    }
}
