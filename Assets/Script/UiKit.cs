using UnityEngine;
using UnityEngine.UI;

// uGUI(Canvas) 요소를 코드로 만드는 작은 도구 모음. HUD와 ResultScreen이 쓴다.
// 프리팹 없이 코드만으로 화면을 만들기 위한 것이라, 6일차에 디자인을 입힐 때는 이 부분을 프리팹으로 바꿔도 된다.
public static class UiKit
{
    static Font font;

    public static Font DefaultFont
{
    get
    {
        if (font == null)
        {
            font = Resources.Load<Font>("Fonts/Galmuri11");   // Assets/Resources/Fonts/Galmuri11.ttf
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(
                    new[] { "Malgun Gothic", "맑은 고딕", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Arial" }, 32);
                if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            }
        }
        return font;
    }
}
    // 1920x1080 기준으로 화면 크기에 맞춰 늘어나는 오버레이 캔버스
    public static Canvas CreateCanvas(string name, int sortingOrder)
    {
        var go = new GameObject(name);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        return canvas;
    }

    public static RectTransform Rect(Transform parent, string name,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPos, Vector2 sizeDelta)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.pivot = pivot;
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;
        return rt;
    }

    // 한 점에 고정된 크기의 요소
    public static RectTransform Fixed(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        return Rect(parent, name, anchor, anchor, pivot, pos, size);
    }

    // 부모를 가득 채우는 요소 (inset만큼 안쪽으로)
    public static RectTransform Fill(Transform parent, string name, float inset = 0f)
    {
        var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        rt.offsetMin = new Vector2(inset, inset);
        rt.offsetMax = new Vector2(-inset, -inset);
        return rt;
    }

    // 한 오브젝트에는 Image나 Text 중 하나만 붙일 수 있다 (둘 다 Graphic이라서)
    public static Image Panel(RectTransform rt, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    public static Text Label(RectTransform rt, string text, int fontSize, TextAnchor align, Color color, bool outline = true)
    {
        var t = rt.gameObject.AddComponent<Text>();
        t.font = DefaultFont;
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        t.supportRichText = false;

        if (outline)
        {
            var o = rt.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.6f);
            o.effectDistance = new Vector2(2f, -2f);
        }
        return t;
    }
}
