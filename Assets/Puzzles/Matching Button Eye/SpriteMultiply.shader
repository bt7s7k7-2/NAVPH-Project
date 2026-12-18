Shader "Snitches/Sprite Multiply"
{
    Properties
    {
        _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.63
        [Toggle] _UseTextureAlpha ("Use Texture Alpha", Float) = 0
        [HideInInspector] _RendererColor ("RendererColor", Color) = (1, 1, 1, 1)
        [HideInInspector] _AlphaTex ("External Alpha", 2D) = "white" {}
        [HideInInspector] _EnableExternalAlpha ("Enable External Alpha", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "RenderType" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Blend DstColor Zero, Zero One
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            HLSLPROGRAM
            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            #pragma vertex MultiplyVertex
            #pragma fragment MultiplyFragment

            struct Attributes
            {
                COMMON_2D_INPUTS
                half4 color : COLOR;
                UNITY_SKINNED_VERTEX_INPUTS
            };

            struct Varyings
            {
                COMMON_2D_OUTPUTS
                half4 color : COLOR;
            };

            #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/2DCommon.hlsl"

            #pragma multi_compile_instancing
            #pragma multi_compile _ DEBUG_DISPLAY SKINNED_SPRITE

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Opacity;
                float _UseTextureAlpha;
            CBUFFER_END

            Varyings MultiplyVertex(Attributes input)
            {
                UNITY_SKINNED_VERTEX_COMPUTE(input);
                SetUpSpriteInstanceProperties();
                input.positionOS = UnityFlipSprite(input.positionOS, unity_SpriteProps.xy);

                Varyings o = CommonUnlitVertex(input);
                o.color = input.color * _Color * unity_SpriteColor;
                return o;
            }

            half4 MultiplyFragment(Varyings input) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv);
                float3 src = tex.rgb * input.color.rgb;
                float texA = _UseTextureAlpha > 0.5 ? tex.a : 1.0;
                float a = saturate(texA * input.color.a * _Opacity);

                #if !defined(UNITY_COLORSPACE_GAMMA)
                    float3 srcSrgb = LinearToSRGB(src);
                    float3 factorSrgb = lerp(float3(1.0, 1.0, 1.0), srcSrgb, a);
                    float3 factor = SRGBToLinear(factorSrgb);
                #else
                    float3 factor = lerp(float3(1.0, 1.0, 1.0), src, a);
                #endif

                return half4(factor, 1.0);
            }
            ENDHLSL
        }
    }
}
