using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(SpriteRenderer))]
public class BackgroundFit : MonoBehaviour
{
    [Header("대상")]
    public Camera cam;                         // 비우면 Camera.main

    [Header("배치")]
    [Tooltip("카메라에서 배경까지의 거리. 캐릭터(z=0)보다 뒤여야 한다. 카메라가 z=-11이면 20 정도.")]
    public float distance = 20f;
    [Tooltip("시야보다 얼마나 크게 둘지. 1.12 = 12% 여유 (흔들림/Punch 대비)")]
    [Range(1.0f, 1.4f)] public float margin = 1.12f;
    [Tooltip("월드 단위 오프셋(화면 평면 기준). 카운터 높이를 벨트에 맞출 때 조절.")]
    public Vector2 offset = Vector2.zero;
    public int sortingOrder = -100;

    [Header("도트 선명도")]
    [Tooltip("켜면 최종 화면 픽셀 크기에 맞춰 배경 한 칸(도트)이 정수 픽셀이 되도록 배율을 스냅한다.")]
    public bool snapToIntegerPixels = false;

    SpriteRenderer sr;
    Vector3 anchorPos;
    Quaternion anchorRot;
    bool anchored;

    void OnEnable()
    {
        sr = GetComponent<SpriteRenderer>();
        anchored = false;
        if (!Application.isPlaying) Refresh();
    }

    void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        anchored = false;
    }

    void LateUpdate() { Refresh(); }

    void OnValidate()
    {
        if (!isActiveAndEnabled) return;
        anchored = false;
        Refresh();
    }

    void Refresh()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;

        sr.sortingOrder = sortingOrder;

        if (!Application.isPlaying || !anchored)
        {
            anchorPos = cam.transform.position;
            anchorRot = cam.transform.rotation;
            anchored = true;
        }

        float viewH, viewW;
        if (cam.orthographic)
        {
            viewH = cam.orthographicSize * 2f;
            viewW = viewH * cam.aspect;
        }
        else
        {
            viewH = 2f * distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            viewW = viewH * cam.aspect;
        }

        Vector2 sz = sr.sprite.bounds.size;          // scale 1일 때 월드 크기
        float scale = Mathf.Max(viewW * margin / sz.x, viewH * margin / sz.y);

        if (snapToIntegerPixels)
        {
            float ppu = sr.sprite.pixelsPerUnit;
            float screenPxPerWorld = Screen.height / viewH;
            float dotScreenPx = scale / ppu * screenPxPerWorld;
            if (dotScreenPx >= 1f)
                scale *= Mathf.Ceil(dotScreenPx) / dotScreenPx;
        }

        Vector3 fwd = anchorRot * Vector3.forward;
        Vector3 right = anchorRot * Vector3.right;
        Vector3 up = anchorRot * Vector3.up;

        transform.SetPositionAndRotation(
            anchorPos + fwd * distance + right * offset.x + up * offset.y,
            anchorRot);
        transform.localScale = new Vector3(scale, scale, 1f);
    }

    [ContextMenu("텍스처 설정 점검 (Point/무압축)")]
    void CheckTexture()
    {
        var s = GetComponent<SpriteRenderer>().sprite;
        if (s == null) { Debug.LogWarning("[BackgroundFit] 스프라이트가 없습니다."); return; }
        var t = s.texture;
        if (t.filterMode != FilterMode.Point)
            Debug.LogWarning($"[BackgroundFit] Filter Mode가 {t.filterMode}입니다. Point로 바꾸세요(도트가 번짐).");
        else
            Debug.Log("[BackgroundFit] Filter Mode = Point ✔");
        Debug.Log($"[BackgroundFit] 텍스처 {t.width}x{t.height}, PPU {s.pixelsPerUnit}. " +
                  "Compression은 Inspector에서 None인지 확인하세요.");
    }
}
