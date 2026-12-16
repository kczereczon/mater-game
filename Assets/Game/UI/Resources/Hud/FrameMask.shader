Shader "Mater/HudFrameMask"
{
    Properties { _MainTex ("Sheet",2D)="white" {} }
    SubShader
    {
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _Frame;
            float _Bevel;
            float _Map;
            float4 frag(v2f_img i):SV_Target
            {
                float4 c=tex2D(_MainTex,i.uv);
                float2 p=float2(i.uv.x,1-i.uv.y)*_MainTex_TexelSize.zw;
                float2 edge=min(p-_Frame.xy,_Frame.zw-p);
                if(all(edge>-2))
                {
                    c.a*=smoothstep(_Bevel-.6,_Bevel+.9,edge.x+edge.y);
                    if(min(edge.x,edge.y)<2 || edge.x+edge.y<_Bevel+3)
                        c.a*=smoothstep(.001,.025,max(c.r,max(c.g,c.b)));
                }
                if(_Map>.5)
                {
                    float2 inner=min(p-float2(158,140),float2(713,634)-p);
                    if(all(inner>=0) && inner.x+inner.y>16)
                    {
                        bool compass=(abs(p.x-444)<47 && min(inner.y,500)<22) ||
                                     (abs(p.y-375)<39 && inner.x<20);
                        if(!compass || max(c.r,max(c.g,c.b))<.0016) c.a=0;
                    }
                    if(p.x>1306 && p.x<1345 && p.y>381 && p.y<427)
                    {
                        float2 q=p-float2(1307,382);
                        float mask=min(q.x+.08*q.y-3, min(q.y+.86*q.x-30,33-q.x-.1*q.y));
                        mask=min(mask,max(30-q.y,1.3*q.x+6-q.y));
                        c.a*=smoothstep(-1,1,mask);
                    }
                }
                return c;
            }
            ENDCG
        }
    }
}
