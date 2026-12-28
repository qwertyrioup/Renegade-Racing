Shader "RR/AlignedVehicleBody"
{
    Properties
    {
        _MainTex ("Body", 2D) = "white" {}
        _Saturation ("Saturation", Range(0, 1.5)) = 1
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "RenderPipeline"="UniversalPipeline"
        }

        Pass
        {
            Tags { "LightMode"="Universal2D" }

            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _Saturation;
            CBUFFER_END

            struct Input
            {
                float3 vertex : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            struct Output
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
            };

            Output Vert(Input i)
            {
                Output o;
                o.vertex = TransformObjectToHClip(i.vertex);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                half4 col = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;

                half luminance = dot(col.rgb, half3(0.299, 0.587, 0.114));
                half3 gray = half3(luminance, luminance, luminance);

                col.rgb = lerp(gray, col.rgb, _Saturation);

                return col;
            }
            ENDHLSL
        }
    }
}