// Paciente en el sillón: una foto de frente del modelo 3D, con capas para la boca, las mejillas y el pestañeo.
// La foto va sobre una malla con el relieve de la cara: al girar un poco la cabeza, la nariz se mueve más que las orejas.
// Es solo textura, sin luces en tiempo real, para que pese poco en tablet y celular.
Shader "MediUc/Paciente"
{
    Properties
    {
        [NoScaleOffset] _Foto ("Foto", 2D) = "white" {}
        [NoScaleOffset] _Abierta ("Boca abierta", 2D) = "white" {}
        [NoScaleOffset] _Inflada ("Mejillas infladas", 2D) = "white" {}
        [NoScaleOffset] _Flujo ("Cuánto se mueve la piel al inflar y al abrir", 2D) = "gray" {}
        [NoScaleOffset] _Parpadeo ("Ojos: abiertos, 25, 50, 75 y 100 % cerrados, ojo solo, huecos y luces", 2D) = "white" {}
        [NoScaleOffset] _Yodo ("Povidona yodada", 2D) = "black" {}
        _Zona ("Zona de la cara en la foto", Vector) = (0,0,1,1)
        _Mejillas ("Mejillas izquierda y derecha, y vaivén de la mandíbula", Vector) = (0,0,0,0)
        _Gesto ("Abierta, sin uso, parpadeo (0 a 4)", Vector) = (0,0,0,0)
        _ZonaOjos ("Zona de los ojos en la foto", Vector) = (0,0,1,1)
        _Mirada ("Hacia dónde mira, en la foto", Vector) = (0,0,0,0)
        _Cabeza ("Giro, inclinación, ladeo y respiración", Vector) = (0,0,0,0)
        _Luz ("Luz", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Foto"
            Tags { "LightMode"="UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Foto); SAMPLER(sampler_Foto);
            TEXTURE2D(_Abierta); TEXTURE2D(_Inflada); TEXTURE2D(_Parpadeo); TEXTURE2D(_Yodo); TEXTURE2D(_Flujo);
            CBUFFER_START(UnityPerMaterial)
                float4 _Zona, _Gesto, _Mejillas, _ZonaOjos, _Mirada, _Cabeza;
                float _Luz;
            CBUFFER_END

            struct Salida { float4 clip : SV_POSITION; float2 uv : TEXCOORD0; float2 cara : TEXCOORD1; half luz : TEXCOORD2; };
            // relieve: x = cuánto sobresale, y = cuánto sigue a la cabeza, z = es persona, w = hacia qué lado mira
            Salida vert(float4 pos : POSITION, float2 uv : TEXCOORD0, float4 relieve : TEXCOORD1)
            {
                Salida o;
                const float2 cmFoto = float2(31.0 * 2400 / 1040, 31.0);
                float2 cm = pos.xy * cmFoto, eje = float2(0, -9.5); // la cabeza gira sobre el cuello
                float fondo = (relieve.x - 0.45) * 22, k = relieve.y;
                float2 mueve = float2(_Cabeza.x, _Cabeza.y) * fondo + float2(-(cm.y - eje.y), cm.x) * _Cabeza.z;
                mueve = mueve * k + float2(0, _Cabeza.w * relieve.z * lerp(1, 0.55, k));
                pos.xy += mueve / cmFoto;
                pos.z -= relieve.x * 0.05; // lo que está delante tapa a lo de atrás
                o.clip = TransformObjectToHClip(pos.xyz);
                o.uv = uv;
                o.luz = 1 - relieve.w * _Cabeza.x * k * 1.6 + _Cabeza.y * k * 0.5; // al girar, un lado recibe más luz
                o.cara = (uv - _Zona.xy) / _Zona.zw;
                return o;
            }

            // la cámara del juego aplica una curva de cine: aquí se deshace, para que la foto conserve sus colores
            half3 SinCurva(half3 c)
            {
                c = min(c, 0.93);
                half3 a = 0.983729 * c - 1, b = 0.4329510 * c - 0.0245786, d = 0.238081 * c + 0.000090537;
                return (-b - sqrt(max(b * b - 4 * a * d, 0))) / (2 * a);
            }

            half4 frag(Salida i) : SV_Target
            {
                float2 q = min(i.cara, 1 - i.cara);
                half dentro = smoothstep(0, 0.04, min(q.x, q.y)) * (1 - smoothstep(0.62, 0.70, i.cara.y)); // los ojos van aparte
                half3 c;
                UNITY_BRANCH
                if (dentro > 0 && _Gesto.x + _Mejillas.x + _Mejillas.y + abs(_Mejillas.z) > 0.001)
                {
                    // la piel se desplaza de un gesto al otro, y la foto cambia mientras se mueve: así no se ven dos caras encimadas
                    float4 f = (SAMPLE_TEXTURE2D_LOD(_Flujo, sampler_Foto, i.cara, 0) - 128.0 / 255) * dentro;
                    float2 dI = f.xy * 0.2033, dA = f.zw * 0.4066; // de 4 y 8 cm a la zona de la cara
                    float kI = lerp(_Mejillas.x, _Mejillas.y, smoothstep(0.36, 0.64, i.cara.x)), kA = _Gesto.x;
                    // la mandíbula acompaña con un vaivén corto
                    float2 m = (i.cara - float2(0.5, 0.24)) / float2(0.17, 0.13);
                    float2 van = _Mejillas.zw * exp(-dot(m, m)) * dentro;
                    float2 b = i.cara - van;
                    c = SAMPLE_TEXTURE2D_LOD(_Foto, sampler_Foto, _Zona.xy + (b - dI * kI - dA * kA) * _Zona.zw, 0).rgb;
                    half3 inflada = SAMPLE_TEXTURE2D_LOD(_Inflada, sampler_Foto, b + dI * (1 - kI), 0).rgb;
                    c = lerp(c, inflada, saturate(kI) * dentro);
                    half3 abierta = SAMPLE_TEXTURE2D_LOD(_Abierta, sampler_Foto, b + dA * (1 - kA), 0).rgb;
                    c = lerp(c, abierta, smoothstep(0.1, 0.9, kA) * dentro);
                }
                else c = SAMPLE_TEXTURE2D_LOD(_Foto, sampler_Foto, i.uv, 0).rgb;
                half yodo = SAMPLE_TEXTURE2D_LOD(_Yodo, sampler_Foto, i.cara, 0).r * step(0, min(q.x, q.y));
                c = lerp(c, c * half3(0.80, 0.36, 0.10), yodo);

                // ojos: detrás de los párpados hay un ojo completo, que se corre sin deformarse. El párpado pasa por cinco posiciones reales
                float2 e = (i.uv - _ZonaOjos.xy) / _ZonaOjos.zw;
                float2 be = min(e, 1 - e);
                half enOjos = smoothstep(0, 0.06, min(be.x, be.y));
                UNITY_BRANCH
                if (enOjos > 0)
                {
                    #define TIRA(p, fila) SAMPLE_TEXTURE2D_LOD(_Parpadeo, sampler_Foto, float2((p).x, (7 - (fila) + clamp((p).y, 0.004, 0.996)) / 8), 0).rgb
                    float f = min(floor(_Gesto.z), 3), k = _Gesto.z - f;
                    half3 parpado = TIRA(e, f);
                    half3 huecos = TIRA(e, 6);
                    half hueco = f < 1 ? huecos.r : f < 2 ? huecos.g : f < 3 ? huecos.b : 0;
                    UNITY_BRANCH
                    if (k > 0.001)
                    {
                        parpado = lerp(parpado, TIRA(e, f + 1), k);
                        hueco = lerp(hueco, f < 1 ? huecos.g : f < 2 ? huecos.b : 0, k);
                    }
                    half2 luces = half2(TIRA(e, 7).r, TIRA(e - 0.45 * _Mirada.xy / _ZonaOjos.zw, 7).g); // la sombra del párpado queda fija y el reflejo de la lámpara se mueve menos que el ojo
                    half3 ojo = TIRA(e - _Mirada.xy / _ZonaOjos.zw, 5) * luces.r * 1.12;
                    ojo = 1 - (1 - ojo) * (1 - 0.85 * luces.g);
                    c = lerp(c, parpado + ojo * hueco, enOjos);
                }
                return half4(SinCurva(c * i.luz) * _Luz, 1);
            }
            ENDHLSL
        }
    }
}
