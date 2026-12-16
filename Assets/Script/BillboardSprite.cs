using UnityEngine;

public enum BillboardMode
{
    Spherical,     // 카메라 위치를 똑바로 본다 (모든 축 회전)
    Cylindrical,   // 세로축(Y)만 돌려 카메라를 본다. 서 있는 스프라이트용
    ViewAligned    // 카메라와 같은 회전을 복사한다. 원근 화면 가장자리에서도 화면과 평행
}

// 스프라이트가 카메라를 향하게 하는 빌보드. 2.5D(원근 카메라 + 스프라이트)의 핵심 부분이다.
//
// 방향 계산: 바라볼 방향 f와 위쪽 힌트 up으로 직교 기저를 만든다.
//   f = 정규화(대상 - 카메라)          스프라이트의 +Z (앞쪽이 카메라 반대로 향한다)
//   r = 정규화(up × f)                 스프라이트의 +X
//   u = f × r                          스프라이트의 +Y
// 이 세 벡터를 열로 둔 회전 행렬이 곧 스프라이트의 회전이다.
//   Spherical   : up = 카메라의 up      -> 스프라이트가 화면에 똑바로 서되, 카메라 위치를 정면으로 본다
//   Cylindrical : f의 Y를 0으로 눌러서 수평 방향만 쓰고 up = 월드 위쪽 -> 스프라이트가 늘 수직으로 선다
public class BillboardSprite : MonoBehaviour
{
    [SerializeField] BillboardMode mode = BillboardMode.Cylindrical;
    public BillboardMode Mode { get => mode; set => mode = value; }

    Camera cam;

    void LateUpdate()
    {
        if (cam == null)
        {
            cam = Camera.main;
            if (cam == null) return;
        }

        Transform c = cam.transform;

        switch (mode)
        {
            case BillboardMode.ViewAligned:
                transform.rotation = c.rotation;
                break;

            case BillboardMode.Spherical:
                transform.rotation = Face(transform.position - c.position, c.up);
                break;

            case BillboardMode.Cylindrical:
                Vector3 flat = transform.position - c.position;
                flat.y = 0f;
                transform.rotation = Face(flat, Vector3.up);
                break;
        }
    }

    // forward 방향을 바라보고 upHint 쪽이 위가 되는 회전. 직교 기저를 직접 만들어 행렬에서 회전을 꺼낸다.
    static Quaternion Face(Vector3 forward, Vector3 upHint)
    {
        if (forward.sqrMagnitude < 1e-8f) return Quaternion.identity;
        Vector3 f = forward.normalized;

        Vector3 r = Vector3.Cross(upHint, f);
        if (r.sqrMagnitude < 1e-8f)                 // 정확히 위/아래를 볼 때 기저가 무너지는 경우
            r = Vector3.Cross(Vector3.forward, f);
        r.Normalize();

        Vector3 u = Vector3.Cross(f, r);

        var m = Matrix4x4.identity;
        m.SetColumn(0, r);
        m.SetColumn(1, u);
        m.SetColumn(2, f);
        return m.rotation;
    }
}
