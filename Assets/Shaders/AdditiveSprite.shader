// 가산(additive) 혼합 스프라이트 셰이더. URP용 Unlit.
//
// 최종 색 = 원래 화면 색 + (텍스처 색 × 정점 색 × Intensity) × 알파
// 겹칠수록 밝아져서 불꽃·빛·링 같은 "빛나는" 효과에 쓴다. 어두운 배경에서 잘 보인다.
// 밝은 배경에서는 더해도 거의 흰색이라 안 보이므로, _DstBlend를 OneMinusSrcAlpha로 바꾸면
// 일반 알파 혼합으로 동작한다 (EffectManager의 Additive 체크로 전환).
//
// SpriteRenderer.color는 정점 색으로 들어오므로 _Color와 곱해진다.
Shader "SushiBeat/AdditiveSprite"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity", Range(0, 4)) = 1.5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (One = 가산)", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
            "IgnoreProjector" = "True"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Blend SrcAlpha [_DstBlend]
        ZWrite Off
        Cull Off

        Pass
        {
            Name "Unlit"

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half4 _Color;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                output.color = input.color * _Color;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                half4 c = tex * input.color;
                c.rgb *= _Intensity;
                return c;
            }
            ENDHLSL
        }
    }
}
