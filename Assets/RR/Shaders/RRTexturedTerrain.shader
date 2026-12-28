Shader "RR/TexturedTerrain"
{
    Properties
    {
        [MainTexture] _MainTex ("Terrain Texture", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1,1,1,1)
        _BusPanel ("Bus lettering panel", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            Tags { "LightMode" = "Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor;
                float4 _MainTex_ST;
                float _BusPanel;
            CBUFFER_END
            Output vert(Input v)
            {
                Output o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv * _MainTex_ST.xy + _MainTex_ST.zw;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float2 uv = i.uv;
                // The bus's blue panel is uniform horizontally, so sample a clear part of
                // the same row where its sponsor lettering would otherwise appear.
                if (_BusPanel > .5 && uv.x > .334 && uv.x < .795 && uv.y > .596 && uv.y < .734)
                    uv.x = .87;
                return SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,uv) * _BaseColor;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
