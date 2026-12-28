Shader "RR/SourceVectorFill"
{
    Properties
    {
        _Stop0 ("First source ARGB", Vector) = (1,1,1,1)
        _Stop1 ("Second source ARGB", Vector) = (1,1,1,1)
        _Stop2 ("Third source ARGB", Vector) = (1,1,1,1)
        _Ratios ("Source ratios / 255", Vector) = (0,1,1,0)
        _StopCount ("Source stop count", Float) = 1
    }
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
            struct Input { float3 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Stop0, _Stop1, _Stop2, _Ratios;
                float _StopCount;
            CBUFFER_END
            Output vert(Input v)
            {
                Output o;
                o.positionCS = TransformObjectToHClip(v.positionOS);
                o.uv = v.uv;
                return o;
            }
            half4 frag(Output i) : SV_Target
            {
                float t = i.uv.x;
                half4 c = _Stop0;
                if (_StopCount > 1)
                    c = lerp(_Stop0, _Stop1, saturate((t - _Ratios.x) / max(.00001, _Ratios.y - _Ratios.x)));
                if (_StopCount > 2 && t > _Ratios.y)
                    c = lerp(_Stop1, _Stop2, saturate((t - _Ratios.y) / max(.00001, _Ratios.z - _Ratios.y)));
                #ifndef UNITY_COLORSPACE_GAMMA
                c.rgb = SRGBToLinear(c.rgb);
                #endif
                return c;
            }
            ENDHLSL
        }
    }
    Fallback "Sprites/Default"
}
