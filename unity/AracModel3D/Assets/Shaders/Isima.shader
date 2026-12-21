// Vurgulanan parçanın ışıması (seçici bloom), VurguIsimasi.cs kullanır. Üç geçiş:
//  0) maske: parça düşük çözünürlüklü dokuya düz beyaz çizilir (nabız _VurguNabiz ile, PartHighlighter ayarlar)
//  1) bulanıklaştırma: 9 örneklik Gauss, bilineer süzme sayesinde 5 okumayla; yön _BlurDir (doku pikseli)
//  2) birleştirme: bulanık maske _Color ile boyanıp ekrana eklemeli karıştırılır
Shader "AracModel3D/Isima"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "black" {}
        _Color ("Işıma rengi (yoğunluk dahil)", Color) = (0.9, 0.27, 0.16, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass // 0: maske
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half _VurguNabiz;

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            half4 frag() : SV_Target
            {
                return _VurguNabiz;
            }
            ENDCG
        }

        Pass // 1: bulanıklaştırma (tek yön)
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float4 _BlurDir;

            half4 frag(v2f_img i) : SV_Target
            {
                float2 d = _BlurDir.xy * _MainTex_TexelSize.xy;
                half c = tex2D(_MainTex, i.uv).r * 0.2270270;
                c += (tex2D(_MainTex, i.uv + d * 1.3846154).r + tex2D(_MainTex, i.uv - d * 1.3846154).r) * 0.3162162;
                c += (tex2D(_MainTex, i.uv + d * 3.2307692).r + tex2D(_MainTex, i.uv - d * 3.2307692).r) * 0.0702703;
                return c;
            }
            ENDCG
        }

        Pass // 2: ekrana eklemeli birleştirme
        {
            Blend One One

            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            half4 _Color;

            half4 frag(v2f_img i) : SV_Target
            {
                return half4(_Color.rgb * tex2D(_MainTex, i.uv).r, 0);
            }
            ENDCG
        }
    }
}
