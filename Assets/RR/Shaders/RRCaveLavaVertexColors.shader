Shader "RR/CaveLavaVertexColors"
{
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            struct Attributes { float3 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; };
            Varyings vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.color = input.color;
                return output;
            }
            half4 frag(Varyings input) : SV_Target
            {
                // Flash's ARGB stops are display-space values. Vertex colors do
                // not receive the automatic sRGB texture conversion in Unity.
                half4 color = input.color;
                #ifndef UNITY_COLORSPACE_GAMMA
                color.rgb = SRGBToLinear(color.rgb);
                #endif
                return color;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
