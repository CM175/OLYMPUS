#ifndef OLYMPUS_DAWN_AETHER
#define OLYMPUS_DAWN_AETHER
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
float DawnHash(float2 p)
{
    float3 v=frac(p.xyx*.1031);
    v+=dot(v,v.yzx+33.33);
    return frac((v.x+v.y)*v.z);
}
float DawnNoise(float2 p)
{
    float2 i=floor(p), f=frac(p);
    f=f*f*(3.-2.*f);
    return lerp(lerp(DawnHash(i),DawnHash(i+float2(1,0)),f.x),
                lerp(DawnHash(i+float2(0,1)),DawnHash(i+1.),f.x),f.y);
}
float DawnCloud(float2 p)
{
    float c=.54*DawnNoise(p);
    p=mul(float2x2(1.7,1.2,-1.2,1.7),p);
    c+=.26*DawnNoise(p+5.);
    c+=.13*DawnNoise(p*2.23);
    c+=.07*DawnNoise(p*4.62);
    return c;
}
half3 DawnOutput(half3 linearColor)
{
    #ifdef UNITY_COLORSPACE_GAMMA
        return LinearToSRGB(linearColor);
    #else
        return linearColor;
    #endif
}
#endif
