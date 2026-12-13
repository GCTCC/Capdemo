using System;
using System.Collections.Generic;
using UnityEngine;

public enum ChartDifficulty
{
    Unspecified = -1,
    Easy = 0,
    Normal = 1,
    Hard = 2,
    Expert = 3
}

[Serializable]
public class DifficultyChart
{
    public ChartDifficulty difficulty = ChartDifficulty.Normal;
    [Min(0)] public int level;
    [Tooltip(".json / .osu 에셋 또는 .osz를 펼쳤을 때 나타나는 개별 TextAsset")]
    public TextAsset chartFile;
    [Tooltip("선택 사항. 비워 두면 난이도/원본 채보 식별자로 자동 생성")]
    public string chartId;
}

[CreateAssetMenu(fileName = "SongDefinition", menuName = "Rhythm Game/Song Definition")]
public class SongDefinition : ScriptableObject
{
    [Tooltip("곡의 고정 ID. 비워 두면 음악 파일 이름을 사용")]
    public string songId;
    public string title;
    public AudioClip audioClip;
    public Texture2D cover;
    public List<DifficultyChart> charts = new List<DifficultyChart>();
    [Tooltip("난이도 표기가 없는 공통 채보. 난이도별 채보가 전혀 없을 때 사용")]
    public TextAsset defaultChart;

    public string SongId { get { return string.IsNullOrWhiteSpace(songId) ? (audioClip != null ? audioClip.name : name) : songId.Trim(); } }
}
