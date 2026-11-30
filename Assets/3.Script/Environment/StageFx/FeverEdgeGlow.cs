using DG.Tweening;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// <summary>
/// 피버 타임 동안 화면 테두리가 하얗게 빛난다.
/// - URP Vignette는 색을 '곱하는' 방식이라 흰색으로는 밝아지지 않아서, 화면 가장자리에 흰 빛을 더하는 오버레이를 쓴다
/// - 같은 시간 동안 URP Volume(Bloom 강화)도 켜서 빛이 번지게 한다(Post Processing이 꺼진 카메라는 피버 동안만 켬)
/// - 박자에 맞춰 살짝 맥동
/// 값은 Inspector에서. DanceSceneEnvironment/StageFx에 붙어 있다.
/// </summary>
public class FeverEdgeGlow : MonoBehaviour
{
    [Header("Edge (흰 테두리)")]
    [SerializeField] private Color edgeColor = Color.white;
    [SerializeField, Range(0f, 1f)] private float edgeAlpha = 0.32f;
    [Tooltip("테두리 두께(화면 대비). 클수록 안쪽까지 번진다")]
    [SerializeField, Range(0.05f, 0.8f)] private float edgeWidth = 0.35f;
    [Tooltip("테두리 모양: 2 = 타원, 클수록 화면 사각형에 가깝게(모서리는 항상 둥글고 매끈)")]
    [SerializeField, Range(2f, 12f)] private float edgeRoundness = 5f;
    [SerializeField, Range(0f, 1f)] private float beatPulse = 0.2f;
    [SerializeField, Min(0.05f)] private float fadeIn = 0.35f;
    [SerializeField, Min(0.05f)] private float fadeOut = 0.6f;
    [Tooltip("HUD 아래에 깔리도록 낮은 정렬")]
    [SerializeField] private int sortingOrder = -5;

    [Header("Volume (Bloom)")]
    [SerializeField] private bool useBloomVolume = true;
    [SerializeField, Range(0f, 5f)] private float bloomIntensity = 0.45f;
    [SerializeField, Range(0f, 2f)] private float bloomThreshold = 0.8f;

    private RhythmWheelFever fever;
    private RhythmWheelTiming timing;
    private CanvasGroup group;
    private RawImage edge;
    private Volume volume;
    private float level;      // 0~1 (피버 켜짐 정도)
    private Tween levelTween;
    private UniversalAdditionalCameraData cameraData;
    private bool originalPostProcessing;

    private void Start()
    {
        fever = FindFirstObjectByType<RhythmWheelFever>();
        if (fever != null)
        {
            fever.OnFeverStarted += HandleStart;
            fever.OnFeverFinished += HandleEnd;
        }
        Build();
        Apply();
    }

    private void OnDestroy()
    {
        if (fever != null)
        {
            fever.OnFeverStarted -= HandleStart;
            fever.OnFeverFinished -= HandleEnd;
        }
        levelTween?.Kill();
    }

    private void HandleStart() => FadeTo(1f, fadeIn);
    private void HandleEnd() => FadeTo(0f, fadeOut);

    private void FadeTo(float target, float duration)
    {
        levelTween?.Kill();
        levelTween = DOTween.To(() => level, v => level = v, target, duration).SetEase(Ease.OutCubic).SetLink(gameObject);
    }

    private void Update() => Apply();

    private void Apply()
    {
        float pulse = 0f;
        if (level > 0.001f)
        {
            if (timing == null) timing = FindFirstObjectByType<RhythmWheelTiming>();
            if (timing != null && timing.TryGetCurrentBeatTiming(timing.ElapsedSeconds, out int beat, out float offset, out float duration) && duration > 0f)
                pulse = Mathf.Exp(-5f * Mathf.Clamp01(offset / duration)) * (beat % 4 == 0 ? 1f : 0.6f);
        }

        if (group != null) group.alpha = level * edgeAlpha * (1f - beatPulse + beatPulse * pulse);
        if (volume != null) volume.weight = level;

        // 원래 Post Processing이 꺼져 있던 카메라는 피버 동안에만 켠다(평소 화면은 그대로).
        if (cameraData != null && !originalPostProcessing)
            cameraData.renderPostProcessing = level > 0.001f;
    }

    // ================= Build =================

    private void Build()
    {
        Canvas canvas = DemoUI.CreateOverlayCanvas("FeverEdgeCanvas", sortingOrder, transform);
        canvas.GetComponent<GraphicRaycaster>().enabled = false;
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.interactable = false;
        group.blocksRaycasts = false;
        group.alpha = 0f;

        var go = new GameObject("Edge", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(canvas.transform, false);
        edge = go.GetComponent<RawImage>();
        DemoUI.Stretch(edge.rectTransform);
        edge.texture = EdgeTexture(edgeWidth, edgeRoundness);
        edge.color = edgeColor;
        edge.raycastTarget = false;

        if (useBloomVolume) BuildVolume();
    }

    private void BuildVolume()
    {
        var go = new GameObject("FeverVolume");
        go.transform.SetParent(transform, false);
        volume = go.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;
        volume.weight = 0f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(bloomIntensity);
        bloom.threshold.Override(bloomThreshold);
        volume.sharedProfile = profile;

        // 메인 카메라에 Post Processing이 꺼져 있으면 Volume이 안 보인다 → 피버 동안만 켠다(Apply).
        Camera cam = Camera.main;
        if (cam != null)
        {
            cameraData = cam.GetUniversalAdditionalCameraData();
            if (cameraData != null) originalPostProcessing = cameraData.renderPostProcessing;
        }
    }

    /// <summary>
    /// 가장자리 흰색, 안쪽 투명 텍스처. 초타원(|x|^p + |y|^p)^(1/p) 거리로 만들어
    /// 사각형처럼 테두리를 따라가면서도 대각선(모서리)에서 겹쳐 뭉치는 이음매 없이 매끈하게 번진다.
    /// </summary>
    private static Texture2D EdgeTexture(float width, float roundness)
    {
        const int w = 320, h = 180;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "FeverEdge" };
        var px = new Color32[w * h];
        float p = Mathf.Max(2f, roundness);
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
        {
            float u = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
            float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
            float d = Mathf.Pow(Mathf.Pow(u, p) + Mathf.Pow(v, p), 1f / p); // 0 = 가운데, 1 = 변 중앙
            float a = Mathf.InverseLerp(1f - width, 1.15f, d);
            a = Mathf.Clamp01(a);
            a = a * a * (3f - 2f * a);   // 부드럽게
            a *= a;                      // 가장자리 쪽에 더 모이도록(은은하게)
            px[y * w + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

}
