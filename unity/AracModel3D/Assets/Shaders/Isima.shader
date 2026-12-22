// Parça ışıması (seçici bloom), VurguIsimasi.cs kullanır. İki maske aynı dokunun iki kanalında taşınır:
// R = arıza vurgusu (kırmızı, nabızlı), G = dokunarak seçilen parça (camgöbeği, sabit). Geçişler:
//  0) arıza maskesi (R): parça düşük çözünürlüklü dokuya çizilir (nabız _VurguNabiz, PartHighlighter ayarlar)
//  1) bulanıklaştırma: 9 örneklik Gauss, bilineer süzme sayesinde 5 okumayla; yön _BlurDir (doku pikseli)
//  2) birleştirme: R × _Color + G × _Color2 ekrana eklemeli karıştırılır
//  3) seçim maskesi (G), ekranda birkaç piksel genişletilmiş (küçük parçanın hâlesi kaybolmasın)
//  4) seçim tonu: seçilen parçanın görünen yüzeyine eklemeli hafif renk, kenarlara doğru artar. Buji, sensör gibi
//     küçük parçalarda ışıma ekranda birkaç piksel kalıyor; ton parçanın kendisini belli eder. Derinlik testli
//     (yalnızca görünen yüzey), kamera olayı AfterForwardAlpha'da çizilir (sahne derinliği o anda bağlı).
Shader "AracModel3D/Isima"
{
    Properties
    {
        _MainTex ("Doku", 2D) = "black" {}
        _Color ("Arıza ışıması (yoğunluk dahil)", Color) = (0.9, 0.27, 0.16, 1)
        _Color2 ("Seçim ışıması (yoğunluk dahil)", Color) = (0.33, 0.57, 0.6, 1)
        _SecimTon ("Seçim tonu", Color) = (0.55, 0.95, 1, 1)
        _TonAyar ("Ton: x orta, y kenar", Vector) = (0.3, 0.9, 0, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass // 0: arıza maskesi (R)
        {
            ColorMask R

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
                half2 c = tex2D(_MainTex, i.uv).rg * 0.2270270;
                c += (tex2D(_MainTex, i.uv + d * 1.3846154).rg + tex2D(_MainTex, i.uv - d * 1.3846154).rg) * 0.3162162;
                c += (tex2D(_MainTex, i.uv + d * 3.2307692).rg + tex2D(_MainTex, i.uv - d * 3.2307692).rg) * 0.0702703;
                return half4(c, 0, 0);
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
            half4 _Color2;

            half4 frag(v2f_img i) : SV_Target
            {
                half2 m = tex2D(_MainTex, i.uv).rg;
                return half4(_Color.rgb * m.r + _Color2.rgb * m.g, 0);
            }
            ENDCG
        }

        Pass // 3: seçim maskesi (G); köşeler ekranda _Genislet kadar dışa itilir ki küçük parçanın hâlesi görünsün
        {
            ColorMask G

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float2 _Genislet; // kırpma uzayında, w = 1 için (2 × piksel / ekran boyutu)

            float4 vert(float4 vertex : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float4 pos = UnityObjectToClipPos(vertex);
                float2 n = TransformViewToProjection(mul((float3x3)UNITY_MATRIX_IT_MV, normal).xy);
                float len = length(n);
                if (len > 1e-5) pos.xy += n / len * _Genislet * pos.w;
                return pos;
            }

            half4 frag() : SV_Target
            {
                return half4(0, 1, 0, 0);
            }
            ENDCG
        }

        Pass // 4: seçim tonu (görünen yüzeye, eklemeli)
        {
            ZTest LEqual
            Offset -1, -1
            Cull Back
            Blend One One

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _SecimTon;
            half4 _TonAyar;

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 normal : TEXCOORD0;
                half3 view : TEXCOORD1;
            };

            v2f vert(float4 vertex : POSITION, float3 normal : NORMAL)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(vertex);
                o.normal = UnityObjectToWorldNormal(normal);
                o.view = WorldSpaceViewDir(vertex);
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                half f = 1 - saturate(dot(normalize(i.normal), normalize(i.view)));
                return half4(_SecimTon.rgb * (_TonAyar.x + _TonAyar.y * f * f), 0);
            }
            ENDCG
        }
    }
}
