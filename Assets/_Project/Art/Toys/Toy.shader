// Vertex colours with one directional light, a highlight and a rim light.
Shader "HopOn/Toy"
{
    Properties
    {
        [MainColor] _BaseColor ("Tint And Brightness", Color) = (0.9, 0.9, 0.9, 1)
        _Shine ("Shine", Range(0, 1)) = 0.3
        _ShineSharpness ("Shine Sharpness", Range(4, 256)) = 60
        _RimColor ("Rim Light", Color) = (0.6, 0.75, 1, 1)
        _RimPower ("Rim Falloff", Range(1, 8)) = 3
        [ToggleUI] _TakesMood ("Apply Colour Grading", Float) = 0
        [HideInInspector] _SrcBlend ("", Float) = 1
        [HideInInspector] _DstBlend ("", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Depth Test", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half4 _RimColor;
            half _Shine;
            half _ShineSharpness;
            half _RimPower;
            half _TakesMood;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]
            ZTest [_ZTest]

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Assets/_Project/Art/Grading/Shaders/HopOnGrade.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half3 color : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.color = SRGBToLinear(input.color.rgb) * _BaseColor.rgb;
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half3 normal = normalize(input.normalWS);
                half3 view = GetWorldSpaceNormalizeViewDir(input.positionWS);
                Light sun = GetMainLight();

                half3 color = input.color * (SampleSH(normal) + sun.color * saturate(dot(normal, sun.direction) * 0.75 + 0.25));
                color += sun.color * (_Shine * pow(saturate(dot(normal, normalize(sun.direction + view))), _ShineSharpness));
                color += _RimColor.rgb * (_RimColor.a * pow(1.0 - saturate(dot(normal, view)), _RimPower) * saturate(normal.y + 0.3));
                color = MixFog(color, input.fog);
                color = _TakesMood > 0.5 ? HopOnGrade(color, input.positionCS) : HopOnVignette(color, input.positionCS);
                return half4(color, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
