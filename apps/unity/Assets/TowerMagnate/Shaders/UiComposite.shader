// Puts the UI of a shot over the camera image: Graphics.Blit of the panel's texture onto the
// camera's half-float linear target. The panel's texture is sRGB, so sampling it gives linear
// values, the same space as the target. The panel draws premultiplied colors onto a transparent
// clear, so "over" is One, OneMinusSrcAlpha.
Shader "Hidden/TowerMagnate/UiComposite"
{
    Properties
    {
        _MainTex ("UI", 2D) = "black" {}
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always
        Blend One OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment Frag

            #include "UnityCG.cginc"

            sampler2D _MainTex;

            float4 Frag(v2f_img input) : SV_Target
            {
                return tex2D(_MainTex, input.uv);
            }
            ENDCG
        }
    }
}
