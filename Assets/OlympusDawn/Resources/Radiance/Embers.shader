Shader "OlympusDawn/Embers"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" "RenderType"="Transparent" }
        Blend SrcAlpha One
        Cull Off ZWrite Off ZTest LEqual
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "../OlympusDawn/Aether.hlsl"
            struct Varyings { float4 pos:SV_POSITION; half4 dye:COLOR; float2 uv:TEXCOORD0; };
            Varyings Vert(float3 pos:POSITION, half4 dye:COLOR, float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.pos=TransformObjectToHClip(pos);
                o.dye=half4(SRGBToLinear(dye.rgb),dye.a);
                o.uv=uv;
                return o;
            }
            half4 Frag(Varyings i):SV_Target
            {
                half edge=1-abs(2*i.uv.y-1);
                half core=pow(saturate(edge),6.0);
                half3 light=i.dye.rgb*(.5+1.9*core)+core*.39;
                return half4(DawnOutput(light),edge*i.dye.a);
            }
            ENDHLSL
        }
    }
}
