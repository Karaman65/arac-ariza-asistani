// Tekerlerin ve gövdenin altına konan sahte yumuşak gölge: zemine yatırılmış dörtgende ortadan kenara
// kararan elips. Gerçek gölge hesabı yok (mobilde pahalı); doku yok.
Shader "AracModel3D/SahteGolge"
{
    Properties
    {
        _Color ("Gölge", Color) = (0, 0, 0.01, 0.6)
        _Inner ("Tam koyu yarıçap (0-1)", Range(0, 0.95)) = 0.4
    }
    SubShader
    {
        // Zeminden hemen sonra, saydam gövdeden önce.
        Tags { "Queue" = "Transparent-90" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        ZWrite Off
        Cull Back
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Inner;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord.xy * 2 - 1;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // _Inner yarıçapına kadar düz koyu, sonra kenara doğru yumuşakça söner (r*r gibi hızlı düşüş
                // gövde altında kalıp görünmüyordu).
                half r = 1 - smoothstep(_Inner, 1.0, length(i.uv));
                return fixed4(_Color.rgb, _Color.a * r);
            }
            ENDCG
        }
    }
}
