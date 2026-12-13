using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;

// 선택 정책은 한 곳에서만 결정한다: 정확한 등급 → 최고 등급 → 난이도 없는 동명 채보.
public static class SongChartResolver
{
    private static readonly Regex Suffix = new Regex(
        @"^(?<song>.+?)(?:\s*[\[\(]\s*(?<diff>EASY|NORMAL|HARD|EXPERT)(?:[\s_\-]*(?:LV\.?\s*)?(?<level>\d+))?\s*[\]\)]|[\s_\-]+(?<diff>EASY|NORMAL|HARD|EXPERT)(?:[\s_\-]+(?:LV\.?\s*)?(?<level>\d+))?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex Version = new Regex(
        @"(?:^|[\s\[\]()/_.\-])(?<diff>EASY|NORMAL|HARD|EXPERT)(?=$|[\s\[\]()/_.\-])(?:[\s_\-]*(?:LV\.?\s*)?(?<level>\d+))?",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static ChartDifficulty ParseDifficulty(string value)
    {
        ChartDifficulty parsed;
        return Enum.TryParse(value ?? "", true, out parsed) && (int)parsed >= 0 && (int)parsed <= 3
            ? parsed : ChartDifficulty.Unspecified;
    }
    public static string Name(ChartDifficulty value)
    {
        return value == ChartDifficulty.Unspecified ? "COMMON" : value.ToString().ToUpperInvariant();
    }
    public static bool TrySplitName(string name, out string song, out ChartDifficulty difficulty, out int level)
    {
        song = name ?? ""; difficulty = ChartDifficulty.Unspecified; level = 0;
        Match match = Suffix.Match(song);
        if (!match.Success) return false;
        song = match.Groups["song"].Value.Trim();
        difficulty = ParseDifficulty(match.Groups["diff"].Value);
        int.TryParse(match.Groups["level"].Value, out level);
        return true;
    }
    public static bool TryReadVersion(string version, out ChartDifficulty difficulty, out int level)
    {
        difficulty = ChartDifficulty.Unspecified; level = 0;
        Match match = Version.Match(version ?? "");
        if (!match.Success) return false;
        difficulty = ParseDifficulty(match.Groups["diff"].Value);
        int.TryParse(match.Groups["level"].Value, out level);
        return true;
    }

    public static DifficultyChart Resolve(IList<DifficultyChart> charts, ChartDifficulty requested, string chartId = null)
    {
        DifficultyChart exact = null, highest = null, common = null;
        if (charts == null) return null;
        foreach (var chart in charts)
        {
            if (chart == null || chart.chartFile == null) continue;
            if (!string.IsNullOrEmpty(chartId) && string.Equals(Identity(chart), chartId, StringComparison.Ordinal)) return chart;
            if (chart.difficulty == ChartDifficulty.Unspecified)
            {
                if (Better(chart, common)) common = chart;
                continue;
            }
            if (chart.difficulty == requested && Better(chart, exact)) exact = chart;
            if (highest == null || chart.difficulty > highest.difficulty
                || (chart.difficulty == highest.difficulty && Better(chart, highest))) highest = chart;
        }
        return exact ?? highest ?? common;
    }
    private static bool Better(DifficultyChart candidate, DifficultyChart current)
    {
        if (current == null) return true;
        if (candidate.level != current.level) return candidate.level > current.level;
        int priority = ChartAutoLoader.SourcePriority(candidate.chartFile).CompareTo(ChartAutoLoader.SourcePriority(current.chartFile));
        if (priority != 0) return priority < 0;
        return string.Compare(Identity(candidate), Identity(current), StringComparison.Ordinal) < 0;
    }
    public static string Identity(DifficultyChart chart)
    {
        if (chart == null) return "random";
        return string.IsNullOrWhiteSpace(chart.chartId)
            ? Name(chart.difficulty) + ":" + ChartAutoLoader.SourceIdentity(chart.chartFile)
            : chart.chartId.Trim();
    }
}
