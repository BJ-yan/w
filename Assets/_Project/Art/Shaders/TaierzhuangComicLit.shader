Shader "W/TaierzhuangComicLit"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor("Base Color", Color) = (1, 1, 1, 1)
        _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Range(0.0, 2.0)) = 0.85

        [Header(American Comic CoH3 Shading)]
        _ShadowColor("Shadow Tint", Color) = (0.44, 0.48, 0.58, 1)
        _RampThreshold("Cel Ramp Threshold", Range(-0.2, 0.6)) = 0.14
        _RampSmoothness("Cel Ramp Smoothness", Range(0.02, 0.45)) = 0.18
        _RimColor("Warm Rim Color", Color) = (1.0, 0.92, 0.76, 1)
        _RimStrength("Rim Strength", Range(0.0, 1.0)) = 0.24
        _RimPower("Rim Power", Range(1.0, 8.0)) = 3.4
        _InkColor("Comic Ink Edge Color", Color) = (0.11, 0.09, 0.08, 1)
        _InkStrength("Comic Ink Edge Strength", Range(0.0, 1.0)) = 0.26
        _SpecStrength("Stylized Specular", Range(0.0, 1.0)) = 0.12
        _Glossiness("Specular Sharpness", Range(4.0, 96.0)) = 24.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
        }
        LOD 250

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half4 _ShadowColor;
                half _RampThreshold;
                half _RampSmoothness;
                half4 _RimColor;
                half _RimStrength;
                half _RimPower;
                half4 _InkColor;
                half _InkStrength;
                half _SpecStrength;
                half _Glossiness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float4 tangentOS  : TANGENT;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float2 uv          : TEXCOORD0;
                float3 positionWS  : TEXCOORD1;
                float3 normalWS    : TEXCOORD2;
                float3 tangentWS   : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float  fogFactor   : TEXCOORD5;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                VertexPositionInputs posInputs = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                output.positionCS = posInputs.positionCS;
                output.positionWS = posInputs.positionWS;
                output.normalWS = normInputs.normalWS;
                output.tangentWS = normInputs.tangentWS;
                output.bitangentWS = normInputs.bitangentWS;
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(posInputs.positionCS.z);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);

                half4 texCol = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
                half3 albedo = texCol.rgb * _BaseColor.rgb;

                // 切线空间法线扰动（勾勒笔触与建筑砖瓦微立体）
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3x3 tbn = float3x3(
                    normalize(input.tangentWS),
                    normalize(input.bitangentWS),
                    normalize(input.normalWS));
                half3 normalWS = normalize(mul(normalTS, tbn));

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);

                half ndl = dot(normalWS, mainLight.direction);
                half shadowAtten = mainLight.shadowAttenuation * mainLight.distanceAttenuation;

                // 美漫厚涂软阶梯明暗交界（向阳暖亮 + 背光冷蓝青阴影，告别灰脏线性漫反射）
                half celLit = smoothstep(_RampThreshold - _RampSmoothness, _RampThreshold + _RampSmoothness, ndl);
                half litFactor = celLit * lerp(0.32h, 1.0h, shadowAtten);

                half3 ambient = SampleSH(normalWS) * 0.42h;
                half3 shadowTint = _ShadowColor.rgb + ambient * 0.55h;
                half3 sunTint = mainLight.color.rgb * 1.08h + ambient * 0.35h;
                half3 diffuse = albedo * lerp(shadowTint, sunTint, litFactor);

                // 风格化硬朗高光（金属钢盔、枪管、釉面瓦棱）
                half3 viewDirWS = normalize(GetWorldSpaceViewDir(input.positionWS));
                half3 halfVec = normalize(mainLight.direction + viewDirWS);
                half ndh = saturate(dot(normalWS, halfVec));
                half specStep = smoothstep(0.45h, 0.58h, pow(ndh, _Glossiness));
                half3 spec = mainLight.color.rgb * specStep * _SpecStrength * shadowAtten;

                // 暖阳轮廓光 + 美漫黑墨微勾边（极大增强 RTS 俯视人物/载具与建筑轮廓辨识度）
                half ndv = saturate(dot(normalWS, viewDirWS));
                half fresnel = pow(1.0h - ndv, _RimPower);
                half3 warmRim = _RimColor.rgb * fresnel * _RimStrength * saturate(ndl * 0.5h + 0.65h);

                half inkEdge = smoothstep(0.70h, 0.92h, 1.0h - ndv) * _InkStrength;
                half3 finalCol = diffuse + spec + warmRim;
                finalCol = lerp(finalCol, _InkColor.rgb * (albedo + 0.12h), inkEdge);

                // SSAO 接触阴影叠加
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 normalizedScreenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    AmbientOcclusionFactor aoFactor = GetScreenSpaceAmbientOcclusion(normalizedScreenUV);
                    finalCol *= lerp(1.0h, aoFactor.indirectAmbientOcclusion, 0.55h);
                #endif

                finalCol = MixFog(finalCol, input.fogFactor);
                return half4(finalCol, 1.0h);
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

            HLSLPROGRAM
            #pragma vertex ShadowPassVertex
            #pragma fragment ShadowPassFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/ShadowCasterPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthOnlyVertex
            #pragma fragment DepthOnlyFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthOnlyPass.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/DepthNormalsPass.hlsl"
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
