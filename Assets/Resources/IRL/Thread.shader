// De levensdraad. Additief met een zachte rand-gloed, plus een "golf" langs de lengte van de draad (uv.y):
// rond _Origin kleurt de draad over een afstand _Reach naar _ColorB, met een gloeiende rand (_EdgeColor).
//  - goed einde: goud dat vanaf de knoop naar beide kanten over de draad loopt;
//  - slecht einde: een smeulend lont-vuurtje dat van de breuk naar de speler brandt en as achterlaat.
Shader "Oncologie/Thread"
{
    Properties
    {
        _ColorA ("Kleur", Color) = (1, 0.12, 0.08, 1)
        _ColorB ("Kleur na de golf", Color) = (1, 0.78, 0.3, 1)
        _EdgeColor ("Gloed aan de rand van de golf", Color) = (1, 0.6, 0.2, 1)
        _Origin ("Golf: vertrekpunt (0..1 langs de draad)", Float) = 0
        _Reach ("Golf: bereik (0 = geen golf)", Float) = 0
        _Soft ("Golf: zachtheid", Float) = 0.012
        _Alpha ("Zichtbaarheid", Range(0, 1)) = 1
        _Fill ("Binnenvulling", Range(0, 1)) = 0.85
        _RimPower ("Randscherpte", Range(0.5, 8)) = 1.2
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+1" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Pass
        {
            Name "Thread"
            Tags { "LightMode"="UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ColorA, _ColorB, _EdgeColor;
                float _Origin, _Reach, _Soft;
                half _Alpha, _Fill, _RimPower;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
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
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normalWS);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = pow(1.0h - saturate(abs(dot(n, viewDir))), _RimPower);

                float d = abs(i.uv.y - _Origin);
                float on = step(0.00001, _Reach);
                float w = on * (1.0 - smoothstep(_Reach - _Soft, _Reach, d));
                float e = on * exp(-pow((d - _Reach) / max(_Soft, 1e-4), 2.0));

                half3 col = lerp(_ColorA.rgb, _ColorB.rgb, w);
                half3 c = col * (_Fill + rim) + _EdgeColor.rgb * e * 2.5h;
                return half4(c * _Alpha, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
