using UnityEngine;
/// <summary>
/// 대상(회전하는 무대 등)을 위치·회전만 따라간다. 대상의 비균일 스케일을 물려받지 않아 글씨·화면이 찌그러지지 않는다.
/// </summary>
public class RigidFollow : MonoBehaviour
{
    private Transform target;
    private Vector3 localPosition;
    private Quaternion localRotation;

    public void Bind(Transform followTarget)
    {
        target = followTarget;
        Quaternion inv = Quaternion.Inverse(target.rotation);
        localPosition = inv * (transform.position - target.position);
        localRotation = inv * transform.rotation;
    }

    private void LateUpdate()
    {
        if (target == null) return;
        transform.SetPositionAndRotation(target.position + target.rotation * localPosition, target.rotation * localRotation);
    }
}
