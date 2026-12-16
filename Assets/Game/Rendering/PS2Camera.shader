Shader "Mater/Rendering/PS2 Camera"
{
    Properties
    {
        _PixelBlockSize ("Pixel block size", Range(1, 6)) = 2
        _ColorLevels ("Color levels", Range(8, 64)) = 32
        _DitherStrength ("Dither strength", Range(0, 0.08)) = 0.018
        _Saturation ("Saturation", Range(0.5, 1.5)) = 1.05
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "PS2Camera"
            ZTest Always ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _PixelBlockSize;
            float _ColorLevels;
            float _DitherStrength;
            float _Saturation;

            float Bayer4(float2 pixel)
            {
                int2 p = (int2)pixel % 4;
                float row0 = p.x == 0 ? 0 : p.x == 1 ? 8 : p.x == 2 ? 2 : 10;
                float row1 = p.x == 0 ? 12 : p.x == 1 ? 4 : p.x == 2 ? 14 : 6;
                float row2 = p.x == 0 ? 3 : p.x == 1 ? 11 : p.x == 2 ? 1 : 9;
                float row3 = p.x == 0 ? 15 : p.x == 1 ? 7 : p.x == 2 ? 13 : 5;
                float value = p.y == 0 ? row0 : p.y == 1 ? row1 : p.y == 2 ? row2 : row3;
                return (value + 0.5) / 16.0 - 0.5;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 screenSize = _BlitTexture_TexelSize.zw;
                float2 blockCount = max(1.0, floor(screenSize / max(1.0, _PixelBlockSize)));
                float2 pixelUv = (floor(input.texcoord * blockCount) + 0.5) / blockCount;
                half4 color = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, pixelUv);

                half luminance = dot(color.rgb, half3(0.2126, 0.7152, 0.0722));
                color.rgb = lerp(luminance.xxx, color.rgb, _Saturation);
                float dither = Bayer4(floor(input.texcoord * screenSize / max(1.0, _PixelBlockSize))) * _DitherStrength;
                float levels = max(2.0, _ColorLevels);
                color.rgb = floor(saturate(color.rgb + dither) * (levels - 1.0) + 0.5) / (levels - 1.0);
                return color;
            }
            ENDHLSL
        }
    }
}
