using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class LightController : MonoBehaviour
{
    [SerializeField] private PhaseController phaseController;
    [SerializeField] private RhythmWheelFever rhythmWheelFever;
    [SerializeField] private GameObject club_Light;
    [SerializeField] private GameObject sub_Light;
    [SerializeField] private GameObject light_Prefab;

    [Min(0)] [SerializeField] private int club_Light_Count = 4;
    [Min(0)] [SerializeField] private int sub_Light_Count = 3;
    [Min(0f)] [SerializeField] private float club_AngleOffset = 8f;
    [Min(0f)] [SerializeField] private float sub_AngleOffset = 8f;
    [SerializeField] private float club_RotationSpeed = 24f;
    [SerializeField] private float sub_RotationSpeed = -18f;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private readonly List<Material> clubLightMaterials = new();
    private readonly List<Material> subLightMaterials = new();
    private readonly List<Transform> clubLightTransforms = new();
    private readonly List<Transform> subLightTransforms = new();

    private void Awake()
    {
        phaseController ??= PhaseController.Instance ?? FindFirstObjectByType<PhaseController>();
        CreateLights(club_Light, club_Light_Count, club_AngleOffset, clubLightMaterials, clubLightTransforms);
        CreateLights(sub_Light, sub_Light_Count, sub_AngleOffset, subLightMaterials, subLightTransforms);
    }

    private void OnEnable()
    {
        if (phaseController == null)
            phaseController = PhaseController.Instance ?? FindFirstObjectByType<PhaseController>();

        if (rhythmWheelFever == null)
            rhythmWheelFever = FindFirstObjectByType<RhythmWheelFever>();

        if (phaseController != null)
        {
            phaseController.PhaseChanged += HandlePhaseChanged;
            ApplyPhaseColors(phaseController.CurrentPhase);
        }

        if (rhythmWheelFever != null)
        {
            rhythmWheelFever.OnFeverStarted += HideGeneratedLights;
            rhythmWheelFever.OnFeverFinished += ShowGeneratedLights;
            if (rhythmWheelFever.IsActive)
                SetGeneratedLightsActive(false);
        }
    }

    private void OnDisable()
    {
        if (phaseController != null)
            phaseController.PhaseChanged -= HandlePhaseChanged;
        if (rhythmWheelFever != null)
        {
            rhythmWheelFever.OnFeverStarted -= HideGeneratedLights;
            rhythmWheelFever.OnFeverFinished -= ShowGeneratedLights;
        }
    }

    private void Update()
    {
        RotateLights(clubLightTransforms, club_RotationSpeed);
        RotateLights(subLightTransforms, sub_RotationSpeed);
    }

    private void HideGeneratedLights() => SetGeneratedLightsActive(false);
    private void ShowGeneratedLights() => SetGeneratedLightsActive(true);

    private void SetGeneratedLightsActive(bool active)
    {
        SetLightsActive(clubLightTransforms, active);
        SetLightsActive(subLightTransforms, active);
    }

    private static void SetLightsActive(List<Transform> lights, bool active)
    {
        foreach (Transform lightTransform in lights)
            if (lightTransform != null && lightTransform.gameObject.activeSelf != active)
                lightTransform.gameObject.SetActive(active);
    }

    private static void RotateLights(List<Transform> lights, float speed)
    {
        float deltaAngle = speed * Time.deltaTime;
        foreach (Transform lightTransform in lights)
            if (lightTransform != null && lightTransform.gameObject.activeInHierarchy)
                lightTransform.Rotate(0f, 0f, deltaAngle, Space.Self);
    }

    private void CreateLights(GameObject parent, int count, float angleOffset, List<Material> createdMaterials, List<Transform> createdTransforms)
    {
        if (parent == null || light_Prefab == null || count <= 0)
        {
            if (count > 0 && parent != null && light_Prefab == null)
                Debug.LogWarning($"{nameof(LightController)}: Light Prefab is not assigned.", this);
            return;
        }

        float step = 360f / count;
        for (int i = 0; i < count; i++)
        {
            float angle = step * i + Random.Range(-angleOffset, angleOffset);
            GameObject lightObject = Instantiate(light_Prefab, parent.transform, false);
            createdTransforms.Add(lightObject.transform);
            // Rotate each generated GameObject around its local Z axis while
            // keeping the prefab's authored local position and scale.
            lightObject.transform.localRotation = Quaternion.Euler(0f, 0f, angle) * lightObject.transform.localRotation;

            Renderer[] renderers = lightObject.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer target in renderers)
            {
                if (target == null || target.sharedMaterial == null || !target.sharedMaterial.HasProperty(ColorId))
                    continue;

                createdMaterials.Add(target.material);
            }

            Graphic[] graphics = lightObject.GetComponentsInChildren<Graphic>(true);
            foreach (Graphic graphic in graphics)
            {
                if (graphic == null || graphic.material == null || !graphic.material.HasProperty(ColorId))
                    continue;

                Material instance = new Material(graphic.material);
                graphic.material = instance;
                createdMaterials.Add(instance);
            }
        }
    }

    private void HandlePhaseChanged(Phase phase) => ApplyPhaseColors(phase);

    private void ApplyPhaseColors(Phase phase)
    {
        if (phaseController == null)
            return;

        if (phase == Phase.Villain)
        {
            ApplyRandomPhaseColors(clubLightMaterials);
            ApplyRandomPhaseColors(subLightMaterials);
            return;
        }

        int topSlot;
        int bottomSlot;
        switch (phase)
        {
            case Phase.Techno:
                topSlot = 3;
                bottomSlot = 1;
                break;
            case Phase.Pop:
                topSlot = 1;
                bottomSlot = 2;
                break;
            case Phase.HipHop:
                topSlot = 2;
                bottomSlot = 3;
                break;
            default:
                return;
        }

        Color topColor = GetPhaseColorSlot(topSlot);
        Color bottomColor = GetPhaseColorSlot(bottomSlot);
        ApplyColor(clubLightMaterials, topColor);
        ApplyColor(subLightMaterials, bottomColor);
    }

    private void ApplyRandomPhaseColors(List<Material> materials)
    {
        Color[] colors = phaseController.phase_Colors;
        if (colors == null || colors.Length == 0)
            return;

        foreach (Material material in materials)
            if (material != null)
                material.SetColor(ColorId, colors[Random.Range(0, colors.Length)]);
    }

    private Color GetPhaseColorSlot(int slot)
    {
        Color[] colors = phaseController.phase_Colors;
        if (colors == null || slot < 1 || slot > colors.Length)
            return Color.white;

        return colors[slot - 1];
    }

    private static void ApplyColor(List<Material> materials, Color color)
    {
        foreach (Material material in materials)
            if (material != null)
                material.SetColor(ColorId, color);
    }

    private void OnDestroy()
    {
        DestroyMaterials(clubLightMaterials);
        DestroyMaterials(subLightMaterials);
    }

    private static void DestroyMaterials(List<Material> materials)
    {
        foreach (Material material in materials)
            if (material != null)
                Destroy(material);
        materials.Clear();
    }
}
