using UnityEngine;

/// <summary>
/// 카운트다운 효과음(FMOD). CountDownController.OnTick을 듣고 3·2·1 숫자마다, 끝나는 순간(0)에 Go를 재생한다.
/// - 곡 시작 전 카운트다운, Pause 복귀 카운트다운, 일반전 페이즈 전환 3·2·1 모두 같은 소리
/// - Go는 1 다음에 0이 올 때만(중간에 취소·숨김이면 재생 안 함)
/// FMOD 이벤트: event:/SFX/Countdown_3, _2, _1, _Go (fmodProject, Bank A). 볼륨은 옵션의 효과음 볼륨.
/// CountDownController가 자동으로 붙인다.
/// </summary>
public class CountdownSfx : MonoBehaviour
{
    [SerializeField] private CountDownController controller;

    [Header("FMOD Events (비우면 그 숫자는 무음)")]
    [SerializeField] private string threeEvent = "event:/SFX/Countdown_3";
    [SerializeField] private string twoEvent = "event:/SFX/Countdown_2";
    [SerializeField] private string oneEvent = "event:/SFX/Countdown_1";
    [SerializeField] private string goEvent = "event:/SFX/Countdown_Go";

    private int lastTick;

    private void Awake()
    {
        if (controller == null) controller = GetComponent<CountDownController>();
        if (controller == null) controller = FindFirstObjectByType<CountDownController>();
    }

    private void OnEnable()
    {
        if (controller != null) controller.OnTick += HandleTick;
    }

    private void OnDisable()
    {
        if (controller != null) controller.OnTick -= HandleTick;
    }

    private void HandleTick(int number)
    {
        string path = number switch
        {
            3 => threeEvent,
            2 => twoEvent,
            1 => oneEvent,
            0 => lastTick == 1 ? goEvent : null,
            _ => null,
        };
        lastTick = number;
        GameSettings.PlaySfx(path);
    }
}
