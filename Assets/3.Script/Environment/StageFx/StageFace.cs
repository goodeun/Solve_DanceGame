using UnityEngine;

/// <summary>
/// 무대 모델(FBX) 안의 오브젝트(Monitor, Cube.003 등)를 이름으로 찾고,
/// 그 메시 상자에서 카메라를 향한 면(앞면)의 중심·방향·크기를 계산한다.
/// 모델 축(Blender -90도 회전 등)과 상관없이 "화면 쪽 면"에 연출을 붙이기 위한 도우미.
/// </summary>
public struct StageFace
{
    public Vector3 center;   // 면 중심(월드)
    public Vector3 normal;   // 면 바깥 방향(월드, 정규화)
    public Vector3 up;       // 면 위쪽(월드 위와 가장 가까운 축)
    public Vector3 right;    // 면 오른쪽
    public Vector2 size;     // 면 가로·세로(월드)

    public Quaternion FacingRotation => Quaternion.LookRotation(-normal, up); // UI·쿼드가 바깥(카메라)을 보게

    /// <summary>씬에서 이름이 같은 Transform을 찾는다(비활성 포함). root를 주면 그 아래에서만.</summary>
    public static Transform FindByName(string objectName, Transform root = null)
    {
        if (string.IsNullOrEmpty(objectName)) return null;
        if (root != null)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == objectName) return t;
            return null;
        }
        foreach (Transform t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name == objectName) return t;
        return null;
    }

    /// <summary>target의 메시 상자에서 viewer(카메라 위치)를 가장 정면으로 보는 면.</summary>
    public static bool TryGetFacing(Transform target, Vector3 viewer, out StageFace face)
    {
        face = default;
        if (target == null) return false;

        Bounds local;
        var filter = target.GetComponent<MeshFilter>();
        if (filter != null && filter.sharedMesh != null) local = filter.sharedMesh.bounds;
        else
        {
            var skinned = target.GetComponent<SkinnedMeshRenderer>();
            if (skinned == null || skinned.sharedMesh == null) return false;
            local = skinned.sharedMesh.bounds;
        }

        Vector3[] axes = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        float best = float.NegativeInfinity;
        Vector3 bestAxis = Vector3.forward;
        foreach (Vector3 axis in axes)
        {
            Vector3 c = target.TransformPoint(local.center + Vector3.Scale(axis, local.extents));
            Vector3 n = target.TransformDirection(axis).normalized;
            float score = Vector3.Dot(n, (viewer - c).normalized);
            if (score > best) { best = score; bestAxis = axis; }
        }

        face.center = target.TransformPoint(local.center + Vector3.Scale(bestAxis, local.extents));
        face.normal = target.TransformDirection(bestAxis).normalized;

        // 면 위의 두 축 중 월드 위와 가장 가까운 축을 '위'로
        Vector3 a1 = Mathf.Abs(bestAxis.x) > 0.5f ? Vector3.up : Vector3.right;
        Vector3 a2 = Mathf.Abs(bestAxis.z) > 0.5f ? Vector3.up : Vector3.forward;
        if (Mathf.Abs(bestAxis.y) > 0.5f) { a1 = Vector3.right; a2 = Vector3.forward; }
        Vector3 w1 = target.TransformVector(Vector3.Scale(a1, local.size));
        Vector3 w2 = target.TransformVector(Vector3.Scale(a2, local.size));

        Vector3 upVec = Mathf.Abs(Vector3.Dot(w1.normalized, Vector3.up)) >= Mathf.Abs(Vector3.Dot(w2.normalized, Vector3.up)) ? w1 : w2;
        Vector3 sideVec = upVec == w1 ? w2 : w1;
        if (Vector3.Dot(upVec, Vector3.up) < 0f) upVec = -upVec;

        face.up = Vector3.ProjectOnPlane(upVec, face.normal).normalized;
        face.right = Vector3.Cross(face.up, face.normal).normalized; // 바깥에서 봤을 때 오른쪽
        face.size = new Vector2(sideVec.magnitude, upVec.magnitude);
        return face.size.x > 0.0001f && face.size.y > 0.0001f;
    }

    /// <summary>게임 화면 카메라 위치(없으면 원점 앞).</summary>
    public static Vector3 ViewerPosition()
    {
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : new Vector3(0f, 5f, -15f);
    }
}
