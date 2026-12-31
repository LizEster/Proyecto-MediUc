// Guante, manga y brazo que se ven delante de la foto del paciente. La luz es la misma de la foto y va calculada aquí,
// sin luces en tiempo real. La sombra entre los dedos viene guardada en los vértices.
Shader "MediUc/Guante"
{
    Properties
    {
        _Color ("Color", Color) = (0.1,0.38,0.8,1)
        _Brillo ("Brillo", Range(0,1)) = 0.5
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Brillo;
            CBUFFER_END
            struct Salida { float4 clip : SV_POSITION; half3 normal : TEXCOORD0; float3 mundo : TEXCOORD1; half ao : TEXCOORD2; };
            Salida vert(float4 pos : POSITION, float3 normal : NORMAL, half4 color : COLOR)
            {
                Salida o;
                o.mundo = TransformObjectToWorld(pos.xyz);
                o.clip = TransformWorldToHClip(o.mundo);
                o.normal = TransformObjectToWorldNormal(normal);
                o.ao = color.r;
                return o;
            }
            // la cámara del juego aplica una curva de cine: aquí se deshace
            half3 SinCurva(half3 c)
            {
                c = min(c, 0.93);
                half3 a = 0.983729 * c - 1, b = 0.4329510 * c - 0.0245786, d = 0.238081 * c + 0.000090537;
                return (-b - sqrt(max(b * b - 4 * a * d, 0))) / (2 * a);
            }
            half4 frag(Salida i, bool frente : SV_IsFrontFace) : SV_Target
            {
                half3 v = GetWorldSpaceNormalizeViewDir(i.mundo);
                half3 n = normalize(i.normal) * (frente ? 1 : -1);
                const half3 clave = normalize(half3(-0.55, 0.62, -0.70)), relleno = normalize(half3(0.85, 0.10, -0.55));
                half ao = i.ao;
                half k = saturate((dot(n, clave) + 0.25) / 1.25), r = saturate((dot(n, relleno) + 0.4) / 1.4);
                half cielo = 0.5 + 0.5 * n.y;
                half3 luz = k * k * half3(0.98, 0.95, 0.90) + r * half3(0.20, 0.23, 0.26) + lerp(half3(0.10, 0.12, 0.14), half3(0.34, 0.37, 0.39), cielo);
                half3 c = _Color.rgb * luz * lerp(_Color.rgb * 0.5, 1, ao) * lerp(0.35, 1, ao);
                // brillo ancho del látex y borde claro
                half h = saturate(dot(n, normalize(clave + v))), h2 = saturate(dot(n, normalize(relleno + v)));
                half borde = pow(1 - saturate(dot(n, v)), 3);
                c += _Brillo * ao * (pow(h, 28) * 0.20 + pow(h, 140) * 0.30 + pow(h2, 40) * 0.07 + borde * 0.16 * half3(0.85, 0.95, 1));
                return half4(SinCurva(c), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half frag(float4 c : SV_POSITION) : SV_Target { return c.z; }
            ENDHLSL
        }
    }
}
