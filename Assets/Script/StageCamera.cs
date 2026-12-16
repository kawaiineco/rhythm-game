using UnityEngine;

// 카메라를 2.5D 시점으로 맞추고, 화면 흔들림(Shake)과 박자 맞춤 줌(Punch)을 맡는다.
// Main Camera에 붙인다.
[RequireComponent(typeof(Camera))]
public class StageCamera : MonoBehaviour
{
    [SerializeField] Vector3 position = new Vector3(0f, 1.6f, -11f);
    [SerializeField] Vector3 lookAt = new Vector3(0f, 0.2f, 0f);
    [SerializeField, Range(10f, 60f)] float fieldOfView = 30f;
    [SerializeField] Color background = new Color(0.17f, 0.11f, 0.10f);

    [Header("연출")]
    [Tooltip("Punch가 원래대로 돌아오는 속도 (클수록 빠름)")]
    [SerializeField] float punchRecover = 14f;

    Camera cam;
    Vector3 basePosition;
    float shakeAmplitude, shakeDuration, shakeTime;
    float punch;
    float noiseSeed;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = fieldOfView;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = background;

        transform.position = position;
        transform.LookAt(lookAt);
        basePosition = transform.position;
        noiseSeed = Random.value * 100f;
    }

    // 화면을 amplitude(유닛)만큼 duration(초) 동안 흔든다. 점점 약해진다.
    public void Shake(float amplitude, float duration)
    {
        if (amplitude < shakeAmplitude * (1f - shakeTime / Mathf.Max(shakeDuration, 0.0001f))) return;   // 더 센 흔들림이 진행 중이면 무시
        shakeAmplitude = amplitude;
        shakeDuration = Mathf.Max(duration, 0.01f);
        shakeTime = 0f;
    }

    // 화각을 degrees만큼 순간적으로 줄였다가(확대) 되돌린다. 박자마다 쿵 하는 느낌.
    public void Punch(float degrees)
    {
        punch = Mathf.Max(punch, degrees);
    }

    void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;

        // 흔들림: 부드러운 퍼린 노이즈로 오른쪽/위쪽 방향 이동. 시간이 갈수록 선형으로 약해진다.
        Vector3 offset = Vector3.zero;
        if (shakeTime < shakeDuration)
        {
            shakeTime += dt;
            float fade = 1f - Mathf.Clamp01(shakeTime / shakeDuration);
            float t = Time.unscaledTime * 38f;
            float nx = Mathf.PerlinNoise(noiseSeed, t) * 2f - 1f;
            float ny = Mathf.PerlinNoise(noiseSeed + 50f, t) * 2f - 1f;
            offset = (transform.right * nx + transform.up * ny) * (shakeAmplitude * fade);
        }
        transform.position = basePosition + offset;

        // 줌: 지수로 줄어든다
        punch *= Mathf.Exp(-punchRecover * dt);
        cam.fieldOfView = fieldOfView - punch;
    }
}