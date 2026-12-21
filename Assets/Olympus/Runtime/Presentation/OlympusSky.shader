Shader "Olympus/Elysian Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Varyings { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.ray = vertex.xyz;
                return o;
            }
            float hash21(float2 p)
            {
                float3 a = frac(p.xyx * .1031);
                a += dot(a, a.yzx + 33.33);
                return frac((a.x + a.y) * a.z);
            }
            float noise2(float2 p)
            {
                float2 i = floor(p), f = frac(p);
                f = f*f*(3.-2.*f);
                return lerp(lerp(hash21(i), hash21(i+float2(1,0)),f.x),
                            lerp(hash21(i+float2(0,1)), hash21(i+1.),f.x),f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.ray);
                float3 horizon = float3(.93,.78,.6);
                float3 sky = lerp(horizon,float3(.06,.33,.66),smoothstep(-.05,.62,d.y));
                sky = lerp(sky,float3(.24,.46,.7),smoothstep(.0,.65,-d.y));
                float2 p = d.xz / (abs(d.y)+.08) * 2.1 + _Time.y*.015;
                float n = .55*noise2(p) + .27*noise2(p*2.3) + .18*noise2(p*5.8);
                sky = lerp(sky,float3(1,.94,.85),smoothstep(.49,.81,n)*saturate(.65-d.y));
                float dist = length(d-normalize(float3(.53,.4,.91)));
                sky += float3(1,.69,.32)*(.4*exp(-6*dist) + .8*(1-smoothstep(.072,.076,dist))
                     + .55*(1-smoothstep(.001,.003,abs(dist-.095))));
                return half4(sky,1);
            }
            ENDHLSL
        }
    }
}
