// Horango 바닥 셰이더 (URP 17, PC Forward+ · 모바일 Forward) — 화면 방식 "그림 세상"(Look.Painted) 전용
// - 바닥 색 지도(_BaseMap, 4px/m — 지역 색·얼룩)는 그대로 쓰고, 그 위에 바닥 질감 5장(풀·숲·바위·흙·재)을 얹는다
// - 어느 질감을 쓸지는 섞기 지도(_SplatMap: R 숲 · G 바위 · B 흙/모래 · A 재, 나머지 = 풀)가 정한다
// - 경계는 질감의 밝기를 따라 들쭉날쭉하게 섞어(높이 섞기) 색이 번지는 띠가 안 보이게 한다
// - 질감은 땅 좌표(m)로 깔고, 같은 질감을 크게 한 번 더 겹쳐 반복 무늬를 흐린다
Shader "Horango/Ground"
{
    Properties
    {
        _BaseMap ("Color Map", 2D) = "white" {}
        _SplatMap ("Splat Map (R forest, G rock, B dirt, A ash)", 2D) = "black" {}
        _Tex0 ("Grass", 2D) = "gray" {}
        _Tex1 ("Forest", 2D) = "gray" {}
        _Tex2 ("Rock", 2D) = "gray" {}
        _Tex3 ("Dirt", 2D) = "gray" {}
        _Tex4 ("Ash", 2D) = "gray" {}
        _Mean0 ("Grass Mean", Vector) = (0.5, 0.5, 0.5, 1)
        _Mean1 ("Forest Mean", Vector) = (0.5, 0.5, 0.5, 1)
        _Mean2 ("Rock Mean", Vector) = (0.5, 0.5, 0.5, 1)
        _Mean3 ("Dirt Mean", Vector) = (0.5, 0.5, 0.5, 1)
        _Mean4 ("Ash Mean", Vector) = (0.5, 0.5, 0.5, 1)
        _Tile ("Tiles per meter", Float) = 0.33
        _Detail ("Detail Strength", Range(0, 1.5)) = 1
        _HueMix ("Texture Hue Mix", Range(0, 1)) = 0.35
        _Edge ("Blend Edge Roughness", Range(0, 1)) = 0.4
        _Tint ("Ground Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float4 _SplatMap_ST;
            float4 _Mean0;
            float4 _Mean1;
            float4 _Mean2;
            float4 _Mean3;
            float4 _Mean4;
            float _Tile;
            float _Detail;
            float _HueMix;
            float _Edge;
            float4 _Tint;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "GroundForward"
            Tags { "LightMode" = "UniversalForwardOnly" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);   SAMPLER(sampler_BaseMap);
            TEXTURE2D(_SplatMap);  SAMPLER(sampler_SplatMap);
            TEXTURE2D(_Tex0);      SAMPLER(sampler_Tex0);
            TEXTURE2D(_Tex1);
            TEXTURE2D(_Tex2);
            TEXTURE2D(_Tex3);
            TEXTURE2D(_Tex4);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half Lum(half3 c) { return dot(c, half3(0.2126h, 0.7152h, 0.0722h)); }

            // 한 겹: 가까이 깐 질감에 크게 깐 같은 질감의 밝기 차이를 곱해 반복 무늬를 흐린다.
            // 돌려주는 값은 평균 밝기가 1 안팎인 색 (rgb) — _HueMix 만큼만 질감 고유 색을 남긴다.
            half3 Layer(TEXTURE2D_PARAM(tex, smp), float2 uvNear, float2 uvFar, half3 mean)
            {
                half3 a = SAMPLE_TEXTURE2D(tex, smp, uvNear).rgb;
                half3 b = SAMPLE_TEXTURE2D(tex, smp, uvFar).rgb;
                half m = max(Lum(mean), 0.002h);
                half3 c = a * lerp(1.0h, Lum(b) / m, 0.5h);
                half3 neutral = Lum(c) / m;          // 밝기 차이만
                half3 hued = c / m;                  // 질감 색까지
                return min(lerp(neutral, hued, _HueMix), 3.0h);
            }

            half Edge(half w, half3 layer)
            {
                // 밝은 알갱이(돌·마른 잎)가 먼저 드러나고 어두운 틈은 늦게 바뀐다
                half h = w + (Lum(layer) - 1.0h) * _Edge * 0.5h;
                return smoothstep(0.38h, 0.62h, h) * step(0.004h, w);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half3 macro = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb;
                half4 splat = SAMPLE_TEXTURE2D(_SplatMap, sampler_SplatMap, i.uv);

                float2 uvNear = i.positionWS.xz * _Tile;
                // 크게 한 번 더: 약 3.7배 크게, 33° 돌려서
                float2 uvFar = float2(dot(i.positionWS.xz, float2(0.8387, -0.5446)), dot(i.positionWS.xz, float2(0.5446, 0.8387))) * (_Tile * 0.27);

                half3 d = Layer(TEXTURE2D_ARGS(_Tex0, sampler_Tex0), uvNear, uvFar, _Mean0.rgb);
                half3 l1 = Layer(TEXTURE2D_ARGS(_Tex1, sampler_Tex0), uvNear, uvFar, _Mean1.rgb);
                d = lerp(d, l1, Edge(splat.r, l1));
                half3 l2 = Layer(TEXTURE2D_ARGS(_Tex2, sampler_Tex0), uvNear, uvFar, _Mean2.rgb);
                d = lerp(d, l2, Edge(splat.g, l2));
                half3 l4 = Layer(TEXTURE2D_ARGS(_Tex4, sampler_Tex0), uvNear, uvFar, _Mean4.rgb);
                d = lerp(d, l4, Edge(splat.a, l4));
                half3 l3 = Layer(TEXTURE2D_ARGS(_Tex3, sampler_Tex0), uvNear, uvFar, _Mean3.rgb);
                d = lerp(d, l3, Edge(splat.b, l3));

                half3 albedo = macro * _Tint.rgb * lerp(half3(1, 1, 1), d, _Detail);

                float3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half3 direct = mainLight.color * (mainLight.distanceAttenuation * mainLight.shadowAttenuation * saturate(dot(n, mainLight.direction)));
                half3 ambient = SampleSH(n);

                float2 screenUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    AmbientOcclusionFactor ao = GetScreenSpaceAmbientOcclusion(screenUV);
                    direct *= ao.directAmbientOcclusion;
                    ambient *= ao.indirectAmbientOcclusion;
                #endif

                half3 light = ambient + direct;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = i.positionWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint lightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(lightCount)
                        Light l = GetAdditionalLight(lightIndex, i.positionWS, half4(1, 1, 1, 1));
                        light += l.color * (l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)));
                    LIGHT_LOOP_END
                #endif

                half3 col = albedo * light;
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
            ENDHLSL
        }

        // 깊이 (깊이 텍스처·물가 효과용)
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                return o;
            }

            half Frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        // 깊이+법선 (PC의 SSAO용)
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 2.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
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
