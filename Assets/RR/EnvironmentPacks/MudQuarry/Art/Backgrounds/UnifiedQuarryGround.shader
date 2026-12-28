Shader "RR/UnifiedQuarryGround"
{
 Properties
 {
  _Rock("Rock",2D)="white"{}
  _Soil("Soil",2D)="white"{}
  _RoadHeight("Road height",2D)="black"{}
  _HeightBounds("Height bounds",Vector)=(0,350,0,0)
 }
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Cull Off ZWrite Off
  Pass
  {
   Tags{"LightMode"="Universal2D"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_Rock);SAMPLER(sampler_Rock);
   TEXTURE2D(_Soil);SAMPLER(sampler_Soil);
   TEXTURE2D(_RoadHeight);SAMPLER(sampler_RoadHeight);
   CBUFFER_START(UnityPerMaterial)
   float4 _HeightBounds;
   CBUFFER_END
   struct A{float3 p:POSITION;};
   struct V{float4 p:SV_POSITION;float2 world:TEXCOORD0;};
   V vert(A a){V v;float3 w=TransformObjectToWorld(a.p);v.p=TransformWorldToHClip(w);v.world=w.xy;return v;}
   float hash(float2 p){return frac(sin(dot(p,float2(127.1,311.7)))*43758.5453);}
   float noise(float2 p){float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);}
   half4 frag(V i):SV_Target
   {
    float road=SAMPLE_TEXTURE2D(_RoadHeight,sampler_RoadHeight,float2(saturate((i.world.x-_HeightBounds.x)/_HeightBounds.y),.5)).r;
    float depth=max(0,road-i.world.y);
    // Approved image 3: one painted earth-to-bedrock cross section follows the
    // authored road. Its first row meets the physical road with no visual gap.
    float variation=noise(float2(i.world.x*.19,0));
    float paintedDepth=depth/(4.5+(variation-.5)*.45);
    float2 earthUV=float2(i.world.x/13.5,1-saturate(paintedDepth));
    half3 earth=SAMPLE_TEXTURE2D(_Soil,sampler_Soil,earthUV).rgb;
    float2 rockUV=i.world*.23;
    rockUV+=float2(noise(i.world*.19),noise(i.world*.19+13))*.15;
    half3 rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,rockUV).rgb;
    // Continue very deep cliff faces without stretching the texture's last row.
    half3 c=lerp(earth,rock,smoothstep(4.05,5.0,depth));
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}
