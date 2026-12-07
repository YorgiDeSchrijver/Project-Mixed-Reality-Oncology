// Bloedrode rand rond het beeld voor in de headset (post-processing is op de Quest te duur).
// De rand wordt per oog berekend uit de kijkhoek, dus links en rechts vallen netjes samen.
// Staat in Resources zodat de shader zeker in de build zit.
Shader "Oncologie/ColonVignette"
{
    Properties
    {
        _Color("Kleur", Color) = (0.38, 0.01, 0.02, 1)
        _Inner("Begin van de rand (tan van de kijkhoek)", Float) = 1.6
        _Softness("Zachtheid", Float) = 0.55
        _Opacity("Dekking", Range(0,1)) = 0
    }

    SubShader
    {
        // net vóór de gewone transparante laag: vragenpaneel en ondertitels blijven erbovenop leesbaar
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-10" }

        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Inner;
                float _Softness;
                float _Opacity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionVS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionVS = TransformWorldToView(positionWS);
                o.positionCS = TransformWorldToHClip(positionWS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float r = length(input.positionVS.xy) / max(-input.positionVS.z, 1e-4);
                half a = smoothstep(_Inner, _Inner + _Softness, r) * _Opacity;
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
