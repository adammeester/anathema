Shader "Caelith/VotiveRadiance"
{
    Properties
    {
        _MainTex("Light map", 2D) = "white" {}
        _Radiance("Linear radiance and opacity", Vector) = (1,0.3,0.02,0.2)
        _Fade("Envelope", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            ZWrite Off
            ZTest LEqual
            Cull [_Cull]
            Blend One OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _Radiance;
            float _Fade;
            struct Input { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct Output { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Output vert(Input input)
            {
                Output o;
                o.position = UnityObjectToClipPos(input.vertex);
                o.uv = input.uv;
                return o;
            }
            float4 frag(Output i) : SV_Target
            {
                float3 light = _Radiance.rgb * tex2D(_MainTex,i.uv).rgb;
                #ifdef UNITY_COLORSPACE_GAMMA
                light = LinearToGammaSpace(light);
                #endif
                return float4(light * _Fade, saturate(_Radiance.a * _Fade));
            }
            ENDCG
        }
    }
}
