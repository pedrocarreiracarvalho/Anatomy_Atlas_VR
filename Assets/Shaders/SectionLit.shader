// Simple lit URP shader with a global cross-section plane.
// Fragments on the positive side of _SectionPlane are discarded while _SectionEnabled = 1.
// Back faces (the inside of a cut surface) are drawn in a darker flat colour, which reads as
// the cut "cap" and makes internal structures easy to see.
Shader "AnatomyAtlas/SectionLit"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardSection"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Smoothness;
            CBUFFER_END

            // Set from C# with Shader.SetGlobalVector / SetGlobalFloat
            float4 _SectionPlane;   // xyz = normal, w = -dot(normal, pointOnPlane)
            float _SectionEnabled;

            // "Atlas" lighting, set by AtlasLook (alpha = 0 when not set -> Unity ambient is used)
            half4 _AtlasSkyColor;
            half4 _AtlasGroundColor;
            half4 _AtlasRimColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert (Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag (Varyings i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                if (_SectionEnabled > 0.5 && dot(_SectionPlane.xyz, i.positionWS) + _SectionPlane.w > 0.0)
                    discard;

                bool isFront = IS_FRONT_VFACE(face, true, false);
                if (!isFront)
                    return half4(_BaseColor.rgb * 0.45, 1.0);

                float3 n = normalize(i.normalWS);
                Light mainLight = GetMainLight();
                half ndl = saturate(dot(n, mainLight.direction));

                half3 ambient = SampleSH(n);
                if (_AtlasSkyColor.a > 0.5)
                    ambient = lerp(_AtlasGroundColor.rgb, _AtlasSkyColor.rgb, n.y * 0.5 + 0.5);

                half3 diffuse = _BaseColor.rgb * (mainLight.color * ndl + ambient);

                float3 viewDir = GetWorldSpaceNormalizeViewDir(i.positionWS);
                float3 h = normalize(mainLight.direction + viewDir);
                half spec = pow(saturate(dot(n, h)), lerp(8.0, 128.0, _Smoothness)) * _Smoothness * 0.5;
                half rim = pow(1.0 - saturate(dot(n, viewDir)), 3.0);

                return half4(diffuse + mainLight.color * spec + _AtlasRimColor.rgb * rim, 1.0);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
