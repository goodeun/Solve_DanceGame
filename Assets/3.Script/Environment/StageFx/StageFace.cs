using System.Collections.Generic;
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
        face.right = Vector3.Cross(face.normal, face.up).normalized; // 바깥(관객)에서 봤을 때 오른쪽
        face.size = new Vector2(sideVec.magnitude, upVec.magnitude);
        return face.size.x > 0.0001f && face.size.y > 0.0001f;
    }

    /// <summary>
    /// 상자 근사 대신 실제 메시에서 카메라를 향한 앞면 삼각형만 골라낸다(사선·경사진 면도 정확히).
    /// faceMesh는 target의 로컬 좌표(그대로 target의 자식으로 두면 딱 붙고 같이 움직인다), offset만큼 바깥으로 띄운다.
    /// uv는 앞면을 감싸는 사각형 기준(관객이 볼 때 왼쪽 아래 0,0). face에는 그 사각형의 중심·크기·방향이 들어간다.
    /// 메시가 Read/Write 꺼져 있으면 false(→ TryGetFacing 상자 근사를 쓰면 된다).
    /// </summary>
    public static bool TryBuildFrontFace(Transform target, Vector3 viewer, float offset, out Mesh faceMesh, out StageFace face)
        => TryBuildFrontFace(target, viewer, offset, false, out faceMesh, out face);

    /// <param name="largestPlane">
    /// true면 앞을 향한 평면들(깊이별로 묶음) 중 가장 넓은 평면을 고른다. 모니터처럼 테두리(베젤)가 화면보다 살짝 튀어나온 모델에서
    /// 테두리 대신 안쪽 화면에 맞추기 위함. false면 가장 바깥 평면.
    /// </param>
    public static bool TryBuildFrontFace(Transform target, Vector3 viewer, float offset, bool largestPlane, out Mesh faceMesh, out StageFace face)
    {
        faceMesh = null;
        face = default;
        if (target == null || !TryGetFacing(target, viewer, out StageFace box)) return false;

        Mesh mesh = null;
        var filter = target.GetComponent<MeshFilter>();
        if (filter != null) mesh = filter.sharedMesh;
        if (mesh == null || !mesh.isReadable) return false;

        Vector3[] verts = mesh.vertices;
        int[] tris = mesh.triangles;
        var picked = new List<int>();
        float bestPlane = float.NegativeInfinity;
        var planeOf = new List<float>();

        // 1) 상자 앞면 방향과 거의 같은 방향의 삼각형
        for (int i = 0; i < tris.Length; i += 3)
        {
            Vector3 a = target.TransformPoint(verts[tris[i]]);
            Vector3 b = target.TransformPoint(verts[tris[i + 1]]);
            Vector3 c = target.TransformPoint(verts[tris[i + 2]]);
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-12f) continue;
            n.Normalize();
            if (Vector3.Dot(n, box.normal) < 0.8f) continue;
            float plane = Vector3.Dot((a + b + c) / 3f, box.normal);
            picked.Add(i);
            planeOf.Add(plane);
            bestPlane = Mathf.Max(bestPlane, plane);
        }
        if (picked.Count == 0) return false;

        // 2) 그중 가장 바깥 평면(앞면)만. 두께의 일부 이내면 같은 면으로 본다.
        float thickness = Mathf.Max(0.0001f, (target.TransformVector(mesh.bounds.size)).magnitude * 0.02f);

        float chosenPlane = bestPlane;
        // 베젤과 화면의 깊이 차가 작아도 나뉘도록 묶음 기준은 촘촘하게
        float clusterTolerance = thickness * 0.15f;
        if (largestPlane)
        {
            // 깊이가 비슷한 삼각형끼리 묶어 넓이를 더하고, 가장 넓은 묶음의 깊이를 고른다.
            var clusters = new List<(float plane, float area)>();
            for (int k = 0; k < picked.Count; k++)
            {
                int i = picked[k];
                Vector3 a = target.TransformPoint(verts[tris[i]]);
                Vector3 b = target.TransformPoint(verts[tris[i + 1]]);
                Vector3 c = target.TransformPoint(verts[tris[i + 2]]);
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                int found = -1;
                for (int m = 0; m < clusters.Count; m++)
                    if (Mathf.Abs(clusters[m].plane - planeOf[k]) <= clusterTolerance) { found = m; break; }
                if (found < 0) clusters.Add((planeOf[k], area));
                else clusters[found] = (clusters[found].plane, clusters[found].area + area);
            }
            float bestArea = -1f;
            foreach (var cl in clusters)
                if (cl.area > bestArea) { bestArea = cl.area; chosenPlane = cl.plane; }
        }

        var front = new List<int>();
        Vector3 normalSum = Vector3.zero;
        for (int k = 0; k < picked.Count; k++)
        {
            if (largestPlane ? Mathf.Abs(planeOf[k] - chosenPlane) > clusterTolerance : planeOf[k] < bestPlane - thickness) continue;
            int i = picked[k];
            front.Add(i);
            Vector3 a = target.TransformPoint(verts[tris[i]]);
            Vector3 b = target.TransformPoint(verts[tris[i + 1]]);
            Vector3 c = target.TransformPoint(verts[tris[i + 2]]);
            normalSum += Vector3.Cross(b - a, c - a); // 넓이 가중
        }

        Vector3 normal = normalSum.normalized;
        Vector3 up = Vector3.ProjectOnPlane(Vector3.up, normal);
        if (up.sqrMagnitude < 1e-6f) up = Vector3.ProjectOnPlane(box.up, normal);
        up.Normalize();
        Vector3 right = Vector3.Cross(normal, up).normalized; // 관객(바깥)에서 봤을 때 오른쪽

        // 3) 앞면 범위(면 위 2D 사각형)
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (int i in front)
            for (int j = 0; j < 3; j++)
            {
                Vector3 w = target.TransformPoint(verts[tris[i + j]]);
                var p = new Vector2(Vector3.Dot(w, right), Vector3.Dot(w, up));
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
        Vector2 size = max - min;
        if (size.x < 1e-5f || size.y < 1e-5f) return false;

        // 4) 메시(target 로컬). 바깥으로 offset만큼 띄운다.
        Vector3 localOffset = target.InverseTransformVector(normal * offset);
        var outVerts = new List<Vector3>();
        var outUv = new List<Vector2>();
        var outTris = new List<int>();
        foreach (int i in front)
            for (int j = 0; j < 3; j++)
            {
                Vector3 lv = verts[tris[i + j]];
                Vector3 w = target.TransformPoint(lv);
                outVerts.Add(lv + localOffset);
                outUv.Add(new Vector2((Vector3.Dot(w, right) - min.x) / size.x, (Vector3.Dot(w, up) - min.y) / size.y));
                outTris.Add(outVerts.Count - 1);
            }

        faceMesh = new Mesh { name = target.name + "_FrontFace" };
        faceMesh.SetVertices(outVerts);
        faceMesh.SetUVs(0, outUv);
        faceMesh.SetTriangles(outTris, 0);
        faceMesh.RecalculateNormals();
        faceMesh.RecalculateBounds();

        // right·up·normal은 서로 직교하는 단위 벡터라 좌표를 그대로 합치면 월드 위치가 된다.
        Vector2 mid = (min + max) * 0.5f;
        float depth = float.NegativeInfinity;
        foreach (int i in front)
            for (int j = 0; j < 3; j++)
                depth = Mathf.Max(depth, Vector3.Dot(target.TransformPoint(verts[tris[i + j]]), normal));
        face.normal = normal;
        face.up = up;
        face.right = right;
        face.size = size;
        face.center = right * mid.x + up * mid.y + normal * depth;
        return true;
    }

    /// <summary>게임 화면 카메라 위치(없으면 원점 앞).</summary>
    public static Vector3 ViewerPosition()
    {
        Camera cam = Camera.main;
        return cam != null ? cam.transform.position : new Vector3(0f, 5f, -15f);
    }
}
