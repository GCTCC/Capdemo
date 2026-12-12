using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEditor;
using UnityEngine;

// 실제 Unity 임포트 파이프라인, Resources, JSON, OSZ 연결을 검사한다.
public static class SongDifficultyChecks
{
    [MenuItem("Tools/CapDemo/리듬게임/난이도별 채보 연결 검사", priority = 86)]
    public static void Run()
    {
        if (EditorApplication.isPlaying) { Debug.LogWarning("Play를 종료한 뒤 검사하세요."); return; }
        string resourceFolder = "__SongDifficultyChecks_" + Guid.NewGuid().ToString("N");
        string folder = "Assets/Resources/" + resourceFolder;
        GameObject helper = null;
        bool created = false;
        try
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
            AssetDatabase.CreateFolder("Assets/Resources", resourceFolder);
            created = true;
            File.WriteAllBytes(folder + "/Fixture.wav", SilentWave());
            File.WriteAllText(folder + "/Fixture.json", Neutral(0), new UTF8Encoding(false));
            File.WriteAllText(folder + "/Fixture [HARD 12].json", Neutral(3), new UTF8Encoding(false));
            File.WriteAllText(folder + "/Fixture [EXPERT 14].json", Neutral(5), new UTF8Encoding(false));
            File.WriteAllText(folder + "/Manual.json", Neutral(2), new UTF8Encoding(false));
            File.WriteAllBytes(folder + "/Pack.wav", SilentWave());
            using (var zip = ZipFile.Open(folder + "/Pack.osz", ZipArchiveMode.Create))
            {
                WriteEntry(zip, "normal.osu", Osu("NORMAL 8", 1));
                WriteEntry(zip, "expert.osu", Osu("EXPERT 14", 5));
                WriteEntry(zip, "ignored4k.osu", Osu("EXPERT 99", 5).Replace("CircleSize:6", "CircleSize:4"));
            }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            helper = new GameObject("Song Difficulty Verification");
            helper.hideFlags = HideFlags.HideAndDontSave;
            var loader = helper.AddComponent<ChartAutoLoader>();
            var serialized = new SerializedObject(loader);
            serialized.FindProperty("resourcesFolder").stringValue = resourceFolder;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var songs = loader.GetAvailableSongs();
            Require(songs.Count == 2, "공통 음악 2개만 곡 목록에 표시");
            var fixture = songs.Find(s => s.SongId == "Fixture");
            Require(fixture != null, "음악 발견");
            var easy = fixture.Resolve("EASY");
            var hard = fixture.Resolve("HARD");
            Require(easy.ActualDifficulty == "EXPERT" && easy.Level == 14, "EASY 없음 → EXPERT 14");
            Require(hard.ActualDifficulty == "HARD" && hard.Level == 12, "HARD 정확히 선택");
            Require(easy.CacheKey != hard.CacheKey, "같은 곡의 다른 난이도 캐시 키 분리");
            ChartData parsed;
            Require(loader.TryLoadSong(easy, out parsed) && parsed.notes[0].lane == 5, "대체 채보의 실제 노트 변환");
            Require(loader.TryLoadSong(hard, out parsed) && parsed.notes[0].lane == 3, "정확한 채보의 실제 노트 변환");
            var commonOnly = new ChartAutoLoader.SongEntry { audioClip = fixture.audioClip, chartFile = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/Fixture.json") };
            Require(commonOnly.Resolve("EXPERT").ActualDifficulty == "COMMON", "난이도 없는 동명 채보 호환");

            var pack = songs.Find(s => s.SongId == "Pack");
            Require(pack != null && pack.charts.Count == 2, "OSZ 전체 6K 하위 에셋 검색 / main 중복 제거 / 4K 제외");
            Require(loader.TryLoadSong(pack, "NORMAL", out parsed) && parsed.notes[0].lane == 1, "OSZ NORMAL 실제 노트");
            Require(loader.TryLoadSong(pack, "HARD", out parsed) && parsed.notes[0].lane == 5, "OSZ HARD 없음 → EXPERT 실제 노트");

            var definition = ScriptableObject.CreateInstance<SongDefinition>();
            definition.songId = "fixture-stable-id"; definition.title = "Fixture Title"; definition.audioClip = fixture.audioClip;
            definition.charts.Add(new DifficultyChart { difficulty = ChartDifficulty.Hard, level = 10,
                chartFile = AssetDatabase.LoadAssetAtPath<TextAsset>(folder + "/Manual.json") });
            AssetDatabase.CreateAsset(definition, folder + "/Definition.asset");
            AssetDatabase.SaveAssets();
            songs = loader.GetAvailableSongs();
            Require(songs.Count == 2, "곡 정의 + 동명 음악의 중복 곡 제거");
            fixture = songs.Find(s => s.SongId == "fixture-stable-id");
            Require(fixture != null && fixture.DisplayName == "Fixture Title", "고정 ID와 표시 제목 분리");
            Require(loader.TryLoadSong(fixture, "HARD", out parsed) && parsed.notes[0].lane == 2 && parsed.level == 10,
                "Inspector 수동 연결이 해당 등급 자동 검색을 우선");
            Require(fixture.Resolve("NORMAL").ActualDifficulty == "EXPERT", "등록되지 않은 다른 등급은 자동 목록으로 보완");
            Debug.Log("[SongDifficulty] Unity 연결 검사 통과: 자동 파일명/선택 난이도/최고 난이도/공통 채보/OSZ 하위 에셋/수동 곡 정의/캐시 식별자");
        }
        finally
        {
            if (helper != null) UnityEngine.Object.DestroyImmediate(helper);
            if (created) AssetDatabase.DeleteAsset(folder);
        }
    }

    [MenuItem("Tools/CapDemo/리듬게임/난이도별 채보 연결 검사", true)]
    private static bool CanRun() { return !EditorApplication.isPlayingOrWillChangePlaymode; }

    private static void Require(bool condition, string description)
    {
        if (!condition) throw new InvalidOperationException("[SongDifficulty] " + description);
    }
    private static void WriteEntry(ZipArchive zip, string name, string content)
    {
        using (var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false))) writer.Write(content);
    }
    private static string Neutral(int lane)
    {
        return "{\"bpm\":120,\"notes\":[{\"noteId\":0,\"lane\":" + lane + ",\"hitTime\":1,\"type\":\"Tap\",\"endTime\":1}]}";
    }
    private static string Osu(string version, int lane)
    {
        return "osu file format v14\n[General]\nMode:3\n[Metadata]\nVersion:" + version
            + "\n[Difficulty]\nCircleSize:6\n[TimingPoints]\n0,500,4,0,0,100,1,0\n[HitObjects]\n"
            + (lane * 85 + 42) + ",192,1000,1,0,0:0:0:0:\n";
    }
    private static byte[] SilentWave()
    {
        const int samples = 4800;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36 + samples * 2);
            writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1);
            writer.Write((short)1); writer.Write(48000); writer.Write(96000); writer.Write((short)2); writer.Write((short)16);
            writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples * 2); writer.Write(new byte[samples * 2]);
            return stream.ToArray();
        }
    }
}
