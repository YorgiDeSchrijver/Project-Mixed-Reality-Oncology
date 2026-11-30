// Zachte additieve gloed voor deeltjes, lichtparels en bliksem in de zwarte kamer.
// _Radial = 1: ronde vlek (deeltjes/quads), 0: zachte lijn over de breedte (LineRenderer).
Shader "Oncologie/Glow"
{
    Properties
    {
        _BaseColor ("Kleur", Color) = (1, 0.8, 0.4, 1)
        _Intensity ("Intensiteit", Float) = 1
        _Radial ("Rond (1) of lijn (0)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+2" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Intensity, _Radial;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 d = i.uv - 0.5;
                float r = _Radial > 0.5 ? length(d) * 2.0 : abs(d.y) * 2.0;
                half a = saturate(1.0 - r);
                a = a * a;
                return half4(_BaseColor.rgb * i.color.rgb * i.color.a * a * _Intensity, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
