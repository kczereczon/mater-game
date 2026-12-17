Shader "Mater/ValeGrass"
{
    Properties { _MainTex("Plant",2D)="white"{} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            HLSLPROGRAM
            #pragma vertex vert_img
            #pragma fragment Plant
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float2 _Coating;
            float4 _Elements;
            half4 Plant(v2f_img i):SV_Target
            {
                half4 c=tex2D(_MainTex,i.uv);
                float y=i.uv.y;
                float variation=.07*sin(i.uv.x*56+y*10)+.04*sin(i.uv.x*123);
                float frost=smoothstep(.04,1.05,y+variation+.76*_Coating.x-.52)*_Coating.x;
                float light=saturate(dot(c.rgb,float3(.21,.72,.07))*1.6);
                c.rgb*=lerp(1,half3(.66,.93,.8),_Coating.y);
                c.rgb=lerp(c.rgb,light*half3(.18,.062,.025),_Elements.x);
                c.rgb=lerp(c.rgb,light*half3(.38,.31,.23),_Elements.y*.84);
                c.rgb=lerp(c.rgb,light*half3(.19,.07,.29),_Elements.z*.88);
                c.rgb+=half3(.27,.26,.033)*_Elements.w*y;
                c.rgb=lerp(c.rgb,half3(.72,.86,1)*(.52+.48*light),frost);
                return c;
            }
            ENDHLSL
        }
    }
}
