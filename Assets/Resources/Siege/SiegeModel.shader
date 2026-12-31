// The common enemies of Siege as they are baked by SiegeModelBaker. Every vertex hangs on one bone, and the bones' places in
// every frame of every clip are rows of a texture, so an enemy needs no skeleton and no Animator: all enemies of a model are
// drawn together, each at its own moment of its own clip.
Shader "Anathema/Siege Model"
{
    Properties
    {
        _Bones ("Bones by frame", 2D) = "black" {}
        _Glow ("Glow", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "DisableBatching" = "True" }
        CGPROGRAM
// Upgrade NOTE: excluded shader from OpenGL ES 2.0 because it uses non-square matrices
#pragma exclude_renderers gles
        // addshadow: the shadow is posed too, or it would stand still under a running enemy.
        #pragma surface surf Standard vertex:pose addshadow fullforwardshadows nolightmap nodynlightmap nometa
        #pragma instancing_options assumeuniformscaling
        #pragma target 3.5

        sampler2D_float _Bones;
        float4 _Bones_TexelSize;
        half _Glow;

        UNITY_INSTANCING_BUFFER_START(Props)
            UNITY_DEFINE_INSTANCED_PROP(float4, _Pose) // frame, the one after it, how far between them; the frame it is leaving
            UNITY_DEFINE_INSTANCED_PROP(float, _Leaving) // how much is left of that one
        UNITY_INSTANCING_BUFFER_END(Props)

        struct Input
        {
            fixed4 color : COLOR;
            half3 surface; // metallic, smoothness, glow
        };

        float3x4 BoneAt(float bone, float row)
        {
            float x = bone * 3 + 0.5, y = (row + 0.5) * _Bones_TexelSize.y;
            return float3x4(tex2Dlod(_Bones, float4(x * _Bones_TexelSize.x, y, 0, 0)),
                            tex2Dlod(_Bones, float4((x + 1) * _Bones_TexelSize.x, y, 0, 0)),
                            tex2Dlod(_Bones, float4((x + 2) * _Bones_TexelSize.x, y, 0, 0)));
        }

        void pose(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            float4 at = UNITY_ACCESS_INSTANCED_PROP(Props, _Pose);
            float leaving = UNITY_ACCESS_INSTANCED_PROP(Props, _Leaving);
            float bone = round(v.texcoord.x);
            float3x4 place = lerp(BoneAt(bone, at.x), BoneAt(bone, at.y), at.z);
            if (leaving > 0) place = lerp(place, BoneAt(bone, at.w), leaving);
            v.vertex.xyz = mul(place, float4(v.vertex.xyz, 1));
            v.normal = normalize(mul((float3x3)place, v.normal) + float3(0, 1e-5, 0));
            o.surface = v.texcoord.yzw;
        }

        void surf(Input IN, inout SurfaceOutputStandard o)
        {
            half glow = IN.surface.z;
            o.Albedo = IN.color.rgb * (1 - saturate(glow));
            o.Metallic = IN.surface.x;
            o.Smoothness = IN.surface.y;
            o.Emission = IN.color.rgb * glow * _Glow;
        }
        ENDCG
    }
}
