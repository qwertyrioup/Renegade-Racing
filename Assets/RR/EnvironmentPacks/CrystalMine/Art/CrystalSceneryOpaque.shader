Shader "RR/CrystalMineOpaqueScenery"
{
    Properties { [MainTexture] _MainTex("Sprite",2D)="white"{} }
    SubShader
    {
        Tags { "RenderType"="TransparentCutout" "Queue"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Cull Off
        ZWrite Off
        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 positionOS:POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            struct Output { float4 positionCS:SV_POSITION; float2 uv:TEXCOORD0; float4 color:COLOR; };
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            Output vert(Input v)
            {
                Output o; o.positionCS=TransformObjectToHClip(v.positionOS);
                o.uv=v.uv; o.color=v.color; return o;
            }
            half4 frag(Output i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                // Preserve the authored openings; visible rock is completely opaque.
                clip(c.a-.15);
                return half4(c.rgb*i.color.rgb,1);
            }
            ENDHLSL
        }
    }
}
