using System;
using System.Collections.Generic;
using UnityEngine;

// 이미지가 준비되기 전에 쓰는 임시 도형 스프라이트를 코드로 만든다. (6일차에 진짜 이미지로 교체)
// 모두 흰색이고 SpriteRenderer.color로 색을 입힌다. 크기는 1 유닛이라 localScale로 키운다.
public static class PlaceholderArt
{
    const int Size = 64;
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Circle()
    {
        return Get("circle", (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01((1f - d) * Size * 0.5f);
        });
    }

    public static Sprite Ring()
    {
        return Get("ring", (u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float outer = Mathf.Clamp01((1f - d) * Size * 0.5f);
            float inner = Mathf.Clamp01((d - 0.78f) * Size * 0.5f);
            return outer * inner;
        });
    }

    public static Sprite RoundRect()
    {
        return Get("roundrect", (u, v) =>
        {
            const float r = 0.35f;
            float qx = Mathf.Abs(u) - (1f - r);
            float qy = Mathf.Abs(v) - (1f - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            float outside = Mathf.Sqrt(ox * ox + oy * oy);
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            float d = outside + inside - r;          // 둥근 사각형의 부호 있는 거리
            return Mathf.Clamp01(-d * Size * 0.5f);
        });
    }

    // coverage(u, v): u, v는 -1~1, 반환은 0~1 (그 점의 불투명도)
    static Sprite Get(string key, Func<float, float, float> coverage)
    {
        if (cache.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var px = new Color[Size * Size];
        for (int y = 0; y < Size; y++)
        {
            for (int x = 0; x < Size; x++)
            {
                float u = (x + 0.5f) / Size * 2f - 1f;
                float v = (y + 0.5f) / Size * 2f - 1f;
                px[y * Size + x] = new Color(1f, 1f, 1f, coverage(u, v));
            }
        }
        tex.SetPixels(px);
        tex.Apply();

        Sprite s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), Size);
        cache[key] = s;
        return s;
    }
}
