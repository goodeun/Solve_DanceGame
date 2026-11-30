using System.Collections.Generic;
using UnityEngine;

/// <summary>Plays Rival's long dance at the current music tempo. Ready before the song, frozen by normal Pause.</summary>
[RequireComponent(typeof(Animator))]
public sealed class RivalDanceAnimator : MonoBehaviour
{
    [SerializeField] private FmodMusicClock musicClock;
    [SerializeField, Min(1f)] private float authoredBpm = 128f;
    [SerializeField, Min(0f)] private float blendSeconds = .15f;
    [SerializeField] private bool playWithoutMusicClock = true;

    [Header("Dance Override (이 캐릭터만 다른 춤)")]
    [Tooltip("넣으면 춤 상태(Rival_DanceLoop)의 클립을 이걸로 바꿔 반복 재생한다. 예: Snake Hip Hop Dance")]
    [SerializeField] private AnimationClip danceClip;
    [Tooltip("바꿀 원래 클립 이름(춤 상태의 클립)")]
    [SerializeField] private string replaceClipName = "Rival_ClubFusion_80Bars_128BPM";
    [Tooltip("넣은 춤의 원래 BPM. 0이면 곡 템포와 상관없이 1배속으로 재생")]
    [SerializeField, Min(0f)] private float danceClipBpm = 0f;

    private static readonly int Ready = Animator.StringToHash("Rival_Ready");
    private static readonly int Dance = Animator.StringToHash("Rival_DanceLoop");
    private Animator animator;
    private bool dancing;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (musicClock == null) musicClock = FindFirstObjectByType<FmodMusicClock>();
        ApplyDanceOverride();
    }

    /// <summary>춤 상태의 클립만 danceClip으로 바꾼 Override Controller를 이 Animator에만 입힌다(프리펩·컨트롤러 원본은 그대로).</summary>
    private void ApplyDanceOverride()
    {
        if (danceClip == null || animator == null || animator.runtimeAnimatorController == null) return;

        var overrides = new AnimatorOverrideController(animator.runtimeAnimatorController) { name = "RivalDanceOverride" };
        var pairs = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        overrides.GetOverrides(pairs);
        bool replaced = false;
        for (int i = 0; i < pairs.Count; i++)
        {
            if (pairs[i].Key == null || pairs[i].Key.name != replaceClipName) continue;
            pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, danceClip);
            replaced = true;
        }
        if (!replaced)
        {
            // 이름이 다르면 대기 자세를 뺀 나머지(춤) 클립을 바꾼다
            for (int i = 0; i < pairs.Count; i++)
                if (pairs[i].Key != null && !pairs[i].Key.name.Contains("Ready"))
                    pairs[i] = new KeyValuePair<AnimationClip, AnimationClip>(pairs[i].Key, danceClip);
        }
        overrides.ApplyOverrides(pairs);
        animator.runtimeAnimatorController = overrides;
    }

    // 오브젝트를 껐다 켜면(공중 무대 숨김·등장 등) Animator가 기본 상태(Ready)로 돌아가므로 상태를 다시 맞춘다.
    private void OnEnable() => dancing = false;

    private void Update()
    {
        bool shouldDance = musicClock != null
            ? musicClock.IsStarted && !musicClock.IsEnded
            : playWithoutMusicClock;

        if (shouldDance != dancing)
        {
            dancing = shouldDance;
            animator.CrossFadeInFixedTime(dancing ? Dance : Ready, blendSeconds, 0, 0f);
        }

        if (dancing)
        {
            // A music-only pause must also stop this character even when timeScale is unchanged.
            animator.speed = musicClock != null && musicClock.IsPaused
                ? 0f
                : TempoScale();
        }
        else animator.speed = 1f;
    }

    private float TempoScale()
    {
        if (danceClip != null && danceClipBpm <= 0f) return 1f; // 바꾼 춤: 템포 맞춤 없이 그대로 반복
        float authored = danceClip != null ? danceClipBpm : authoredBpm;
        return musicClock != null ? musicClock.BPM / Mathf.Max(1f, authored) : 1f;
    }
}
