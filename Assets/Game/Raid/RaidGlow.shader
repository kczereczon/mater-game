Shader "Mater/RaidGlow"
{
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 position : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            Output Vert(Input v)
            {
                Output o;
                o.position=TransformObjectToHClip(v.position);
                o.color=v.color;
                o.uv=v.uv;
                return o;
            }
            half4 Frag(Output i) : SV_Target
            {
                half core=1-abs(i.uv.y*2-1);
                return half4(i.color.rgb*(1+core)+pow(saturate(core),8)*.55,i.color.a*smoothstep(0,.55,core));
            }
            ENDHLSL
        }
    }
}
