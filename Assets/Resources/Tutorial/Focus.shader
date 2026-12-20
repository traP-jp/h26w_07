Shader "Practice/Focus"
{
    Properties { [PerRendererData] _MainTex ("Texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vary { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            float4 _Circles[3];
            float4 _Size;
            Vary vert(appdata_base i)
            {
                Vary o;
                o.vertex=UnityObjectToClipPos(i.vertex);
                o.uv=i.texcoord.xy;
                return o;
            }
            fixed4 frag(Vary i):SV_Target
            {
                float2 p=(i.uv-.5)*_Size.xy;
                float d=10000;
                for(int j=0;j<3;j++)
                    d=min(d,length(p-_Circles[j].xy)-_Circles[j].z);
                float edge=1-smoothstep(4,10,abs(d));
                if(_Size.z<.5) return float4(1,.85,.22,_Size.w*max(edge,.5*exp(-abs(d)/32)));
                return float4(lerp(float3(.065,.035,.17),float3(1,.85,.4),edge),
                    max(.66*smoothstep(0,42,d),edge*.9)*_Size.w);
            }
            ENDCG
        }
    }
}
