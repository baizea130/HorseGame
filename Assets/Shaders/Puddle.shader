Shader "Custom/Puddle"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.22, 0.30, 0.35, 0.75)
        _ShallowColor ("Shallow Color", Color) = (0.35, 0.45, 0.50, 1)
        _DeepColor ("Deep Color", Color) = (0.10, 0.16, 0.22, 1)

        _RippleScale ("Ripple Scale", Range(1, 60)) = 18
        _RippleSpeed ("Ripple Speed", Range(0, 3)) = 0.9
        _RippleStrength ("Ripple Strength", Range(0, 2)) = 0.55

        _DepthTint ("Depth Tint", Range(0.1, 6)) = 2.2
        _EdgeFoamColor ("Edge Foam Color", Color) = (0.80, 0.90, 0.95, 0.75)
        _EdgeFoamWidth ("Edge Foam Width", Range(0.02, 2)) = 0.35

        _Smoothness ("Smoothness", Range(0, 1)) = 0.85
        _Opacity ("Opacity", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "RenderType"="Transparent"
            "IgnoreProjector"="True"
        }

        LOD 200
        Cull Back
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

            fixed4 _BaseColor;
            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _EdgeFoamColor;

            float _RippleScale;
            float _RippleSpeed;
            float _RippleStrength;
            float _DepthTint;
            float _EdgeFoamWidth;
            float _Smoothness;
            float _Opacity;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1;
                float3 worldPos : TEXCOORD2;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.screenPos = ComputeScreenPos(o.pos);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.uv * _RippleScale;
                float t = _Time.y * _RippleSpeed;

                float waveA = sin(uv.x * 1.20 + t * 1.30) * cos(uv.y * 1.65 - t * 0.95);
                float waveB = sin((uv.x + uv.y) * 1.05 - t * 1.55);
                float wave = (waveA + waveB) * 0.5;

                float ddxWave = ddx(wave);
                float ddyWave = ddy(wave);
                float2 ripple = float2(ddxWave, ddyWave) * _RippleStrength;
                float3 normalWS = normalize(float3(ripple.x, 1.0, ripple.y));

                float sceneEyeDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(i.screenPos)));
                float surfaceEyeDepth = i.screenPos.w;
                float depthDelta = max(0.0, sceneEyeDepth - surfaceEyeDepth);

                float deepFactor = saturate(depthDelta * _DepthTint);
                float shoreFactor = 1.0 - saturate(depthDelta / max(_EdgeFoamWidth, 0.0001));

                float3 waterColor = lerp(_ShallowColor.rgb, _DeepColor.rgb, deepFactor);
                waterColor *= _BaseColor.rgb;

                float3 viewDir = normalize(_WorldSpaceCameraPos.xyz - i.worldPos);
                float3 fakeLightDir = normalize(float3(0.35, 1.0, 0.25));
                float3 halfDir = normalize(viewDir + fakeLightDir);

                float ndotl = saturate(dot(normalWS, fakeLightDir));
                float ndoth = saturate(dot(normalWS, halfDir));
                float fresnel = pow(1.0 - saturate(dot(normalWS, viewDir)), 3.0);

                float3 diffuse = waterColor * (0.30 + ndotl * 0.70);
                float specPower = lerp(12.0, 96.0, _Smoothness);
                float specular = pow(ndoth, specPower) * _Smoothness;

                float3 color = diffuse + specular.xxx * 0.35 + fresnel.xxx * 0.18;
                color = lerp(color, _EdgeFoamColor.rgb, shoreFactor * _EdgeFoamColor.a);

                float alpha = saturate(_Opacity * _BaseColor.a);
                return fixed4(color, alpha);
            }
            ENDCG
        }
    }

    Fallback "Transparent/Diffuse"
}
