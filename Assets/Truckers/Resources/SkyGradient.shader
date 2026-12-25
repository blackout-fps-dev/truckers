Shader "Truckers/SkyGradient"
{
    Properties
    {
        _MainTex ("Gradient", 2D) = "white" {}
    }
    SubShader
    {
        // Background queue and no depth write: the dome is a backdrop, never an occluder, so it
        // can never hide the ground however large its radius is. No fog either, because the
        // whole point of the dome is that it *is* the haze at the horizon.
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                return tex2D(_MainTex, i.uv);
            }
            ENDCG
        }
    }
    Fallback "Unlit/Texture"
}
