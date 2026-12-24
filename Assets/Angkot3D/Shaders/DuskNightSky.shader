// Two panoramas, blended by the game clock. Same longitude layout as Unity's Skybox/Panoramic.
Shader "Angkot3D/Dusk Night Sky"
{
    Properties
    {
        [NoScaleOffset] _Dusk ("Dusk", 2D) = "grey" {}
        [NoScaleOffset] _Night ("Night", 2D) = "black" {}
        _Blend ("Night share", Range(0, 1)) = 0
        _Exposure ("Exposure", Range(0, 8)) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.0
            #include "UnityCG.cginc"

            sampler2D _Dusk, _Night;
            half4 _Dusk_HDR, _Night_HDR;
            half _Blend, _Exposure;

            struct Attributes
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.position = UnityObjectToClipPos(v.vertex);
                o.direction = v.vertex.xyz;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 d = normalize(i.direction);
                float2 uv = float2(0.5 - atan2(d.z, d.x) * UNITY_INV_TWO_PI, 1.0 - acos(d.y) * UNITY_INV_PI);
                // no mip selection across the seam where atan2 jumps
                half3 dusk = DecodeHDR(tex2Dlod(_Dusk, float4(uv, 0, 0)), _Dusk_HDR);
                half3 night = DecodeHDR(tex2Dlod(_Night, float4(uv, 0, 0)), _Night_HDR);
                return half4(lerp(dusk, night, _Blend) * _Exposure, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
