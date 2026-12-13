using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;

// 버전 증가로 기존 OSZ도 다시 임포트한다. 모든 6K 난이도를 개별 TextAsset으로 보존한다.
[ScriptedImporter(2, new[] { "osu", "osz" })]
public class OsuManiaChartImporter : ScriptedImporter
{
    [SerializeField, Tooltip("기존 main TextAsset에 표시할 엔트리. 모든 난이도 하위 에셋은 항상 등록됩니다.")]
    private string beatmapEntryName = "";

    public override void OnImportAsset(AssetImportContext ctx)
    {
        var charts = new List<ChartAutoLoader.OsuChartText>();
        try
        {
            string extension = Path.GetExtension(ctx.assetPath).ToLowerInvariant();
            string sourceName = Path.GetFileNameWithoutExtension(ctx.assetPath);
            string error;
            if (extension == ".osz")
            {
                if (!ChartAutoLoader.TryReadOszCharts(File.ReadAllBytes(ctx.assetPath), out charts, out error))
                { ctx.LogImportError(error); return; }
            }
            else
            {
                if (new FileInfo(ctx.assetPath).Length > 16 * 1024 * 1024)
                { ctx.LogImportError("osu 파일이 16MiB를 넘습니다."); return; }
                charts.Add(new ChartAutoLoader.OsuChartText { entryName = "", text = File.ReadAllText(ctx.assetPath, Encoding.UTF8) });
            }
            var valid = new List<ChartAutoLoader.OsuChartText>();
            foreach (var chart in charts)
            {
                var target = ScriptableObject.CreateInstance<ChartData>();
                try
                {
                    if (ChartAutoLoader.TryApplyOsu(chart.text, target, out error)) valid.Add(chart);
                    else ctx.LogImportWarning(chart.entryName + ": " + error);
                }
                finally { UnityEngine.Object.DestroyImmediate(target); }
            }
            if (valid.Count == 0) { ctx.LogImportError("사용 가능한 6K 채보가 없습니다."); return; }
            var preferred = valid.Find(c => c.entryName == beatmapEntryName) ?? valid[0];
            // 기존 main asset의 식별자 "chart"는 유지한다.
            var main = MakeAsset(preferred, sourceName, extension, sourceName);
            ctx.AddObjectToAsset("chart", main);
            ctx.SetMainObject(main);
            if (extension == ".osz")
            {
                foreach (var chart in valid)
                {
                    var sub = MakeAsset(chart, sourceName, extension, Path.GetFileNameWithoutExtension(chart.entryName));
                    ctx.AddObjectToAsset("osu:" + chart.entryName, sub);
                }
            }
            Debug.Log("[osu 자동 등록] " + ctx.assetPath + " / " + valid.Count + "개 채보. 난이도별 선택 가능");
        }
        catch (Exception ex) { ctx.LogImportError("osu!mania 채보 등록 실패: " + ex.Message); }
    }

    private static TextAsset MakeAsset(ChartAutoLoader.OsuChartText chart, string sourceName, string extension, string name)
    {
        return new TextAsset(ChartAutoLoader.CreateOsuSourceAssetText(chart.text, sourceName, extension, chart.entryName)) { name = name };
    }
}
