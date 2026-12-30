// Material húmedo y translúcido para encía, lengua, dientes y hueso.
// El color viene pintado en los vértices; el relieve fino se calcula aquí, en milímetros.
Shader "MediUc/Tejido"
{
    Properties
    {
        _Tinte ("Tinte", Color) = (1,1,1,1)
        _Suavidad ("Brillo húmedo", Range(0,1)) = 0.75
        _Relieve ("Relieve", Range(0,2)) = 0.4
        _Escala ("Escala del relieve", Float) = 2.5
        _Interior ("Color interior", Color) = (0.8,0.15,0.1,1)
        _Translucidez ("Translucidez", Range(0,1)) = 0.5
        _Venas ("Vasos", Range(0,1)) = 0
        _RecibeSangre ("Recibe sangre", Range(0,1)) = 1
        [HDR] _Brillo ("Resaltado", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tinte, _Interior, _Brillo;
            float _Suavidad, _Relieve, _Escala, _Translucidez, _Venas, _RecibeSangre;
        CBUFFER_END
        float4 _Sangre[24]; // xyz = mundo, w = radio
        float _SangreCuenta;

        float azar(float3 p)
        {
            p = frac(p * 0.3183099 + 0.1);
            p *= 17.0;
            return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
        }
        float ruido(float3 x)
        {
            float3 i = floor(x), f = frac(x);
            f = f * f * f * (f * (f * 6 - 15) + 10);
            return lerp(lerp(lerp(azar(i), azar(i + float3(1,0,0)), f.x), lerp(azar(i + float3(0,1,0)), azar(i + float3(1,1,0)), f.x), f.y),
                        lerp(lerp(azar(i + float3(0,0,1)), azar(i + float3(1,0,1)), f.x), lerp(azar(i + float3(0,1,1)), azar(i + float3(1,1,1)), f.x), f.y), f.z);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile _ _FORWARD_PLUS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Entrada { float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float3 mm : TEXCOORD0; };
            struct Salida
            {
                float4 clip : SV_POSITION; float3 mundo : TEXCOORD0; float3 normal : TEXCOORD1;
                float4 color : TEXCOORD2; float3 mm : TEXCOORD3;
            };

            Salida vert(Entrada v)
            {
                Salida o;
                o.mundo = TransformObjectToWorld(v.pos.xyz);
                o.clip = TransformWorldToHClip(o.mundo);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.color = v.color;
                o.mm = v.mm;
                return o;
            }

            float altura(float3 p) { return ruido(p) * 0.8 + ruido(p * 2.3 + 7.1) * 0.2; }

            // luz que entra y se esparce dentro del tejido
            half3 Esparcir(Light luz, float3 n, float3 v)
            {
                float nl = dot(n, luz.direction);
                float envuelta = saturate((nl + 0.55) / 1.55);
                float extra = envuelta * envuelta - saturate(nl) * 0.55;
                float contra = pow(saturate(dot(v, -normalize(luz.direction + n * 0.35))), 3) * 0.35;
                return luz.color * (luz.distanceAttenuation * lerp(0.25, 1, luz.shadowAttenuation) * (max(extra, 0) + contra));
            }

            half4 frag(Salida i) : SV_Target
            {
                float3 nGeo = normalize(i.normal);
                float3 v = GetWorldSpaceNormalizeViewDir(i.mundo);
                float3 p = i.mm * _Escala;
                float ancho = saturate(1.6 - length(fwidth(p)) * 1.3);
                float h0 = altura(p);
                const float e = 0.12;
                float3 grad = float3(altura(p + float3(e,0,0)), altura(p + float3(0,e,0)), altura(p + float3(0,0,e))) - h0;
                grad = TransformObjectToWorldDir(grad / e, false);
                grad -= nGeo * dot(grad, nGeo);

                half3 base = i.color.rgb * _Tinte.rgb;
                float suave = _Suavidad;
                float relieve = _Relieve;

                if (_Venas > 0)
                {
                    float r = abs(ruido(i.mm * 0.42 + ruido(i.mm * 0.9) * 1.4) - 0.5);
                    float vena = smoothstep(0.035, 0.0, r) * smoothstep(0.45, 0.7, ruido(i.mm * 0.17 + 4));
                    base = lerp(base, base * half3(0.72, 0.35, 0.42), vena * _Venas);
                }

                // sangre acumulada durante la cirugía
                float sangre = 0;
                int cuenta = (int)_SangreCuenta;
                for (int k = 0; k < cuenta; k++)
                {
                    float d = distance(i.mundo, _Sangre[k].xyz) / max(_Sangre[k].w, 1e-3);
                    sangre = max(sangre, 1 - d);
                }
                float borde = ruido(i.mm * 1.3) * 0.6 + ruido(i.mm * 3.7) * 0.25;
                sangre = smoothstep(0.0, 0.16, sangre - borde * 0.55) * _RecibeSangre;
                base = lerp(base, lerp(half3(0.40, 0.012, 0.010), half3(0.20, 0.004, 0.005), ruido(i.mm * 0.8)), sangre * 0.93);
                suave = lerp(suave, 0.93, sangre);
                relieve *= 1 - 0.75 * sangre;

                float3 n = normalize(nGeo - grad * relieve * ancho * 0.22);
                suave *= lerp(1, 0.86 + 0.22 * ruido(i.mm * 0.7 + 3), 0.8);

                InputData datos = (InputData)0;
                datos.positionWS = i.mundo;
                datos.positionCS = i.clip;
                datos.normalWS = n;
                datos.viewDirectionWS = v;
                datos.shadowCoord = TransformWorldToShadowCoord(i.mundo);
                datos.bakedGI = SampleSH(n);
                datos.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.clip);
                datos.shadowMask = 1;

                SurfaceData s = (SurfaceData)0;
                s.albedo = base;
                s.smoothness = saturate(suave);
                s.occlusion = i.color.a;
                s.alpha = 1;
                s.emission = _Brillo.rgb * (0.35 + 0.65 * pow(1 - saturate(dot(n, v)), 2));
                half4 c = UniversalFragmentPBR(datos, s);

                half3 sss = 0;
                Light principal = GetMainLight(datos.shadowCoord);
                sss += Esparcir(principal, nGeo, v);
                #if defined(_ADDITIONAL_LIGHTS)
                InputData inputData = datos;
                uint pixelLightCount = GetAdditionalLightsCount();
                #if USE_FORWARD_PLUS
                for (uint li = 0; li < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); li++)
                    sss += Esparcir(GetAdditionalLight(li, i.mundo, half4(1,1,1,1)), nGeo, v);
                #endif
                LIGHT_LOOP_BEGIN(pixelLightCount)
                    sss += Esparcir(GetAdditionalLight(lightIndex, i.mundo, half4(1,1,1,1)), nGeo, v);
                LIGHT_LOOP_END
                #endif
                c.rgb += sss * base * _Interior.rgb * _Translucidez * (1 - sangre * 0.7) * lerp(0.4, 1, i.color.a);
                return half4(c.rgb, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection, _LightPosition;
            float4 vert(float4 pos : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 w = TransformObjectToWorld(pos.xyz);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 l = normalize(_LightPosition - w);
                #else
                float3 l = _LightDirection;
                #endif
                float4 c = TransformWorldToHClip(ApplyShadowBias(w, TransformObjectToWorldNormal(normal), l));
                return ApplyShadowClamping(c);
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 pos : POSITION) : SV_POSITION { return TransformObjectToHClip(pos.xyz); }
            half frag(float4 c : SV_POSITION) : SV_Target { return c.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct S { float4 c : SV_POSITION; float3 n : TEXCOORD0; };
            S vert(float4 pos : POSITION, float3 normal : NORMAL)
            {
                S o; o.c = TransformObjectToHClip(pos.xyz); o.n = TransformObjectToWorldNormal(normal); return o;
            }
            half4 frag(S i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
}
