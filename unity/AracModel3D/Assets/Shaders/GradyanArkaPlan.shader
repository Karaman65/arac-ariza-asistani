// Arka plan: ekranın üstünden altına koyu lacivertten siyaha geçen gradyan, ortada hafif aydınlık.
// Gökyüzü (Skybox) olarak çizilir ama renk kamera yönünden değil ekran konumundan gelir; kamera dönerken
// arka plan sabit kalır. Doku yok.
Shader "AracModel3D/GradyanArkaPlan"
{
    Properties
    {
        _TopColor ("Üst", Color) = (0.07, 0.11, 0.22, 1)
        _BottomColor ("Alt", Color) = (0.01, 0.012, 0.025, 1)
        _CenterGlow ("Orta aydınlığı", Range(0, 1)) = 0.35
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _TopColor;
            fixed4 _BottomColor;
            half _CenterGlow;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 screen : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen = ComputeScreenPos(o.pos);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = i.screen.xy / i.screen.w;
                half3 c = lerp(_BottomColor.rgb, _TopColor.rgb, smoothstep(0.0, 1.0, uv.y));
                // Ekranın ortasında (aracın arkasında) hafif bir aydınlık; kenarlara doğru kararır.
                float2 d = (uv - float2(0.5, 0.45)) * float2(1.0, 0.6);
                c += _TopColor.rgb * _CenterGlow * saturate(1 - dot(d, d) * 6);
                return fixed4(c, 1);
            }
            ENDCG
        }
    }
}
