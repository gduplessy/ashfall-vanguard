// Flat-colour additive silhouette for the arena squad rim light: ignores the texture's colour and keeps only its
// alpha, so a slightly enlarged copy behind a dark figure reads as a crisp class-coloured edge. Unlit (no Light2D).
Shader "Ashfall/ArenaRim"
{
    Properties { _MainTex ("Texture", 2D) = "white" {} _Intensity ("Intensity", Float) = 1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend One One
        ZWrite Off Cull Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial) float4 _MainTex_ST; float _Intensity; CBUFFER_END
            struct A { float4 pos : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
            V vert(A i) { V o; o.pos = TransformObjectToHClip(i.pos.xyz); o.uv = i.uv; o.col = i.col; return o; }
            half4 frag(V i) : SV_Target
            {
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a * i.col.a;
                // Square the alpha so semi-transparent fringe/antialias pixels do not smear into a soft halo.
                return half4(i.col.rgb * (a * a) * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
