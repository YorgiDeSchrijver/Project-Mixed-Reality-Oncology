// Stap 2 van de omlijning van de poliep: de vorm iets opgeblazen langs de normalen, alleen getekend waar
// PolypOutlineMask de poliep NIET markeerde. Zo blijft een gloeiende rand rond het silhouet over, ook door de
// darmwand heen (ZTest Always). De dikte groeit mee met de afstand, zodat de rand op elke afstand even dik oogt.
Shader "Oncologie/PolypOutline"
{
    Properties
    {
        _Color("Kleur", Color) = (1, 0.8, 0.4, 1)
        _Thickness("Dikte (per meter afstand)", Float) = 0.006
        _MinThickness("Minimale dikte (m)", Float) = 0.004
    }

    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+101" }

        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha One          // optellend: de rand gloeit
            Stencil { Ref 64 ReadMask 64 Comp NotEqual }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Thickness;
                float _MinThickness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float width = max(_MinThickness, distance(positionWS, GetCameraPositionWS()) * _Thickness);
                o.positionCS = TransformWorldToHClip(positionWS + normalWS * width);
                return o;
            }

            half4 frag(Varyings input) : SV_Target { return _Color; }
            ENDHLSL
        }
    }
}
