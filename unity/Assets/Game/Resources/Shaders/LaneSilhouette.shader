// Additive solid-colour silhouette for lane rim lights: uses only the sprite's alpha, tinted by vertex colour.
// Unlit (no Light2D) so it is safe on the Tensor G5 / PowerVR path; mirrors AdditiveGlow's structure.
// _Intensity stays at 1 so the rim never exceeds the bloom threshold (a controlled edge, not a white-hot outline).
Shader "Ashfall/LaneSilhouette"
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
                half a = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a;
                // Square the alpha so soft AA fringes stay thin instead of haloing.
                a *= a * i.col.a;
                return half4(i.col.rgb * a * _Intensity, 0);
            }
            ENDHLSL
        }
    }
}
