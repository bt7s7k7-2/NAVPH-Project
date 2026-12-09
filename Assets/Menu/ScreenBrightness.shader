// Darkens or brightens everything drawn before it, used by the brightness setting
Shader "Snitches/Screen Brightness"
{
    Properties
    {
        // Not used, but UI images always set it
        [HideInInspector] _MainTex ("Texture", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "IgnoreProjector" = "True" "RenderType" = "Transparent" }
        Cull Off
        ZWrite Off
        ZTest Always
        // The result is 2 * output * screen, so an output of 0.5 keeps the picture as it is
        Blend DstColor SrcColor

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _ScreenBrightness;

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            half4 frag(float4 position : SV_POSITION) : SV_Target
            {
                // Not set yet, for example in the editor, means normal brightness
                float brightness = _ScreenBrightness > 0.0 ? _ScreenBrightness : 1.0;
                return half4(brightness.xxx * 0.5, 1.0);
            }
            ENDCG
        }
    }
}
