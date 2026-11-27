Shader "VRFactory/Water"
{
    Properties
    {
        _Tint ("Water Tint", Color) = (0.36, 0.76, 0.88, 1.0)
        _FoamColor ("Foam Color", Color) = (0.92, 0.98, 1.0, 1.0)
        _DeepColor ("Deep Shadow Tint", Color) = (0.14, 0.44, 0.62, 1.0)
        _FlowSpeed ("Flow Speed", Range(0.2, 8.0)) = 2.4
        _StreakScale ("Streak Scale", Range(0.2, 4.0)) = 1.2
        _FoamThreshold ("Foam Threshold", Range(0.4, 0.95)) = 0.74
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardUnlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 color      : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 positionWS  : TEXCOORD0;
                float3 normalWS    : TEXCOORD1;
                float4 color       : COLOR;
                float  fogFactor   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half4 _FoamColor;
                half4 _DeepColor;
                float _FlowSpeed;
                float _StreakScale;
                float _FoamThreshold;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise2D(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                VertexPositionInputs posInputs = GetVertexPositionInputs(IN.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(IN.normalOS);

                OUT.positionHCS = posInputs.positionCS;
                OUT.positionWS = posInputs.positionWS;
                OUT.normalWS = normalize(normInputs.normalWS);
                OUT.color = IN.color;
                OUT.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                float t = _Time.y * _FlowSpeed;
                float3 n = normalize(IN.normalWS);
                float isFlat = step(0.55, abs(n.y));

                float2 fallUV = float2(IN.positionWS.x * 1.3, IN.positionWS.y * 0.45 + t * 0.85);
                float2 riverUV = float2(IN.positionWS.x * 1.15, IN.positionWS.z * 0.55 - t * 0.55);
                float2 flowUV = lerp(fallUV, riverUV, isFlat) * _StreakScale;

                float n1 = Noise2D(flowUV);
                float n2 = Noise2D(flowUV * float2(2.2, 1.4) + float2(0.0, t * 0.3));
                float foamMask = smoothstep(_FoamThreshold - 0.04, _FoamThreshold + 0.04, n1 * 0.62 + n2 * 0.38);

                half3 baseWater = lerp(_DeepColor.rgb, _Tint.rgb, saturate(0.45 + 0.55 * n1));
                half3 col = lerp(baseWater, IN.color.rgb * 1.05, 0.35);
                col = lerp(col, _FoamColor.rgb, foamMask);
                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Unlit"
}
