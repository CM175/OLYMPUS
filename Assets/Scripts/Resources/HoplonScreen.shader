Shader "OLYMPUS/Hoplon Screen"
{
    Properties
    {
        _Team ("Team", Color) = (0.15,0.85,1,1)
        _HitTime ("Last block", Float) = -5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest LEqual
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Team;
                float _HitTime;
            CBUFFER_END

            struct ScreenPoint { float4 pos:SV_POSITION; float2 p:TEXCOORD0; };
            ScreenPoint Vert(float3 v:POSITION)
            {
                ScreenPoint o;
                o.pos=TransformObjectToHClip(v);
                o.p=v.xy*2;
                return o;
            }

            float stroke(float d, float width)
            {
                return 1-smoothstep(width,width+max(.002,fwidth(d)),abs(d));
            }

            half4 Frag(ScreenPoint i):SV_Target
            {
                float2 p=i.p;
                float r=length(p);
                float edge=max(abs(p.x),abs(p.y));
                float angle=atan2(p.y,p.x+.00001);
                float rim=stroke(edge-.98,.018)+stroke(edge-.923,.005);
                float ring=stroke(r-.86,.006)+stroke(r-.74,.003);
                float rays=smoothstep(.76,.79,r)*(1-smoothstep(.83,.85,r))*
                    smoothstep(.83,.99,cos(angle*48));
                float diamonds=stroke(abs(p.x)+abs(p.y)-1.54,.009)*smoothstep(.76,.88,edge);
                float age=max(0,_Time.y-_HitTime);
                float pulse=saturate(1-age*4);
                float wave=stroke(r-age*5,.027)*pulse;
                float detail=saturate(rim+ring+rays+diamonds);
                half3 gold=half3(1.7,1.03,.28);
                half3 c=lerp(_Team.rgb,gold,saturate(ring+rays+diamonds+wave));
                c+=pulse*.48+detail*.28;
                // Keep the reticle clear even when the first-person camera is close.
                float alpha=.055+.14*edge*edge+.7*detail+.18*pulse+.35*wave;
                return half4(c,saturate(alpha));
            }
            ENDHLSL
        }
    }
}
