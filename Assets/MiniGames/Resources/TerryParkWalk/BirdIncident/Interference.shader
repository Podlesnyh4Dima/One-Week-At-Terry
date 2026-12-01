Shader "Hidden/Terry/BirdInterference"
{
    Properties { _MainTex ("Park", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Strength, _Seconds;
            fixed4 frag(v2f_img i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Seconds, s = _Strength;
                float band = sin(uv.y * 19 + t * 1.7);
                uv.x += s * (.024 * band + .008 * sin(uv.y * 63 - t * 3));
                uv.y += s * .012 * sin(uv.x * 7 + t);
                // Each column sags at a different speed near the end of the ramp.
                float melt = smoothstep(.42, 1, s);
                float column = .5 + .5 * sin(uv.x * 17 + .9 * sin(uv.x * 39 + t * .45));
                float pull = melt * melt * (.12 + .31 * column);
                #if UNITY_UV_STARTS_AT_TOP
                    pull = -pull;
                #endif
                uv.y += pull;
                float split = s * (.005 + .005 * band);
                float3 c = tex2D(_MainTex, saturate(uv)).rgb;
                c.r = tex2D(_MainTex, saturate(uv + float2(split, pull * .47))).r;
                c.b = tex2D(_MainTex, saturate(uv - float2(split, pull * .47))).b;
                float3 trail = tex2D(_MainTex, saturate(uv + float2(0, pull * .75))).rgb;
                c = lerp(c, trail, .26 * melt);
                float grain = frac(sin(dot(floor(uv * float2(800, 450)), float2(12.9898,78.233)) + floor(t * 18)) * 43758.5453);
                c += s * ((grain - .5) * .19 + .038 * sin(uv.y * 1300));
                return fixed4(saturate(c * lerp(float3(1,1,1), float3(.82,1.1,.89), s)), 1);
            }
            ENDCG
        }
    }
}
