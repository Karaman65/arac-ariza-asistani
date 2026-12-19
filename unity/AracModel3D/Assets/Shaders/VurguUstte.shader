// Vurgulanan parçanın üstüne çizilen yarı saydam katman. ZTest Always: parça başka parçaların
// (bobin, şasi, kaporta) arkasında kalsa bile görünür. Parçanın kendisi ayrıca kırmızı yanıp söner.
Shader "AracModel3D/VurguUstte"
{
    Properties
    {
        _Color ("Renk", Color) = (1, 0.15, 0.1, 0.45)
    }
    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }

            fixed4 frag() : SV_Target
            {
                return _Color;
            }
            ENDCG
        }
    }
}
