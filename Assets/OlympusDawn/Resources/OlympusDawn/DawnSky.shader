Shader "OlympusDawn/Elysian Sky"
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
            #include "Aether.hlsl"

            struct Output { float4 pos : SV_POSITION; float3 ray : TEXCOORD0; };
            Output Vert(float4 v:POSITION)
            {
                Output o;
                o.pos=TransformObjectToHClip(v.xyz);
                o.ray=v.xyz;
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float3 d=normalize(i.ray);
                float3 sun=normalize(float3(-.71,.86,-.55));
                float dist=length(d-sun);
                float3 rim=float3(.99,.78,.52);
                float3 sky=lerp(rim,float3(.22,.55,.84),smoothstep(-.02,.22,d.y));
                sky=lerp(sky,float3(.023,.143,.45),smoothstep(.16,.88,d.y));
                float2 uv=d.xz/(.08+abs(d.y))*1.45+float2(_Time.y*.006,.18);
                float c=DawnCloud(uv);
                float density=smoothstep(.46,.75,c)*(.94-.67*saturate(d.y));
                sky=lerp(sky,lerp(float3(.61,.70,.84),float3(1.15,1.02,.85),c),density);
                sky=lerp(sky,float3(.72,.82,.98),smoothstep(.02,.2,-d.y));
                float ring=1.-smoothstep(.0008,.0027,abs(dist-.106));
                sky+=float3(1,.68,.32)*(.50*exp(-6.*dist)+1.65*(1.-smoothstep(.068,.071,dist))+.69*ring);
                return half4(DawnOutput(sky),1);
            }
            ENDHLSL
        }
    }
}
