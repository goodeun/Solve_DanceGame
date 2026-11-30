using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using DG.Tweening;
using TMPro;
using System.Globalization;

/// <summary>
/// 인게임 점수 표시.
/// - 쉼표 구분(1,230,456). 첫 숫자만 더 크고 살짝 기울어진다(Lead Digit)
/// - 백만 점 이상이면 첫 숫자 뒤에 검은 배지(스프라이트)가 깔린다
/// - 글자색 = 현재 페이즈 색(페이즈가 바뀌면 부드럽게 따라감)
/// - 검은 드롭 섀도(포토샵 Drop Shadow: 거리 4, 크기 6, 각도 -139)를 TMP Underlay로 흉내 낸다
/// 폰트: Score Font Asset(TMP 폰트 에셋) + Score Material Preset(그림자 머티리얼)을 넣으면 그걸 쓴다.
///   메뉴 Solve/Demo/Create Score Shadow Material로 포토샵 값(거리 4, 크기 6, 각도 -139) 그대로 프리셋을 만들고 자동 연결한다.
///   비어 있으면 DemoUISettings.scoreSourceFont → 기존 폰트 순으로 쓰고, 그림자는 코드로 대략 입힌다.
/// </summary>
public class ScoreUI : MonoBehaviour
{

    [SerializeField] private TextMeshProUGUI score_t;
    [SerializeField] private TextMeshProUGUI addScore_t;

    [Header("Font (TMP)")]
    [Tooltip("점수용 TMP 폰트 에셋(예: LibreFranklin-Black SDF)")]
    [SerializeField] private TMP_FontAsset scoreFontAsset;
    [Tooltip("드롭 섀도가 들어간 머티리얼 프리셋. 넣으면 아래 Drop Shadow(코드) 설정은 쓰지 않는다")]
    [SerializeField] private Material scoreMaterialPreset;
    [Tooltip("이탤릭이 아닌 폰트를 기울여 쓴다(폰트 자체가 이탤릭이면 끄기)")]
    [SerializeField] private bool italic = true;

    [Header("Style (시안: Franklin Gothic Demi Italic)")]
    [SerializeField, Min(1f)] private float fontSize = 53.1f;
    [Tooltip("첫 숫자 크기")]
    [SerializeField, Min(1f)] private float leadDigitSize = 72.15f;
    [Tooltip("첫 숫자 기울기(도, +면 반시계)")]
    [SerializeField, Range(-30f, 30f)] private float leadDigitTilt = 6f;
    [Tooltip("점수 글자 전체 기울기(도, +면 오른쪽이 올라감, -면 오른쪽이 내려감). 시안처럼 HUD 띠 각도에 맞추기")]
    [SerializeField, Range(-30f, 30f)] private float textTilt = -8.9f;
    [SerializeField] private bool usePhaseColor = true;
    [SerializeField] private Color fallbackColor = new Color(1f, 0.25f, 0.9f, 1f);
    [SerializeField, Min(0f)] private float colorFollowSpeed = 6f;

    [Header("Lead Badge (백만 점 이상일 때 첫 숫자 뒤)")]
    [SerializeField] private int badgeThreshold = 1000000;
    [Tooltip("비우면 기울어진 검은 사각형을 자동으로 만든다")]
    [SerializeField] private Sprite leadBadgeSprite;
    [SerializeField] private Color badgeColor = Color.black;
    [Tooltip("첫 숫자 크기 대비 배지 크기")]
    [SerializeField] private Vector2 badgeScale = new Vector2(1.35f, 1.1f);
    [SerializeField] private Vector2 badgeOffset = new Vector2(0f, 0f);
    [Tooltip("배지 추가 회전(점수 글자 기울기에 더해짐)")]
    [SerializeField, Range(-30f, 30f)] private float badgeExtraTilt = 0f;

    [Header("Drop Shadow (TMP Underlay)")]
    [SerializeField] private bool dropShadow = true;
    [SerializeField] private Color shadowColor = Color.black;
    [Tooltip("포토샵 각도(빛이 오는 방향). 그림자는 반대쪽으로 진다")]
    [SerializeField] private float shadowAngle = -139f;
    [Tooltip("포토샵 거리(px)")]
    [SerializeField, Min(0f)] private float shadowDistance = 4f;
    [Tooltip("포토샵 크기(px) → 그림자 두께")]
    [SerializeField, Min(0f)] private float shadowSize = 6f;
    [Tooltip("px → TMP Underlay 단위 환산(폰트·아틀라스에 따라 다름, 화면 보고 조정)")]
    [SerializeField, Min(0.001f)] private float pixelToUnderlay = 0.12f;
    [SerializeField, Range(0f, 1f)] private float shadowSoftness = 0.15f;

    private int cachingScore;
    private Vector2 addScore_ancore;
    private Sequence seq;

    private bool styled;
    private Image badge;
    private Color currentColor;
    private bool hasColor;
    private static Sprite generatedBadge;
    private static TMP_FontAsset scoreFont;

    private void OnEnable()
    {
        ApplyStyle();
        addScore_ancore = addScore_t.transform.position;
        ScoreUpdate(0);
        addScore_t.text = "0";
        addScore_t.alpha = 0f;
    }

    private void OnDisable()
    {
        if (badge != null) badge.enabled = false;
    }

    public void ScoreUpdate(int totalScore)
    {
        cachingScore = totalScore;
        if (score_t == null) return;

        score_t.text = Format(totalScore);
        UpdateBadge(totalScore >= badgeThreshold);
    }

    /// <summary>쉼표 구분 + 첫 숫자만 크게·기울여서(TMP 리치 텍스트).</summary>
    private string Format(int value)
    {
        string formatted = Mathf.Max(0, value).ToString("N0", CultureInfo.InvariantCulture);
        return formatted.Length > 0
            ? $"<size={leadDigitSize.ToString(CultureInfo.InvariantCulture)}><rotate={leadDigitTilt.ToString(CultureInfo.InvariantCulture)}>{formatted[0]}</rotate></size>{formatted.Substring(1)}"
            : formatted;
    }

    public void ShowAddedScore(int addedScore)
    {
        if (addedScore <= 0) return;

        addScore_t.text = $"{addedScore:N0}";
        addScore_t.transform.position = addScore_ancore;
        addScore_t.alpha = 0f;
        seq.Kill();
        seq = DOTween.Sequence();
        seq.Append(addScore_t.transform.DOMove(new Vector2(addScore_ancore.x, addScore_ancore.y - 5f), 0.2f))
            .Join(addScore_t.DOFade(1f, 0.2f))
            .Append(addScore_t.DOFade(0f, 0.3f));
    }

    private void Update()
    {
        if (score_t == null) return;

        Color target = fallbackColor;
        if (usePhaseColor && PhaseController.Instance != null) target = PhaseController.Instance.CurrentBaseColor;
        target.a = 1f;

        if (!hasColor) { currentColor = target; hasColor = true; }
        else currentColor = Color.Lerp(currentColor, target, 1f - Mathf.Exp(-colorFollowSpeed * Time.unscaledDeltaTime));

        if (score_t.color != currentColor) score_t.color = currentColor;
        if (addScore_t != null)
        {
            float a = addScore_t.alpha;
            addScore_t.color = new Color(currentColor.r, currentColor.g, currentColor.b, a);
        }
    }

    // ================= Style =================

    private void ApplyStyle()
    {
        if (styled || score_t == null) return;
        styled = true;

        TMP_FontAsset font = scoreFontAsset != null ? scoreFontAsset : ResolveFont();
        StyleTexts(font, true);
    }

    /// <summary>폰트·머티리얼·크기 등 글자 설정. 에디터 미리보기에서도 같이 쓴다(코드 그림자는 실행 중에만).</summary>
    private void StyleTexts(TMP_FontAsset font, bool allowCodeShadow)
    {
        foreach (TextMeshProUGUI text in new[] { score_t, addScore_t })
        {
            if (text == null) continue;
            if (font != null && text.font != font) text.font = font;
            text.fontStyle = italic ? FontStyles.Italic : FontStyles.Normal;
            text.richText = true;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;

            if (scoreMaterialPreset != null && font != null) text.fontSharedMaterial = scoreMaterialPreset;
            else if (allowCodeShadow && dropShadow) ApplyShadow(text);
        }
        if (score_t != null)
        {
            score_t.fontSize = fontSize;
            score_t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, textTilt);
        }
    }

    [Header("Editor Preview")]
    [Tooltip("에디터(플레이 전)에서 점수 칸에 미리 보여 줄 숫자. 0이면 미리보기 안 함")]
    [SerializeField] private int editorPreviewScore = 1230456;

#if UNITY_EDITOR
    // 인스펙터 값을 바꾸면 플레이하지 않아도 Scene/Game 창에 바로 반영(폰트·크기·첫 숫자·그림자 머티리얼).
    // 배지와 페이즈 색은 실행 중에만 보인다.
    private void OnValidate()
    {
        if (Application.isPlaying || score_t == null || editorPreviewScore <= 0) return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || score_t == null || Application.isPlaying) return;
            StyleTexts(scoreFontAsset, false);
            score_t.text = Format(editorPreviewScore);
            UnityEditor.EditorUtility.SetDirty(score_t);
            if (addScore_t != null) UnityEditor.EditorUtility.SetDirty(addScore_t);
        };
    }
#endif

    private static TMP_FontAsset ResolveFont()
    {
        if (scoreFont != null) return scoreFont;
        DemoUISettings settings = DemoUI.Settings;
        if (settings == null || settings.scoreSourceFont == null) return null;
        scoreFont = TMP_FontAsset.CreateFontAsset(settings.scoreSourceFont);
        return scoreFont;
    }

    private void ApplyShadow(TMP_Text text)
    {
        // 글자마다 따로 쓰도록 머티리얼 인스턴스(fontMaterial)에 Underlay를 켠다.
        Material material = text.fontMaterial;
        if (material == null) return;

        float rad = shadowAngle * Mathf.Deg2Rad;
        // 포토샵 각도는 빛이 오는 방향 → 그림자는 반대쪽(화면 좌표, y 위쪽)
        Vector2 dir = new Vector2(-Mathf.Cos(rad), -Mathf.Sin(rad));
        Vector2 offset = dir * shadowDistance * pixelToUnderlay;

        material.EnableKeyword("UNDERLAY_ON");
        material.SetColor("_UnderlayColor", shadowColor);
        material.SetFloat("_UnderlayOffsetX", Mathf.Clamp(offset.x, -1f, 1f));
        material.SetFloat("_UnderlayOffsetY", Mathf.Clamp(offset.y, -1f, 1f));
        material.SetFloat("_UnderlayDilate", Mathf.Clamp(shadowSize * pixelToUnderlay, -1f, 1f));
        material.SetFloat("_UnderlaySoftness", shadowSoftness);
    }

    // ================= Badge =================

    private void UpdateBadge(bool show)
    {
        if (!show)
        {
            if (badge != null) badge.enabled = false;
            return;
        }

        EnsureBadge();
        score_t.ForceMeshUpdate();
        TMP_TextInfo info = score_t.textInfo;
        if (info == null || info.characterCount == 0) { badge.enabled = false; return; }

        TMP_CharacterInfo lead = info.characterInfo[0];
        Vector3 bl = lead.bottomLeft, tr = lead.topRight;
        Vector3 center = (bl + tr) * 0.5f + (Vector3)badgeOffset;
        Vector2 size = new Vector2(Mathf.Abs(tr.x - bl.x), Mathf.Abs(tr.y - bl.y));
        // 숫자 '1'처럼 폭이 좁은 글자도 배지는 일정한 모양이 되도록 높이 기준
        float h = Mathf.Max(size.y, leadDigitSize * 0.7f);

        RectTransform rect = badge.rectTransform;
        rect.position = score_t.transform.TransformPoint(center);
        // 스프라이트가 있으면 그 가로세로 비율을 지킨다.
        float aspect = badge.sprite != null && badge.sprite.rect.height > 0f ? badge.sprite.rect.width / badge.sprite.rect.height : 0.78f;
        rect.sizeDelta = new Vector2(h * badgeScale.y * aspect * (badgeScale.x / badgeScale.y), h * badgeScale.y);
        // 배지 그림(scoreBack)은 이미 기울어진 모양이라 글자 기울기(textTilt)만 따르고, 추가 회전은 badgeExtraTilt로.
        rect.rotation = score_t.transform.rotation * Quaternion.Euler(0f, 0f, badgeExtraTilt);
        badge.color = badgeColor;
        badge.enabled = true;
    }

    private void EnsureBadge()
    {
        if (badge != null) return;

        // 점수 글자 뒤에 깔리도록 형제 중 바로 앞에 둔다.
        var go = new GameObject("LeadBadge", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(score_t.transform.parent, false);
        rect.SetSiblingIndex(score_t.transform.GetSiblingIndex());
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);

        badge = go.GetComponent<Image>();
        badge.raycastTarget = false;
        badge.sprite = leadBadgeSprite != null ? leadBadgeSprite : GeneratedBadge();
        badge.type = Image.Type.Simple;
    }

    /// <summary>임시 배지: 오른쪽으로 기운 검은 평행사변형(모서리 살짝 부드럽게).</summary>
    private static Sprite GeneratedBadge()
    {
        if (generatedBadge != null) return generatedBadge;
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = (x + 0.5f) / size * 2f - 1f;
            float v = (y + 0.5f) / size * 2f - 1f;
            float slanted = u - v * 0.18f;                    // 위로 갈수록 오른쪽으로 기움
            float dx = 0.8f - Mathf.Abs(slanted);
            float dy = 0.95f - Mathf.Abs(v);
            float edge = Mathf.Min(dx, dy);
            byte a = (byte)(Mathf.Clamp01(edge * size * 0.5f) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        generatedBadge = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        return generatedBadge;
    }

#if UNITY_EDITOR
    /// <summary>에디터 메뉴(점수 그림자 머티리얼 만들기)에서 폰트·프리셋을 연결한다.</summary>
    public void EditorSetFont(TMP_FontAsset fontAsset, Material preset)
    {
        scoreFontAsset = fontAsset;
        scoreMaterialPreset = preset;
    }
#endif

    #region 디버그

    public void DEBUG_ScoreUpdate()
    {
        StartCoroutine(DEBUG_ScoreUpdate_co());
    }

    public IEnumerator DEBUG_ScoreUpdate_co()
    {

        ScoreUpdate(11000);

        yield return new WaitForSeconds(3f);

        ScoreUpdate(11002);

        yield return new WaitForSeconds(3f);

        ScoreUpdate(1230456);
    }

    #endregion
}
