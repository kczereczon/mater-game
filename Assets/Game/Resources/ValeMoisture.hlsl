float4 _ValeClimate; // Wetness, snow cover, rainfall, elapsed seconds.
float4 _ValeFields[16];
float _ValePowers[16];
float _ValeCount;
struct ValeZone
{
    float fire,water,earth,shadow,light,ice,spark;
    float3 tint;
    float strength;
};

ValeZone ValeSample(float2 p)
{
    ValeZone z=(ValeZone)0;
    [loop] for(int i=0;i<(int)_ValeCount;i++)
    {
        float4 f=_ValeFields[i];
        float v=(1-smoothstep(.22,1,distance(p,f.xy)*f.z))*_ValePowers[i];
        if(v<=0) continue;
        if(f.w==1) z.fire=max(z.fire,v);
        if(f.w==2) z.water=max(z.water,v);
        if(f.w==3) z.earth=max(z.earth,v);
        if(f.w==4) z.shadow=max(z.shadow,v);
        if(f.w==5) z.light=max(z.light,v);
        if(f.w==6) z.ice=max(z.ice,v);
        if(f.w==7) z.spark=max(z.spark,v);
    }
    z.shadow*=1-z.light;
    z.spark*=1-z.earth;
    z.water=max(z.water,z.ice*z.fire);
    z.ice=saturate(z.ice*(1-z.fire)*(1+z.water));
    z.fire*=1-max(z.water,_ValeClimate.z);
    z.strength=z.fire+z.water+z.earth+z.shadow+z.light+z.spark;
    z.tint=(float3(.22,.047,.012)*z.fire+float3(.024,.29,.34)*z.water+
        float3(.39,.23,.09)*z.earth+float3(.093,.019,.19)*z.shadow+
        float3(.95,.74,.24)*z.light+float3(.11,.29,.87)*z.spark)/max(.001,z.strength);
    z.strength=saturate(z.strength);
    return z;
}

float ValeNoise(float2 p)
{
    return .5+.25*sin(p.x*2+sin(p.y*3))+.25*sin(p.y*1.6+p.x);
}

float2 ValeRipple(float2 p)
{
    p*=1.7;
    float2 cell=floor(p);
    float seed=frac(sin(dot(cell,float2(41.3,73.7)))*4315.1);
    float t=frac(_ValeClimate.w*1.6+seed);
    float2 d=frac(p)-.38-.24*float2(seed,frac(seed*19));
    float ring=1-smoothstep(.005,.04,abs(length(d)-.36*t));
    return d*ring*(1-t)*_ValeClimate.z*7;
}
