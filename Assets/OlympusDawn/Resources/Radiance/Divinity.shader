Shader "OlympusDawn/Divinity"
{
    Properties
    {
        _Team ("Team rim", Color) = (.22,.8,1,1)
        _Hit ("Impact", Float) = 0
        [HideInInspector] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../OlympusDawn/Aether.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Team;
                float _Hit;
            CBUFFER_END
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                half3 normal:TEXCOORD1;
                half4 dye:COLOR;
                half fog:TEXCOORD2;
            };
            Varyings Vert(float3 pos:POSITION, float3 normal:NORMAL, half4 dye:COLOR)
            {
                Varyings o;
                o.world=TransformObjectToWorld(pos);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(normal);
                o.dye=half4(SRGBToLinear(dye.rgb),dye.a);
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half3 n=normalize(i.normal);
                half3 v=GetWorldSpaceNormalizeViewDir(i.world);
                half3 l=normalize(half3(-.6,.82,.4)+v*.45);
                half lit=smoothstep(-.07,.18,dot(n,l))*.54+.53*saturate(dot(n,l));
                half metal=step(.22,i.dye.a)*(1-step(.8,i.dye.a));
                half glow=step(.8,i.dye.a);
                half spec=pow(saturate(dot(n,normalize(v+l))),32.0);
                half3 shade=i.dye.rgb*(half3(.30,.355,.48)+lit*half3(1.0,.9,.72));
                shade+=spec*(.09+metal*.96)*half3(1,.85,.59);
                shade+=i.dye.rgb*glow*(1.72+.35*sin(_Time.y*4.1));
                half rim=pow(1.0-saturate(dot(n,v)),3.0);
                shade+=_Team.rgb*(rim*1.19+.032);
                shade=lerp(shade,half3(2.1,1.35,.77),_Hit*.75);
                return half4(MixFog(DawnOutput(shade),i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
