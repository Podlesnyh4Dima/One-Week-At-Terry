Shader "Hidden/Terry/AbandonedMoonlight"
{
    SubShader { Tags { "RenderPipeline" = "HDRenderPipeline" }
        Cull Off ZWrite Off ZTest Always
        Pass { HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex Vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"
            TEXTURE2D_X(_ParkColor);
            float4 _Lamp, _Player;
            float4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 paint = LOAD_TEXTURE2D_X(_ParkColor, uint2(input.positionCS.xy)).rgb;
                float2 screen = input.positionCS.xy * _ScreenSize.zw;
                float2 lamp = ComputeNormalizedDeviceCoordinates(GetCameraRelativePositionWS(_Lamp.xyz), UNITY_MATRIX_VP);
                float2 player = ComputeNormalizedDeviceCoordinates(GetCameraRelativePositionWS(_Player.xyz), UNITY_MATRIX_VP);
                float2 aspect = float2(_ScreenSize.x / _ScreenSize.y, 1);
                float2 delta = (screen - lamp) * aspect;
                float forward = delta.x * _Lamp.w;
                float spread = .012 + .23 * max(0, forward);
                float beam = (1-smoothstep(spread*.35, spread, abs(delta.y))) *
                    smoothstep(-.008,.014,forward) * (1-smoothstep(.15,.83,forward));
                float glow = 1-smoothstep(.015,.23,length((screen-player)*aspect));
                float luma = dot(paint,float3(.26,.64,.10));
                float3 moon = lerp(luma.xxx,paint,.22)*float3(.12,.18,.29);
                float3 lit = lerp(luma.xxx,paint,.80)*float3(1,.86,.64);
                return float4(lerp(moon,lit,saturate(.48*glow+.94*beam)) + beam*.025,1);
            }
        ENDHLSL }
    }
}
