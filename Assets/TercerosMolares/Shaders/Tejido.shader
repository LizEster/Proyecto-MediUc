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
        _Mancha ("Sangre pegada (muela extraída)", Range(0,1)) = 0
        [HDR] _Brillo ("Resaltado", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tinte, _Interior, _Brillo;
            float _Suavidad, _Relieve, _Escala, _Translucidez, _Venas, _RecibeSangre, _Mancha;
        CBUFFER_END
        float4 _Sangre[24]; // xyz = mundo, w = radio
        float _SangreCuenta;

        // azar de las 8 esquinas de una celda en dos pasos
        float4 azar4(float4 x, float4 y, float z)
        {
            x = frac(x * 0.3183099 + 0.1) * 17.0; y = frac(y * 0.3183099 + 0.1) * 17.0; z = frac(z * 0.3183099 + 0.1) * 17.0;
            return frac(x * y * z * (x + y + z));
        }
        // xyz = pendiente, w = valor: una sola lectura da el relieve completo
        float4 ruidoG(float3 p)
        {
            float3 i = floor(p), f = p - i;
            float3 u = f * f * f * (f * (f * 6 - 15) + 10), du = 30 * f * f * (f * (f - 2) + 1);
            float4 cx = i.x + float4(0,1,0,1), cy = i.y + float4(0,0,1,1);
            float4 a = azar4(cx, cy, i.z), b = azar4(cx, cy, i.z + 1);
            float4 m = lerp(a, b, u.z), dz = b - a;
            float2 my = lerp(m.xy, m.zw, u.y);
            float2 dy = m.zw - m.xy;
            float2 zy = lerp(dz.xy, dz.zw, u.y);
            return float4((my.y - my.x) * du.x, lerp(dy.x, dy.y, u.x) * du.y, lerp(zy.x, zy.y, u.x) * du.z, lerp(my.x, my.y, u.x));
        }
        float ruido(float3 p) { return ruidoG(p).w; }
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

            struct Entrada { float4 pos : POSITION; float3 normal : NORMAL; float4 color : COLOR; float4 mm : TEXCOORD0; };
            struct Salida
            {
                float4 clip : SV_POSITION; float3 mundo : TEXCOORD0; float3 normal : TEXCOORD1;
                float4 color : TEXCOORD2; float4 mm : TEXCOORD3; // mm.w = pulido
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
                float3 mm = i.mm.xyz;
                float3 p = mm * _Escala;
                float ancho = saturate(1.6 - length(fwidth(p)) * 1.3);
                float3 grad = 0;
                if (ancho > 0) grad = ruidoG(p).xyz * 0.8 + ruidoG(p * 2.3 + 7.1).xyz * 0.46;
                grad = TransformObjectToWorldDir(grad, false);
                grad -= nGeo * dot(grad, nGeo);

                half3 base = i.color.rgb * _Tinte.rgb;
                float suave = _Suavidad * i.mm.w;
                float relieve = _Relieve;

                if (_Venas > 0)
                {
                    float r = abs(ruido(mm * 0.42 + ruido(mm * 0.9) * 1.4) - 0.5);
                    float vena = smoothstep(0.035, 0.0, r) * smoothstep(0.45, 0.7, ruido(mm * 0.17 + 4));
                    base = lerp(base, base * half3(0.72, 0.35, 0.42), vena * _Venas);
                }

                // ---- sangre: "grueso" es la capa de líquido en cada punto
                float grueso = 0;
                float3 borde = 0; // hacia dónde crece la capa, para que el borde se vea abultado
                int cuenta = (int)_SangreCuenta;
                UNITY_BRANCH
                if (_RecibeSangre > 0 && cuenta > 0)
                {
                    float4 g = ruidoG(mm * 0.9);
                    float3 torcido = i.mundo + g.xyz * 0.035;
                    for (int k = 0; k < cuenta; k++)
                    {
                        float3 d = torcido - _Sangre[k].xyz;
                        d.y *= d.y < 0 ? 0.6 : 1.15; // escurre hacia abajo
                        float inv = 1 / max(_Sangre[k].w * _Sangre[k].w, 1e-4);
                        float x = saturate(1 - dot(d, d) * inv);
                        float carga = saturate(_Sangre[k].w * 3 + 0.12); // una gota chica es delgada y clara
                        grueso += x * x * carga;
                        borde -= d * (x * inv * carga);
                    }
                    grueso *= saturate(1.45 - 1.25 * g.w) * _RecibeSangre;
                }
                UNITY_BRANCH
                if (_Mancha > 0)
                {
                    // restos en la raíz y algunos hilos en la corona
                    float4 g = ruidoG(mm * float3(0.75, 0.30, 0.75) + 11);
                    float4 fino = ruidoG(mm * float3(2.6, 1.1, 2.6));
                    float raiz = smoothstep(1.2, -3.5, mm.y);
                    float capa = saturate((g.w + fino.w * 0.45 - lerp(0.98, 0.40, raiz)) * 1.3);
                    grueso += capa * capa * 0.9 * _Mancha;
                    borde += TransformObjectToWorldDir(g.xyz * 0.5 + fino.xyz * 0.35, false) * (0.9 * capa);
                }
                float sangre = smoothstep(0.0, 0.10, grueso);
                UNITY_BRANCH
                if (sangre > 0)
                {
                    float hondo = 1 - exp(-grueso * 1.7);
                    // la capa delgada deja ver el tejido; la gruesa es casi negra
                    half3 liquido = lerp(half3(0.47, 0.018, 0.012), half3(0.13, 0.002, 0.004), hondo);
                    half3 velo = base * exp(-(0.35 + grueso * 5) * half3(0.5, 3.2, 3.4));
                    base = lerp(base, lerp(velo, liquido, saturate(0.10 + hondo * 1.5)), sangre);
                    suave = lerp(suave, 0.95, sangre);
                    relieve *= 1 - 0.85 * saturate(sangre * (0.4 + hondo));
                    borde -= nGeo * dot(borde, nGeo);
                    float largo = length(borde);
                    borde *= min(largo, 1.0) / max(largo, 1e-4) * sangre * exp(-grueso * 3.5);
                }

                float3 n = normalize(nGeo - grad * relieve * ancho * 0.22 - borde * 0.55);
                suave *= lerp(1, 0.86 + 0.22 * ruido(mm * 0.7 + 3), 0.8);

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
