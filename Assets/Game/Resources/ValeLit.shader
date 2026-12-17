Shader "Mater/ValeLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Base",2D)="white"{}
        [MainColor] _BaseColor("Tint",Color)=(1,1,1,1)
        _BumpMap("Normal",2D)="bump"{}
        _BumpScale("Normal strength",Float)=1
        _Smoothness("Gloss",Range(0,1))=.3
        _Metallic("Metal",Range(0,1))=0
        _MetallicGlossMap("Metal map",2D)="white"{}
        _Cutoff("Cutoff",Float)=.5
        _Cull("Cull",Float)=2
        _Surface("Surface",Float)=0
        _WorkflowMode("Workflow",Float)=1
        _SpecularHighlights("Highlights",Float)=1
        _EnvironmentReflections("Environment",Float)=1
        _ReceiveShadows("Shadows",Float)=1
        _WeatherResponse("Gloss, snow, drying, water",Vector)=(.85,1,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "ValeForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull [_Cull]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex LitPassVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile_local _ _NORMALMAP
            #pragma multi_compile_local_fragment _ _METALLICSPECGLOSSMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _FOG_ANALYTIC _FOG_VOLUMETRIC
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "ValeMoisture.hlsl"
            float4 _WeatherResponse;

            void WeatherSurface(float2 uv, float3 world, float3 normal, out SurfaceData s)
            {
                InitializeStandardLitSurfaceData(uv,s);
                float up=saturate(normalize(normal).y);
                float2 p=world.xz;
                float variation=ValeNoise(p);
                ValeZone z=ValeSample(p);
                float wet=pow(saturate(max(_ValeClimate.x,z.water)),_WeatherResponse.z);
                s.albedo=lerp(s.albedo,s.albedo*(.28+z.tint*1.35),z.strength*.72);
                s.emission+=z.tint*(.12*z.light+.1*z.spark+.08*z.fire)*up;
                wet*=lerp(.34,1,up)*(.68+.32*variation);
                float snow=max(_ValeClimate.y*(1-z.fire),z.ice)*smoothstep(.22,.82,up+.26*(variation-.5))*_WeatherResponse.y;
                float water=_WeatherResponse.w;
                s.albedo*=1-wet*.27*(1-water);
                s.smoothness=lerp(s.smoothness,max(s.smoothness,_WeatherResponse.x),wet);
                if(_ValeClimate.z>.01 && up>.85 && (water>.5 || wet>.36))
                    s.normalTS=normalize(s.normalTS+float3(ValeRipple(p)*.18,0));
                s.albedo=lerp(s.albedo,half3(.73,.84,.97)*(.87+.13*variation),snow);
                s.smoothness=lerp(s.smoothness,.32,snow);
                s.metallic*=1-snow;
            }
            // Inject the weather layer before URP builds its lighting inputs.
            #define InitializeStandardLitSurfaceData(uv,s) WeatherSurface(uv,input.positionWS,input.normalWS,s)
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
