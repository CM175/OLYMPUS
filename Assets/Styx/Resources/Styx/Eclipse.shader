Shader "OlympusDawn/Styx/Eclipse"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/OlympusDawn/Resources/OlympusDawn/Aether.hlsl"
            struct Varyings { float4 pos:SV_POSITION; float3 ray:TEXCOORD0; };
            Varyings Vert(float4 p:POSITION)
            {
                Varyings v;
                v.pos=TransformObjectToHClip(p.xyz);
                v.ray=p.xyz;
                return v;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float3 d=normalize(i.ray);
                float2 uv=d.xz/(.22+abs(d.y));
                float density=DawnCloud(uv*2.1+float2(.006*_Time.y,0));
                float3 haze=lerp(float3(.85,.20,.105),float3(.125,.041,.139),smoothstep(-.08,.47,d.y));
                float3 c=lerp(haze,float3(.014,.012,.058),smoothstep(.3,.87,d.y));
                c+=float3(.34,.047,.06)*smoothstep(.35,.79,density);
                float2 stars=uv*86;
                c+=smoothstep(.99,1.,DawnHash(floor(stars)))*(1.-smoothstep(.03,.24,length(frac(stars)-.5)))*saturate(d.y*2.);
                float r=distance(d,normalize(float3(-.32,.61,1.)));
                c+=float3(1.23,.31,.082)*exp(-14.*abs(r-.14));
                c=lerp(float3(.026,.01,.046),c,smoothstep(.136,.14,r));
                c+=float3(2.4,1.1,.36)*(1.-smoothstep(.001,.006,abs(r-.14)));
                return half4(DawnOutput(c),1);
            }
            ENDHLSL
        }
    }
}
