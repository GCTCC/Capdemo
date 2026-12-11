using UnityEngine;

// 씬 오브젝트를 유지하지 않고 플레이 결과의 복사본만 다음 씬에 전달한다.
public static class RhythmResultContext
{
    public static string SongTitle { get; private set; }
    public static string SongId { get; private set; }
    public static string Difficulty { get; private set; } = "NORMAL";
    public static int DifficultyLevel { get; private set; }
    public static string RequestedDifficulty { get; private set; } = "NORMAL";
    public static string ChartId { get; private set; }
    public static string ChartKey { get; private set; }
    public static int PlayId { get; private set; }
    public static PlayResult Result { get; private set; }
    public static RhythmEntryMode Mode { get; private set; }
    public static string ReturnSceneName { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        SongTitle = null;
        SongId = null; ChartId = null; ChartKey = null;
        Difficulty = RequestedDifficulty = "NORMAL";
        DifficultyLevel = 0; PlayId = 0;
        Result = null;
        Mode = RhythmEntryMode.Single;
        ReturnSceneName = null;
    }

    public static void Set(string title, PlayResult source, RhythmEntryMode mode,
        string returnSceneName, ChartAutoLoader.SongEntry song = null)
    {
        SongId = song != null ? song.SongId : title;
        Difficulty = song != null ? song.ActualDifficulty : "NORMAL";
        DifficultyLevel = song != null ? song.Level : 0;
        RequestedDifficulty = song != null ? song.RequestedDifficultyName : "NORMAL";
        ChartId = song != null ? song.ChartId : null;
        ChartKey = song != null ? song.ChartKey : null;
        PlayId++;
        SongTitle = title;
        Mode = mode;
        ReturnSceneName = returnSceneName;
        Result = new PlayResult
        {
            score = source.score,
            maxCombo = source.maxCombo,
            perfectCount = source.perfectCount,
            greatCount = source.greatCount,
            goodCount = source.goodCount,
            missCount = source.missCount,
            isFullCombo = source.isFullCombo
        };
    }
}
