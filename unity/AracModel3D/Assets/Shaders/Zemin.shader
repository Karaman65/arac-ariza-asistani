// Aracın altındaki zemin: koyu, hafif ızgaralı; araçtan uzaklaştıkça arka plana karışarak kaybolur.
// Aracın çevresi biraz daha aydınlık (ışık havuzu); sahte gölgeler bu açık alanın üstünde seçilir.
// Izgara dünya koordinatından hesaplanır (doku yok); çizgiler fwidth ile yumuşatılır.
Shader "AracModel3D/Zemin"
{
    Properties
    {
        _Color ("Zemin", Color) = (0.08, 0.11, 0.18, 0.55)
        _PoolColor ("Araç çevresi (ışık havuzu)", Color) = (0.17, 0.24, 0.38, 1)
        _LineColor ("Izgara çizgisi", Color) = (0.30, 0.50, 0.85, 0.16)
        _Cell ("Izgara aralığı (m)", Float) = 0.5
        _Center ("Merkez (dünya)", Vector) = (0, 0, 0, 0)
        _FadeStart ("Kaybolma başı (m)", Float) = 1.5
        _FadeEnd ("Kaybolma sonu (m)", Float) = 5
    }
    SubShader
    {
        // Opak parçalardan sonra, saydam gövdeden önce çizilir.
        Tags { "Queue" = "Transparent-100" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Back
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _PoolColor;
            fixed4 _LineColor;
            float _Cell;
            float4 _Center;
            float _FadeStart;
            float _FadeEnd;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 p = i.world.xz / _Cell;
                float2 w = fwidth(p);
                float2 g = abs(frac(p - 0.5) - 0.5) / max(w, 1e-4);
                half grid = 1 - saturate(min(g.x, g.y));

                half d = length(i.world.xz - _Center.xz);
                half fade = 1 - smoothstep(_FadeStart, _FadeEnd, d);
                half pool = 1 - smoothstep(0, _FadeStart * 2, d);
                half baseA = _Color.a * fade;
                half lineA = _LineColor.a * grid * fade;
                half3 c = lerp(_Color.rgb, _PoolColor.rgb, pool) * baseA + _LineColor.rgb * lineA;
                return half4(c, saturate(baseA + lineA));
            }
            ENDCG
        }
    }
}
