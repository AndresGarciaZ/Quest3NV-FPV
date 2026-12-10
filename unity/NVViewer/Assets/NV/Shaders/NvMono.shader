// NV/Mono — draws a single-channel (R8) luma texture as greyscale.
// Unlit and render-pipeline agnostic (plain vertex/fragment pass; URP runs it as
// "SRPDefaultUnlit"). Stereo-instancing macros are REQUIRED on Quest: both eyes are
// drawn in one instanced pass, and without them the quad appears in one eye only.
Shader "NV/Mono"
{
    Properties
    {
        _MainTex ("Luma (R8)", 2D) = "black" {}
        _Gain    ("Digital gain", Range(0, 16)) = 1      // multiplies luma before the curve
        _Gamma   ("Gamma exponent", Range(0.2, 3)) = 1   // y^_Gamma: <1 lifts shadows
        _Invert  ("Invert (white-hot style)", Range(0, 1)) = 0
        _Bin     ("Noise filter (software binning)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            ZWrite On
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;                  // (1/width, 1/height, width, height)
            float _Gain, _Gamma, _Invert, _Bin;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID          // which eye/instance this vertex belongs to
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO              // carries the eye index to the rasterizer
            };

            v2f vert (appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);             // selects the eye's view-projection matrix
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                // Only .r carries data: the camera is mono and frames are uploaded as R8.
                float y;
                if (_Bin > 0.5)
                {
                    // Software binning: four bilinear taps half a texel off-centre. Each tap
                    // averages a 2x2 block, so together they cover 3x3 texels with 1-2-1 tent
                    // weights: random noise drops ~2.7x for about one display pixel of blur
                    // (the display shows ~25 px/deg; the feed is ~50 px/deg, so little is lost).
                    float2 h = 0.5 * _MainTex_TexelSize.xy;
                    y = 0.25 * (tex2D(_MainTex, i.uv + float2(-h.x, -h.y)).r
                              + tex2D(_MainTex, i.uv + float2( h.x, -h.y)).r
                              + tex2D(_MainTex, i.uv + float2(-h.x,  h.y)).r
                              + tex2D(_MainTex, i.uv + float2( h.x,  h.y)).r);
                }
                else y = tex2D(_MainTex, i.uv).r;
                y = saturate(y * _Gain);
                y = pow(y, _Gamma);
                y = lerp(y, 1.0 - y, _Invert);
                return fixed4(y, y, y, 1);
            }
            ENDCG
        }
    }
}
