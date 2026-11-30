using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 비동기 로딩 화면. SceneFlow.Load가 이걸 거쳐 씬을 바꾼다.
/// - 시안 바탕(보스전 플레이어 색) 위에 캐릭터가 검은 실루엣으로 춤춘다(크레딧과 같은 춤 상태)
/// - 로딩이 끝나면 우측 하단에 NEXT ▶ (비정형 검은 판 + 흰 테두리 + 흰 글씨)가 깜빡이고, 아무 키나 누르면 넘어간다
/// 캐릭터는 DemoUISettings.loadingCharacterPrefab(Player 프리펩)을 게임 스크립트를 뗀 채로 복제해 쓴다.
/// 캐릭터·씬과 상관없이 동작하도록 전부 실행 시 만들고, 끝나면 스스로 지운다.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    private const int SortingOrder = 3000;
    private static readonly Vector3 RigPosition = new Vector3(0f, -5000f, 0f);

    public static bool IsLoading { get; private set; }

    private string sceneName;
    private CanvasGroup group;
    private RectTransform nextPrompt;
    private RawImage silhouette;
    private Camera rigCamera;
    private RenderTexture texture;
    private GameObject rig;

    /// <summary>로딩 화면을 띄우고 sceneName을 비동기로 불러온다.</summary>
    public static void Load(string sceneName)
    {
        if (IsLoading) return;
        var go = new GameObject("LoadingScreen");
        DontDestroyOnLoad(go);
        var screen = go.AddComponent<LoadingScreen>();
        screen.sceneName = sceneName;
        IsLoading = true;
        screen.StartCoroutine(screen.Run());
    }

    private IEnumerator Run()
    {
        DemoUISettings settings = DemoUI.Settings;
        BuildUi(settings);
        BuildCharacter(settings);

        // 화면을 덮은 뒤 로드 시작
        yield return group.DOFade(1f, 0.25f).SetUpdate(true).WaitForCompletion();

        AsyncOperation op = SceneManager.LoadSceneAsync(sceneName);
        if (op == null)
        {
            Finish();
            yield break;
        }
        op.allowSceneActivation = false;

        float shownAt = Time.unscaledTime;
        float minShow = settings != null ? settings.loadingMinSeconds : 1.2f;
        while (op.progress < 0.9f || Time.unscaledTime - shownAt < minShow) yield return null;

        // 로딩 완료 → NEXT ▶
        ShowNext();
        yield return null;
        while (!AnyInput()) yield return null;

        nextPrompt.DOKill();
        nextPrompt.DOScale(1.25f, 0.12f).SetEase(Ease.OutQuad).SetUpdate(true);
        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        yield return group.DOFade(0f, 0.3f).SetUpdate(true).WaitForCompletion();
        Finish();
    }

    private void Finish()
    {
        IsLoading = false;
        if (rigCamera != null) rigCamera.targetTexture = null;
        if (texture != null) texture.Release();
        if (rig != null) Destroy(rig);
        Destroy(gameObject);
    }

    private static bool AnyInput()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame) return true;
        Mouse mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    // ================= UI =================

    private void BuildUi(DemoUISettings settings)
    {
        Canvas canvas = DemoUI.CreateOverlayCanvas("LoadingCanvas", SortingOrder, transform);
        group = canvas.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;

        Color background = settings != null ? settings.loadingBackground : new Color(0.25f, 0.85f, 1f);
        var bg = DemoUI.CreatePanel("Background", canvas.transform, background);
        DemoUI.Stretch((RectTransform)bg.transform);

        // 살짝 어두운 사선 띠(배경 리듬감)
        var band = DemoUI.CreatePanel("Band", canvas.transform, new Color(0f, 0f, 0f, 0.08f));
        var bandRect = band.rectTransform;
        bandRect.anchorMin = bandRect.anchorMax = new Vector2(0.5f, 0.5f);
        bandRect.sizeDelta = new Vector2(3200f, 360f);
        bandRect.localRotation = Quaternion.Euler(0f, 0f, 14f);

        // 춤추는 실루엣(렌더 텍스처를 검정으로)
        var silhouetteGo = new GameObject("Silhouette", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        var rect = (RectTransform)silhouetteGo.transform;
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(760f, 950f);
        rect.anchoredPosition = new Vector2(-260f, -40f);
        silhouette = silhouetteGo.GetComponent<RawImage>();
        silhouette.color = Color.black;
        silhouette.raycastTarget = false;
        silhouette.enabled = false;

        // 로딩 중 표시(작게)
        var loading = DemoUI.CreateText("Loading", canvas.transform, "LOADING", 30f, TextAlignmentOptions.Right, true);
        var lr = loading.rectTransform;
        lr.anchorMin = lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(1f, 0f);
        lr.sizeDelta = new Vector2(400f, 50f);
        lr.anchoredPosition = new Vector2(-60f, 140f);
        loading.color = new Color(0f, 0f, 0f, 0.55f);
        loading.characterSpacing = 18f;
        loading.DOFade(0.15f, 0.6f).SetLoops(-1, LoopType.Yoyo).SetUpdate(true).SetLink(loading.gameObject);

        nextPrompt = BuildNextPrompt(canvas.transform);
        nextPrompt.gameObject.SetActive(false);
    }

    /// <summary>NEXT ▶ : 비정형 검은 판 + 흰 테두리 + 흰 글씨.</summary>
    private static RectTransform BuildNextPrompt(Transform parent)
    {
        var root = DemoUI.CreateRect("Next", parent);
        root.anchorMin = root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(1f, 0f);
        root.sizeDelta = new Vector2(230f, 64f);
        root.anchoredPosition = new Vector2(-56f, 52f);
        root.localRotation = Quaternion.Euler(0f, 0f, 4f);

        SkewQuadGraphic stroke = Quad("Stroke", root, new Vector2(240f, 74f));
        stroke.color = Color.white;
        stroke.SetCorners(new Vector2(-4f, -6f), new Vector2(18f, 3f), new Vector2(8f, 6f), new Vector2(-14f, -3f));

        SkewQuadGraphic plate = Quad("Plate", root, new Vector2(228f, 62f));
        plate.color = Color.black;
        plate.SetCorners(new Vector2(-2f, -4f), new Vector2(16f, 2f), new Vector2(6f, 4f), new Vector2(-12f, -2f));

        var text = DemoUI.CreateText("Label", root, "NEXT ▶", 30f, TextAlignmentOptions.Center, true);
        DemoUI.Stretch(text.rectTransform);
        text.color = Color.white;
        text.fontStyle = FontStyles.Bold | FontStyles.Italic;
        text.characterSpacing = 6f;
        return root;
    }

    private static SkewQuadGraphic Quad(string name, RectTransform parent, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SkewQuadGraphic));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        var g = go.GetComponent<SkewQuadGraphic>();
        g.raycastTarget = false;
        return g;
    }

    private void ShowNext()
    {
        nextPrompt.gameObject.SetActive(true);
        nextPrompt.localScale = Vector3.one * 0.6f;
        var cg = nextPrompt.gameObject.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        DOTween.Sequence().SetUpdate(true).SetLink(nextPrompt.gameObject)
            .Append(cg.DOFade(1f, 0.15f))
            .Join(nextPrompt.DOScale(1f, 0.2f).SetEase(Ease.OutBack, 2.5f))
            .OnComplete(() =>
            {
                // 부드러운 페이드 없이 딱딱 켜졌다 꺼지는 깜빡임
                DOTween.Sequence().SetUpdate(true).SetLink(nextPrompt.gameObject).SetLoops(-1)
                    .AppendInterval(0.5f)
                    .AppendCallback(() => cg.alpha = 0f)
                    .AppendInterval(0.3f)
                    .AppendCallback(() => cg.alpha = 1f);
            });
    }

    // ================= Character =================

    private void BuildCharacter(DemoUISettings settings)
    {
        GameObject prefab = settings != null ? settings.loadingCharacterPrefab : null;
        if (prefab == null) return;

        // 비활성 부모 아래에 복제해 게임 스크립트(PlayerManager 등)가 깨어나기 전에 떼어 낸다.
        rig = new GameObject("LoadingRig");
        rig.SetActive(false);
        DontDestroyOnLoad(rig);
        rig.transform.position = RigPosition;

        GameObject character = Instantiate(prefab, rig.transform);
        character.transform.localPosition = Vector3.zero;
        character.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        Strip(character);

        Animator animator = character.GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.UnscaledTime;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        rig.SetActive(true);
        if (animator != null)
        {
            string state = settings.loadingDanceState;
            int hash = Animator.StringToHash(state);
            if (!animator.HasState(0, hash)) hash = Animator.StringToHash(settings.loadingDanceFallback);
            if (animator.HasState(0, hash)) animator.Play(hash, 0, 0f);
        }

        // 전신이 들어오는 카메라
        Bounds bounds = MeasureBounds(character);
        float height = Mathf.Max(0.5f, bounds.size.y);
        var camGo = new GameObject("LoadingCamera");
        camGo.transform.SetParent(rig.transform, false);
        rigCamera = camGo.AddComponent<Camera>();
        rigCamera.clearFlags = CameraClearFlags.SolidColor;
        rigCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
        rigCamera.fieldOfView = 30f;
        rigCamera.nearClipPlane = 0.05f;
        rigCamera.depth = -20f;
        rigCamera.allowHDR = false;
        float distance = height * 1.5f * 0.5f / Mathf.Tan(15f * Mathf.Deg2Rad);
        Vector3 look = bounds.center;
        rigCamera.transform.position = look + new Vector3(0f, 0f, -distance);
        rigCamera.transform.LookAt(look);
        rigCamera.farClipPlane = distance + height * 3f;

        texture = new RenderTexture(608, 760, 24, RenderTextureFormat.ARGB32) { name = "LoadingSilhouetteRT", antiAliasing = 2 };
        rigCamera.targetTexture = texture;
        silhouette.texture = texture;
        silhouette.enabled = true;
    }

    private static void Strip(GameObject clone)
    {
        // 'Player' 태그가 남아 있으면 새 씬의 FeverCamera 등이 FindWithTag("Player")로 이 복제본을 잡아 버린다.
        foreach (Transform t in clone.GetComponentsInChildren<Transform>(true))
            t.gameObject.tag = "Untagged";
        for (int pass = 0; pass < 3; pass++)
        {
            foreach (MonoBehaviour mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb != null) DestroyImmediate(mb);
            foreach (Collider c in clone.GetComponentsInChildren<Collider>(true)) DestroyImmediate(c);
            foreach (Rigidbody r in clone.GetComponentsInChildren<Rigidbody>(true)) DestroyImmediate(r);
            foreach (AudioSource a in clone.GetComponentsInChildren<AudioSource>(true)) DestroyImmediate(a);
            foreach (Camera c in clone.GetComponentsInChildren<Camera>(true)) DestroyImmediate(c);
        }
    }

    private static Bounds MeasureBounds(GameObject root)
    {
        bool any = false;
        Bounds b = new Bounds(root.transform.position + Vector3.up, Vector3.one);
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer) continue;
            if (!any) { b = r.bounds; any = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }
}
