Shader "RR/MudQuarryTerrain"
{
 Properties
 {
  [MainTexture] _MainTex("Terrain",2D)="white"{}
  [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
  _Saturation("Saturation",Range(0,1))=1
  _Contrast("Contrast",Range(0,1))=1
  _TextureScale("Texture scale",Float)=1
 }
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
  Blend SrcAlpha OneMinusSrcAlpha
  ZWrite Off Cull Off
  Pass
  {
   Tags{"LightMode"="Universal2D"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct A{float3 p:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
   TEXTURE2D(_MainTex);SAMPLER(sampler_MainTex);
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseColor;float _Saturation,_Contrast,_TextureScale;
   CBUFFER_END
   V vert(A a){V v;v.p=TransformObjectToHClip(a.p);v.uv=a.uv*_TextureScale;return v;}
   half4 frag(V i):SV_Target
   {
    half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv)*_BaseColor;
    half grey=dot(c.rgb,half3(.2126,.7152,.0722));
    c.rgb=lerp(grey.xxx,c.rgb,_Saturation);
    c.rgb=(c.rgb-.42)*_Contrast+.42;
    return c;
   }
   ENDHLSL
  }
 }
}
