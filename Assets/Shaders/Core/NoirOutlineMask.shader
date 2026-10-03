// Screen-space outline - mask pass.
// Draws ONLY the renderers registered in OutlineManager, flattened to white.
// Rendered into an R8 target so NoirOutlineComposite can find the union
// silhouette. Never rendered to the camera directly.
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
            ColorMask R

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
            };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(1.0h, 0.0h, 0.0h, 1.0h);
            }
            ENDHLSL
        }
    }

    Fallback Off
}