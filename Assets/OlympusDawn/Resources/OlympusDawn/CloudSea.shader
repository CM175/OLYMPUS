Shader "OlympusDawn/Cloud Sea"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Aether.hlsl"
            struct Output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            Output Vert(float4 v:POSITION)
            {
                Output o;
                o.world=TransformObjectToWorld(v.xyz);
                o.pos=TransformWorldToHClip(o.world);
                return o;
            }
            half4 Frag(Output i):SV_Target
            {
                float2 p = i.world.xz*.071+float2(_Time.y*.029,.08);
                float d = DawnCloud(p);
                float ridge = DawnCloud(p*1.17+float2(.05,_Time.y*.018));
                float3 color=lerp(float3(.20,.43,.73),float3(1.08,.98,.85),smoothstep(.24,.75,d*.65+ridge*.35));
                color=lerp(color,float3(.98,.83,.68),smoothstep(30.,100.,distance(_WorldSpaceCameraPos.xyz,i.world)));
                return half4(DawnOutput(color),1);
            }
            ENDHLSL
        }
    }
}
