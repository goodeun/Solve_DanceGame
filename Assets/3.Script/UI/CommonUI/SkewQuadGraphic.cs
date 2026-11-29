using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 네 꼭짓점을 따로 밀 수 있는 UI 사각형(기울어진 판, 톱니처럼 각진 모양). 스프라이트 없이 단색으로 그린다.
/// 페르소나식 Pause 버튼(PersonaButtonSkin)에 쓴다.
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class SkewQuadGraphic : MaskableGraphic
{
    [Tooltip("꼭짓점 오프셋(px): 왼쪽 아래, 왼쪽 위, 오른쪽 위, 오른쪽 아래")]
    [SerializeField] private Vector2 bottomLeft, topLeft, topRight, bottomRight;

    public void SetCorners(Vector2 bl, Vector2 tl, Vector2 tr, Vector2 br)
    {
        bottomLeft = bl; topLeft = tl; topRight = tr; bottomRight = br;
        SetVerticesDirty();
    }

    /// <summary>위쪽이 오른쪽으로 skew(px)만큼 밀린 평행사변형.</summary>
    public void SetSkew(float skew)
    {
        float half = skew * 0.5f;
        SetCorners(new Vector2(-half, 0f), new Vector2(half, 0f), new Vector2(half, 0f), new Vector2(-half, 0f));
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        Rect r = GetPixelAdjustedRect();
        Vector2 bl = new Vector2(r.xMin, r.yMin) + bottomLeft;
        Vector2 tl = new Vector2(r.xMin, r.yMax) + topLeft;
        Vector2 tr = new Vector2(r.xMax, r.yMax) + topRight;
        Vector2 br = new Vector2(r.xMax, r.yMin) + bottomRight;

        Color32 c = color;
        AddVert(vh, bl, c, new Vector2(0f, 0f));
        AddVert(vh, tl, c, new Vector2(0f, 1f));
        AddVert(vh, tr, c, new Vector2(1f, 1f));
        AddVert(vh, br, c, new Vector2(1f, 0f));
        vh.AddTriangle(0, 1, 2);
        vh.AddTriangle(0, 2, 3);
    }

    private static void AddVert(VertexHelper vh, Vector2 position, Color32 color, Vector2 uv)
    {
        UIVertex v = UIVertex.simpleVert;
        v.position = position;
        v.color = color;
        v.uv0 = uv;
        vh.AddVert(v);
    }
}
