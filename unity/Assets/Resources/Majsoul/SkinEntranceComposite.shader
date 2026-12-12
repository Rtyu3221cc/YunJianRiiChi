Shader "YunJian/SkinEntranceComposite" {
 Properties {
  _MainTex ("Premultiplied particle buffer", 2D) = "black" {}
  _Tint ("Tint", Color) = (1,1,1,1)
  _EmissionCompression ("Emission compression", Float) = 0
 }
 SubShader {
  Tags {"Queue"="Overlay"}
  Pass {
   Blend One OneMinusSrcAlpha
   ZTest Always ZWrite Off Cull Off
   CGPROGRAM
   #pragma vertex vert_img
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;
   float4 _Tint;
   float _EmissionCompression;

   float4 frag(v2f_img input):SV_Target {
    float4 sample = tex2D(_MainTex,input.uv);
    float alpha = saturate(sample.a);
    float3 baseColor = min(sample.rgb, alpha);
    float3 emission = max(sample.rgb-baseColor, 0);
    float peak = max(emission.r,max(emission.g,emission.b));
    // Leave faint rays and sparks at their authored strength and roll off the
    // accumulated emissive headroom before blending over the lobby portrait.
    emission /= 1 + _EmissionCompression * max(0,peak-.12);
    float2 edge = min(input.uv,1-input.uv);
    float fade = saturate(min(edge.x,edge.y)*64) * _Tint.a;
    return float4((baseColor+emission)*_Tint.rgb,alpha)*fade;
   }
   ENDCG
  }
 }
}
