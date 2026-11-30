using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Pause 버튼을 페르소나풍으로 꾸민다(색은 페이즈 색 + 검정 + 흰색만).
/// - 평소: 기울어진 검은 판 + 흰 테두리 + 흰 글씨(굵은 이탤릭 대문자), 왼쪽에 페이즈 색 칼날 띠
/// - 선택(키보드·마우스): 판이 흰색으로 뒤집히고 글씨는 검정, 뒤에서 페이즈 색 톱니 모양이 '착' 튀어나오며 살짝 기울어진다
/// 버튼 자체의 위치·OnClick은 그대로 두고, 그 위에 비주얼만 덧씌운다(기존 Image·Legacy Text는 숨김).
/// PauseMenuButtons가 ButtonGroup 아래 버튼에 자동으로 붙인다.
/// </summary>
[RequireComponent(typeof(Button))]
public class PersonaButtonSkin : MonoBehaviour, ISelectHandler, IDeselectHandler, IPointerEnterHandler
{
    [SerializeField] private Vector2 size = new Vector2(420f, 72f);
    [SerializeField, Range(0f, 60f)] private float skew = 26f;
    [SerializeField] private float fontSize = 44f;
    [Tooltip("버튼마다 번갈아 기울어지는 각도")]
    [SerializeField, Range(0f, 10f)] private float restTilt = 2.5f;
    [SerializeField, Range(0f, 15f)] private float selectedTilt = 5f;
    [SerializeField] private float selectedShift = 28f;
    [SerializeField] private Color fallbackPhaseColor = new Color(1f, 0.18f, 0.78f, 1f);

    private RectTransform visual;
    private SkewQuadGraphic burst, outline, plate, stripe;
    private TextMeshProUGUI label;
    private bool built;
    private bool selected;
    private int index;
    private float baseTilt;

    /// <summary>위에서부터의 순서(번갈아 기울기·살짝 엇갈린 배치에 쓴다).</summary>
    public void Init(int order)
    {
        index = order;
        Build();
        ApplyState(false, true);
    }

    private void OnEnable()
    {
        if (!built) return;
        bool isSelected = EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject;
        ApplyState(isSelected, true);
    }

    private void Update()
    {
        if (!built) return;
        Color phase = PhaseColor();
        burst.color = phase;
        stripe.color = phase;
    }

    public void OnSelect(BaseEventData eventData) => ApplyState(true, false);
    public void OnDeselect(BaseEventData eventData) => ApplyState(false, false);

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (EventSystem.current != null && GetComponent<Button>().interactable)
            EventSystem.current.SetSelectedGameObject(gameObject);
    }

    // ================= State =================

    private void ApplyState(bool on, bool instant)
    {
        if (!built) return;
        selected = on;

        Color black = Color.black, white = Color.white;
        plate.color = on ? white : black;
        outline.color = on ? black : white;
        label.color = on ? black : white;

        float tilt = on ? baseTilt + (index % 2 == 0 ? selectedTilt : -selectedTilt) : baseTilt;
        float shift = on ? selectedShift : 0f;
        float scale = on ? 1.08f : 1f;

        visual.DOKill();
        burst.rectTransform.DOKill();
        if (instant)
        {
            visual.localRotation = Quaternion.Euler(0f, 0f, tilt);
            visual.anchoredPosition = new Vector2(Stagger() + shift, 0f);
            visual.localScale = Vector3.one * scale;
            burst.rectTransform.localScale = on ? Vector3.one : new Vector3(0f, 1f, 1f);
            return;
        }

        visual.DOLocalRotate(new Vector3(0f, 0f, tilt), 0.14f).SetEase(Ease.OutBack, 3f).SetUpdate(true);
        visual.DOAnchorPos(new Vector2(Stagger() + shift, 0f), 0.14f).SetEase(Ease.OutCubic).SetUpdate(true);
        visual.DOScale(scale, 0.14f).SetEase(Ease.OutBack, 2f).SetUpdate(true);
        if (on)
        {
            burst.rectTransform.localScale = new Vector3(0f, 1.3f, 1f);
            burst.rectTransform.DOScale(Vector3.one, 0.16f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true);
        }
        else
        {
            burst.rectTransform.DOScaleX(0f, 0.1f).SetEase(Ease.InQuad).SetUpdate(true);
        }
    }

    private float Stagger() => (index % 2 == 0 ? 0f : -18f);

    // ================= Build =================

    private void Build()
    {
        if (built) return;
        built = true;

        var button = GetComponent<Button>();
        button.transition = Selectable.Transition.None;
        var rect = (RectTransform)transform;
        rect.sizeDelta = size;

        // 기존 그래픽 숨김(클릭 영역은 투명 Image로 유지)
        if (button.targetGraphic != null) button.targetGraphic.color = new Color(1f, 1f, 1f, 0f);
        string text = name.Replace("_b", "");
        foreach (Text legacy in GetComponentsInChildren<Text>(true))
        {
            if (!string.IsNullOrEmpty(legacy.text)) text = legacy.text;
            legacy.enabled = false;
        }
        foreach (TMP_Text tmp in GetComponentsInChildren<TMP_Text>(true))
        {
            if (!string.IsNullOrEmpty(tmp.text)) text = tmp.text;
            tmp.enabled = false;
        }

        visual = DemoUI.CreateRect("PersonaVisual", rect);
        visual.anchorMin = visual.anchorMax = new Vector2(0.5f, 0.5f);
        visual.sizeDelta = size;
        visual.SetAsLastSibling();
        baseTilt = index % 2 == 0 ? restTilt : -restTilt * 0.6f;

        // 선택 시 뒤에서 튀어나오는 페이즈 색 톱니
        burst = Quad("Burst", visual, new Vector2(size.x + 70f, size.y + 34f));
        burst.SetCorners(new Vector2(-6f, -10f), new Vector2(24f, 6f), new Vector2(10f, 12f), new Vector2(-30f, -18f));
        burst.rectTransform.anchoredPosition = new Vector2(16f, -4f);
        burst.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);

        // 흰 테두리 → 검은 판
        outline = Quad("Outline", visual, size + new Vector2(10f, 10f));
        outline.SetSkew(skew + 4f);
        plate = Quad("Plate", visual, size);
        plate.SetSkew(skew);

        // 왼쪽 칼날 띠(페이즈 색)
        stripe = Quad("Stripe", visual, new Vector2(16f, size.y + 6f));
        stripe.SetSkew(skew + 6f);
        stripe.rectTransform.anchoredPosition = new Vector2(-size.x * 0.5f + 4f, 0f);

        label = DemoUI.CreateText("Label", visual, text.ToUpperInvariant(), fontSize, TextAlignmentOptions.Left, true);
        DemoUI.Stretch(label.rectTransform);
        label.margin = new Vector4(34f, 0f, 16f, 0f);
        label.fontStyle = FontStyles.Bold | FontStyles.Italic;
        label.characterSpacing = 6f;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.raycastTarget = false;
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

    private Color PhaseColor()
    {
        Color c = PhaseController.Instance != null ? PhaseController.Instance.CurrentBaseColor : fallbackPhaseColor;
        c.a = 1f;
        return c;
    }
}
