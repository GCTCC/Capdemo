using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(SongDefinition))]
public class SongDefinitionEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox("선택 난이도 → 최고 난이도(EXPERT > HARD > NORMAL > EASY) → 공통 채보. 같은 등급에서는 큰 레벨을 우선합니다. 난이도 미지정 OSZ 이름은 직접 슬롯에 연결하세요.", MessageType.Info);
        var song = (SongDefinition)target;
        if (song.audioClip == null) EditorGUILayout.HelpBox("Audio Clip을 연결하세요.", MessageType.Warning);
        var seen = new HashSet<ChartDifficulty>();
        foreach (var chart in song.charts ?? new List<DifficultyChart>())
        {
            if (chart == null || chart.chartFile == null) continue;
            if (!seen.Add(chart.difficulty)) EditorGUILayout.HelpBox("동일 난이도 중복: " + chart.difficulty + ". 큰 레벨의 채보를 실행합니다.", MessageType.Warning);
        }
    }

    [MenuItem("Tools/CapDemo/리듬게임/곡 정의 에셋 자동 생성", priority = 85)]
    public static void CreateMissingDefinitions()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 실행하세요."); return; }
        var go = new GameObject("Song Definition Discovery");
        go.hideFlags = HideFlags.HideAndDontSave;
        try
        {
            var songs = go.AddComponent<ChartAutoLoader>().GetAvailableSongs();
            EnsureFolder("Assets/Resources/RhythmSongs/Definitions");
            int created = 0;
            foreach (var song in songs)
            {
                if (song.definition != null) continue;
                var definition = ScriptableObject.CreateInstance<SongDefinition>();
                definition.songId = song.SongId;
                definition.title = song.DisplayName;
                definition.audioClip = song.audioClip;
                definition.cover = song.albumCover;
                for (int i = 0; i < 4; i++)
                {
                    var choice = SongChartResolver.Resolve(song.charts, (ChartDifficulty)i);
                    if (choice != null && choice.difficulty == (ChartDifficulty)i)
                        definition.charts.Add(new DifficultyChart { difficulty = choice.difficulty, level = choice.level,
                            chartFile = choice.chartFile, chartId = choice.chartId });
                }
                var common = SongChartResolver.Resolve(song.charts.FindAll(c => c != null && c.difficulty == ChartDifficulty.Unspecified), ChartDifficulty.Unspecified);
                if (common != null) definition.defaultChart = common.chartFile;
                string safe = song.SongId;
                foreach (char c in Path.GetInvalidFileNameChars()) safe = safe.Replace(c, '_');
                foreach (char c in "<>:\"/\\|?*") safe = safe.Replace(c, '_');
                string path = AssetDatabase.GenerateUniqueAssetPath("Assets/Resources/RhythmSongs/Definitions/" + safe + ".asset");
                AssetDatabase.CreateAsset(definition, path);
                created++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[SongDefinition] " + created + "곡 생성 완료. 기존 곡 정의는 유지했습니다. Inspector에서 난이도/레벨을 확인하세요.");
        }
        finally { UnityEngine.Object.DestroyImmediate(go); }
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
