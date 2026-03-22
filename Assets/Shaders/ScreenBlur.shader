Shader "Hidden/Custom/ScreenBlur"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _BlurTex ("Blur Tex", 2D) = "black" {}
        _BlurSize ("Blur Size", Float) = 1.0
        _ClearDistance ("Clear Distance", Float) = 8.0
        _BlurTransition ("Blur Transition", Float) = 12.0
    }

    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 stepUV = float2(_MainTex_TexelSize.x * _BlurSize, 0.0);

                fixed4 c = tex2D(_MainTex, uv) * 0.227027;
                c += tex2D(_MainTex, uv + stepUV * 1.384615) * 0.316216;
                c += tex2D(_MainTex, uv - stepUV * 1.384615) * 0.316216;
                c += tex2D(_MainTex, uv + stepUV * 3.230769) * 0.070270;
                c += tex2D(_MainTex, uv - stepUV * 3.230769) * 0.070270;
                return c;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _BlurSize;

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float2 stepUV = float2(0.0, _MainTex_TexelSize.y * _BlurSize);

                fixed4 c = tex2D(_MainTex, uv) * 0.227027;
                c += tex2D(_MainTex, uv + stepUV * 1.384615) * 0.316216;
                c += tex2D(_MainTex, uv - stepUV * 1.384615) * 0.316216;
                c += tex2D(_MainTex, uv + stepUV * 3.230769) * 0.070270;
                c += tex2D(_MainTex, uv - stepUV * 3.230769) * 0.070270;
                return c;
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            sampler2D _BlurTex;
            float _ClearDistance;
            float _BlurTransition;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                fixed4 originalCol = tex2D(_MainTex, uv);
                fixed4 blurredCol = tex2D(_BlurTex, uv);

                float rawDepth = SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, uv);
                float eyeDepth = LinearEyeDepth(rawDepth);
                float transition = max(_BlurTransition, 0.001);
                float blurFactor = saturate((eyeDepth - _ClearDistance) / transition);

                return lerp(originalCol, blurredCol, blurFactor);
            }
            ENDCG
        }
    }

    Fallback Off
}
