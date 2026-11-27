Shader "VRFactory/ToonInk"
{
    Properties
    {
        _BaseColor ("Base Tint", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Tint", Color) = (0.44, 0.56, 0.68, 1)
        _ShadowThreshold ("Cel Cutoff", Range(-0.5, 0.5)) = 0.08
        _ShadowSmooth ("Cel Softness", Range(0.005, 0.2)) = 0.035
        _RimColor ("Sun Rim Color", Color) = (0.94, 0.98, 0.86, 1)
        _RimStrength ("Sun Rim Strength", Range(0.0, 1.0)) = 0.26
        _InkStrength ("Ink Edge Strength", Range(0.0, 0.8)) = 0.28
        _InkColor ("Ink Edge Color", Color) = (0.06, 0.09, 0.11, 1)
        _GrassTex ("Grass Turf Texture", 2D) = "white" {}
        _GrassTexScale ("Grass Tile Scale", Float) = 0.28
        _GrassDetailStrength ("Grass Detail Strength", Range(0.0, 1.0)) = 0.85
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
            Name "ForwardToon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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

            TEXTURE2D(_GrassTex);
            SAMPLER(sampler_GrassTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _ShadowColor;
                float _ShadowThreshold;
                float _ShadowSmooth;
                half4 _RimColor;
                float _RimStrength;
                float _InkStrength;
                half4 _InkColor;
                float _GrassTexScale;
                float _GrassDetailStrength;
            CBUFFER_END

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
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

                float3 N = normalize(IN.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(IN.positionWS));

                Light mainLight = GetMainLight();
                float NdotL = dot(N, mainLight.direction);

                float litStep = smoothstep(_ShadowThreshold - _ShadowSmooth, _ShadowThreshold + _ShadowSmooth, NdotL);
                float skyBounce = saturate(N.y * 0.5 + 0.5) * 0.14;

                half3 albedo = IN.color.rgb * _BaseColor.rgb;

                // Apply textured grass turf detail automatically to green upward-facing ground surfaces
                float greenDom = IN.color.g - max(IN.color.r, IN.color.b);
                float isGrass = saturate((greenDom - 0.04) * 7.5) * saturate((N.y - 0.55) * 3.0);
                if (isGrass > 0.01)
                {
                    float2 grassUV = IN.positionWS.xz * _GrassTexScale;
                    half3 texGrass = SAMPLE_TEXTURE2D(_GrassTex, sampler_GrassTex, grassUV).rgb;

                    // Crisp procedural blade-stroke micro-variation (also looks textured if _GrassTex is unassigned)
                    float2 bladeCell = floor(IN.positionWS.xz * float2(7.5, 2.8));
                    float bladeNoise = Hash21(bladeCell);
                    float2 tuftCell = floor(IN.positionWS.xz * 0.9);
                    float tuftPatch = Hash21(tuftCell);
                    half3 procTint = lerp(half3(0.76, 0.84, 0.72), half3(1.16, 1.18, 0.92), bladeNoise * 0.65 + tuftPatch * 0.35);

                    half3 grassMod = lerp(half3(1.0, 1.0, 1.0), texGrass * procTint * 1.12, isGrass * _GrassDetailStrength);
                    albedo *= grassMod;
                }

                // Respect day/night main light & ambient sky brightness
                half3 ambient = unity_AmbientSky.rgb;
                half lightLum = saturate((mainLight.color.r + mainLight.color.g + mainLight.color.b) * 0.45);
                half3 litColor = mainLight.color * 0.88 + ambient * 0.42;
                half3 shadowFill = lerp(ambient * 0.75 + half3(0.04, 0.06, 0.11), _ShadowColor.rgb + skyBounce, lightLum);
                half3 shaded = albedo * lerp(shadowFill, litColor, litStep);

                // Additional point lights (Torches, Campfires, Village Lanterns & Lightning Flashes!)
                #ifdef _ADDITIONAL_LIGHTS
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_FORWARD_PLUS
                InputData inputData = (InputData)0;
                inputData.positionWS = IN.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(IN.positionHCS);
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    half addNdotL = saturate(dot(N, addLight.direction) * 0.65 + 0.35);
                    half addStep = smoothstep(0.08, 0.45, addNdotL);
                    shaded += albedo * addLight.color * (addLight.distanceAttenuation * addLight.shadowAttenuation * (0.45 + 0.55 * addStep));
                LIGHT_LOOP_END
                #else
                for (uint lightIndex = 0u; lightIndex < pixelLightCount; ++lightIndex)
                {
                    Light addLight = GetAdditionalLight(lightIndex, IN.positionWS);
                    half addNdotL = saturate(dot(N, addLight.direction) * 0.65 + 0.35);
                    half addStep = smoothstep(0.08, 0.45, addNdotL);
                    shaded += albedo * addLight.color * (addLight.distanceAttenuation * addLight.shadowAttenuation * (0.45 + 0.55 * addStep));
                }
                #endif
                #endif

                float fresnel = 1.0 - saturate(dot(N, V));
                float rim = smoothstep(0.62, 0.78, fresnel) * saturate(NdotL + 0.35) * _RimStrength * lightLum;
                shaded += _RimColor.rgb * rim;

                float inkEdge = smoothstep(0.76, 0.90, fresnel) * _InkStrength;
                shaded = lerp(shaded, _InkColor.rgb, inkEdge);

                shaded = MixFog(shaded, IN.fogFactor);
                return half4(shaded, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
