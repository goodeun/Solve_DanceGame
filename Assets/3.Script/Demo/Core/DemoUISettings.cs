using TMPro;
using UnityEngine;

/// <summary>
/// 데모 흐름 공용 설정. Assets/Resources/DemoUISettings.asset 하나를 사용한다.
/// 코드로 생성하는 UI(카운트다운, 경고 배너, 대사창, 타이틀, 결과)의 폰트·색상과 씬 이름을 모아둔다.
/// </summary>
[CreateAssetMenu(menuName = "Solve/Demo UI Settings", fileName = "DemoUISettings")]
public class DemoUISettings : ScriptableObject
{
    [Header("Fonts (한글 글리프 포함 TMP 폰트)")]
    public TMP_FontAsset bodyFont;
    public TMP_FontAsset titleFont;

    [Tooltip("지정하면 bodyFont 대신 이 폰트 파일로 동적 TMP 폰트를 만들어 본문(대사·버튼·안내)에 쓴다. 임시: Pretendard Medium")]
    public Font bodySourceFont;
    [Tooltip("인게임 점수 폰트 원본(Franklin Gothic Demi Italic 등 .ttf/.otf). 비우면 기존 폰트를 기울여 쓴다")]
    public Font scoreSourceFont;

    [Header("Colors (마젠타 - 시안 - 그린)")]
    public Color magenta = new Color(1f, 0.18f, 0.78f);
    public Color cyan = new Color(0.25f, 0.85f, 1f);
    public Color green = new Color(0.75f, 1f, 0.2f);
    public Color panel = new Color(0.08f, 0.03f, 0.12f, 0.92f);
    public Color text = Color.white;

    [Header("Optional Images (비워두면 텍스트로 표시)")]
    public Sprite phaseChangeSprite;
    public Sprite changeNextSprite;
    public Sprite dialogueBoxSprite;
    public Sprite dialogueNextIcon;

    [Header("Dialogue Fonts (대사 글꼴)")]
    [Tooltip("기본 대사 글꼴(TMP 폰트 에셋). 비우면 아래 원본 폰트로 실행 중 한글 동적 TMP 폰트를 만든다")]
    public TMP_FontAsset dialogueFont;
    [Tooltip("기본 대사 글꼴 원본(.ttf/.otf). 예: 부산단디고딕")]
    public Font dialogueSourceFont;
    [Tooltip("플레이어 대사 글꼴(TMP 폰트 에셋). 비우면 아래 원본 폰트로 동적 생성")]
    public TMP_FontAsset playerDialogueFont;
    [Tooltip("플레이어 대사 글꼴 원본(.ttf/.otf). 예: Mona")]
    public Font playerDialogueSourceFont;

    [Header("Dialogue Speech Bubble (넣으면 네모 대사창 대신 이 말풍선)")]
    [Tooltip("흰 말풍선 몸통(번개 꼬리·망점)")] public Sprite dialogueBubbleBody;
    [Tooltip("몸통 뒤 판(흰색 실루엣) → 페이즈 색으로 칠해지고 박자에 맞춰 아래로 커진다")] public Sprite dialogueBubbleBack;
    [Tooltip("이름표")] public Sprite dialogueBubbleNameTag;
    [Tooltip("앞 스피커(둥근 스피커, 맨 앞)")] public Sprite dialogueBubbleFrontSpeaker;
    [Tooltip("뒤 스피커(확성기, 몸통 뒤)")] public Sprite dialogueBubbleRearSpeaker;
    [Tooltip("Spine 대사창 프리펩(SkeletonGraphic + SpineBubbleSkin). 넣으면 대사창 이미지 대신 쓴다. SPINE_BUBBLE_GUIDE.md 참고")]
    public GameObject dialogueBoxSpinePrefab;

    [Header("Loading Screen (씬 전환 비동기 로딩)")]
    public bool useLoadingScreen = true;
    [Tooltip("실루엣으로 춤출 캐릭터(Player 프리펩). 게임 스크립트는 떼고 쓴다")]
    public GameObject loadingCharacterPrefab;
    public Color loadingBackground = new Color(0.25f, 0.85f, 1f);
    [Tooltip("춤 상태 이름(크레딧과 같은 상태). 없으면 대체 상태")]
    public string loadingDanceState = "Credit_Dance";
    public string loadingDanceFallback = "Fever_Loop";
    [Tooltip("로딩이 빨리 끝나도 이만큼은 보여 준다(초)")]
    [Min(0f)] public float loadingMinSeconds = 1.2f;

    [Header("Scene Names (Build Settings에 등록된 이름)")]
    public string titleScene = "DemoTitle";
    public string tutorialScene = "DemoTutorial";
    public string mainScene = "DemoMain";
    public string bossScene = "DemoBoss";
    public string resultScene = "DemoResult";
}
