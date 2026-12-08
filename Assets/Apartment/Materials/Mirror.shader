Shader "Apartment/Planar Mirror"
{
 Properties{_BaseMap("Reflection",2D)="black"{} _Dirt("Dirt",2D)="white"{} _DeathDistortion("Death distortion",Range(0,1))=0}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque"}
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);TEXTURE2D(_Dirt);SAMPLER(sampler_Dirt);
   float4x4 _ReflectionVP;
   float _DeathDistortion;
   struct A{float4 position:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 position:SV_POSITION;float4 reflection:TEXCOORD0;float2 uv:TEXCOORD1;};
   V vert(A a){V o;o.position=TransformObjectToHClip(a.position.xyz);o.reflection=ComputeScreenPos(mul(_ReflectionVP,float4(TransformObjectToWorld(a.position.xyz),1)));o.uv=a.uv;return o;}
   half4 frag(V i):SV_Target
   {
     float2 uv=i.reflection.xy/i.reflection.w;
     float crack=0;
     if(_DeathDistortion>0)
     {
       float2 from=i.uv-float2(.46,.59);
       float radius=length(from);
       float angle=atan2(from.y,from.x);
       float seam=abs(sin(angle*5+sin(radius*37)*.46+radius*6));
       float spread=smoothstep(radius-.04,radius+.015,_DeathDistortion*.74);
       crack=(1-smoothstep(.012,.065,seam))*spread*smoothstep(.007,.04,radius);
       float piece=sign(sin(angle*5+radius*6));
       uv+=float2(piece*.016,sin(from.y*88+_Time.y*31)*.008)*_DeathDistortion*spread;
     }
     half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,uv).rgb;
     half dirt=SAMPLE_TEXTURE2D(_Dirt,sampler_Dirt,i.uv).r;
     return half4(c*lerp(.69,.86,dirt)+.012+crack*_DeathDistortion*.26,1);
   }
   ENDHLSL
  }
 }
}
