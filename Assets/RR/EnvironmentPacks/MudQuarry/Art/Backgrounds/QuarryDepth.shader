Shader "RR/MudQuarryDepth"
{
    Properties
    {
        [PerRendererData] _MainTex("Illustration",2D)="white"{}
        _RemoveWhite("White matte",Float)=0
        _RemoveSky("Industrial sky",Float)=0
    }
    SubShader
    {
        Tags {"Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline"}
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        Pass
        {
            Tags {"LightMode"="Universal2D"}
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A{float3 p:POSITION;float2 uv:TEXCOORD0;};
            struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float _RemoveWhite,_RemoveSky;
            CBUFFER_END
            V vert(A a){V v;v.p=TransformObjectToHClip(a.p);v.uv=a.uv;return v;}
            half4 frag(V i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                if(_RemoveWhite>.5 && i.uv.y>.74)clip(.95-min(c.r,min(c.g,c.b)));
                if(_RemoveSky>.5 && i.uv.y>.57)
                {
                    float sky=smoothstep(.05,.16,c.b-c.r)*smoothstep(.03,.10,c.g-c.r);
                    float white=smoothstep(.83,.98,min(c.r,min(c.g,c.b)));
                    c.a*=1-max(sky,white);
                }
                clip(c.a-.04);return c;
            }
            ENDHLSL
        }
    }
}
