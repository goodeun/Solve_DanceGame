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
            // 객석의 보이는 메시 전부를 감싸는 네모(객석 로컬) → 그 윗면 테두리 안쪽에 기둥
            if (!TryGetSeatBounds(seat.transform, out Bounds local)) continue;
            var holder = new GameObject("SeatLightPillar", typeof(MeshFilter));
            holder.layer = seat.gameObject.layer;
            holder.transform.SetParent(seat.transform, false);
            FloorLightPillar pillar = holder.AddComponent<FloorLightPillar>();
            pillar.Configure(false, heightPerWidth, inset, true, intensityScale);
            pillar.SetBox(local);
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

    /// <summary>객석 아래 보이는 MeshRenderer 전부를 합친 범위(객석 루트 로컬).</summary>
    private static bool TryGetSeatBounds(Transform root, out Bounds local)
    {
        local = default;
        bool any = false;
        foreach (MeshRenderer renderer in root.GetComponentsInChildren<MeshRenderer>())
        {
            if (!renderer.enabled || renderer.GetComponent<FloorLightPillar>() != null) continue;
            if (renderer.transform.parent != null && renderer.transform.parent.GetComponent<FloorLightPillar>() != null) continue;
            var filter = renderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            Bounds mb = filter.sharedMesh.bounds;
            Vector3 c = mb.center, e = mb.extents;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = c + new Vector3((k & 1) == 0 ? -e.x : e.x, (k & 2) == 0 ? -e.y : e.y, (k & 4) == 0 ? -e.z : e.z);
                Vector3 p = root.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        return any;
    }
}
