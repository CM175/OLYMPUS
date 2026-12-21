Shader "OlympusDawn/Styx/River"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/OlympusDawn/Resources/OlympusDawn/Aether.hlsl"
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; };
            Varyings Vert(float4 p:POSITION)
            {
                Varyings v;
                v.world=TransformObjectToWorld(p.xyz);
                v.pos=TransformWorldToHClip(v.world);
                return v;
            }
            half4 Frag(Varyings i):SV_Target
            {
                float t=_Time.y;
                float2 p=i.world.xz*float2(1.2,.35);
                float a=DawnCloud(p+float2(.07*t,.48*t));
                float b=DawnCloud(p*1.65-float2(.19*t,.39*t));
                float edge=1.-smoothstep(.003,.054,abs(a+.35*b-.72));
                float3 c=lerp(float3(.006,.068,.095),float3(.018,.65,.6),smoothstep(.18,.86,a));
                c+=float3(.24,.85,.71)*edge*(.38+.48*b);
                float dist=distance(_WorldSpaceCameraPos.xyz,i.world);
                c=lerp(c,float3(.29,.065,.106),smoothstep(32.,100.,dist));
                return half4(DawnOutput(c),1);
            }
            ENDHLSL
        }
    }
}
