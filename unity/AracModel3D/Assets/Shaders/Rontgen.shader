// Kaporta ve camlar için "röntgen" görünümü (3d/onizleme_render.py içindeki _rontgen malzemesinin karşılığı):
// yüzün ortası neredeyse saydam, bakış açısına göre yatıklaşan kenarlar mavi parlar (Fresnel). Yalnızca ön yüzler
// çizilir; içteki motor ve parçalar net görünür. Mobil için tek geçiş, doku yok, gölge yok.
Shader "AracModel3D/Rontgen"
{
    Properties
    {
        _Color ("Gövde rengi (alfa = ortadaki saydamlık)", Color) = (0.45, 0.62, 0.85, 0.06)
        _RimColor ("Kenar parlaması", Color) = (0.32, 0.62, 1.0, 1)
        _RimPower ("Kenar keskinliği", Range(0.5, 8)) = 4.5
        _RimStrength ("Kenar gücü", Range(0, 3)) = 1.4
        _SpecStrength ("Parlama (ana ışık)", Range(0, 2)) = 0.6
        _Opacity ("Genel görünürlük (patlatmada azalır)", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            ZWrite Off
            Cull Back
            // Önceden çarpılmış alfa: renk kendi içinde alfayla çarpılı gelir, parlama toplanır gibi davranır.
            Blend One OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half _SpecStrength;
            half _Opacity;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 normal : TEXCOORD0;
                float3 viewDir : TEXCOORD1;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.viewDir = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                half3 n = normalize(i.normal);
                half3 v = normalize(i.viewDir);
                half ndv = saturate(dot(n, v));
                half rim = pow(1 - ndv, _RimPower) * _RimStrength;

                // Ana ışıktan (önden) gelen dar bir parlama: gövde hatları seçilsin.
                half3 l = normalize(_WorldSpaceLightPos0.xyz);
                half spec = pow(saturate(dot(n, normalize(l + v))), 48) * _SpecStrength;

                half a = saturate(_Color.a + rim * 0.35 + spec * 0.4) * _Opacity;
                half3 c = (_Color.rgb * _Color.a + _RimColor.rgb * rim + spec) * _Opacity;
                return half4(c, a);
            }
            ENDCG
        }
    }
}
