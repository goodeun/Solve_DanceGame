using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause 메뉴 버튼 연결(Resume / Option / Credit / Main).
/// PauseSystem 프리팹의 버튼 OnClick이 비어 있어 이름으로 찾아 코드에서 연결한다.
/// 버튼·패널을 Inspector에서 직접 지정해도 된다.
/// - Resume : 기존 흐름 유지(메뉴 닫기 → 1박 카운트다운 → 재개)
/// - Option, Credit : 서브 패널을 열고 ESC로 닫는다(PauseManager의 서브 패널 스택 사용)
/// - Credit : 크레딧 롤(CreditRollView)
/// - Main : 확인 팝업 후 타이틀 씬으로 이동
/// - Quit : 확인 팝업 후 게임 종료(프리팹에 없으면 Main 버튼을 복제해 아래에 만든다)
/// Option 패널에는 설정 화면(OptionsMenuView)을 붙인다.
/// </summary>
public class PauseMenuButtons : MonoBehaviour
{
    [SerializeField] private PauseManager pauseManager;
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button optionButton;
    [SerializeField] private Button creditButton;
    [SerializeField] private Button mainButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private string quitLabel = "Quit";
    [SerializeField] private string quitConfirmMessage = "게임을 종료할까요?";
    [SerializeField] private GameObject optionPanel;
    [SerializeField] private GameObject creditPanel;
    [Tooltip("Pause 캔버스 정렬 순서. 대사창(650)·배너·카운트다운보다 앞, 확인 팝업(2000)보다 뒤")]
    [SerializeField] private int pauseSortingOrder = 1500;
    [Tooltip("Pause 버튼을 페르소나풍(페이즈 색·검정·흰색)으로 꾸민다(PersonaButtonSkin)")]
    [SerializeField] private bool personaSkin = true;
    [SerializeField] private string mainConfirmMessage = "타이틀로 돌아갈까요?\n진행 중인 플레이는 저장되지 않습니다.";

    private Transform pauseRoot;
    // 같은 PauseManager에 버튼이 두 번 연결되면 팝업이 두 개 뜨므로 하나만 연결한다.
    private static readonly System.Collections.Generic.HashSet<PauseManager> wired = new System.Collections.Generic.HashSet<PauseManager>();
    private PauseManager wiredManager;

    private void Awake()
    {
        if (pauseManager == null) pauseManager = GetComponentInChildren<PauseManager>(true);
        if (pauseManager == null) pauseManager = FindFirstObjectByType<PauseManager>(FindObjectsInactive.Include);
        if (pauseManager == null) return;
        if (!wired.Add(pauseManager)) return;
        wiredManager = pauseManager;

        // 버튼·패널은 PauseSystem 아래에서 찾는다(이 컴포넌트가 다른 오브젝트에 있어도 동작).
        pauseRoot = pauseManager.transform.root;

        // Pause 패널이 대사창보다 앞에 보이도록 PauseSystem의 Canvas 정렬을 올린다.
        foreach (Canvas canvas in pauseRoot.GetComponentsInChildren<Canvas>(true))
        {
            if (!canvas.isRootCanvas && !canvas.overrideSorting) continue;
            canvas.overrideSorting = true;
            canvas.sortingOrder = pauseSortingOrder;
        }

        if (resumeButton == null) resumeButton = FindButton("Resume_b");
        if (optionButton == null) optionButton = FindButton("Option_b");
        if (creditButton == null) creditButton = FindButton("Credit_b");
        if (mainButton == null) mainButton = FindButton("Main_b");
        if (quitButton == null) quitButton = FindButton("Quit_b");
        if (quitButton == null && mainButton != null) quitButton = CreateQuitButton();
        var buttons = PauseButtonLayout.Collect(pauseRoot);
        if (personaSkin)
        {
            for (int i = 0; i < buttons.Count; i++)
            {
                var skin = buttons[i].GetComponent<PersonaButtonSkin>();
                if (skin == null) skin = buttons[i].gameObject.AddComponent<PersonaButtonSkin>();
                skin.Init(i);
            }
        }
        if (optionPanel == null) optionPanel = FindChild("OptionPanel");
        if (creditPanel == null) creditPanel = FindChild("CreditPanel");

        // 서브 패널·팝업은 처음에 닫아 둔다(반투명 배경이 겹쳐 화면이 희게 덮이던 문제).
        // PausePanel의 자식이면 서브 메뉴 진입 때 PausePanel과 함께 꺼지므로 PausePanel 옆(형제)으로 옮긴다.
        PrepareSubPanel(optionPanel);
        if (optionPanel != null && optionPanel.GetComponent<OptionsMenuView>() == null)
            optionPanel.AddComponent<OptionsMenuView>();
        // Credit 버튼은 크레딧 롤(검은 화면 + 좌측 하단 춤추는 캐릭터)을 연다.
        if (creditPanel != null && creditPanel.GetComponent<CreditRollView>() == null)
            creditPanel.AddComponent<CreditRollView>();
        PrepareSubPanel(creditPanel);
        PrepareSubPanel(FindChild("MainConfirmPopup"));
        resumeButton?.onClick.AddListener(Resume);
        optionButton?.onClick.AddListener(() => OpenSubPanel(optionPanel));
        creditButton?.onClick.AddListener(() => OpenSubPanel(creditPanel));
        mainButton?.onClick.AddListener(GoToTitle);
        quitButton?.onClick.AddListener(QuitGame);
    }

    private void OnDestroy()
    {
        if (wiredManager != null) wired.Remove(wiredManager);
        wired.RemoveWhere(m => m == null);
    }

    /// <summary>Main 버튼을 복제해 바로 아래에 Quit 버튼을 만든다(버튼 간격은 기존 버튼 배치에서 계산).</summary>
    private Button CreateQuitButton()
    {
        var mainRect = (RectTransform)mainButton.transform;
        GameObject copy = Instantiate(mainButton.gameObject, mainRect.parent);
        copy.name = "Quit_b";
        var rect = (RectTransform)copy.transform;

        float spacing = 100f;
        if (creditButton != null)
            spacing = Mathf.Max(60f, Mathf.Abs(((RectTransform)creditButton.transform).anchoredPosition.y - mainRect.anchoredPosition.y));
        rect.anchoredPosition = mainRect.anchoredPosition + new Vector2(0f, -spacing);

        foreach (Text legacy in copy.GetComponentsInChildren<Text>(true)) legacy.text = quitLabel;
        foreach (TMPro.TMP_Text tmp in copy.GetComponentsInChildren<TMPro.TMP_Text>(true)) tmp.text = quitLabel;

        return copy.GetComponent<Button>();
    }

    public void QuitGame()
    {
        StoryDialogueView.InputBlockCount++;
        DemoUI.ShowConfirmPopup(quitConfirmMessage, "종료", () =>
        {
            StoryDialogueView.InputBlockCount = Mathf.Max(0, StoryDialogueView.InputBlockCount - 1);
            SceneFlow.Quit();
        }, "취소", () => StoryDialogueView.InputBlockCount = Mathf.Max(0, StoryDialogueView.InputBlockCount - 1), 2000);
    }

    private static void PrepareSubPanel(GameObject panel)
    {
        if (panel == null) return;

        Transform parent = panel.transform.parent;
        if (parent != null && parent.GetComponent<PausePanelView>() != null && parent.parent != null)
            panel.transform.SetParent(parent.parent, false);

        panel.SetActive(false);
    }

    private Button FindButton(string name)
    {
        GameObject go = FindChild(name);
        return go != null ? go.GetComponent<Button>() : null;
    }

    private GameObject FindChild(string name)
    {
        foreach (Transform t in pauseRoot.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t.gameObject;
        return null;
    }

    public void Resume()
    {
        if (pauseManager != null && pauseManager.isPauseActive)
            pauseManager.ReturnGame();
    }

    private void OpenSubPanel(GameObject panel)
    {
        if (pauseManager == null || panel == null) return;

        // 패널에 전용 연출(크레딧 롤 등)이 있으면 그걸 쓰고, 없으면 기본 슬라이드 패널
        IPauseSubPanel sub = panel.GetComponent<IPauseSubPanel>();
        if (sub == null) sub = panel.AddComponent<SimplePauseSubPanel>();
        pauseManager.OpenSubPanel(sub);
    }

    public void GoToTitle()
    {
        StoryDialogueView.InputBlockCount++;
        DemoUI.ShowConfirmPopup(mainConfirmMessage, "타이틀로", () =>
        {
            StoryDialogueView.InputBlockCount = Mathf.Max(0, StoryDialogueView.InputBlockCount - 1);
            SceneFlow.Load(DemoUI.Settings.titleScene);
        }, "취소", () => StoryDialogueView.InputBlockCount = Mathf.Max(0, StoryDialogueView.InputBlockCount - 1), 2000);
    }
}
