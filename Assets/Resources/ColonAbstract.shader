// Effen, zacht belichte kleur zonder textures voor de abstracte darm (ringen en cellen).
// Kleur per instantie, met mist en stereo, zodat het goedkoop blijft op de Quest.
Shader "Oncologie/ColonAbstract"
{
    Properties
    {
        _Color("Kleur", Color) = (0.9, 0.45, 0.5, 1)
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }

        Pass
        {
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                half4 color = UNITY_ACCESS_INSTANCED_PROP(Props, _Color);
                float3 view = normalize(GetCameraPositionWS() - input.positionWS);
                half facing = saturate(dot(normalize(input.normalWS), view));
                // lichter in het midden, donkerder aan de rand: leest als een vorm zonder lampen
                half3 rgb = color.rgb * (0.35 + 0.65 * facing);
                rgb = MixFog(rgb, input.fog);
                return half4(rgb, 1);
            }
            ENDHLSL
        }
    }
}
