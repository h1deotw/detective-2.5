// Screen-space outline - mask pass.
// Draws ONLY the renderers registered in OutlineManager, flattened to white.
// Rendered into an RG target: R is the mask (1.0 = silhouette), G carries the
// eye depth of the silhouette in metres. NoirOutlineComposite dilates R to find
// the union silhouette and uses G to drop the band where nearer geometry (the
// floor at the feet) already covers it. Never rendered to the camera directly.
Shader "Hidden/Noir/OutlineMask"
{
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "NoirOutlineMask"

            Cull Off
            ZWrite Off
            ZTest LEqual
            Blend Off
            ColorMask RG

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float eyeDepth : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.eyeDepth = -mul(UNITY_MATRIX_V, float4(positionWS, 1.0)).z;
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // R: silhouette mask. G: eye depth in metres (full float on purpose -
                // the composite reconstructs depth from it, and half quantisation
                // would add ~4 mm of noise in the 4-6 m range).
                return float4(1.0, input.eyeDepth, 0.0, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}