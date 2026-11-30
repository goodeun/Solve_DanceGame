using System;
using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 진행용 대사창(기본 대사 매니저).
/// 글씨가 하나씩 등장하고, 전부 등장하면 대사창 하단에 삼각형 아이콘이 깜빡인다.
/// ESC를 제외한 모든 키(또는 마우스 클릭)로 대사를 넘긴다. ESC는 Pause로 전달된다.
/// UI 참조를 지정하지 않으면 실행 시 기본 대사창을 만든다.
/// </summary>
public class StoryDialogueView : MonoBehaviour
{
    private static StoryDialogueView instance;

    [Header("UI (비워두면 자동 생성)")]
    [SerializeField] private RectTransform box;
    [SerializeField] private Image boxImage;
    [SerializeField] private Image standingImage;
    [SerializeField] private TextMeshProUGUI nameText;
    [SerializeField] private TextMeshProUGUI bodyText;
    [SerializeField] private Graphic nextIcon;
    [SerializeField] private Image gloomOverlay;
    [SerializeField] private int sortingOrder = 650;

    [Header("Typing")]
    [SerializeField, Min(0.005f)] private float charInterval = 0.035f;
    [SerializeField, Min(10f)] private float baseFontSize = 30f;
    [SerializeField, Min(1f)] private float emphasisScale = 1.35f;

    [Header("Style Colors")]
    [SerializeField] private Color normalBoxColor = new Color(0.08f, 0.03f, 0.12f, 0.92f);
    [SerializeField] private Color angryBoxColor = new Color(0.45f, 0.02f, 0.08f, 0.95f);
    [SerializeField] private Color gloomyBoxColor = new Color(0.05f, 0.06f, 0.14f, 0.95f);
    [SerializeField] private Color gloomyTextColor = new Color(0.65f, 0.72f, 0.9f);

    [Header("Style SFX (FMOD 이벤트 경로, 비워두면 무음)")]
    [SerializeField] private string angrySfxEvent;
    [SerializeField] private string gloomySfxEvent;

    private Coroutine playRoutine;
    private SpineBubbleSkin boxSkin;
    private PauseManager pauseManager;
    private Action pendingComplete;

    public bool IsPlaying => playRoutine != null;
    /// <summary>팝업 등이 열려 있을 때 대사 넘김을 막는다.</summary>
    public static int InputBlockCount;

    public static StoryDialogueView GetOrCreate()
    {
        if (instance != null) return instance;

        instance = FindFirstObjectByType<StoryDialogueView>();
        if (instance != null) return instance;

        var go = new GameObject("StoryDialogueView");
        instance = go.AddComponent<StoryDialogueView>();
        return instance;
    }

    private void Awake()
    {
        if (instance == null) instance = this;
        pauseManager = FindFirstObjectByType<PauseManager>();
        Build();
        SetVisible(false);
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Build()
    {
        if (box != null && bodyText != null) return;

        DemoUISettings s = DemoUI.Settings;
        Canvas canvas = DemoUI.CreateOverlayCanvas("DialogueCanvas", sortingOrder, transform);

        gloomOverlay = DemoUI.CreatePanel("GloomOverlay", canvas.transform, new Color(0.02f, 0.03f, 0.1f, 0f));
        DemoUI.Stretch((RectTransform)gloomOverlay.transform);
        gloomOverlay.raycastTarget = false;

        standingImage = DemoUI.CreatePanel("Standing", canvas.transform, Color.white);
        var standingRect = (RectTransform)standingImage.transform;
        standingRect.anchorMin = standingRect.anchorMax = new Vector2(0f, 0f);
        standingRect.pivot = new Vector2(0.5f, 0f);
        standingRect.sizeDelta = new Vector2(420f, 620f);
        standingRect.anchoredPosition = new Vector2(300f, 40f);
        standingImage.preserveAspect = true;
        standingImage.raycastTarget = false;

        // 말풍선 리소스가 있으면 네모 대사창 대신 말풍선(스피커·이름표·페이즈 색 뒤판)
        if (s.dialogueBubbleBody != null)
        {
            BuildBubble(canvas.transform, s);
        }
        else
        {
            boxImage = DemoUI.CreatePanel("Box", canvas.transform, normalBoxColor, s.dialogueBoxSprite);
            box = (RectTransform)boxImage.transform;
            box.anchorMin = new Vector2(0f, 0f);
            box.anchorMax = new Vector2(1f, 0f);
            box.pivot = new Vector2(0.5f, 0f);
            box.offsetMin = new Vector2(520f, 40f);
            box.offsetMax = new Vector2(-120f, 330f);
            var outline = boxImage.gameObject.AddComponent<Outline>();
            outline.effectColor = s.magenta;
            outline.effectDistance = new Vector2(4f, -4f);

            // Spine 대사창(있으면 이미지 대신 꿈틀거리는 말풍선). 글자보다 뒤에 깔린다.
            if (s.dialogueBoxSpinePrefab != null)
            {
                GameObject spine = Instantiate(s.dialogueBoxSpinePrefab, box, false);
                spine.name = "SpineBox";
                spine.transform.SetAsFirstSibling();
                boxSkin = spine.GetComponent<SpineBubbleSkin>();
                if (boxSkin == null) boxSkin = spine.GetComponentInChildren<SpineBubbleSkin>(true);
                if (boxSkin != null && boxSkin.IsReady)
                {
                    boxImage.enabled = false;
                    outline.enabled = false;
                }
            }

            nameText = DemoUI.CreateText("Name", box, "", 40f, TextAlignmentOptions.Left, true);
            var nameRect = (RectTransform)nameText.transform;
            nameRect.anchorMin = new Vector2(0f, 1f);
            nameRect.anchorMax = new Vector2(1f, 1f);
            nameRect.pivot = new Vector2(0f, 0f);
            nameRect.offsetMin = new Vector2(30f, 6f);
            nameRect.offsetMax = new Vector2(-30f, 66f);
            nameText.color = s.cyan;

            bodyText = DemoUI.CreateText("Body", box, "", baseFontSize, TextAlignmentOptions.TopLeft);
            DemoUI.Stretch((RectTransform)bodyText.transform, 50f, 50f, 40f, 60f);
        }

        if (s.dialogueNextIcon != null)
        {
            var icon = DemoUI.CreatePanel("Next", box, Color.white, s.dialogueNextIcon);
            icon.type = Image.Type.Simple;
            nextIcon = icon;
        }
        else
        {
            var icon = DemoUI.CreateText("Next", box, "▼", 40f);
            icon.color = s.green;
            nextIcon = icon;
        }
        if (bubbleMode)
        {
            nextIcon.transform.SetParent(boxImage.transform, false);
            if (nextIcon is TextMeshProUGUI nextText) nextText.color = bubbleTextColor;
            DemoUI.Place((RectTransform)nextIcon.transform, new Vector2(1f, 0f), new Vector2(60f, 50f), new Vector2(-150f * bubbleScale, 64f * bubbleScale));
        }
        else
            DemoUI.Place((RectTransform)nextIcon.transform, new Vector2(0.5f, 0f), new Vector2(60f, 50f), new Vector2(0f, 30f));
    }

    // ---------------- 대사 중 게임 HUD 숨김 ----------------

    [Header("Hide During Dialogue")]
    [Tooltip("대사가 떠 있는 동안 리듬 휠·말풍선(태클/객석 말풍선)을 숨긴다")]
    [SerializeField] private bool hideGameplayHud = true;
    [SerializeField, Min(0.01f)] private float hudFadeDuration = 0.2f;

    private bool hudHidden;
    private readonly List<CanvasGroup> hiddenGroups = new List<CanvasGroup>();
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();

    private void SetGameplayHudHidden(bool hide)
    {
        if (!hideGameplayHud || hudHidden == hide) return;
        hudHidden = hide;

        if (hide)
        {
            hiddenGroups.Clear();
            foreach (RhythmWheelUI wheel in FindObjectsByType<RhythmWheelUI>(FindObjectsSortMode.None)) HideGroup(wheel.gameObject);
            foreach (NGBubbleManager bubbles in FindObjectsByType<NGBubbleManager>(FindObjectsSortMode.None)) HideGroup(bubbles.gameObject);
            HideWorldBubbles();
        }
        else
        {
            foreach (CanvasGroup group in hiddenGroups)
            {
                if (group == null) continue;
                group.DOKill();
                group.DOFade(1f, hudFadeDuration).SetUpdate(true);
            }
            hiddenGroups.Clear();
            foreach (Renderer r in hiddenRenderers) if (r != null) r.enabled = true;
            hiddenRenderers.Clear();
        }
    }

    private void HideGroup(GameObject go)
    {
        var group = go.GetComponent<CanvasGroup>();
        if (group == null) group = go.AddComponent<CanvasGroup>();
        group.DOKill();
        group.DOFade(0f, hudFadeDuration).SetUpdate(true);
        hiddenGroups.Add(group);
    }

    /// <summary>객석 위 월드 말풍선(Bubble)은 렌더러를 끈다(대사 중 새로 뜬 것도 LateUpdate에서 계속 끔).</summary>
    private void HideWorldBubbles()
    {
        foreach (Bubble bubble in FindObjectsByType<Bubble>(FindObjectsSortMode.None))
            foreach (Renderer r in bubble.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer) continue;
                r.enabled = false;
                hiddenRenderers.Add(r);
            }
    }

    private void LateUpdate()
    {
        if (hudHidden) HideWorldBubbles();
    }

    private void OnDisable()
    {
        SetGameplayHudHidden(false);
    }

    // ---------------- 말풍선(리소스) ----------------

    [Header("Speech Bubble")]
    [Tooltip("말풍선 크기 배수(원본 픽셀 기준)")]
    [SerializeField, Range(0.4f, 1.5f)] private float bubbleScale = 0.92f;
    [Tooltip("말풍선 위치(화면 아래 가운데 기준)")]
    [SerializeField] private Vector2 bubblePosition = new Vector2(200f, 34f);
    [Tooltip("말풍선 글자 영역 여백(원본 픽셀): 왼쪽, 오른쪽, 위, 아래")]
    [SerializeField] private Vector4 bubbleTextMargin = new Vector4(220f, 150f, 92f, 56f);
    [SerializeField] private Color bubbleTextColor = Color.black;
    [SerializeField] private Color bubbleNameColor = Color.black;
    [SerializeField] private Color bubbleNormalTint = Color.white;
    [SerializeField] private Color bubbleAngryTint = new Color(1f, 0.72f, 0.72f, 1f);
    [SerializeField] private Color bubbleGloomyTint = new Color(0.76f, 0.8f, 0.95f, 1f);
    [SerializeField] private Color bubbleGloomyTextColor = new Color(0.12f, 0.16f, 0.35f, 1f);
    [SerializeField] private Color fallbackPhaseColor = new Color(0.6f, 0.5f, 1f, 1f);

    private bool bubbleMode;
    private Image bubbleBack;

    /// <summary>
    /// 말풍선 배치(원본 픽셀, 몸통 왼쪽 위 기준·아래가 +y). 겹침 순서(위→아래): frontSpeaker, nameTag, body, rearSpeaker, back.
    /// </summary>
    private void BuildBubble(Transform canvas, DemoUISettings s)
    {
        bubbleMode = true;
        float k = bubbleScale;
        Vector2 bodySize = s.dialogueBubbleBody.rect.size;

        box = DemoUI.CreateRect("Bubble", canvas);
        box.anchorMin = box.anchorMax = new Vector2(0.5f, 0f);
        box.pivot = new Vector2(0.5f, 0f);
        box.sizeDelta = bodySize * k;
        box.anchoredPosition = bubblePosition;

        // 맨 뒤: 페이즈 색 뒤판(아래로 쿵쿵)
        if (s.dialogueBubbleBack != null)
        {
            Vector2 size = s.dialogueBubbleBack.rect.size;
            bubbleBack = BubblePart("Back", s.dialogueBubbleBack, new Vector2(bodySize.x - size.x - 4f, bodySize.y - size.y + 12f), size, new Vector2(0.5f, 1f));
            var bounce = bubbleBack.gameObject.AddComponent<BeatBounce>();
            bounce.Configure(0.05f, new Vector2(0.15f, 1f), new Vector2(0f, -4f), 1.6f, 0.55f);
            bounce.Rebase();
        }

        // 뒤 스피커(확성기) - 몸통 뒤
        if (s.dialogueBubbleRearSpeaker != null)
            AddSpeaker(BubblePart("RearSpeaker", s.dialogueBubbleRearSpeaker, new Vector2(339f, -125f), s.dialogueBubbleRearSpeaker.rect.size, new Vector2(0.5f, 0.5f)), 0.1f);

        // 몸통
        boxImage = BubblePart("Body", s.dialogueBubbleBody, Vector2.zero, bodySize, new Vector2(0.5f, 0.5f));
        boxImage.color = bubbleNormalTint;

        // 꼬리(왼쪽)·기울어진 윗변을 피하고 위아래·양옆에 여백을 둔 글자 영역.
        // 세로 가운데 정렬이라 한두 줄일 때도 위에 붙지 않고 가운데쯤(조금 아래)에 놓인다.
        bodyText = DemoUI.CreateText("Body", boxImage.transform, "", baseFontSize, TextAlignmentOptions.Left);
        DemoUI.Stretch((RectTransform)bodyText.transform, bubbleTextMargin.x * k, bubbleTextMargin.y * k, bubbleTextMargin.z * k, bubbleTextMargin.w * k);
        bodyText.color = bubbleTextColor;

        // 이름표 + 이름
        Transform nameParent = box;
        if (s.dialogueBubbleNameTag != null)
            nameParent = BubblePart("NameTag", s.dialogueBubbleNameTag, new Vector2(100f, -54f), s.dialogueBubbleNameTag.rect.size, new Vector2(0.5f, 0.5f)).transform;
        nameText = DemoUI.CreateText("Name", nameParent, "", 40f, TextAlignmentOptions.Center, true);
        DemoUI.Stretch((RectTransform)nameText.transform, 24f * k, 44f * k, 14f * k, 30f * k);
        nameText.color = bubbleNameColor;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 18f;
        nameText.fontSizeMax = 40f;

        // 맨 앞: 둥근 스피커
        if (s.dialogueBubbleFrontSpeaker != null)
            AddSpeaker(BubblePart("FrontSpeaker", s.dialogueBubbleFrontSpeaker, new Vector2(341f, -50f), s.dialogueBubbleFrontSpeaker.rect.size, new Vector2(0.5f, 0.5f)), 0.14f);
    }

    /// <summary>원본 픽셀 좌표(몸통 왼쪽 위 기준, 아래가 +y)로 말풍선 조각을 놓는다.</summary>
    private Image BubblePart(string name, Sprite sprite, Vector2 topLeft, Vector2 size, Vector2 pivot)
    {
        float k = bubbleScale;
        var image = DemoUI.CreatePanel(name, box, Color.white, sprite);
        image.type = Image.Type.Simple;
        image.raycastTarget = false;
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = pivot;
        rect.sizeDelta = size * k;
        rect.anchoredPosition = new Vector2((topLeft.x + size.x * pivot.x) * k, -(topLeft.y + size.y * (1f - pivot.y)) * k);
        return image;
    }

    private static void AddSpeaker(Image speaker, float amount)
    {
        var bounce = speaker.gameObject.AddComponent<BeatBounce>();
        bounce.Configure(amount, Vector2.one, Vector2.zero, 1.6f, 0.55f);
        bounce.Rebase();
    }

    private void Update()
    {
        if (!bubbleMode || bubbleBack == null || !bubbleBack.isActiveAndEnabled) return;
        Color phase = PhaseController.Instance != null ? PhaseController.Instance.CurrentBaseColor : fallbackPhaseColor;
        phase.a = 1f;
        bubbleBack.color = phase;
    }

    private void SetVisible(bool visible)
    {
        SetGameplayHudHidden(visible);
        if (box != null) box.gameObject.SetActive(visible);
        if (standingImage != null) standingImage.gameObject.SetActive(visible && standingImage.sprite != null);
        if (!visible && gloomOverlay != null) gloomOverlay.color = new Color(gloomOverlay.color.r, gloomOverlay.color.g, gloomOverlay.color.b, 0f);
        if (!visible && nextIcon != null) nextIcon.gameObject.SetActive(false);
    }

    public void Play(IList<StoryDialogueLine> lines, Action onComplete)
    {
        Stop(false);

        if (lines == null || lines.Count == 0)
        {
            onComplete?.Invoke();
            return;
        }

        pendingComplete = onComplete;
        playRoutine = StartCoroutine(PlayRoutine(lines));
    }

    /// <summary>재생 중인 대사를 중단한다. invokeComplete가 true면 완료 콜백을 호출한다.</summary>
    public void Stop(bool invokeComplete)
    {
        if (playRoutine != null) StopCoroutine(playRoutine);
        playRoutine = null;
        SetVisible(false);

        Action complete = pendingComplete;
        pendingComplete = null;
        if (invokeComplete) complete?.Invoke();
    }

    // ---------------- Pause 숨김 ----------------

    [Header("Pause")]
    [Tooltip("Pause 시 대사창이 아래로 내려가는 거리")]
    [SerializeField] private float pauseHideDistance = 520f;
    [SerializeField, Min(0.05f)] private float pauseHideDuration = 0.3f;

    private bool pauseHidden;
    private bool hasPauseOrigin;
    private Vector2 boxPauseOrigin;
    private Vector2 standingPauseOrigin;

    /// <summary>Pause 중 대사창을 아래로 숨기거나 되돌린다(대사가 없으면 아무 일도 하지 않음).</summary>
    public static void SetPauseHidden(bool hidden)
    {
        if (instance != null) instance.ApplyPauseHidden(hidden);
    }

    private void ApplyPauseHidden(bool hidden)
    {
        if (pauseHidden == hidden || box == null) return;
        pauseHidden = hidden;

        if (!hasPauseOrigin)
        {
            boxPauseOrigin = box.anchoredPosition;
            if (standingImage != null) standingPauseOrigin = ((RectTransform)standingImage.transform).anchoredPosition;
            hasPauseOrigin = true;
        }

        Vector2 offset = hidden ? new Vector2(0f, -pauseHideDistance) : Vector2.zero;
        Ease ease = hidden ? Ease.InBack : Ease.OutBack;

        box.DOKill(true);
        box.DOAnchorPos(boxPauseOrigin + offset, pauseHideDuration).SetEase(ease).SetUpdate(true);

        if (standingImage != null)
        {
            var standing = (RectTransform)standingImage.transform;
            standing.DOKill(true);
            standing.DOAnchorPos(standingPauseOrigin + offset, pauseHideDuration).SetEase(ease).SetUpdate(true);
        }
    }

    private bool IsPaused => (pauseManager != null && pauseManager.isPauseActive) || Time.timeScale == 0f;

    private bool AdvancePressed()
    {
        if (IsPaused || InputBlockCount > 0) return false;

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.anyKey.wasPressedThisFrame && !keyboard.escapeKey.wasPressedThisFrame)
            return true;

        var mouse = Mouse.current;
        return mouse != null && mouse.leftButton.wasPressedThisFrame;
    }

    private IEnumerator WaitUnscaled(float seconds)
    {
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            yield return null;
            if (!IsPaused) elapsed += Time.unscaledDeltaTime;
        }
    }

    private IEnumerator PlayRoutine(IList<StoryDialogueLine> lines)
    {
        // 대사를 시작시킨 키 입력이 첫 대사를 바로 넘기지 않도록 한 프레임 쉰다.
        yield return null;

        foreach (StoryDialogueLine line in lines)
        {
            if (line == null) continue;

            if (line.delayBefore > 0f)
            {
                SetVisible(false);
                yield return WaitUnscaled(line.delayBefore);
            }

            bool wasVisible = box.gameObject.activeSelf;
            ApplyLine(line);
            SetVisible(true);
            if (boxSkin != null)
            {
                if (!wasVisible && line.style == DialogueStyle.Normal) boxSkin.PlayAppear();
                else boxSkin.PlayStyle(line.style);
            }
            line.onLineStarted?.Invoke();

            // 타이핑
            bodyText.text = line.text;
            bodyText.maxVisibleCharacters = 0;
            bodyText.ForceMeshUpdate();
            int total = bodyText.textInfo.characterCount;
            float timer = 0f;
            int visible = 0;
            nextIcon.gameObject.SetActive(false);

            while (visible < total)
            {
                yield return null;
                if (AdvancePressed())
                {
                    visible = total;
                    break;
                }
                if (IsPaused) continue;

                timer += Time.unscaledDeltaTime;
                while (timer >= charInterval && visible < total)
                {
                    timer -= charInterval;
                    visible++;
                }
                bodyText.maxVisibleCharacters = visible;
            }

            bodyText.maxVisibleCharacters = total;
            nextIcon.gameObject.SetActive(true);
            nextIcon.DOKill();
            nextIcon.canvasRenderer.SetAlpha(1f);
            nextIcon.CrossFadeAlpha(0.15f, 0.45f, true);
            float blink = 0f;

            yield return null;
            while (!AdvancePressed())
            {
                blink += Time.unscaledDeltaTime;
                if (blink >= 0.5f)
                {
                    blink = 0f;
                    bool dim = nextIcon.canvasRenderer.GetAlpha() > 0.5f;
                    nextIcon.CrossFadeAlpha(dim ? 0.15f : 1f, 0.45f, true);
                }
                yield return null;
            }

            line.onLineFinished?.Invoke();
        }

        playRoutine = null;
        SetVisible(false);

        Action complete = pendingComplete;
        pendingComplete = null;
        complete?.Invoke();
    }

    private void ApplyLine(StoryDialogueLine line)
    {
        // 스탠딩
        Sprite standing = line.isPlayerLine
            ? (PlayerManager.Instance != null ? PlayerManager.Instance.GetStanding(line.playerStanding) : null)
            : line.standingSprite;
        standingImage.sprite = standing;
        standingImage.gameObject.SetActive(standing != null);

        nameText.text = line.speakerName ?? string.Empty;
        nameText.gameObject.SetActive(!string.IsNullOrEmpty(line.speakerName));

        // 분류별 연출
        box.DOKill(true);
        boxImage.color = bubbleMode ? bubbleNormalTint : normalBoxColor;
        bodyText.color = bubbleMode ? bubbleTextColor : DemoUI.Settings.text;
        bodyText.fontSize = baseFontSize;
        // 강조 등으로 커져도 말풍선 밖으로 넘치지 않게 칸에 맞춰 줄인다
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 16f;
        bodyText.fontSizeMax = baseFontSize;
        // 기본 대사는 부산단디고딕, 플레이어 대사는 Mona(DemoUISettings의 Dialogue Fonts)
        TMP_FontAsset lineFont = DemoUI.DialogueFont(line.isPlayerLine);
        if (lineFont != null && bodyText.font != lineFont) bodyText.font = lineFont;
        bodyText.fontStyle = FontStyles.Normal;
        gloomOverlay.DOKill();

        switch (line.style)
        {
            case DialogueStyle.Emphasis:
                bodyText.fontSize = baseFontSize * emphasisScale;
                bodyText.fontSizeMax = baseFontSize * emphasisScale;
                bodyText.fontStyle = FontStyles.Bold;
                box.DOPunchScale(Vector3.one * 0.04f, 0.3f, 6, 0.5f).SetUpdate(true);
                FadeGloom(0f);
                break;

            case DialogueStyle.Angry:
                boxImage.color = bubbleMode ? bubbleAngryTint : angryBoxColor;
                bodyText.fontStyle = FontStyles.Bold;
                box.DOShakeAnchorPos(0.4f, 18f, 30, 90f, false, true).SetEase(Ease.OutQuad).SetUpdate(true);
                PlaySfx(angrySfxEvent);
                FadeGloom(0f);
                break;

            case DialogueStyle.Gloomy:
                boxImage.color = bubbleMode ? bubbleGloomyTint : gloomyBoxColor;
                bodyText.color = bubbleMode ? bubbleGloomyTextColor : gloomyTextColor;
                bodyText.fontStyle = FontStyles.Italic;
                PlaySfx(gloomySfxEvent);
                FadeGloom(0.45f);
                break;

            default:
                FadeGloom(0f);
                break;
        }
    }

    private void FadeGloom(float alpha)
    {
        if (gloomOverlay == null) return;
        gloomOverlay.DOFade(alpha, 0.6f).SetUpdate(true);
    }

    private static void PlaySfx(string eventPath)
    {
        if (string.IsNullOrEmpty(eventPath)) return;

        GameSettings.PlaySfx(eventPath);
    }
}
