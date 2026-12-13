using UnityEngine;
using UnityEngine.UI;

// 시각 표현 전용. 스프라이트가 없는 기존 설정창에서도 같은 잘린 모서리를 그린다.
// 입력/측정/저장 상태에는 관여하지 않으며 기본 UI 흰 텍스처만 사용한다.
public sealed class RhythmSyncPreviewSurface : MaskableGraphic
{
    public float cornerCut = 12f;
    public Color borderColor = new Color(0.45f, 0.80f, 0.74f, 0.55f);
    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var r = rectTransform.rect;
        float cut = Mathf.Clamp(cornerCut, 0f, Mathf.Min(r.width, r.height) * 0.5f);
        var points = new[] {
            new Vector2(r.xMin, r.yMax), new Vector2(r.xMax, r.yMax),
            new Vector2(r.xMax, r.yMin + cut), new Vector2(r.xMax - cut, r.yMin),
            new Vector2(r.xMin, r.yMin)
        };
        foreach (var point in points) vh.AddVert(point, color, Vector2.zero);
        for (int i = 1; i < points.Length - 1; i++) vh.AddTriangle(0, i, i + 1);
        // 각 변 안쪽에 1px 선을 그린다. 별도 머티리얼/텍스처를 생성하지 않는다.
        for (int i = 0; i < points.Length; i++)
        {
            var a = points[i];
            var b = points[(i + 1) % points.Length];
            var d = b - a;
            if (d.sqrMagnitude < 0.0001f) continue;
            var inset = new Vector2(d.y, -d.x).normalized;
            int start = vh.currentVertCount;
            vh.AddVert(a, borderColor, Vector2.zero);
            vh.AddVert(b, borderColor, Vector2.zero);
            vh.AddVert(b + inset, borderColor, Vector2.zero);
            vh.AddVert(a + inset, borderColor, Vector2.zero);
            vh.AddTriangle(start, start + 1, start + 2);
            vh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
