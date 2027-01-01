// Additive glow in the vertex colour. The mood sets its strength, at 0 the mesh is collapsed.
Shader "HopOn/Lamp"
{
    Properties
    {
        _From ("Switch-On Threshold", Range(0, 0.99)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

            half _HopOnLamps;

            CBUFFER_START(UnityPerMaterial)
                half _From;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                half strength = saturate((_HopOnLamps - _From) / (1.0 - _From));
                output.positionCS = strength > 0.0 ? TransformObjectToHClip(input.positionOS.xyz) : 0.0;
                output.color = SRGBToLinear(input.color.rgb) * strength;
                #if defined(FOG_LINEAR)
                output.color *= ComputeFogFactor(output.positionCS.z);
                #endif
                output.uv = input.uv * 2.0 - 1.0;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half glow = saturate(1.0 - dot(input.uv, input.uv));
                return half4(input.color * glow * glow * glow, 1.0);
            }
            ENDHLSL
        }
    }
}
