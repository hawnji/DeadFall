Shader "Deadfall/ForgeScan"
{
    Properties
    {
        _Before("Original",Color)=(1,1,1,1)
        _After("Finish",Color)=(1,1,1,1)
        _Plane("Collar plane",Vector)=(1,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Before, _After, _Plane;
            CBUFFER_END
            struct Varyings { float4 clip : SV_POSITION; float3 normal : TEXCOORD0; float distance : TEXCOORD1; };
            Varyings Vert(float4 position : POSITION, float3 normal : NORMAL)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(position.xyz);
                o.clip = TransformWorldToHClip(world);
                o.normal = TransformObjectToWorldNormal(normal);
                o.distance = dot(_Plane,float4(world,1));
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                half3 base = lerp(_Before.rgb,_After.rgb,smoothstep(-.012,.012,i.distance));
                half light = .48 + .55 * saturate(normalize(i.normal).y + .35);
                half heat = 1 - smoothstep(.003,.042,abs(i.distance));
                return half4(base * light + heat*heat*half3(5,1.2,.12),1);
            }
            ENDHLSL
        }
    }
}
