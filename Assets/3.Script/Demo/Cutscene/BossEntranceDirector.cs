using System;
using System.Collections.Generic;
using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// 보스 등장 컷씬 연출 보조(BossIntroCutscene에 붙는다).
/// 1) 관객 무리: 컷씬 동안 라이벌이 걸어갈 경로(TimelineCutscene Moves의 점들) 주변에 관객(Audience 프리펩)을 세우고,
///    라이벌이 지나가면 양옆으로 밀려나며(비틀) 라이벌을 가리키거나 놀라 뛴다. 컷씬이 끝나면 지운다.
/// 2) 틸트업 롱샷: 지정한 컷씬 카메라를 라이벌 앞 낮은 곳에 두고 발 → 머리로 천천히 올려다본다.
/// 3) 표정: 라이벌 얼굴 블렌드셰이프(MINIUS: Jito, Smile, Joy, Angry, Surprised, Sad + Mouth…)를 시간에 맞춰 바꾼다.
/// 모든 크기는 라이벌 키 기준이라 모델 크기와 상관없이 맞는다. 시간은 Timeline 시간(대사 중엔 멈춤).
/// </summary>
[DefaultExecutionOrder(-50)] // TimelineCutscene(-60)이 보스를 경로로 옮긴 뒤, Cinemachine Brain보다 먼저 카메라 위치를 정한다
public class BossEntranceDirector : MonoBehaviour
{
    [Serializable]
    public class Expression
    {
        [Tooltip("Timeline 시간(초)")] public float time;
        [Tooltip("블렌드셰이프 이름=값(0~100) 목록. 예: Jito=100, MouthSmile=60")]
        public string shapes = "Jito=100";
    }

    [SerializeField] private TimelineCutscene cutscene;
    [Tooltip("걸어 나오는 라이벌(비우면 이름 WalkingRival)")]
    [SerializeField] private Transform walker;

    [Header("Crowd (관객 무리)")]
    [SerializeField] private GameObject audiencePrefab;
    [SerializeField, Range(0, 40)] private int crowdCount = 16;
    [Tooltip("경로 양옆 폭(라이벌 키 배수)")]
    [SerializeField, Min(0.1f)] private float crowdWidth = 2.4f;
    [Tooltip("경로 중 관객이 서 있는 구간(0 = 출발, 1 = 도착)")]
    [SerializeField] private Vector2 crowdRange = new Vector2(0.15f, 0.92f);
    [Tooltip("관객 키 = 라이벌 키 × 이 값")]
    [SerializeField, Range(0.3f, 1.5f)] private float audienceHeightRatio = 0.85f;
    [Tooltip("밀어내는 반경(라이벌 키 배수)")]
    [SerializeField, Min(0.05f)] private float pushRadius = 0.55f;
    [SerializeField, Min(0f)] private float pushStrength = 1.3f;
    [SerializeField, Min(0.1f)] private float pushSpeed = 8f;
    [SerializeField] private int randomSeed = 7;
    [Tooltip("카메라 동선·카메라→보스 시선 구간에서 관객을 비우는 폭(라이벌 키 배수). 보스가 지나가는 길목 관객은 남긴다")]
    [SerializeField, Min(0f)] private float cameraClearance = 0.5f;

    [Header("Tilt-up Shot (발 → 머리 롱샷)")]
    [Tooltip("틸트업을 할 컷씬 카메라 이름")]
    [SerializeField] private string tiltCameraName = "Cam1_Wide";
    [SerializeField] private float tiltStart = 0f;
    [Tooltip("발 → 얼굴까지 올라가는 시간. 걷기(6.5초)보다 조금 짧게 해서 얼굴에서 잠깐 멈춘 뒤 클로즈업으로 넘어간다")]
    [SerializeField, Min(0.1f)] private float tiltDuration = 5.6f;
    [Tooltip("카메라가 라이벌 앞쪽에 있는 거리(키 배수)")]
    [SerializeField] private float cameraAhead = 1.5f;
    [Tooltip("카메라 시작 높이(키 배수, 발 근처에서 출발)")]
    [SerializeField] private float cameraHeight = 0.12f;
    [Tooltip("카메라 끝 높이(키 배수). 틸트와 함께 카메라도 이 높이까지 올라간다(크레인 업)")]
    [SerializeField] private float cameraEndHeight = 0.8f;
    [SerializeField] private float cameraSide = 0.25f;
    [Tooltip("올라가는 속도 곡선: 일정하게 올라가다 얼굴에서 부드럽게 멈춤")]
    [SerializeField] private AnimationCurve tiltCurve = new AnimationCurve(new Keyframe(0f, 0f, 1.3f, 1.3f), new Keyframe(1f, 1f, 0f, 0f));
    [Tooltip("컷씬 동안 카메라 전환을 블렌드 없이 바로 컷으로(끝나면 원래 블렌드로 복구)")]
    [SerializeField] private bool hardCutBetweenShots = true;
    [SerializeField, Range(0f, 1f)] private float lookFrom = 0.02f;
    [SerializeField, Range(0f, 1.2f)] private float lookTo = 0.9f;

    [Header("Close-up (얼굴 클로즈업, 경로 끝에서 라이벌을 따라감)")]
    [SerializeField] private string closeCameraName = "Cam2_Close";
    [Tooltip("라이벌 앞쪽 거리(키 배수)")]
    [SerializeField] private float closeAhead = 0.75f;
    [SerializeField] private float closeHeight = 0.82f;
    [SerializeField] private float closeSide = 0.22f;
    [SerializeField, Range(0f, 1.2f)] private float closeLook = 0.84f;
    [Tooltip("얼굴(Close Look 지점)이 화면 세로 어디에 오게 할지(0 = 아래, 0.5 = 가운데, 1 = 위). " +
             "대사창이 화면 아래 약 30%를 가리므로 0.62 정도면 입까지 보이고 턱은 살짝 걸친다")]
    [SerializeField, Range(0.3f, 0.9f)] private float closeFaceScreenY = 0.62f;

    [Header("Lights (컷씬 동안만)")]
    [Tooltip("보스가 멈추는 곳(경로 끝)을 위에서 비추는 스포트 라이트 → 바닥에 둥근 빛 웅덩이")]
    [SerializeField] private bool useLights = true;
    [SerializeField] private Color keyColor = new Color(1f, 0.92f, 0.85f, 1f);
    [Tooltip("모델 크기와 상관없이 같은 밝기가 되도록 거리²를 곱해 쓴다")]
    [SerializeField, Min(0f)] private float keyStrength = 1.6f;
    [SerializeField, Range(10f, 120f)] private float keyAngle = 42f;
    [Tooltip("스포트 라이트 높이(키 배수)")]
    [SerializeField] private float keyHeight = 2.4f;
    [Tooltip("스포트 라이트를 앞(관객·카메라 쪽)으로 당기는 거리(키 배수)")]
    [SerializeField] private float keyForward = 0.7f;
    [Space]
    [Tooltip("얼굴 앞 포인트 라이트(표정이 잘 보이게)")]
    [SerializeField] private Color faceColor = new Color(1f, 0.95f, 0.92f, 1f);
    [SerializeField, Min(0f)] private float faceStrength = 0.9f;
    [Tooltip("클로즈업 때 얼굴 라이트 배수")]
    [SerializeField, Min(1f)] private float closeUpBoost = 1.7f;
    [Tooltip("클로즈업이 시작되는 Timeline 시간(초)")]
    [SerializeField] private float closeUpTime = 6.5f;
    [SerializeField] private float faceForward = 0.6f;
    [SerializeField] private float faceHeight = 0.9f;
    [SerializeField, Min(0.05f)] private float lightFadeIn = 0.8f;

    [Header("Expression (얼굴)")]
    [Tooltip("얼굴 블렌드셰이프가 있는 메시 이름")]
    [SerializeField] private string faceMeshName = "Body";
    [SerializeField, Min(0.01f)] private float expressionBlend = 0.25f;
    [SerializeField] private List<Expression> expressions = new List<Expression>
    {
        new Expression { time = 0f, shapes = "Jito=100, MouthSmile=35" },     // 시큰둥하게 비웃으며 걸어 나옴
        new Expression { time = 5.2f, shapes = "Angry=55, MouthSmile=80" },   // 관객을 밀치고 나와 도발
        new Expression { time = 6.6f, shapes = "Joy=100, MouthJoy=100" },     // 클로즈업: 씩 웃음
    };

    private readonly List<CrowdMember> crowd = new List<CrowdMember>();
    private GameObject crowdRoot;
    private Transform tiltCamera;
    private Transform closeCamera;
    private Light keyLight, faceLight;
    private CinemachineBrain brain;
    // 샷 방향(컷씬 시작 때 한 번 정함). 보스가 경로 모퉁이에서 방향을 틀거나 도착해 돌아서도 카메라가 휘둘리지 않게.
    private Vector3 shotForward = Vector3.back;   // 클로즈업: 멈춘 뒤 바라보는 방향
    private Vector3 tiltForward = Vector3.back;
    private Vector3 walkSide = Vector3.right;     // 걷는 방향의 옆(관객은 이 축으로만 밀린다)   // 롱샷: 걸어오는 방향과 멈춘 뒤 방향의 중간(걷는 동안·멈춘 뒤 모두 얼굴이 보이게)
    private Vector3 tiltCamPos;
    private bool tiltCamPlaced;
    [Tooltip("롱샷 카메라가 보스 위치를 따라가는 부드러움(클수록 바로 따라감)")]
    [SerializeField, Min(0.1f)] private float cameraFollowSharpness = 3f;
    private CinemachineBlendDefinition savedBlend;
    private bool blendSaved;
    private float keyIntensity, faceIntensity, lightLevel;
    private SkinnedMeshRenderer face;
    private readonly Dictionary<int, float> faceCurrent = new Dictionary<int, float>();
    private readonly Dictionary<int, float> faceTarget = new Dictionary<int, float>();
    private float walkerHeight = 2f;
    private bool running;

    private class CrowdMember
    {
        public Transform t;
        public Animator animator;
        public Vector3 home;
        public Vector3 offset;
        public Quaternion homeRotation;
        public bool reacted;
    }

    private void Awake()
    {
        if (cutscene == null) cutscene = GetComponent<TimelineCutscene>();
        if (walker == null) walker = StageFace.FindByName("WalkingRival", transform);
    }

    private void OnEnable()
    {
        if (cutscene == null) return;
        cutscene.Started += HandleStarted;
        cutscene.Finished += HandleFinished;
    }

    private void OnDisable()
    {
        if (cutscene == null) return;
        cutscene.Started -= HandleStarted;
        cutscene.Finished -= HandleFinished;
    }

    private void HandleStarted()
    {
        running = true;
        if (walker != null) walkerHeight = Mathf.Max(0.3f, MeasureHeight(walker.gameObject));
        tiltCamera = StageFace.FindByName(tiltCameraName, transform);
        closeCamera = StageFace.FindByName(closeCameraName, transform);
        face = FindFace();
        shotForward = ShotForward(out Vector3 walkDir);
        walkSide = Vector3.Cross(Vector3.up, walkDir).normalized;
        tiltForward = walkDir; // 롱샷: 보스가 걸어오는 방향의 정면(걷는 동안 앞모습이 보이게)
        SpawnCrowd();
        if (useLights) BuildLights();
        tiltCamPlaced = false;
        if (hardCutBetweenShots) SetHardCut(true);
    }

    private void HandleFinished()
    {
        running = false;
        if (crowdRoot != null) Destroy(crowdRoot);
        crowd.Clear();
        if (keyLight != null) Destroy(keyLight.gameObject);
        if (faceLight != null) Destroy(faceLight.gameObject);
        keyLight = faceLight = null;
        // 게임 카메라로 돌아가는 순간도 컷으로 넘기고(휙 미끄러지는 블렌드 없음), 그 뒤에 원래 블렌드로 복구
        if (isActiveAndEnabled) StartCoroutine(RestoreBlendAfterCut());
        else SetHardCut(false);
    }

    private void LateUpdate()
    {
        if (!running || cutscene == null || walker == null) return;
        float time = (float)cutscene.CurrentTime;
        UpdateCrowd();
        UpdateTilt(time);
        UpdateClose();
        UpdateFace(time);
        UpdateLights(time);
    }

    // ================= Crowd =================

    private void SpawnCrowd()
    {
        if (audiencePrefab == null || crowdCount <= 0) return;
        List<Vector3> path = PathPoints();
        if (path.Count < 2) return;

        crowdRoot = new GameObject("CutsceneCrowd");
        crowdRoot.transform.SetParent(transform, false);
        crowdRoot.SetActive(false); // 스크립트가 깨기 전에 떼어 내려고 비활성으로 만든다

        var random = new System.Random(randomSeed);
        Vector3 lookTarget = path[path.Count - 1] + (path[path.Count - 1] - path[0]);
        List<(Vector3 from, Vector3 to)> sightLines = CameraSightLines(path);
        for (int i = 0; i < crowdCount; i++)
        {
            // 카메라 동선·시선을 가리지 않는 자리를 몇 번까지 다시 뽑는다
            Vector3 pos = default;
            bool placed = false;
            for (int attempt = 0; attempt < 16 && !placed; attempt++)
            {
                float along = Mathf.Lerp(crowdRange.x, crowdRange.y, (i + (float)random.NextDouble()) / crowdCount);
                Vector3 p = Sample(path, along, out Vector3 dir);
                Vector3 side = Vector3.Cross(Vector3.up, dir).normalized;
                // 가운데(라이벌이 지나갈 길)에도 몇 명 서 있게 해서 밀치고 나오게 한다
                float lateral = ((float)random.NextDouble() * 2f - 1f) * crowdWidth * 0.5f * walkerHeight;
                pos = p + side * lateral + dir * ((float)random.NextDouble() - 0.5f) * walkerHeight * 0.3f;
                placed = !BlocksCamera(pos, sightLines);
            }
            if (!placed) continue;

            GameObject member = Instantiate(audiencePrefab, crowdRoot.transform);
            member.transform.position = pos;
            Vector3 facing = lookTarget - pos;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.001f) member.transform.rotation = Quaternion.LookRotation(facing) * Quaternion.Euler(0f, (float)random.NextDouble() * 50f - 25f, 0f);
            foreach (MonoBehaviour mb in member.GetComponentsInChildren<MonoBehaviour>(true)) DestroyImmediate(mb);
            // 물리로 서로·카메라·보스를 밀지 않게
            foreach (Rigidbody rb in member.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(rb);
            foreach (Collider col in member.GetComponentsInChildren<Collider>(true)) DestroyImmediate(col);

            crowd.Add(new CrowdMember
            {
                t = member.transform,
                animator = member.GetComponentInChildren<Animator>(),
                home = pos,
                homeRotation = member.transform.rotation,
            });
        }

        crowdRoot.SetActive(true);

        // 키 맞추기
        foreach (CrowdMember m in crowd)
        {
            float h = MeasureHeight(m.t.gameObject);
            if (h > 0.01f) m.t.localScale *= walkerHeight * audienceHeightRatio / h;
            if (m.animator != null) m.animator.Play("Idle", 0, (float)random.NextDouble());
        }
    }

    /// <summary>롱샷 카메라가 지나갈 자리와, 그 카메라에서 보스까지의 시선(보스 바로 앞 길목은 제외).</summary>
    private List<(Vector3 from, Vector3 to)> CameraSightLines(List<Vector3> path)
    {
        var lines = new List<(Vector3, Vector3)>();
        Vector3 side = Vector3.Cross(Vector3.up, tiltForward);
        Vector3 offset = tiltForward * cameraAhead * walkerHeight + side * cameraSide * walkerHeight;
        float skip = 0.35f * walkerHeight; // 보스 바로 앞 길목(밀치고 나오는 관객 자리)은 남긴다
        Vector3 previousCam = Vector3.zero;
        for (int k = 0; k <= 24; k++)
        {
            Vector3 q = Sample(path, k / 24f, out _);
            Vector3 cam = q + offset;
            Vector3 toCam = cam - q;
            toCam.y = 0f;
            Vector3 start = q + (toCam.sqrMagnitude > 0.0001f ? toCam.normalized * Mathf.Min(skip, toCam.magnitude) : Vector3.zero);
            lines.Add((start, cam));
            if (k > 0) lines.Add((previousCam, cam)); // 카메라 이동 동선
            previousCam = cam;
        }
        return lines;
    }

    private bool BlocksCamera(Vector3 position, List<(Vector3 from, Vector3 to)> lines)
    {
        float clearance = cameraClearance * walkerHeight;
        var p = new Vector2(position.x, position.z);
        foreach (var (from, to) in lines)
        {
            var a = new Vector2(from.x, from.z);
            var b = new Vector2(to.x, to.z);
            Vector2 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            if (Vector2.Distance(p, a + ab * t) < clearance) return true;
        }
        return false;
    }

    private void UpdateCrowd()
    {
        float radius = pushRadius * walkerHeight;
        WalkerPose(out Vector3 w, out _);
        float dt = Time.deltaTime;
        foreach (CrowdMember m in crowd)
        {
            if (m.t == null) continue;
            Vector3 from = m.home + m.offset - w;
            from.y = 0f;
            float d = from.magnitude;
            if (d < radius)
            {
                // 라이벌 진행 방향의 양옆으로만 밀려난다(앞쪽 카메라 동선으로 밀려 들어오지 않게). 밀린 만큼은 그대로 남는다.
                float sideSign = Vector3.Dot(from, walkSide) >= 0f ? 1f : -1f;
                Vector3 dir = walkSide * sideSign;
                m.offset += dir * (radius - d) * pushStrength * Mathf.Clamp01(pushSpeed * dt);
                if (!m.reacted)
                {
                    m.reacted = true;
                    if (m.animator != null) m.animator.CrossFadeInFixedTime(UnityEngine.Random.value < 0.5f ? "Pointing Forward" : "Joyful Jump", 0.15f, 0);
                }
            }

            m.t.position = Vector3.Lerp(m.t.position, m.home + m.offset, 1f - Mathf.Exp(-pushSpeed * dt));

            // 밀린 사람은 라이벌 쪽을 돌아본다
            if (m.reacted)
            {
                Vector3 look = w - m.t.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.001f)
                    m.t.rotation = Quaternion.Slerp(m.t.rotation, Quaternion.LookRotation(look), 1f - Mathf.Exp(-3f * dt));
            }
        }
    }

    // ================= Tilt-up =================

    private void UpdateTilt(float time)
    {
        if (tiltCamera == null || !tiltCamera.gameObject.activeInHierarchy) return;

        float t = Mathf.Clamp01((time - tiltStart) / tiltDuration);
        float k = tiltCurve.Evaluate(t);

        WalkerPose(out Vector3 basePos, out _);
        Vector3 forward = tiltForward;
        Vector3 side = Vector3.Cross(Vector3.up, forward);

        // 카메라는 고정된 샷 방향에서 보스 위치만 부드럽게 따라간다(회전으로 휘둘리지 않음).
        float height = Mathf.Lerp(cameraHeight, cameraEndHeight, k); // 틸트와 함께 카메라도 올라간다
        Vector3 target = basePos + forward * cameraAhead * walkerHeight + side * cameraSide * walkerHeight + Vector3.up * height * walkerHeight;
        if (!tiltCamPlaced) { tiltCamPos = target; tiltCamPlaced = true; }
        else tiltCamPos = Vector3.Lerp(tiltCamPos, target, 1f - Mathf.Exp(-cameraFollowSharpness * Time.deltaTime));
        Vector3 look = basePos + Vector3.up * Mathf.Lerp(lookFrom, lookTo, k) * walkerHeight;
        tiltCamera.SetPositionAndRotation(tiltCamPos, Quaternion.LookRotation(look - tiltCamPos, Vector3.up));
    }

    private void UpdateClose()
    {
        if (closeCamera == null || !closeCamera.gameObject.activeInHierarchy) return;
        WalkerPose(out Vector3 basePos, out _);
        Vector3 forward = shotForward;
        Vector3 side = Vector3.Cross(Vector3.up, forward);
        Vector3 cam = basePos + forward * closeAhead * walkerHeight + side * closeSide * walkerHeight + Vector3.up * closeHeight * walkerHeight;
        Vector3 look = basePos + Vector3.up * closeLook * walkerHeight;

        // 얼굴을 화면 중앙이 아닌 closeFaceScreenY 높이에 두려면 카메라를 그만큼 아래로 숙인다.
        float fov = 32f;
        var vcam = closeCamera.GetComponent<CinemachineCamera>();
        if (vcam != null && vcam.Lens.FieldOfView > 1f) fov = vcam.Lens.FieldOfView;
        float pitch = Mathf.Atan((closeFaceScreenY - 0.5f) * 2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad)) * Mathf.Rad2Deg;
        Quaternion rotation = Quaternion.LookRotation(look - cam, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
        closeCamera.SetPositionAndRotation(cam, rotation);
    }

    /// <summary>샷 방향: 보스가 멈춘 뒤 바라보는 곳(LookTarget) 쪽, 없으면 경로 전체 방향.</summary>
    private Vector3 ShotForward(out Vector3 walkDirection)
    {
        List<Vector3> path = PathPoints();
        Vector3 dir = path.Count >= 2 ? path[path.Count - 1] - path[0] : Vector3.back;
        dir.y = 0f;
        walkDirection = dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.back;
        Transform lookTarget = StageFace.FindByName("LookTarget", transform);
        if (lookTarget != null && path.Count > 0) dir = lookTarget.position - path[path.Count - 1];
        dir.y = 0f;
        return dir.sqrMagnitude > 0.001f ? dir.normalized : Vector3.back;
    }

    /// <summary>보스의 실제 위치·정면. 컷씬 경로가 계산한 값을 우선(Timeline 애니메이션이 위치를 덮어쓰는 순간에도 정확).</summary>
    private void WalkerPose(out Vector3 position, out Vector3 forward)
    {
        Quaternion rotation = walker.rotation;
        position = walker.position;
        if (cutscene != null && cutscene.TryGetMovedPose(walker, out Vector3 p, out Quaternion r))
        {
            position = p;
            rotation = r;
        }
        forward = rotation * Vector3.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.back;
        forward.Normalize();
    }

    private System.Collections.IEnumerator RestoreBlendAfterCut()
    {
        yield return null;
        yield return null;
        SetHardCut(false);
    }

    private void SetHardCut(bool on)
    {
        if (on)
        {
            if (brain == null && Camera.main != null) brain = Camera.main.GetComponent<CinemachineBrain>();
            if (brain == null || blendSaved) return;
            savedBlend = brain.DefaultBlend;
            blendSaved = true;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.Cut, 0f);
        }
        else if (brain != null && blendSaved)
        {
            brain.DefaultBlend = savedBlend;
            blendSaved = false;
        }
    }

    // ================= Lights =================

    private void BuildLights()
    {
        List<Vector3> path = PathPoints();
        if (path.Count == 0) return;
        Vector3 end = path[path.Count - 1];

        // 멈춘 뒤 바라보는 방향(LookTarget, 없으면 마지막 진행 방향)
        Vector3 facing = path.Count >= 2 ? path[path.Count - 1] - path[path.Count - 2] : Vector3.back;
        Transform lookTarget = StageFace.FindByName("LookTarget", transform);
        if (lookTarget != null) facing = lookTarget.position - end;
        facing.y = 0f;
        facing = facing.sqrMagnitude > 0.001f ? facing.normalized : Vector3.back;

        float h = walkerHeight;
        var parent = new GameObject("CutsceneLights").transform;
        parent.SetParent(transform, false);

        // 키 라이트: 끝점 위·앞에서 가슴 쪽을 비춰 바닥에 빛 웅덩이(멈추는 곳이 빛의 중심)
        Vector3 keyPos = end + Vector3.up * keyHeight * h + facing * keyForward * h;
        Vector3 keyAim = end + Vector3.up * 0.45f * h;
        keyLight = NewLight("BossKeySpot", parent, LightType.Spot, keyColor, keyPos);
        keyLight.transform.rotation = Quaternion.LookRotation(keyAim - keyPos);
        keyLight.spotAngle = keyAngle;
        keyLight.innerSpotAngle = keyAngle * 0.55f;
        float keyDistance = Vector3.Distance(keyPos, keyAim);
        keyLight.range = keyDistance * 2.2f;
        keyIntensity = keyStrength * keyDistance * keyDistance;

        // 얼굴 라이트: 끝점에서 얼굴 앞
        Vector3 facePos = end + Vector3.up * faceHeight * h + facing * faceForward * h;
        faceLight = NewLight("BossFaceLight", parent, LightType.Point, faceColor, facePos);
        faceLight.range = h * 1.3f;
        faceIntensity = faceStrength * faceLight.range * faceLight.range * 0.25f;

        lightLevel = 0f;
        keyLight.intensity = faceLight.intensity = 0f;
    }

    private static Light NewLight(string name, Transform parent, LightType type, Color color, Vector3 position)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        var light = go.AddComponent<Light>();
        light.type = type;
        light.color = color;
        light.shadows = LightShadows.None;
        light.renderMode = LightRenderMode.ForcePixel;
        return light;
    }

    private void UpdateLights(float time)
    {
        if (keyLight == null) return;
        lightLevel = Mathf.MoveTowards(lightLevel, 1f, Time.deltaTime / lightFadeIn);
        float boost = time >= closeUpTime ? closeUpBoost : 1f;
        keyLight.intensity = keyIntensity * lightLevel;
        faceLight.intensity = Mathf.Lerp(faceLight.intensity, faceIntensity * boost * lightLevel, 1f - Mathf.Exp(-4f * Time.deltaTime));
    }

    // ================= Face =================

    private SkinnedMeshRenderer FindFace()
    {
        if (walker == null) return null;
        foreach (SkinnedMeshRenderer r in walker.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.name == faceMeshName && r.sharedMesh != null && r.sharedMesh.blendShapeCount > 0) return r;
        foreach (SkinnedMeshRenderer r in walker.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (r.sharedMesh != null && r.sharedMesh.GetBlendShapeIndex("Smile") >= 0) return r;
        return null;
    }

    private void UpdateFace(float time)
    {
        if (face == null || expressions.Count == 0) return;

        Expression current = null;
        foreach (Expression e in expressions)
            if (e != null && time >= e.time && (current == null || e.time >= current.time)) current = e;
        if (current == null) return;

        // 목표 표정 계산(목록에 없는 셰이프는 0으로)
        foreach (int key in new List<int>(faceTarget.Keys)) faceTarget[key] = 0f;
        foreach (string part in current.shapes.Split(','))
        {
            string[] kv = part.Split('=');
            if (kv.Length != 2) continue;
            int index = face.sharedMesh.GetBlendShapeIndex(kv[0].Trim());
            if (index < 0 || !float.TryParse(kv[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float value)) continue;
            faceTarget[index] = value;
        }

        float k = 1f - Mathf.Exp(-Time.deltaTime / expressionBlend * 3f);
        foreach (KeyValuePair<int, float> pair in faceTarget)
        {
            faceCurrent.TryGetValue(pair.Key, out float now);
            now = Mathf.Lerp(now, pair.Value, k);
            faceCurrent[pair.Key] = now;
            face.SetBlendShapeWeight(pair.Key, now);
        }
    }

    // ================= Helpers =================

    private List<Vector3> PathPoints()
    {
        var list = new List<Vector3>();
        Transform pathRoot = StageFace.FindByName("RivalPath", transform);
        if (pathRoot != null)
            foreach (Transform child in pathRoot) list.Add(child.position);
        if (list.Count < 2 && walker != null)
        {
            list.Clear();
            list.Add(walker.position - walker.forward * walkerHeight * 3f);
            list.Add(walker.position);
        }
        return list;
    }

    private static Vector3 Sample(List<Vector3> points, float t, out Vector3 direction)
    {
        float total = 0f;
        for (int i = 1; i < points.Count; i++) total += Vector3.Distance(points[i - 1], points[i]);
        float target = total * Mathf.Clamp01(t);
        direction = Vector3.forward;
        for (int i = 1; i < points.Count; i++)
        {
            float len = Vector3.Distance(points[i - 1], points[i]);
            direction = (points[i] - points[i - 1]);
            direction.y = 0f;
            direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            if (target <= len || i == points.Count - 1)
                return Vector3.Lerp(points[i - 1], points[i], len > 0f ? Mathf.Clamp01(target / len) : 1f);
            target -= len;
        }
        return points[points.Count - 1];
    }

    private static float MeasureHeight(GameObject go)
    {
        bool any = false;
        Bounds b = default;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return any ? b.size.y : 0f;
    }

#if UNITY_EDITOR
    public void EditorSetup(TimelineCutscene playable, Transform walking, GameObject audience)
    {
        cutscene = playable;
        walker = walking;
        audiencePrefab = audience;
    }
#endif
}
