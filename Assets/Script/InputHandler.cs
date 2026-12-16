using UnityEngine;
using UnityEngine.InputSystem;

public class InputHandler : MonoBehaviour
{
    [SerializeField] BeatClock clock;
    [SerializeField] JudgementSystem judgement;

    InputAction press;

    void OnEnable()
    {
        press = new InputAction("Press", InputActionType.Button, "<Keyboard>/space");
        press.performed += OnPress;
        press.Enable();
    }

    void OnDisable()
    {
        press.performed -= OnPress;
        press.Disable();
    }

    void OnPress(InputAction.CallbackContext ctx)
    {
        if (!clock.IsPlaying) return;
        // 프레임 시각이 아니라 입력이 발생한 시각을 곡 시간으로 바꿔서 넘긴다.
        judgement.OnInput(clock.InputTimeToSongTime(ctx.time));
    }
}
