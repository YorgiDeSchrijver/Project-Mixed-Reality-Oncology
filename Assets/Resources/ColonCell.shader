// Doorschijnend celmembraan: gloeiende rand, zachte binnenkant, klein glanspunt en een traag golvende vorm.
// Geen textures; kleur per instantie. De alfa van _Color bepaalt hoe sterk het membraan zichtbaar is.
Shader "Oncologie/ColonCell"
{
    Properties
    {
        _Color("Kleur", Color) = (1, 0.6, 0.65, 1)
        _Wobble("Golving van de vorm", Range(0, 0.2)) = 0.06
    }

    SubShader
    {
        // vóór het vignet en de zwarte overgang, zodat de cellen netjes mee in- en uitfaden
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" }

        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Wobble;
            CBUFFER_END

            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS   : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float  fog        : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);

                // elke cel golft op een eigen ritme (fase uit zijn plek)
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float phase = dot(centre, float3(3.1, 5.7, 4.3));
                float3 p = input.positionOS.xyz;
                float wave = sin(p.x * 3.0 + _Time.y * 1.3 + phase)
                           * sin(p.y * 3.5 - _Time.y * 1.1 + phase)
                           * sin(p.z * 2.5 + _Time.y * 0.9);
                p *= 1.0 + wave * _Wobble * 2.0;

                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float3 n = normalize(input.normalWS);
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                half facing = saturate(dot(n, view));
                half rim = pow(1.0 - facing, 2.2);

                // vaste lichtrichting schuin boven, enkel voor een zacht glanspunt
                float3 light = normalize(float3(0.35, 0.8, -0.3));
                half gloss = pow(saturate(dot(n, normalize(light + view))), 40.0);

                half alpha = saturate(0.16 + rim * 0.75) * color.a;
                half3 rgb = color.rgb * (0.16 + rim * 1.25) * color.a + gloss * 0.45 * color.a;
                rgb = MixFog(rgb, input.fog);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
}
