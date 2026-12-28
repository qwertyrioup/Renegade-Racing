Shader "RR/QuarryGroundPreview"
{
 Properties
 {
  _Rock("Rock",2D)="white"{}
  _Soil("Soil",2D)="white"{}
  _RoadHeight("Road height",2D)="black"{}
  _HeightBounds("Height bounds",Vector)=(0,350,0,0)
  _SoilTint("Soil tint",Color)=(.38,.32,.28,1)
  _Depth("Soil depth",Vector)=(.14,.25,0,0)
  _SoilScale("Soil scale",Float)=.8
  _SoilStrength("Soil strength",Float)=1
  _Gravel("Gravel",Float)=0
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
   float4 _HeightBounds,_SoilTint,_Depth;float _SoilScale,_SoilStrength,_Gravel;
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
    float coarse=noise(i.world*2.7);
    float fine=noise(i.world*18.0);
    // A thin irregular soil layer grows into stone; there is no separate ribbon mesh.
    float seam=_Depth.x+coarse*_Depth.y+(fine-.5)*.065;
    float soil=(1-smoothstep(seam-.07,seam+.12,depth))*_SoilStrength;
    float2 rockUV=i.world*.23;
    rockUV+=float2(noise(i.world*.19),noise(i.world*.19+13))*.15;
    half3 rock=SAMPLE_TEXTURE2D(_Rock,sampler_Rock,rockUV).rgb;
    // Equal scale on both axes: a narrow sampled row extrudes into wood-like columns.
    float2 dirtUV=i.world*_SoilScale;
    half3 dirt=SAMPLE_TEXTURE2D(_Soil,sampler_Soil,dirtUV).rgb*_SoilTint.rgb;
    dirt*=.92+fine*.13; dirt=lerp(dirt,rock,smoothstep(.52,.72,noise(i.world*13))*_Gravel);
    half3 c=lerp(rock,dirt,soil);
    // Small soil pockets around the exposed boundary bind the two materials visually.
    float pockets=(1-smoothstep(.48,.70,coarse))*saturate(1-depth/1.1)*.24;
    c=lerp(c,dirt,pockets*(1-soil));
    return half4(c,1);
   }
   ENDHLSL
  }
 }
}

