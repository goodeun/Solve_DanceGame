#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 메뉴: Solve/Demo/Create Score Shadow Material
/// Project 창에서 TMP 폰트 에셋(예: LibreFranklin-Black SDF)을 선택하고 실행하면,
/// 포토샵 Drop Shadow(거리 4px, 크기 6px, 각도 -139°)를 TMP Underlay로 정확히 환산한 머티리얼 프리셋을 만들고
/// MasterCanvas 프리펩의 ScoreUI(점수·획득 점수)에 폰트와 프리셋을 연결한다.
///
/// 환산(RATIOS_OFF 기준): 화면 px = Underlay 값 × GradientScale × (글자 크기 / 폰트 에셋 샘플링 크기)
/// </summary>
public static class ScoreFontMenu
{
    private const string MasterCanvasPath = "Assets/2.Model/Prefabs/UI/MasterCanvas.prefab";

    // 포토샵 시안 값
    private const float TargetFontSize = 53.1f;   // 점수 글자 크기(pt ≈ px)
    private const float ShadowDistancePx = 4f;
    private const float ShadowThicknessPx = 3f;  // 번짐 없는 단색 그림자 두께(획·입체 느낌)
    private const int MinPaddingPx = 18;          // 그림자(거리+두께)가 잘리지 않을 아틀라스 여백
    private const float ShadowAngle = -139f;      // 빛이 오는 방향. 그림자는 반대쪽

    [MenuItem("Solve/Demo/Create Score Shadow Material")]
    private static void Create()
    {
        var fontAsset = Selection.activeObject as TMP_FontAsset;
        if (fontAsset == null)
        {
            EditorUtility.DisplayDialog("점수 그림자 머티리얼",
                "Project 창에서 TMP 폰트 에셋(SDF)을 먼저 선택해 주세요.\n\n" +
                "아직 .ttf만 있다면: .ttf 우클릭 > Create > TextMeshPro > Font Asset > SDF 로 먼저 변환하세요.", "확인");
            return;
        }

        Material source = fontAsset.material;
        if (source == null)
        {
            EditorUtility.DisplayDialog("점수 그림자 머티리얼", "이 폰트 에셋에 기본 머티리얼이 없습니다.", "확인");
            return;
        }

        var material = new Material(source) { name = fontAsset.name + " - ScoreShadow" };

        float gradientScale = material.HasProperty("_GradientScale") ? material.GetFloat("_GradientScale") : fontAsset.atlasPadding + 1f;
        float pointSize = fontAsset.faceInfo.pointSize > 0 ? fontAsset.faceInfo.pointSize : 90f;
        // 화면 1px에 해당하는 Underlay 값
        float perPixel = pointSize / (gradientScale * TargetFontSize);

        float rad = ShadowAngle * Mathf.Deg2Rad;
        Vector2 dir = new Vector2(-Mathf.Cos(rad), -Mathf.Sin(rad));   // 그림자 방향(위가 +Y)
        Vector2 offset = dir * ShadowDistancePx * perPixel;

        // 번짐(그라데이션) 없이 딱 떨어지는 단색 그림자
        float dilate = ShadowThicknessPx * perPixel;
        float softness = 0f;

        material.EnableKeyword("UNDERLAY_ON");
        material.EnableKeyword("RATIOS_OFF");   // 위 환산식을 그대로 쓰기 위해 TMP 자동 비율 보정 끔
        material.SetColor("_UnderlayColor", Color.black);
        material.SetFloat("_UnderlayOffsetX", Mathf.Clamp(offset.x, -1f, 1f));
        material.SetFloat("_UnderlayOffsetY", Mathf.Clamp(offset.y, -1f, 1f));
        material.SetFloat("_UnderlayDilate", Mathf.Clamp(dilate, -1f, 1f));
        material.SetFloat("_UnderlaySoftness", Mathf.Clamp01(softness));

        string folder = System.IO.Path.GetDirectoryName(AssetDatabase.GetAssetPath(fontAsset)).Replace('\\', '/');
        string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{material.name}.mat");
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();

        bool linked = LinkToMasterCanvas(fontAsset, material);
        string paddingNote = fontAsset.atlasPadding < MinPaddingPx
            ? $"\n\n주의: 폰트 에셋 Padding이 {fontAsset.atlasPadding}라 그림자가 잘릴 수 있어요. 폰트 에셋의 Generation Settings에서 Padding을 {MinPaddingPx} 이상으로 바꾸고 다시 실행하세요."
            : "";

        Selection.activeObject = material;
        EditorUtility.DisplayDialog("점수 그림자 머티리얼",
            $"만들었어요: {path}\n" +
            $"Underlay  Offset ({offset.x:0.###}, {offset.y:0.###})  Dilate {dilate:0.###}  Softness {softness:0.###}\n" +
            $"(샘플링 {pointSize}pt, GradientScale {gradientScale})\n\n" +
            (linked ? "MasterCanvas의 점수에 폰트와 머티리얼을 연결했어요." : "MasterCanvas에서 ScoreUI를 찾지 못했어요. Score 오브젝트의 ScoreUI에 직접 넣어 주세요.") +
            "\n\n그림자가 너무 진하거나 얇으면 이 머티리얼의 Underlay 값을 직접 조정하면 됩니다." + paddingNote, "확인");
    }

    private static bool LinkToMasterCanvas(TMP_FontAsset fontAsset, Material material)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(MasterCanvasPath);
        if (root == null) return false;
        bool linked = false;
        try
        {
            foreach (ScoreUI ui in root.GetComponentsInChildren<ScoreUI>(true))
            {
                ui.EditorSetFont(fontAsset, material);
                linked = true;
            }
            if (linked) PrefabUtility.SaveAsPrefabAsset(root, MasterCanvasPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return linked;
    }
}
#endif
