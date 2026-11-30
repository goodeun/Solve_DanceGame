using UnityEngine;

/// <summary>
/// 무대 모델의 "Cube.003" 앞면을 전광판으로 만든다.
/// 플레이어를 정면에서 찍는 전용 카메라 → 저해상도 RenderTexture → LED 도트 셰이더(Solve/LedScreen).
/// 사이버펑크 전광판처럼 도트(돗돗돗)·스캔라인·가끔 줄 밀림 글리치·깜빡임, 칸 사이가 살짝 비쳐 홀로그램 느낌.
/// 위치는 실행 시 Cube.003의 카메라 쪽 면을 계산해서 잡는다. DanceSceneEnvironment/StageFx에 붙어 있다.
/// </summary>
public class LedBillboard : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private string boardName = "Cube.003";
    [Tooltip("면에서 살짝 띄우는 거리(겹쳐 깜빡이지 않게)")]
    [SerializeField, Min(0f)] private float surfaceOffset = 0.02f;
    [Tooltip("면 가장자리 여백(비율, 메시를 못 읽어 사각형으로 대신할 때만)")]
    [SerializeField, Range(0f, 0.3f)] private float margin = 0f;

    [Header("LED")]
    [Tooltip("세로 도트 수(가로는 면 비율로 자동)")]
    [SerializeField, Range(16, 200)] private int dotsVertical = 64;
    [Tooltip("도트당 렌더 해상도(픽셀)")]
    [SerializeField, Range(1, 6)] private int pixelsPerDot = 3;
    [SerializeField, Range(0f, 6f)] private float brightness = 2.2f;
    [SerializeField] private bool tintWithPhase = false;

    [Header("Player Camera")]
    [Tooltip("플레이어 키 대비 카메라 거리")]
    [SerializeField, Range(0.5f, 6f)] private float distance = 1.7f;
    [Tooltip("바라보는 높이(플레이어 키 대비, 0 = 발, 1 = 머리)")]
    [SerializeField, Range(0f, 1f)] private float lookHeight = 0.6f;
    [SerializeField, Range(10f, 90f)] private float fieldOfView = 32f;
    [SerializeField] private Color background = new Color(0f, 0f, 0f, 1f);
    [Tooltip("이 레이어는 찍지 않는다(UI, 액체 파티클 등)")]
    [SerializeField] private LayerMask excludeLayers = (1 << 5) | (1 << 6);

    private static readonly int TintId = Shader.PropertyToID("_Tint");

    private Camera playerCamera;
    private RenderTexture texture;
    private Material material;
    private Transform player;
    private float playerHeight = 3f;

    private void Start()
    {
        Transform board = StageFace.FindByName(boardName);
        if (board == null)
        {
            Debug.LogWarning($"LedBillboard: '{boardName}'을(를) 찾지 못해 전광판을 만들지 않았어요.", this);
            return;
        }

        // 실제 앞면 삼각형으로 만든 화면(사선 면에도 딱 붙음). 실패하면 상자 근사 사각형.
        Vector3 viewer = StageFace.ViewerPosition();
        bool exact = StageFace.TryBuildFrontFace(board, viewer, surfaceOffset, out Mesh faceMesh, out StageFace face);
        if (!exact && !StageFace.TryGetFacing(board, viewer, out face))
        {
            Debug.LogWarning($"LedBillboard: '{boardName}'의 앞면을 계산하지 못했어요.", this);
            return;
        }

        Vector2 size = exact ? face.size : face.size * (1f - margin * 2f);
        int dotsX = Mathf.Max(8, Mathf.RoundToInt(dotsVertical * size.x / size.y));

        // 카메라 텍스처
        texture = new RenderTexture(dotsX * pixelsPerDot, dotsVertical * pixelsPerDot, 16) { name = "LedBillboardRT", filterMode = FilterMode.Bilinear };
        texture.Create();

        // 전광판 면
        Shader shader = Resources.Load<Shader>("Shaders/SolveLedScreen");
        if (shader == null) shader = Shader.Find("Solve/LedScreen");
        if (shader == null) return;
        material = new Material(shader);
        material.SetTexture("_MainTex", texture);
        material.SetVector("_Cells", new Vector4(dotsX, dotsVertical, 0f, 0f));
        material.SetFloat("_Brightness", brightness);
        material.SetFloat("_EdgeFade", exact ? 0.004f : 0.03f);

        var quad = new GameObject("LedBillboardScreen", typeof(MeshFilter), typeof(MeshRenderer));
        if (exact)
        {
            // 전광판 오브젝트의 자식 → 모양이 딱 맞고, 무대가 돌면(WASD) 같이 돈다.
            quad.transform.SetParent(board, false);
            quad.transform.localPosition = Vector3.zero;
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = Vector3.one;
            quad.GetComponent<MeshFilter>().sharedMesh = faceMesh;
        }
        else
        {
            quad.transform.position = face.center + face.normal * surfaceOffset;
            quad.transform.rotation = face.FacingRotation;
            quad.GetComponent<MeshFilter>().sharedMesh = Quad(size);
            quad.AddComponent<RigidFollow>().Bind(board);
        }
        quad.layer = board.gameObject.layer;
        var renderer = quad.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        // 플레이어 카메라
        var camGo = new GameObject("LedBillboardCamera");
        camGo.transform.SetParent(transform, false);
        playerCamera = camGo.AddComponent<Camera>();
        playerCamera.targetTexture = texture;
        playerCamera.clearFlags = CameraClearFlags.SolidColor;
        playerCamera.backgroundColor = background;
        playerCamera.fieldOfView = fieldOfView;
        playerCamera.nearClipPlane = 0.1f;
        playerCamera.farClipPlane = 200f;
        playerCamera.cullingMask = ~excludeLayers.value;
        playerCamera.depth = -10;
        playerCamera.allowMSAA = false;
        playerCamera.allowHDR = false;
    }

    private void LateUpdate()
    {
        if (playerCamera == null) return;

        if (player == null)
        {
            PlayerManager pm = PlayerManager.Instance != null ? PlayerManager.Instance : FindFirstObjectByType<PlayerManager>();
            if (pm == null) return;
            player = pm.transform;
            playerHeight = MeasureHeight(player);
        }

        // 플레이어 정면(게임 카메라 쪽)에서 찍는다.
        Vector3 toViewer = StageFace.ViewerPosition() - player.position;
        toViewer.y = 0f;
        if (toViewer.sqrMagnitude < 0.001f) toViewer = Vector3.back;
        Vector3 target = player.position + Vector3.up * playerHeight * lookHeight;
        playerCamera.transform.position = target + toViewer.normalized * playerHeight * distance + Vector3.up * playerHeight * 0.05f;
        playerCamera.transform.LookAt(target);

        if (tintWithPhase && material != null && PhaseController.Instance != null)
            material.SetColor(TintId, Color.Lerp(Color.white, PhaseController.Instance.CurrentBaseColor, 0.6f));
    }

    private void OnDestroy()
    {
        if (playerCamera != null) playerCamera.targetTexture = null;
        if (texture != null) texture.Release();
        if (material != null) Destroy(material);
    }

    private static float MeasureHeight(Transform root)
    {
        bool any = false;
        Bounds b = default;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? Mathf.Max(0.5f, b.size.y) : 3f;
    }

    /// <summary>면 크기의 사각형(양면). uv: 관객 기준 왼쪽 아래 (0,0).</summary>
    private static Mesh Quad(Vector2 size)
    {
        float hx = size.x * 0.5f, hy = size.y * 0.5f;
        var mesh = new Mesh { name = "LedBillboardQuad" };
        // 오브젝트 +Z가 면 안쪽(관객이 바라보는 방향)이라, 관객 기준 오른쪽 = +X
        mesh.vertices = new[] { new Vector3(-hx, -hy), new Vector3(-hx, hy), new Vector3(hx, hy), new Vector3(hx, -hy) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
