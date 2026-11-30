using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 무대 모니터(Mainflatform의 "Monitor") 앞에 월드 캔버스를 깔고, 판정이 날 때마다
/// 화면에서 튀어나오는 홀로그램 글씨를 띄운다(JUST! / GOOD / BAD / MISS).
/// - 화면에서 빛(빔)이 뻗고, 글씨가 화면 표면에서 앞으로 떠오르며 커진다
/// - 색 = 현재 페이즈 색(JUST는 흰빛이 섞여 더 밝게), 살짝 깜빡이고 RGB가 어긋나는 글리치
/// 위치는 실행 시 Monitor의 화면 쪽 면을 계산해서 잡는다. DanceSceneEnvironment/StageFx에 붙어 있다.
/// </summary>
public class MonitorHologramJudge : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private string monitorName = "Monitor";
    [Tooltip("화면 면에서 앞으로 띄우는 거리(화면 세로 대비)")]
    [SerializeField, Range(0f, 2f)] private float hoverDistance = 0.35f;
    [Tooltip("글씨 크기(화면 세로 대비)")]
    [SerializeField, Range(0.1f, 2f)] private float textHeight = 0.55f;
    [Tooltip("글씨 세로 위치(화면 세로 대비, +면 위로)")]
    [SerializeField, Range(-0.5f, 0.5f)] private float textOffsetY = 0.1f;

    [Header("Labels")]
    [SerializeField] private string justLabel = "JUST!";
    [SerializeField] private string goodLabel = "GOOD";
    [SerializeField] private string badLabel = "BAD";
    [SerializeField] private string missLabel = "MISS";

    [Header("Look")]
    [SerializeField] private Color fallbackColor = new Color(0.3f, 1f, 1f, 1f);
    [SerializeField, Range(0f, 1f)] private float justWhiteMix = 0.45f;
    [SerializeField, Range(0f, 1f)] private float missDim = 0.45f;
    [SerializeField, Min(0.05f)] private float holdSeconds = 0.35f;
    [SerializeField, Min(0.05f)] private float fadeSeconds = 0.25f;
    [SerializeField, Range(0f, 0.1f)] private float glitchOffset = 0.025f;

    private ComboAndMagnification combo;
    private RectTransform root;
    private TextMeshProUGUI main, ghostA, ghostB;
    private Image beam, screenGlow;
    private CanvasGroup group;
    private Sequence seq;
    private float pixelsPerUnit = 100f;
    private Vector2 canvasSize;
    private bool built;

    private void Start()
    {
        combo = FindFirstObjectByType<ComboAndMagnification>();
        if (combo != null) combo.OnJudged += HandleJudged;
        Build();
    }

    private void OnDestroy()
    {
        if (combo != null) combo.OnJudged -= HandleJudged;
        seq?.Kill();
    }

    private void Update()
    {
        if (!built || group == null || group.alpha <= 0.01f) return;
        // 살짝 흔들리는 RGB 어긋남(홀로그램 글리치)
        float t = Time.time;
        float jitter = (Mathf.PerlinNoise(t * 9f, 0.3f) - 0.5f) * 2f;
        float px = glitchOffset * canvasSize.y;
        ghostA.rectTransform.anchoredPosition = new Vector2(px * (1f + jitter), 0f);
        ghostB.rectTransform.anchoredPosition = new Vector2(-px * (1f - jitter), px * 0.3f * jitter);
    }

    // ================= Show =================

    private void HandleJudged(Keys key, Judge judge, float offset)
    {
        if (!built) return;

        string text = judge switch
        {
            Judge.Just => justLabel,
            Judge.Good => goodLabel,
            Judge.Bad => badLabel,
            _ => missLabel,
        };

        Color color = PhaseController.Instance != null ? PhaseController.Instance.CurrentBaseColor : fallbackColor;
        color.a = 1f;
        if (judge == Judge.Just) color = Color.Lerp(color, Color.white, justWhiteMix);
        if (judge == Judge.Miss) color = Color.Lerp(color, Color.gray, missDim);

        main.text = ghostA.text = ghostB.text = text;
        main.color = color;
        ghostA.color = new Color(1f, 0.2f, 0.4f, 0.45f);
        ghostB.color = new Color(0.2f, 0.9f, 1f, 0.45f);
        beam.color = new Color(color.r, color.g, color.b, 0.35f);
        screenGlow.color = new Color(color.r, color.g, color.b, 0.5f);

        float hover = hoverDistance * canvasSize.y;
        float scale = judge == Judge.Just ? 1.15f : 1f;

        seq?.Kill();
        group.alpha = 1f;
        main.rectTransform.anchoredPosition3D = Vector3.zero;
        var label = (RectTransform)main.transform.parent;
        float lift = canvasSize.y * textOffsetY;
        label.anchoredPosition3D = new Vector3(0f, lift, 0f);
        label.localScale = Vector3.one * 0.3f;
        beam.rectTransform.localScale = new Vector3(1f, 0f, 1f);

        // UI는 -Z가 바깥(화면 앞)
        seq = DOTween.Sequence().SetLink(gameObject)
            .Append(label.DOAnchorPos3D(new Vector3(0f, lift, -hover), 0.12f).SetEase(Ease.OutCubic))
            .Join(label.DOScale(scale, 0.12f).SetEase(Ease.OutBack, 2.5f))
            .Join(beam.rectTransform.DOScaleY(1f, 0.1f).SetEase(Ease.OutQuad))
            .AppendInterval(holdSeconds)
            .Append(group.DOFade(0f, fadeSeconds))
            .Join(label.DOAnchorPos3D(new Vector3(0f, lift + canvasSize.y * 0.08f, -hover * 1.3f), fadeSeconds));
    }

    // ================= Build =================

    private void Build()
    {
        Transform monitor = StageFace.FindByName(monitorName);
        Vector3 viewer = StageFace.ViewerPosition();
        // 실제 화면(앞을 향한 가장 넓은 평면 = 베젤 안쪽 화면) 범위로 크기를 맞춘다(실패하면 상자 근사).
        StageFace face = default;
        bool ok = monitor != null
            && (StageFace.TryBuildFrontFace(monitor, viewer, 0f, true, out Mesh unused, out face) || StageFace.TryGetFacing(monitor, viewer, out face));
        if (!ok)
        {
            Debug.LogWarning($"MonitorHologramJudge: '{monitorName}'을(를) 찾지 못해 모니터 홀로그램을 만들지 않았어요.", this);
            return;
        }

        var canvasGo = new GameObject("MonitorHologramCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
        // 모니터는 축마다 크기가 달라(비균일 스케일) 자식으로 두면 글씨가 찌그러진다 → 이 오브젝트 아래에 둔다.
        canvasGo.transform.SetParent(transform, true);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;
        group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        root = (RectTransform)canvasGo.transform;
        canvasSize = face.size * pixelsPerUnit;
        root.sizeDelta = canvasSize;
        root.position = face.center + face.normal * 0.01f;
        root.rotation = face.FacingRotation;
        root.localScale = Vector3.one / pixelsPerUnit / LossyAverage(transform);
        // 무대가 돌면(WASD) 모니터를 따라 같이 돈다(모니터의 비균일 스케일은 물려받지 않음).
        canvasGo.AddComponent<RigidFollow>().Bind(monitor);

        Material holo = HologramMaterial();

        // 화면 표면의 은은한 빛
        screenGlow = DemoUI.CreatePanel("ScreenGlow", root, Color.clear);
        DemoUI.Stretch((RectTransform)screenGlow.transform);
        screenGlow.material = holo;
        screenGlow.raycastTarget = false;

        // 화면에서 위(앞)로 뻗는 빛
        beam = DemoUI.CreatePanel("Beam", root, Color.clear);
        beam.material = holo;
        beam.raycastTarget = false;
        var beamRect = beam.rectTransform;
        beamRect.anchorMin = beamRect.anchorMax = new Vector2(0.5f, 0.5f);
        beamRect.pivot = new Vector2(0.5f, 0f);
        beamRect.sizeDelta = new Vector2(canvasSize.x * 0.9f, canvasSize.y * 0.9f);
        beamRect.anchoredPosition = new Vector2(0f, -canvasSize.y * 0.45f);

        // 글씨(떠오르는 묶음) + RGB 고스트 2장
        var label = DemoUI.CreateRect("Label", root);
        label.anchorMin = label.anchorMax = new Vector2(0.5f, 0.5f);
        label.sizeDelta = canvasSize;
        float fontSize = canvasSize.y * textHeight;
        ghostA = MakeText("GhostR", label, fontSize);
        ghostB = MakeText("GhostC", label, fontSize);
        main = MakeText("Main", label, fontSize);

        built = true;
    }

    private TextMeshProUGUI MakeText(string name, RectTransform parent, float size)
    {
        var text = DemoUI.CreateText(name, parent, "", size, TextAlignmentOptions.Center, true);
        DemoUI.Stretch(text.rectTransform);
        text.fontStyle = FontStyles.Bold | FontStyles.Italic;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    private static float LossyAverage(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(0.0001f, (Mathf.Abs(s.x) + Mathf.Abs(s.y) + Mathf.Abs(s.z)) / 3f);
    }

    private static Material holoMaterial;

    private static Material HologramMaterial()
    {
        if (holoMaterial != null) return holoMaterial;
        Shader shader = Resources.Load<Shader>("Shaders/SolveHologramUI");
        if (shader == null) shader = Shader.Find("Solve/HologramUI");
        holoMaterial = shader != null ? new Material(shader) : null;
        return holoMaterial;
    }
}
