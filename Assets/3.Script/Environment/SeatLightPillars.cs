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
            MeshFilter top = LargestMesh(seat.transform);
            if (top == null) continue;
            FloorLightPillar pillar = top.GetComponent<FloorLightPillar>();
            if (pillar == null) pillar = top.gameObject.AddComponent<FloorLightPillar>();
            pillar.Configure(false, heightPerWidth, inset);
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

        Color color = PhaseController.Instance != null ? PhaseController.Instance.CurrentEmissionColor : fallbackColor;
        pillar.Rise(color);
    }

    private void HandleMeasureEnd(bool success)
    {
        foreach (FloorLightPillar pillar in pillars.Values)
            if (pillar != null) pillar.Fall(success);
    }

    /// <summary>객석에서 가장 큰(보이는) 메시 = 객석 바닥판.</summary>
    private static MeshFilter LargestMesh(Transform root)
    {
        MeshFilter best = null;
        float bestArea = 0f;
        foreach (MeshFilter filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null || !renderer.enabled || filter.sharedMesh == null) continue;
            if (filter.GetComponent<FloorLightPillar>() == null && !filter.sharedMesh.isReadable) continue;
            Bounds b = renderer.bounds;
            float area = b.size.x * b.size.z;
            if (area > bestArea) { bestArea = area; best = filter; }
        }
        return best;
    }
}
