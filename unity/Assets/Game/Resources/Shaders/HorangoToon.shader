// Horango 툰 셰이더 (URP 17, PC Forward+ · 모바일 Forward)
// - 명암 2단(밝은 면/그늘) + 그림자 경계 또렷하게 + 가장자리 빛(림)
// - 외곽선: 뒷면을 법선 방향으로 화면 픽셀 기준만큼 부풀려 그린다(화면 전체 후처리보다 가벼워 모바일용)
// - 속성 이름은 glTFast 재질과 같게(baseColorFactor·baseColorTexture …) → HitFlash·TintPart 가 그대로 동작
// - 재질은 코드(World/Toon.cs)가 원래 재질에서 색·텍스처를 옮겨 만든다
Shader "Horango/Toon"
{
    Properties
    {
        baseColorFactor ("Base Color", Color) = (1, 1, 1, 1)
        baseColorTexture ("Base Map", 2D) = "white" {}
        alphaCutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [HDR] emissiveFactor ("Emissive", Color) = (0, 0, 0, 1)
        emissiveTexture ("Emissive Map", 2D) = "white" {}

        _ShadeStep ("Shade Step (N·L)", Range(-1, 1)) = -0.1
        _ShadeSoft ("Shade Softness", Range(0.001, 0.5)) = 0.05
        _ShadeColor ("Shade Tint", Color) = (0.78, 0.74, 0.92, 1)
        _ShadeLight ("Light in Shade", Range(0, 1)) = 0.5
        _LitStrength ("Light Strength", Range(0, 2)) = 1.0
        _RimStrength ("Rim", Range(0, 1)) = 0.2
        _RimPower ("Rim Power", Range(1, 8)) = 4

        _OutlineWidth ("Outline Width (px at 1080p)", Range(0, 6)) = 2
        _OutlineColor ("Outline Color", Color) = (0.1, 0.07, 0.06, 1)
        _OutlineFromBase ("Outline Tint From Base", Range(0, 1)) = 0.55

        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 baseColorFactor;
            float4 baseColorTexture_ST;
            float alphaCutoff;
            float4 emissiveFactor;
            float4 emissiveTexture_ST;
            float _ShadeStep;
            float _ShadeSoft;
            float4 _ShadeColor;
            float _ShadeLight;
            float _LitStrength;
            float _RimStrength;
            float _RimPower;
            float _OutlineWidth;
            float4 _OutlineColor;
            float _OutlineFromBase;
            float _Cull;
        CBUFFER_END

        TEXTURE2D(baseColorTexture);  SAMPLER(samplerbaseColorTexture);
        TEXTURE2D(emissiveTexture);   SAMPLER(sampleremissiveTexture);

        half4 SampleBase(float2 uv)
        {
            return SAMPLE_TEXTURE2D(baseColorTexture, samplerbaseColorTexture, uv) * baseColorFactor;
        }

        void ClipAlpha(half a)
        {
            #if defined(_ALPHATEST_ON)
                clip(a - alphaCutoff);
            #endif
        }
        ENDHLSL

        // ───────────────────────── 1. 색 (툰 명암)
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull [_Cull]
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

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
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, baseColorTexture);
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half Band(half ndl)
            {
                return smoothstep(_ShadeStep - _ShadeSoft, _ShadeStep + _ShadeSoft, ndl);
            }

            half4 Frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 baseCol = SampleBase(i.uv);
                ClipAlpha(baseCol.a);
                half3 albedo = baseCol.rgb;

                float3 n = normalize(i.normalWS);
                n = front ? n : -n;
                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);

                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half shadow = smoothstep(0.35h, 0.65h, mainLight.shadowAttenuation);
                half lit = Band(dot(n, mainLight.direction)) * shadow;
                half3 lightCol = mainLight.color * mainLight.distanceAttenuation * _LitStrength;
                half3 ambient = SampleSH(n);

                half3 shadeLight = ambient + lightCol * _ShadeColor.rgb * _ShadeLight;
                half3 litLight = ambient + lightCol;
                half3 col = albedo * lerp(shadeLight, litLight, lit);

                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        half a = l.distanceAttenuation * l.shadowAttenuation;
                        col += albedo * l.color * a * Band(dot(n, l.direction));
                    LIGHT_LOOP_END
                #endif

                half rim = pow(1.0h - saturate(dot(n, viewDir)), _RimPower) * _RimStrength;
                col += rim * (mainLight.color * (0.35h + 0.65h * lit)) * (0.5h + albedo);

                col += SAMPLE_TEXTURE2D(emissiveTexture, sampleremissiveTexture, i.uv).rgb * emissiveFactor.rgb;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ───────────────────────── 2. 외곽선 (뒷면 부풀리기)
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #pragma multi_compile_instancing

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
                float2 uv : TEXCOORD0;
                half fogFactor : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float4 cs = TransformObjectToHClip(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                float2 dir = mul((float3x3)GetWorldToHClipMatrix(), nWS).xy;
                float len = length(dir);
                dir = len > 1e-5 ? dir / len : float2(0, 0);
                // 두께 = 1080p 기준 픽셀 수, 화면 짧은 변 길이에 맞춰 늘림(휴대폰·PC 같은 느낌)
                float px = _OutlineWidth * min(_ScreenParams.x, _ScreenParams.y) / 1080.0;
                cs.xy += dir * (px * 2.0 / _ScreenParams.xy) * cs.w;
                o.positionCS = cs;
                o.uv = TRANSFORM_TEX(v.uv, baseColorTexture);
                o.fogFactor = ComputeFogFactor(cs.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 baseCol = SampleBase(i.uv);
                ClipAlpha(baseCol.a);
                half3 col = lerp(_OutlineColor.rgb, baseCol.rgb * 0.28h, _OutlineFromBase);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // ───────────────────────── 3. 그림자 던지기
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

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
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                float3 positionWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                o.positionCS = ApplyShadowClamping(cs);
                o.uv = TRANSFORM_TEX(v.uv, baseColorTexture);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(SampleBase(i.uv).a);
                return 0;
            }
            ENDHLSL
        }

        // ───────────────────────── 4. 깊이 (깊이 텍스처·물가 효과용)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = TRANSFORM_TEX(v.uv, baseColorTexture);
                return o;
            }

            half Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(SampleBase(i.uv).a);
                return i.positionCS.z;
            }
            ENDHLSL
        }

        // ───────────────────────── 5. 깊이+법선 (PC의 SSAO용)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_local _ _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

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
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_TRANSFER_INSTANCE_ID(v, o);
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = TRANSFORM_TEX(v.uv, baseColorTexture);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                ClipAlpha(SampleBase(i.uv).a);
                float3 n = normalize(i.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 oct = PackNormalOctQuadEncode(n);
                    return half4(PackFloat2To888(saturate(oct * 0.5 + 0.5)), 0.0);
                #else
                    return half4(n, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
