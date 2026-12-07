// Darmwand van crypten: kleur per hoekpunt (geen textures), een trage golf door de wand (peristaltiek)
// en licht dat afneemt met de afstand tot de kijker, zoals bij een endoscoop. Diepe crypten worden zo vanzelf donker.
Shader "Oncologie/ColonWall"
{
    Properties
    {
        _Wave("Golving van de wand (m)", Float) = 0.02
        _Falloff("Lichtafname per meter", Float) = 0.09
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            // beide kanten: de binnenkant van de buisjes en het slijmvlies zijn allebei zichtbaar
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Wave;
                float _Falloff;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                half4  color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fog        : TEXCOORD2;
                half4  color      : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                // trage golf die door de wand trekt
                float wave = sin(_Time.y * 0.7 + dot(positionWS, float3(0.9, 0.35, 0.6)) * 1.3);
                positionWS += normalWS * wave * _Wave;
                o.positionWS = positionWS;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.normalWS = normalWS;
                o.fog = ComputeFogFactor(o.positionCS.z);
                o.color = input.color;
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 toEye = GetCameraPositionWS() - input.positionWS;
                float distance = length(toEye);
                half facing = abs(dot(normalize(input.normalWS), toEye / max(distance, 1e-4)));
                half lamp = saturate(1.35 - distance * _Falloff);
                half3 rgb = input.color.rgb * (0.4 + 0.6 * facing) * lamp;
                rgb = MixFog(rgb, input.fog);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
