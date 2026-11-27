Shader "VRFactory/WavyGrass"
{
    Properties
    {
        _MainTex ("Grass Clump Texture", 2D) = "white" {}
        _Cutoff ("Alpha Cutoff", Range(0.05, 0.9)) = 0.32
        _BaseColor ("Base Color", Color) = (0.28, 0.58, 0.24, 1)
        _TipColor ("Tip Color", Color) = (0.58, 0.86, 0.34, 1)
        _WindSpeed ("Wind Speed", Range(0.5, 6.0)) = 2.2
        _WindStrength ("Wind Strength", Range(0.0, 0.5)) = 0.14
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ForwardGrass"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float  heightT     : TEXCOORD1;
                float  fogFactor   : TEXCOORD2;
                float  worldHash   : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _TipColor;
                float _Cutoff;
                float _WindSpeed;
                float _WindStrength;
            CBUFFER_END

            Varyings vert(Attributes IN)
            {
                Varyings OUT;
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_TRANSFER_INSTANCE_ID(IN, OUT);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);

                float3 posWS = TransformObjectToWorld(IN.positionOS.xyz);
                float h = saturate(IN.positionOS.y / 0.85);
                float wave = sin(_Time.y * _WindSpeed + posWS.x * 0.7 + posWS.z * 0.5);
                posWS.x += wave * _WindStrength * h * h;
                posWS.z += cos(_Time.y * _WindSpeed * 0.8 + posWS.z * 0.6) * (_WindStrength * 0.5) * h * h;

                OUT.positionHCS = TransformWorldToHClip(posWS);
                OUT.uv = IN.uv;
                OUT.heightT = h;
                OUT.fogFactor = ComputeFogFactor(OUT.positionHCS.z);
                OUT.worldHash = frac(sin(dot(floor(posWS.xz * 2.0), float2(12.9898, 78.233))) * 43758.5453);
                return OUT;
            }

            half4 frag(Varyings IN) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(IN);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(IN);

                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv);
                clip(tex.a - _Cutoff);

                // Blend sampled blade texture with lush root-to-tip & subtle per-tuft color variation
                half3 gradCol = lerp(_BaseColor.rgb, _TipColor.rgb, IN.heightT);
                half3 tint = lerp(half3(0.86, 0.96, 0.82), half3(1.12, 1.06, 0.85), IN.worldHash);
                // If _MainTex is white fallback, use gradCol; if colored blade texture, lift and combine cleanly
                half3 bladeCol = tex.rgb * lerp(gradCol, half3(1.15, 1.18, 1.02), saturate(tex.g - tex.r) * 2.5) * tint;

                // Respond to Day / Dusk / Night moonlight
                Light mainLight = GetMainLight();
                half3 lighting = mainLight.color * 0.78 + unity_AmbientSky.rgb * 0.62;
                half3 col = bladeCol * lighting;

                col = MixFog(col, IN.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
