// Blob shadow. Stays on the ground below its object and fades with the height of the object.
Shader "HopOn/SoftShadow"
{
    Properties
    {
        [NoScaleOffset] _BaseMap ("Shape (white is shadow)", 2D) = "white" {}
        _Tint ("Tint (multiplies the ground)", Color) = (0.7, 0.68, 0.84, 1)
        _Ground ("Ground Height", Float) = 0.012
        _FadeHeight ("Fade Height", Float) = 0.7
        _DepthPull ("Offset Towards The Camera", Float) = 0.045
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "SoftShadow"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            ZWrite Off
            Cull Off
            Blend DstColor Zero

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Ground;
                float _FadeHeight;
                float _DepthPull;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3 uvAndStrength : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                float3 world = TransformObjectToWorld(input.positionOS.xyz);
                output.uvAndStrength = half3(input.uv, saturate(1.0 - (world.y - _Ground) / _FadeHeight));
                world.y = _Ground;
                world += normalize(GetCameraPositionWS() - world) * _DepthPull;
                output.positionCS = TransformWorldToHClip(world);
                #if defined(FOG_LINEAR)
                output.uvAndStrength.z *= ComputeFogFactor(output.positionCS.z);
                #endif
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half shape = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvAndStrength.xy).r * input.uvAndStrength.z;
                return half4(lerp(half3(1.0, 1.0, 1.0), _Tint.rgb, shape), 1.0);
            }
            ENDHLSL
        }
    }
}
