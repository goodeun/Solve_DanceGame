using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// 댄스 플로어 구역의 빛기둥. 구역 메시(쪼개진 바닥 모양)의 외곽선을 위로 밀어 올린 벽을
/// 가산 셰이더(Solve/LightPillar)로 그린다. FloorSection이 자동으로 붙인다.
/// - Rise: 구역이 켜질 때 바닥에서 위로 '팡' 솟구치고, 꺼질 때까지 유지(흐르는 줄무늬)
/// - Fall: 마디가 끝나 꺼질 때 사라진다. 콤보 성공이면 한 번 더 높이 번쩍인 뒤 사라진다
/// 바닥이 회전(사각형 ↔ 마름모)해도 구역의 자식이라 같이 돈다.
/// 높이는 기본적으로 플레이어 무릎 높이에 맞춘다(Humanoid 무릎 뼈 기준, 처음 켜질 때 한 번 잰다).
/// 실제 조명(플레이어에 빛이 닿는 효과)은 별도 컴포넌트 FloorPillarLight가 Risen/Fallen 이벤트를 받아 처리한다.
/// </summary>
[RequireComponent(typeof(MeshFilter))]
public class FloorLightPillar : MonoBehaviour
{
    [Header("Shape")]
    [Tooltip("켜면 기둥 높이를 플레이어 무릎 높이에 맞춘다")]
    [SerializeField] private bool matchPlayerKnee = true;
    [Tooltip("무릎 높이 배수(1 = 무릎, 0.8 = 정강이 중간)")]
    [SerializeField, Range(0.3f, 2f)] private float kneeHeightScale = 1f;
    [Tooltip("플레이어를 못 찾았을 때의 높이(월드)")]
    [SerializeField, Min(0.05f)] private float fallbackHeight = 1f;
    [Tooltip("Match Player Knee를 끄면: 기둥 높이 = 구역 폭 × 이 값")]
    [SerializeField, Min(0.01f)] private float heightMultiplier = 0.3f;
    [Tooltip("구역 경계보다 살짝 안쪽(이웃 구역 기둥과 겹치지 않게, 쪼개진 느낌)")]
    [SerializeField, Range(0.5f, 1f)] private float inset = 0.92f;

    [Header("Look")]
    [SerializeField, Min(0f)] private float intensity = 1.6f;
    [SerializeField, Min(0f)] private float burstIntensity = 3.6f;
    [Tooltip("페이즈 색을 기둥 색으로 쓸 때 밝기를 맞추기 위해 가장 밝은 채널을 1로 정규화")]
    [SerializeField] private bool normalizeColor = true;

    [Header("Timing (초)")]
    [SerializeField, Min(0.01f)] private float riseDuration = 0.14f;
    [SerializeField, Min(0.01f)] private float fallDuration = 0.18f;
    [SerializeField, Range(0f, 1f)] private float successExtraRise = 0.3f;

    private static Shader shader;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int IntensityId = Shader.PropertyToID("_Intensity");
    private static readonly int RiseId = Shader.PropertyToID("_Rise");

    private MeshRenderer pillarRenderer;
    private Material material;
    private Sequence sequence;
    private bool built;
    private bool active;

    public bool IsActive => active;

    /// <summary>코드에서 붙일 때 모양 설정(객석 빛기둥 등). 처음 켜지기 전에 부른다.</summary>
    public void Configure(bool matchKnee, float heightPerFootprint, float insetRatio, bool boxOutline = false, float intensityScale = 1f)
    {
        matchPlayerKnee = matchKnee;
        heightMultiplier = Mathf.Max(0.01f, heightPerFootprint);
        inset = Mathf.Clamp(insetRatio, 0.5f, 1f);
        useBoxOutline = boxOutline;
        intensity *= intensityScale;
        burstIntensity *= intensityScale;
    }

    // true면 메시 외곽 대신 메시 상자의 윗면 사각형(네모)을 테두리로 쓴다(객석처럼 모양이 복잡한 입체용).
    private bool useBoxOutline;
    private bool hasBoxOverride;
    private Bounds boxOverride;

    /// <summary>네모 테두리로 쓸 상자를 직접 지정(이 오브젝트 로컬 좌표). 객석처럼 메시 여러 개를 합친 범위.</summary>
    public void SetBox(Bounds localBounds)
    {
        useBoxOutline = true;
        hasBoxOverride = true;
        boxOverride = localBounds;
    }

    /// <summary>기둥이 솟을 때(색). 같은 마디에서 다시 눌려도 호출된다.</summary>
    public event System.Action<Color> Risen;
    /// <summary>기둥이 사라지기 시작할 때(콤보 성공 여부).</summary>
    public event System.Action<bool> Fallen;
    /// <summary>즉시 숨겨질 때.</summary>
    public event System.Action Hidden;

    /// <summary>기둥 높이(월드). 아직 안 만들어졌으면 0.</summary>
    public float WorldHeight { get; private set; }

    private void OnDisable() => Hide();

    private void OnDestroy()
    {
        sequence?.Kill();
        if (material != null) Destroy(material);
    }

    // ================= Control =================

    /// <summary>구역이 켜질 때. 처음이면 솟구치고, 이미 켜져 있으면 짧게 맥동한다.</summary>
    public void Rise(Color color)
    {
        if (!Build()) return;

        Risen?.Invoke(color);
        SetColor(color);
        sequence?.Kill();
        pillarRenderer.enabled = true;

        if (!active)
        {
            active = true;
            material.SetFloat(RiseId, 0f);
            material.SetFloat(IntensityId, burstIntensity);
            sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(DOTween.To(() => material.GetFloat(RiseId), v => material.SetFloat(RiseId, v), 1f, riseDuration).SetEase(Ease.OutBack, 2.2f))
                .Join(DOTween.To(() => material.GetFloat(IntensityId), v => material.SetFloat(IntensityId, v), intensity, riseDuration * 2.2f).SetEase(Ease.OutCubic));
        }
        else
        {
            // 같은 마디에서 다시 눌리면 살짝 다시 밝아지고 높아진다
            sequence = DOTween.Sequence().SetLink(gameObject)
                .Append(DOTween.To(() => material.GetFloat(IntensityId), v => material.SetFloat(IntensityId, v), burstIntensity * 0.8f, 0.04f))
                .Join(DOTween.To(() => material.GetFloat(RiseId), v => material.SetFloat(RiseId, v), 1.1f, 0.06f).SetEase(Ease.OutQuad))
                .Append(DOTween.To(() => material.GetFloat(IntensityId), v => material.SetFloat(IntensityId, v), intensity, 0.2f))
                .Join(DOTween.To(() => material.GetFloat(RiseId), v => material.SetFloat(RiseId, v), 1f, 0.2f).SetEase(Ease.OutCubic));
        }
    }

    /// <summary>구역이 꺼질 때(마디 끝). 콤보 성공이면 한 번 더 높이 번쩍인 뒤 사라진다.</summary>
    public void Fall(bool success)
    {
        if (!active || material == null) return;
        active = false;
        sequence?.Kill();
        Fallen?.Invoke(success);

        var s = DOTween.Sequence().SetLink(gameObject);
        if (success)
        {
            s.Append(DOTween.To(() => material.GetFloat(RiseId), v => material.SetFloat(RiseId, v), 1f + successExtraRise, 0.06f).SetEase(Ease.OutQuad))
             .Join(DOTween.To(() => material.GetFloat(IntensityId), v => material.SetFloat(IntensityId, v), burstIntensity, 0.06f));
        }
        s.Append(DOTween.To(() => material.GetFloat(IntensityId), v => material.SetFloat(IntensityId, v), 0f, fallDuration).SetEase(Ease.InQuad))
         .OnComplete(() => { if (pillarRenderer != null) pillarRenderer.enabled = false; });
        sequence = s;
    }

    public void Hide()
    {
        Hidden?.Invoke();
        active = false;
        sequence?.Kill();
        if (pillarRenderer != null) pillarRenderer.enabled = false;
    }

    public void SetColor(Color color)
    {
        if (material == null) return;
        if (normalizeColor)
        {
            float max = Mathf.Max(color.r, Mathf.Max(color.g, color.b));
            if (max > 0.0001f) color = new Color(color.r / max, color.g / max, color.b / max, 1f);
        }
        baseColor = color;
        material.SetColor(ColorId, color);
    }

    // ================= Beat flicker =================

    private Color baseColor = Color.white;
    private float beatFlicker;
    private RhythmWheelTiming timing;

    /// <summary>켜져 있는 동안 박자마다 '팟' 밝아졌다가 살짝 어두워지는 점멸(꺼지지는 않음). 0이면 없음, 0.3이면 최대 30% 어두워짐.</summary>
    public void SetBeatFlicker(float amount) => beatFlicker = Mathf.Clamp01(amount);

    private void LateUpdate()
    {
        if (beatFlicker <= 0f || !active || material == null) return;
        if (timing == null)
        {
            timing = FindFirstObjectByType<RhythmWheelTiming>();
            if (timing == null) return;
        }
        float env = 1f;
        if (timing.TryGetCurrentBeatTiming(timing.ElapsedSeconds, out int beat, out float offset, out float duration) && duration > 0f)
            env = Mathf.Exp(-9f * Mathf.Clamp01(offset / duration)); // 박 시작에 1 → 빠르게 줄어듦(팟!)
        // 박 사이엔 beatFlicker만큼 어둡고, 박 순간엔 조금 더 밝게 번쩍
        float factor = (1f - beatFlicker * (1f - env)) * (1f + 0.35f * env);
        material.SetColor(ColorId, baseColor * factor);
    }

    // ================= Build =================

    private bool Build()
    {
        if (built) return pillarRenderer != null;
        built = true;

        if (shader == null) shader = Resources.Load<Shader>("Shaders/SolveLightPillar");
        if (shader == null) shader = Shader.Find("Solve/LightPillar");
        Mesh source = GetComponent<MeshFilter>().sharedMesh;
        if (shader == null) return false;
        if (!hasBoxOverride && (source == null || (!useBoxOutline && !source.isReadable))) return false;

        Mesh mesh = useBoxOutline ? BuildBoxPillarMesh(source) : BuildPillarMesh(source);
        if (mesh == null) return false;

        var go = new GameObject("LightPillar");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        pillarRenderer = go.AddComponent<MeshRenderer>();
        pillarRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pillarRenderer.receiveShadows = false;
        material = new Material(shader);
        pillarRenderer.sharedMaterial = material;
        pillarRenderer.enabled = false;
        return true;
    }

    // ================= Player knee =================

    private static Object kneeOwner;
    private static float kneeY;

    /// <summary>플레이어 무릎 높이(월드 Y). 장면당 한 번 재서 모든 구역이 같은 높이를 쓴다.</summary>
    private static bool TryGetPlayerKneeY(out float y)
    {
        y = 0f;
        PlayerManager player = PlayerManager.Instance;
        if (player == null) player = FindFirstObjectByType<PlayerManager>();
        if (player == null) return false;

        if (kneeOwner != player)
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            if (animator == null || !animator.isHuman) return false;
            Transform left = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            Transform right = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            if (left == null && right == null) return false;
            // 춤 동작 중 한쪽 무릎이 들려 있을 수 있으니 낮은 쪽을 쓴다.
            kneeY = left != null && right != null ? Mathf.Min(left.position.y, right.position.y)
                  : (left != null ? left.position.y : right.position.y);
            kneeOwner = player;
        }

        y = kneeY;
        return true;
    }

    /// <summary>메시 상자(bounds) 윗면의 네모 테두리를 안쪽으로 inset만큼 들여 벽 4장을 세운다.</summary>
    private Mesh BuildBoxPillarMesh(Mesh source)
    {
        Bounds b = hasBoxOverride ? boxOverride : source.bounds;
        // 로컬 축 중 월드 위와 가장 가까운 축 = 높이 축(FBX가 -90도 회전돼 있어도 맞게)
        Vector3 localUpDir = transform.InverseTransformDirection(Vector3.up);
        int upAxis = 0;
        for (int i = 1; i < 3; i++) if (Mathf.Abs(localUpDir[i]) > Mathf.Abs(localUpDir[upAxis])) upAxis = i;
        float upSign = Mathf.Sign(localUpDir[upAxis]);
        int a1 = (upAxis + 1) % 3, a2 = (upAxis + 2) % 3;

        Vector3 c = b.center;
        Vector3 top = c;
        top[upAxis] = c[upAxis] + b.extents[upAxis] * upSign;
        Vector3 e1 = Vector3.zero, e2 = Vector3.zero;
        e1[a1] = b.extents[a1] * inset;
        e2[a2] = b.extents[a2] * inset;
        Vector3[] corners = { top - e1 - e2, top + e1 - e2, top + e1 + e2, top - e1 + e2 };

        // 폭(월드)·기둥 높이
        float w1 = transform.TransformVector(e1 * 2f / inset).magnitude;
        float w2 = transform.TransformVector(e2 * 2f / inset).magnitude;
        float height = Mathf.Max(w1, w2) * heightMultiplier;
        WorldHeight = height;
        Vector3 localUp = transform.InverseTransformVector(Vector3.up * height);

        var outVerts = new List<Vector3>();
        var outUv = new List<Vector2>();
        var outTris = new List<int>();
        float perimeter = 0f;
        for (int i = 0; i < 4; i++) perimeter += Vector3.Distance(corners[i], corners[(i + 1) % 4]);
        float u = 0f;
        for (int i = 0; i < 4; i++)
        {
            Vector3 p0 = corners[i], p1 = corners[(i + 1) % 4];
            float u1 = u + Vector3.Distance(p0, p1) / Mathf.Max(0.0001f, perimeter);
            int start = outVerts.Count;
            outVerts.Add(p0); outUv.Add(new Vector2(u, 0f));
            outVerts.Add(p1); outUv.Add(new Vector2(u1, 0f));
            outVerts.Add(p1 + localUp); outUv.Add(new Vector2(u1, 1f));
            outVerts.Add(p0 + localUp); outUv.Add(new Vector2(u, 1f));
            outTris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            u = u1;
        }

        var mesh = new Mesh { name = "LightPillarBox" };
        mesh.SetVertices(outVerts);
        mesh.SetUVs(0, outUv);
        mesh.SetTriangles(outTris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>원본 메시의 외곽 모서리(삼각형 하나에만 속한 변)를 위로 밀어 올려 벽을 만든다.</summary>
    private Mesh BuildPillarMesh(Mesh source)
    {
        Vector3[] verts = source.vertices;
        int[] allTris = source.triangles;
        if (verts.Length == 0 || allTris.Length == 0) return null;

        // 윗면(위를 향한 가장 높은 면) 삼각형만 쓴다. 바닥 구역(평면)은 전부 해당되고,
        // 객석처럼 두께 있는 입체는 윗면 테두리에서 기둥이 솟는다.
        var tris = new List<int>();
        float topY = float.NegativeInfinity;
        var upTris = new List<int>();
        for (int i = 0; i < allTris.Length; i += 3)
        {
            Vector3 a = transform.TransformPoint(verts[allTris[i]]);
            Vector3 b = transform.TransformPoint(verts[allTris[i + 1]]);
            Vector3 c = transform.TransformPoint(verts[allTris[i + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f || Vector3.Dot(n.normalized, Vector3.up) < 0.7f) continue;
            upTris.Add(i);
            topY = Mathf.Max(topY, (a.y + b.y + c.y) / 3f);
        }
        if (upTris.Count == 0) { upTris.Clear(); for (int i = 0; i < allTris.Length; i += 3) upTris.Add(i); topY = float.PositiveInfinity; }
        float tolerance = 0.05f;
        foreach (int i in upTris)
        {
            float y = (transform.TransformPoint(verts[allTris[i]]).y + transform.TransformPoint(verts[allTris[i + 1]]).y + transform.TransformPoint(verts[allTris[i + 2]]).y) / 3f;
            if (!float.IsInfinity(topY) && y < topY - tolerance) continue;
            tris.Add(allTris[i]); tris.Add(allTris[i + 1]); tris.Add(allTris[i + 2]);
        }

        // 같은 위치 정점 합치기(UV 이음매로 정점이 나뉘어 있어도 외곽만 찾도록)
        var weld = new Dictionary<Vector3Int, int>();
        var canon = new Dictionary<int, int>();
        foreach (int vi in tris)
        {
            if (canon.ContainsKey(vi)) continue;
            Vector3 v = verts[vi];
            var key = new Vector3Int(Mathf.RoundToInt(v.x * 1000f), Mathf.RoundToInt(v.y * 1000f), Mathf.RoundToInt(v.z * 1000f));
            if (!weld.TryGetValue(key, out int id)) { id = vi; weld[key] = vi; }
            canon[vi] = id;
        }

        // 외곽 모서리 찾기
        var edgeCount = new Dictionary<(int, int), int>();
        var edgeDir = new Dictionary<(int, int), (int, int)>();
        for (int i = 0; i < tris.Count; i += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int a = canon[tris[i + k]], b = canon[tris[i + (k + 1) % 3]];
                var key = a < b ? (a, b) : (b, a);
                edgeCount[key] = edgeCount.TryGetValue(key, out int c) ? c + 1 : 1;
                edgeDir[key] = (a, b);
            }
        }

        // 중심(안쪽으로 줄이기용) = 윗면 정점 평균
        Vector3 center = Vector3.zero;
        int centerCount = 0;
        foreach (int vi in canon.Values) { center += verts[vi]; centerCount++; }
        center /= Mathf.Max(1, centerCount);

        // 구역 폭(월드)과 위 방향(로컬)
        Vector3 wMin = Vector3.positiveInfinity, wMax = Vector3.negativeInfinity;
        foreach (Vector3 v in verts)
        {
            Vector3 w = transform.TransformPoint(v);
            wMin = Vector3.Min(wMin, w);
            wMax = Vector3.Max(wMax, w);
        }
        float footprint = Mathf.Max(wMax.x - wMin.x, wMax.z - wMin.z);
        float height = footprint * heightMultiplier;
        if (matchPlayerKnee)
            height = TryGetPlayerKneeY(out float kneeY) ? Mathf.Max(0.05f, (kneeY - wMin.y) * kneeHeightScale) : fallbackHeight;
        WorldHeight = height;
        Vector3 localUp = transform.InverseTransformVector(Vector3.up * height);

        var outVerts = new List<Vector3>();
        var outUv = new List<Vector2>();
        var outTris = new List<int>();

        // 둘레 길이(줄무늬 UV용)
        float perimeter = 0f;
        foreach (var pair in edgeCount)
            if (pair.Value == 1) perimeter += Vector3.Distance(verts[pair.Key.Item1], verts[pair.Key.Item2]);
        perimeter = Mathf.Max(0.0001f, perimeter);

        float u = 0f;
        foreach (var pair in edgeCount)
        {
            if (pair.Value != 1) continue;
            (int a, int b) = edgeDir[pair.Key];
            Vector3 p0 = center + (verts[a] - center) * inset;
            Vector3 p1 = center + (verts[b] - center) * inset;
            float u1 = u + Vector3.Distance(verts[a], verts[b]) / perimeter;

            int start = outVerts.Count;
            outVerts.Add(p0); outUv.Add(new Vector2(u, 0f));
            outVerts.Add(p1); outUv.Add(new Vector2(u1, 0f));
            outVerts.Add(p1 + localUp); outUv.Add(new Vector2(u1, 1f));
            outVerts.Add(p0 + localUp); outUv.Add(new Vector2(u, 1f));
            outTris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
            u = u1;
        }

        if (outVerts.Count == 0) return null;

        var mesh = new Mesh { name = "LightPillar" };
        mesh.SetVertices(outVerts);
        mesh.SetUVs(0, outUv);
        mesh.SetTriangles(outTris, 0);
        mesh.RecalculateBounds();
        return mesh;
    }
}
