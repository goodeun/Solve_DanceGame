using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 객석에도 댄스 플로어처럼 빛기둥을 세운다(더 크게, 객석 윗면 테두리 안쪽에서).
/// 키를 눌러 판정이 나면(Miss 제외) 그 키의 객석 기둥이 솟고, 마디가 끝나면 사라진다(콤보 성공이면 한 번 더 번쩍).
/// 기둥 자체는 FloorLightPillar를 그대로 쓴다. StageController가 자동으로 붙인다.
/// </summary>
public class SeatLightPillars : MonoBehaviour
{
    [Tooltip("기둥 높이 = 객석 폭 × 이 값")]
    [SerializeField, Min(0.05f)] private float heightPerWidth = 0.55f;
    [Tooltip("객석 테두리에서 안쪽으로 들이는 정도(1 = 테두리 그대로)")]
    [SerializeField, Range(0.5f, 1f)] private float inset = 0.82f;
    [Tooltip("밝기 배수(바닥 빛기둥 대비). 기둥이 크니 낮게")]
    [SerializeField, Range(0.05f, 1.5f)] private float intensityScale = 0.35f;
    [Tooltip("박자마다 '팟팟' 밝기 점멸 세기(0 = 없음, 0.65 = 박 사이에 65%까지 어두워짐. 꺼지지는 않음)")]
    [SerializeField, Range(0f, 1f)] private float beatFlicker = 0.65f;
    [SerializeField] private Color fallbackColor = new Color(1f, 0.2f, 0.8f, 1f);

    private StageController stage;
    private ComboAndMagnification combo;
    private readonly Dictionary<StageVisual, FloorLightPillar> pillars = new Dictionary<StageVisual, FloorLightPillar>();

    private void Start()
    {
        stage = GetComponent<StageController>();
        if (stage == null) stage = StageController.Instance;
        combo = FindFirstObjectByType<ComboAndMagnification>();
        if (combo != null) combo.OnJudged += HandleJudged;
        TempEventManager.OnMeasureEnd_Temp += HandleMeasureEnd;

        if (stage == null) return;
        for (int i = 0; i < stage.SeatCount; i++)
        {
            StageVisual seat = stage.GetSeat(i);
            if (seat == null) continue;
            // 객석 바닥판의 네모(객석 로컬) → 그 윗면 테두리 안쪽에 기둥
            if (!TryGetSeatBounds(seat.transform, out Bounds local)) continue;
            var holder = new GameObject("SeatLightPillar", typeof(MeshFilter));
            holder.layer = seat.gameObject.layer;
            holder.transform.SetParent(seat.transform, false);
            FloorLightPillar pillar = holder.AddComponent<FloorLightPillar>();
            pillar.Configure(false, heightPerWidth, inset, true, intensityScale);
            pillar.SetBox(local);
            pillar.SetBeatFlicker(beatFlicker);
            pillars[seat] = pillar;
        }
    }

    private void OnDestroy()
    {
        if (combo != null) combo.OnJudged -= HandleJudged;
        TempEventManager.OnMeasureEnd_Temp -= HandleMeasureEnd;
    }

    private void HandleJudged(Keys key, Judge judge, float offset)
    {
        if (judge == Judge.Miss || stage == null) return;
        StageVisual seat = stage.GetSeatForKey(key);
        if (seat == null || !pillars.TryGetValue(seat, out FloorLightPillar pillar) || pillar == null) return;

        // 그 객석에 입혀진 색(보스전: 라이벌/중립/플레이어 색), 없으면 페이즈 색
        Color color;
        if (!seat.TryGetGlowColor(out color))
            color = PhaseController.Instance != null ? PhaseController.Instance.CurrentEmissionColor : fallbackColor;
        pillar.Rise(color);
    }

    private void HandleMeasureEnd(bool success)
    {
        foreach (FloorLightPillar pillar in pillars.Values)
            if (pillar != null) pillar.Fall(success);
    }

    /// <summary>
    /// 객석 바닥판(보이는 메시 중 가로·세로가 가장 넓고 납작한 것)의 범위(객석 루트 로컬).
    /// 조명·장식처럼 위로 솟은 메시까지 합치면 윗면이 공중으로 올라가 기둥이 뜨므로 바닥판 하나만 쓴다.
    /// </summary>
    private static bool TryGetSeatBounds(Transform root, out Bounds local)
    {
        local = default;
        float bestScore = 0f;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || renderer.GetComponent<FloorLightPillar>() != null) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;

            Bounds b = LocalBounds(root, renderer.transform, filter.sharedMesh.bounds);
            float area = b.size.x * b.size.z;
            float flat = b.size.y / Mathf.Max(0.0001f, Mathf.Sqrt(area)); // 납작할수록 작음
            float score = area / (1f + flat * 4f);
            if (score > bestScore) { bestScore = score; local = b; }
        }
        return bestScore > 0f;
    }

    private static Bounds LocalBounds(Transform root, Transform t, Bounds mb)
    {
        Vector3 c = mb.center, e = mb.extents;
        Bounds result = default;
        for (int k = 0; k < 8; k++)
        {
            Vector3 corner = c + new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z);
            Vector3 p = root.InverseTransformPoint(t.TransformPoint(corner));
            if (k == 0) result = new Bounds(p, Vector3.zero); else result.Encapsulate(p);
        }
        return result;
    }
}
