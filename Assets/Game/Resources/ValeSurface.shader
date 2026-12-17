Shader "Mater/ValeSurface"
{
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha Offset -2,-2
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "ValeMoisture.hlsl"
            struct Input { float3 position:POSITION; half4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Output { float4 position:SV_POSITION; float3 world:TEXCOORD1; half4 color:COLOR; float2 uv:TEXCOORD0; };
            float4 _Climate;
            Output Vert(Input v)
            {
                Output o;
                o.world=TransformObjectToWorld(v.position);
                o.position=TransformWorldToHClip(o.world);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                if(_Climate.w<0.5)
                {
                    float2 p=i.uv*2-1;
                    return half4(i.color.rgb,i.color.a*pow(saturate(1-dot(p,p)),1.6));
                }
                float2 p=i.world.xz;
                float patchiness=ValeNoise(p);
                ValeZone z=ValeSample(p);
                float snow=max(_ValeClimate.y*(1-z.fire),z.ice);
                float edge=1-smoothstep(.57,.98,length(i.uv*2-1));
                float glint=pow(saturate(1-abs(normalize(_WorldSpaceCameraPos-i.world).y)),4);
                half3 wet=lerp(half3(.035,.07,.095),half3(.43,.58,.68),glint*patchiness);
                if(_ValeClimate.z>.01 && patchiness>.48) wet+=length(ValeRipple(p))*.32;
                half3 frost=half3(.69,.85,.98)*_Climate.z;
                float2 q=p+.18*sin(p.yx*3.1);
                float crack=1-smoothstep(.01,.08,abs(sin(q.x*2)+cos(q.y*2.7)));
                float pulse=.68+.32*sin(_ValeClimate.w*3+p.x);
                float3 base=lerp(wet,z.tint,z.strength);
                base*=1-.8*z.earth*crack;
                base+=float3(2,.38,.04)*crack*z.fire*(pulse+z.earth);
                base+=float3(.25,.68,1.8)*crack*z.spark*(pulse+.35*z.water)*.48;
                base+=float3(1,.73,.28)*z.light*(z.fire+.25)*pulse;
                base+=float3(.1,.24,.31)*z.water*pow(saturate(sin(patchiness*45-_ValeClimate.w*2)),8);
                float alpha=saturate(.4*_Climate.x+.78*snow+.38*z.strength);
                return half4(lerp(base,frost,snow),edge*alpha*(.53+.47*patchiness));
            }
            ENDHLSL
        }
    }
}
