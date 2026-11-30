// Röntgen-/scan-look voor Luc tijdens de overgang naar de darm.
// Additief (volgorde-onafhankelijk, geen sorteerproblemen), fresnel-rand + bewegende scanlijn.
// Werkt met single-pass instanced stereo (Quest).
Shader "Oncologie/Hologram"
{
    Properties
    {
        _BaseColor ("Kleur", Color) = (0.35, 0.85, 1, 1)
        _Alpha ("Zichtbaarheid", Range(0, 1)) = 1
        _Fill ("Binnenvulling", Range(0, 1)) = 0.08
        _RimPower ("Randscherpte", Range(0.5, 8)) = 2.2
        _ScanY ("Scanlijn hoogte (wereld Y)", Float) = -100
        _ScanWidth ("Scanlijn breedte", Float) = 0.05
        _Lines ("Fijne lijntjes per meter", Float) = 90
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull (0 = beide kanten, voor als je erin staat)", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Hologram"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Alpha, _Fill, _RimPower;
                float _ScanY, _ScanWidth, _Lines;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = pow(1.0h - saturate(abs(dot(n, viewDir))), _RimPower);
                // fijne horizontale lijntjes, zoals een scanner
                half lines = 0.75h + 0.25h * step(0.5h, frac(i.positionWS.y * _Lines));
                // heldere band die over het lichaam schuift
                half band = saturate(1.0h - abs(i.positionWS.y - _ScanY) / max(_ScanWidth, 1e-4));
                half k = (_Fill + rim) * lines + band * 1.2h;
                return half4(_BaseColor.rgb * k * _Alpha, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
