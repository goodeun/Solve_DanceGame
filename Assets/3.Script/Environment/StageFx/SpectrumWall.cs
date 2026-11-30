using System;
using System.Runtime.InteropServices;
using UnityEngine;

/// <summary>
/// 무대 뒤쪽의 투명한 이퀄라이저(오디오 스펙트럼) 벽.
/// FMOD 마스터 출력에 FFT DSP를 달아 실제로 재생 중인 음악의 주파수를 읽고, 막대(위아래로 퍼짐)와 물결 선으로 그린다(Solve/Spectrum).
/// 색 = 페이즈 색 → 흰색. 위치·크기는 Inspector(Wall Position/Size, DanceSceneEnvironment 기준)에서 조정.
/// DanceSceneEnvironment/StageFx에 붙어 있다.
/// </summary>
public class SpectrumWall : MonoBehaviour
{
    [Header("Placement (DanceSceneEnvironment 기준 로컬)")]
    [SerializeField] private Vector3 wallPosition = new Vector3(0f, 26f, 78f);
    [SerializeField] private Vector2 wallSize = new Vector2(170f, 44f);
    [Tooltip("카메라 쪽을 보게 자동 회전")]
    [SerializeField] private bool faceCamera = true;

    [Header("Bars")]
    [SerializeField, Range(8, 64)] private int barCount = 48;
    [SerializeField] private float minFrequency = 40f;
    [SerializeField] private float maxFrequency = 12000f;
    [Tooltip("이 dB 이하는 0, 0dB 쪽이 1")]
    [SerializeField] private float floorDb = -60f;
    [SerializeField, Range(0.5f, 4f)] private float gain = 1.3f;
    [Tooltip("올라갈 때 빠르기(초당)")]
    [SerializeField, Min(0f)] private float attack = 18f;
    [Tooltip("내려갈 때 빠르기(초당)")]
    [SerializeField, Min(0f)] private float release = 4f;
    [SerializeField] private bool mirror = true;
    [SerializeField, Range(0f, 2f)] private float waveAmount = 1f;
    [SerializeField, Range(0f, 4f)] private float intensity = 1.2f;

    [Header("Color")]
    [SerializeField] private Color fallbackColor = new Color(1f, 0.2f, 0.8f, 1f);
    [SerializeField] private Color highColor = Color.white;

    private const int WindowSize = 2048;
    private static readonly int BarsId = Shader.PropertyToID("_Bars");

    private FMOD.DSP fft;
    private FMOD.ChannelGroup master;
    private bool fftAttached;
    private float[] spectrum = new float[WindowSize];
    private float[] channelBuffer;
    private readonly float[] bars = new float[64];
    private Material material;
    private Transform wall;

    private void Start()
    {
        Shader shader = Resources.Load<Shader>("Shaders/SolveSpectrum");
        if (shader == null) shader = Shader.Find("Solve/Spectrum");
        if (shader == null) return;

        material = new Material(shader);
        material.SetFloat("_BarCount", barCount);
        material.SetFloat("_Mirror", mirror ? 1f : 0f);
        material.SetFloat("_WaveAmount", waveAmount);
        material.SetFloat("_Intensity", intensity);

        var go = new GameObject("SpectrumWallQuad", typeof(MeshFilter), typeof(MeshRenderer));
        wall = go.transform;
        Transform space = transform.parent != null ? transform.parent : transform;
        wall.SetParent(space, false);
        wall.localPosition = wallPosition;
        go.GetComponent<MeshFilter>().sharedMesh = Quad(wallSize);
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        if (faceCamera)
        {
            Vector3 toCam = StageFace.ViewerPosition() - wall.position;
            toCam.y = 0f;
            if (toCam.sqrMagnitude > 0.001f) wall.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
        }

        AttachFft();
    }

    private void AttachFft()
    {
        if (fftAttached) return;
        try
        {
            FMOD.System core = FMODUnity.RuntimeManager.CoreSystem;
            if (core.createDSPByType(FMOD.DSP_TYPE.FFT, out fft) != FMOD.RESULT.OK) return;
            fft.setParameterInt((int)FMOD.DSP_FFT.WINDOWTYPE, (int)FMOD.DSP_FFT_WINDOW.HANNING);
            fft.setParameterInt((int)FMOD.DSP_FFT.WINDOWSIZE, WindowSize);
            if (core.getMasterChannelGroup(out master) != FMOD.RESULT.OK) return;
            fftAttached = master.addDSP(FMOD.CHANNELCONTROL_DSP_INDEX.HEAD, fft) == FMOD.RESULT.OK;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"SpectrumWall: FMOD FFT를 붙이지 못했어요. {e.Message}", this);
        }
    }

    private void Update()
    {
        if (material == null) return;
        if (!fftAttached) AttachFft();

        int count = Mathf.Clamp(barCount, 1, 64);
        int length = 0, sampleRate = 48000;
        bool got = fftAttached && ReadSpectrum(out length, out sampleRate);

        float dt = Time.unscaledDeltaTime;
        for (int i = 0; i < count; i++)
        {
            float target = 0f;
            if (got)
            {
                // 로그 간격 주파수 대역
                float f0 = minFrequency * Mathf.Pow(maxFrequency / minFrequency, i / (float)count);
                float f1 = minFrequency * Mathf.Pow(maxFrequency / minFrequency, (i + 1) / (float)count);
                int b0 = Mathf.Clamp(Mathf.FloorToInt(f0 / sampleRate * WindowSize), 0, length - 1);
                int b1 = Mathf.Clamp(Mathf.CeilToInt(f1 / sampleRate * WindowSize), b0 + 1, length);
                float peak = 0f;
                for (int b = b0; b < b1; b++) peak = Mathf.Max(peak, spectrum[b]);
                float db = 20f * Mathf.Log10(Mathf.Max(peak, 1e-6f));
                target = Mathf.Clamp01((db - floorDb) / -floorDb * gain);
            }

            // 빠르게 튀어 오르고 천천히 내려온다
            float rate = target > bars[i] ? attack : release;
            bars[i] = Mathf.Lerp(bars[i], target, 1f - Mathf.Exp(-rate * dt));
        }

        material.SetFloatArray(BarsId, bars);

        Color low = PhaseController.Instance != null ? PhaseController.Instance.CurrentBaseColor : fallbackColor;
        material.SetColor("_ColorLow", low);
        material.SetColor("_ColorHigh", highColor);
    }

    private bool ReadSpectrum(out int length, out int sampleRate)
    {
        length = 0;
        sampleRate = 48000;
        if (fft.getParameterData((int)FMOD.DSP_FFT.SPECTRUMDATA, out IntPtr data, out uint _) != FMOD.RESULT.OK || data == IntPtr.Zero)
            return false;

        var fftData = (FMOD.DSP_PARAMETER_FFT)Marshal.PtrToStructure(data, typeof(FMOD.DSP_PARAMETER_FFT));
        if (fftData.numchannels <= 0 || fftData.length <= 0) return false;

        length = Mathf.Min(fftData.length, spectrum.Length);
        // 채널 평균
        Array.Clear(spectrum, 0, spectrum.Length);
        if (channelBuffer == null || channelBuffer.Length < fftData.length) channelBuffer = new float[fftData.length];
        float[] buffer = channelBuffer;
        for (int ch = 0; ch < fftData.numchannels; ch++)
        {
            fftData.getSpectrum(ch, ref buffer);
            for (int i = 0; i < length; i++) spectrum[i] += buffer[i] / fftData.numchannels;
        }

        try
        {
            FMODUnity.RuntimeManager.CoreSystem.getSoftwareFormat(out int rate, out _, out _);
            if (rate > 0) sampleRate = rate;
        }
        catch (Exception) { }
        // 칸 하나 = 샘플레이트 / 창 크기(Hz)
        return true;
    }

    private void OnDestroy()
    {
        if (fftAttached)
        {
            try
            {
                master.removeDSP(fft);
                fft.release();
            }
            catch (Exception) { }
        }
        if (material != null) Destroy(material);
    }

    private static Mesh Quad(Vector2 size)
    {
        float hx = size.x * 0.5f, hy = size.y * 0.5f;
        var mesh = new Mesh { name = "SpectrumWallQuad" };
        mesh.vertices = new[] { new Vector3(-hx, -hy), new Vector3(-hx, hy), new Vector3(hx, hy), new Vector3(hx, -hy) };
        mesh.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }
}
