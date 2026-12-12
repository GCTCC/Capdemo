using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Tools > CapDemo > 리듬게임 > 곡 하이라이트 정하기
// 곡마다 곡 선택 미리듣기·결과창 음악이 시작할 자리(초)를 고른다.
// 저장하면 Assets/Resources/RhythmSongs/{곡}_sections.json 의 "highlight" 칸에 들어간다 (없으면 파일을 만든다, 구간 목록은 그대로 둔다).
// 정하지 않은 곡은 첫 CHORUS 구간 → 곡 길이의 30% 지점부터 나온다.
public class SongHighlightWindow : EditorWindow
{
    private const string Folder = "Assets/Resources/RhythmSongs";
    private const int Bars = 400;
    private static readonly Color Mint = new Color(0.18f, 0.89f, 0.75f);

    private readonly List<AudioClip> clips = new List<AudioClip>();
    private string[] names = new string[0];
    private int index;
    private AudioClip clip;
    private float[] wave;
    private bool waveOk;

    private SongSelectHoloController.HighlightFile file;
    private bool fileExists;
    private float start;        // 지금 고른 자리 (초)
    private float savedStart = -1f;
    private float length = 30f; // 들어 볼 길이 = 곡 선택 미리듣기 길이
    private bool dragging;

    private GameObject player;
    private AudioSource source;

    [MenuItem("Tools/CapDemo/리듬게임/곡 하이라이트 정하기", priority = 83)]
    private static void Open()
    {
        var w = GetWindow<SongHighlightWindow>("곡 하이라이트");
        w.minSize = new Vector2(560, 340);
        w.Refresh();
    }

    private void OnEnable()
    {
        Refresh();
        EditorApplication.update += Tick;
    }

    private void OnDisable()
    {
        EditorApplication.update -= Tick;
        StopPlay();
        if (player) DestroyImmediate(player);
    }

    private void Tick()
    {
        if (source && source.isPlaying)
        {
            if (source.time >= start + length) source.Stop();
            Repaint();
        }
    }

    // ───────── 곡 목록 ─────────
    private void Refresh()
    {
        clips.Clear();
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Folder }))
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(guid));
            if (c) clips.Add(c);
        }
        clips.Sort((a, b) => string.Compare(a.name, b.name, System.StringComparison.OrdinalIgnoreCase));
        names = new string[clips.Count];
        for (int i = 0; i < clips.Count; i++) names[i] = clips[i].name;
        index = Mathf.Clamp(index, 0, Mathf.Max(0, clips.Count - 1));
        Load(clips.Count > 0 ? clips[index] : null);
    }

    private string JsonPath => clip ? Folder + "/" + clip.name + "_sections.json" : null;

    private void Load(AudioClip c)
    {
        StopPlay();
        clip = c;
        wave = null;
        file = null;
        fileExists = false;
        savedStart = -1f;
        if (!clip) return;

        string path = JsonPath;
        if (File.Exists(path))
        {
            fileExists = true;
            string text = File.ReadAllText(path);
            try { file = JsonUtility.FromJson<SongSelectHoloController.HighlightFile>(text); }
            catch (System.Exception e) { Debug.LogWarning("[곡 하이라이트] " + path + " 을 읽지 못했어요: " + e.Message); }
            if (file != null && text.Contains("\"highlight\"") && file.highlight >= 0f) savedStart = file.highlight;
        }
        if (file == null) file = new SongSelectHoloController.HighlightFile();
        start = savedStart >= 0f ? savedStart : AutoStart();
        BuildWave();
    }

    // 정하지 않았을 때 나오는 자리 (곡 선택·결과창과 같은 규칙)
    private float AutoStart()
    {
        float max = Mathf.Max(0f, clip.length - 3f);
        if (file != null && file.sections != null)
            foreach (var sec in file.sections)
                if (sec != null && sec.name != null && sec.name.Trim().ToUpperInvariant().StartsWith("CHORUS"))
                    return Mathf.Clamp(sec.time, 0f, max);
        return Mathf.Clamp(clip.length * 0.3f, 0f, max);
    }

    private void BuildWave()
    {
        wave = new float[Bars];
        waveOk = false;
        try
        {
            if (clip.loadType == AudioClipLoadType.DecompressOnLoad && clip.LoadAudioData())
            {
                int ch = Mathf.Max(1, clip.channels);
                int per = Mathf.Max(256, clip.samples / Bars / 4);
                var chunk = new float[per * ch];
                float peak = 0.0001f;
                for (int i = 0; i < Bars; i++)
                {
                    int offset = Mathf.Clamp((int)((long)clip.samples * i / Bars), 0, Mathf.Max(0, clip.samples - per));
                    clip.GetData(chunk, offset);
                    double sum = 0;
                    for (int j = 0; j < chunk.Length; j++) sum += chunk[j] * chunk[j];
                    wave[i] = Mathf.Sqrt((float)(sum / chunk.Length));
                    peak = Mathf.Max(peak, wave[i]);
                }
                for (int i = 0; i < Bars; i++) wave[i] /= peak;
                waveOk = true;
            }
        }
        catch (System.Exception e) { Debug.LogWarning("[곡 하이라이트] 파형을 못 읽었어요: " + e.Message); }
    }

    // ───────── 화면 ─────────
    private void OnGUI()
    {
        if (clips.Count == 0)
        {
            EditorGUILayout.HelpBox(Folder + " 에 곡(음악 파일)이 없어요.", MessageType.Info);
            if (GUILayout.Button("다시 찾기")) Refresh();
            return;
        }

        EditorGUILayout.Space(4);
        using (new EditorGUILayout.HorizontalScope())
        {
            int next = EditorGUILayout.Popup("곡", index, names);
            if (next != index) { index = next; Load(clips[index]); }
            if (GUILayout.Button("목록 새로고침", GUILayout.Width(100))) Refresh();
        }
        if (!clip) return;

        string state = savedStart >= 0f ? "저장된 하이라이트 " + Clock(savedStart)
            : "아직 안 정함 → " + (HasChorus() ? "CHORUS 구간" : "곡 길이 30% 지점") + "(" + Clock(AutoStart()) + ")부터 나옴";
        EditorGUILayout.LabelField("곡 길이 " + Clock(clip.length) + "   ·   " + state, EditorStyles.miniLabel);

        // 파형: 클릭·드래그로 시작 자리
        EditorGUILayout.Space(6);
        Rect r = GUILayoutUtility.GetRect(10, 120, GUILayout.ExpandWidth(true));
        DrawWave(r);
        HandleMouse(r);
        EditorGUILayout.Space(4);

        using (new EditorGUILayout.HorizontalScope())
        {
            float s = EditorGUILayout.FloatField("시작 (초)", start);
            if (!Mathf.Approximately(s, start)) SetStart(s);
            if (GUILayout.Button("-1초", GUILayout.Width(50))) SetStart(start - 1f);
            if (GUILayout.Button("-0.1", GUILayout.Width(44))) SetStart(start - 0.1f);
            if (GUILayout.Button("+0.1", GUILayout.Width(44))) SetStart(start + 0.1f);
            if (GUILayout.Button("+1초", GUILayout.Width(50))) SetStart(start + 1f);
        }
        length = EditorGUILayout.Slider("들어 볼 길이 (초)", length, 5f, 60f);

        EditorGUILayout.Space(6);
        using (new EditorGUILayout.HorizontalScope())
        {
            bool playing = source && source.isPlaying;
            if (GUILayout.Button(playing ? "■ 정지" : "▶ 여기부터 들어 보기", GUILayout.Height(28)))
            {
                if (playing) StopPlay(); else Play();
            }
            GUI.backgroundColor = Mint;
            if (GUILayout.Button("저장", GUILayout.Height(28), GUILayout.Width(110))) Save();
            GUI.backgroundColor = Color.white;
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!HasChorus()))
                if (GUILayout.Button("CHORUS 자리로")) SetStart(AutoStartChorusOnly());
            if (GUILayout.Button("30% 자리로")) SetStart(clip.length * 0.3f);
            using (new EditorGUI.DisabledScope(savedStart < 0f))
                if (GUILayout.Button("저장한 하이라이트 지우기")) Clear();
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox("파형을 클릭하거나 끌어서 시작 자리를 고르고, 들어 본 뒤 저장하세요.\n" +
                                "곡 선택 미리듣기와 결과창 음악이 이 자리부터 나와요. 저장 위치: " + JsonPath, MessageType.None);
    }

    private void DrawWave(Rect r)
    {
        EditorGUI.DrawRect(r, new Color(0.04f, 0.09f, 0.08f));
        float len = Mathf.Max(0.01f, clip.length);

        // 들려줄 구간
        float x0 = r.x + r.width * (start / len);
        float x1 = r.x + r.width * Mathf.Min(1f, (start + length) / len);
        EditorGUI.DrawRect(new Rect(x0, r.y, x1 - x0, r.height), new Color(Mint.r, Mint.g, Mint.b, 0.16f));

        // 파형
        if (waveOk && wave != null)
        {
            float bw = r.width / Bars;
            for (int i = 0; i < Bars; i++)
            {
                float h = Mathf.Max(1f, wave[i] * (r.height - 18f));
                float x = r.x + i * bw;
                bool inside = x >= x0 && x <= x1;
                EditorGUI.DrawRect(new Rect(x, r.y + 14f + (r.height - 18f - h) * 0.5f, Mathf.Max(1f, bw - 0.5f), h),
                    inside ? Mint : new Color(0.45f, 0.6f, 0.56f, 0.7f));
            }
        }
        else
        {
            GUI.Label(new Rect(r.x + 8, r.center.y - 9, r.width, 18),
                "파형을 못 읽었어요 (곡의 Load Type이 Decompress On Load가 아님). 자리 고르기·듣기는 돼요.", EditorStyles.miniLabel);
        }

        // 구간 이름
        if (file != null && file.sections != null)
            foreach (var sec in file.sections)
            {
                if (sec == null) continue;
                float x = r.x + r.width * Mathf.Clamp01(sec.time / len);
                EditorGUI.DrawRect(new Rect(x, r.y, 1f, r.height), new Color(1f, 1f, 1f, 0.25f));
                GUI.Label(new Rect(x + 2, r.y, 90, 14), sec.name, EditorStyles.miniLabel);
            }

        // 시작선
        EditorGUI.DrawRect(new Rect(x0 - 1f, r.y, 2f, r.height), Color.white);
        GUI.Label(new Rect(x0 + 3, r.yMax - 15, 60, 14), Clock(start), EditorStyles.miniBoldLabel);

        // 재생 위치
        if (source && source.isPlaying)
        {
            float px = r.x + r.width * (source.time / len);
            EditorGUI.DrawRect(new Rect(px, r.y, 1f, r.height), new Color(1f, 0.8f, 0.3f));
        }
    }

    private void HandleMouse(Rect r)
    {
        var e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && r.Contains(e.mousePosition)) dragging = true;
        if (dragging && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
        {
            SetStart((e.mousePosition.x - r.x) / r.width * clip.length);
            e.Use();
        }
        if (e.type == EventType.MouseUp && dragging)
        {
            dragging = false;
            if (source && source.isPlaying) Play(); // 듣는 중이면 새 자리부터 다시
            e.Use();
        }
    }

    private void SetStart(float s)
    {
        start = Mathf.Round(Mathf.Clamp(s, 0f, Mathf.Max(0f, clip.length - 3f)) * 10f) / 10f;
        Repaint();
    }

    private bool HasChorus()
    {
        if (file == null || file.sections == null) return false;
        foreach (var sec in file.sections)
            if (sec != null && sec.name != null && sec.name.Trim().ToUpperInvariant().StartsWith("CHORUS")) return true;
        return false;
    }

    private float AutoStartChorusOnly()
    {
        foreach (var sec in file.sections)
            if (sec != null && sec.name != null && sec.name.Trim().ToUpperInvariant().StartsWith("CHORUS")) return sec.time;
        return start;
    }

    // ───────── 듣기 (에디터에서, Play 안 눌러도) ─────────
    private void Play()
    {
        if (!player)
        {
            player = EditorUtility.CreateGameObjectWithHideFlags("Highlight Preview", HideFlags.HideAndDontSave, typeof(AudioSource));
            source = player.GetComponent<AudioSource>();
            source.playOnAwake = false;
        }
        source.Stop();
        source.clip = clip;
        source.time = Mathf.Min(start, Mathf.Max(0f, clip.length - 0.1f));
        source.Play();
    }

    private void StopPlay()
    {
        if (source) source.Stop();
    }

    // ───────── 저장 ─────────
    private void Save()
    {
        file.highlight = start;
        Write();
        savedStart = start;
        Debug.Log("[곡 하이라이트] " + clip.name + " 하이라이트를 " + Clock(start) + " 으로 저장했어요.");
    }

    private void Clear()
    {
        file.highlight = -1f;
        Write();
        savedStart = -1f;
        start = AutoStart();
    }

    private void Write()
    {
        if (file.sections == null) file.sections = new SongSelectHoloController.HighlightSection[0];
        string path = JsonPath;
        File.WriteAllText(path, JsonUtility.ToJson(file, true));
        AssetDatabase.ImportAsset(path);
        fileExists = true;
    }

    private static string Clock(float sec)
    {
        sec = Mathf.Max(0f, sec);
        int m = (int)(sec / 60f);
        return m + ":" + (sec - m * 60f).ToString("00.0");
    }
}
