using UnityEngine;

public struct Ballistic
{
    public Vector3 position;
    public Vector3 velocity;
    public float gravity;
    public float drag;

    public void Step(float dt)
    {
        velocity.y -= gravity * dt;
        velocity -= velocity * (drag * dt);
        position += velocity * dt;
    }

    public static float AnalyticY(float y0, float vy0, float g, float t)
    {
        return y0 + vy0 * t - 0.5f * g * t * t;
    }

    public static string Report(float vy0, float g, float dt, float t)
    {
        var b = new Ballistic { position = Vector3.zero, velocity = new Vector3(0f, vy0, 0f), gravity = g, drag = 0f };
        int steps = Mathf.RoundToInt(t / dt);
        for (int i = 0; i < steps; i++) b.Step(dt);

        float simulated = steps * dt;
        float exact = AnalyticY(0f, vy0, g, simulated);
        return $"오일러 dt={dt * 1000f:0.0}ms, {simulated:0.00}초 후 높이: 적분 {b.position.y:0.0000}, 정확값 {exact:0.0000}, 오차 {b.position.y - exact:0.0000}";
    }
}
