using UnityEngine;

/// <summary>
/// Formas de la boca como funciones de distancia, en milímetros.
/// x = izquierda del paciente, y = arriba, z = hacia la garganta.
/// "s" recorre el arco dental desde la línea media y "u" sale hacia la mejilla.
/// </summary>
public static class Anatomia
{
    // ---------- Utilidades ----------
    public static float Min(float a, float b, float k)
    {
        float h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k;
        return Mathf.Min(a, b) - h * h * k * 0.25f;
    }
    public static float Max(float a, float b, float k) => -Min(-a, -b, k);
    public static float Paso(float a, float b, float x)
    {
        x = Mathf.Clamp01((x - a) / (b - a));
        return x * x * (3 - 2 * x);
    }
    public static float Elipsoide(Vector3 p, Vector3 r)
    {
        var a = new Vector3(p.x / r.x, p.y / r.y, p.z / r.z);
        float k0 = a.magnitude;
        if (k0 < 1e-4f) return -Mathf.Min(r.x, Mathf.Min(r.y, r.z));
        float k1 = new Vector3(a.x / r.x, a.y / r.y, a.z / r.z).magnitude;
        return k0 * (k0 - 1) / k1;
    }
    public static float Caja2(float x, float y, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(x) - hx + r, qy = Mathf.Abs(y) - hy + r;
        float fx = Mathf.Max(qx, 0), fy = Mathf.Max(qy, 0);
        return Mathf.Sqrt(fx * fx + fy * fy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }
    public static float Caja(Vector3 p, Vector3 h, float r)
    {
        var q = new Vector3(Mathf.Abs(p.x) - h.x + r, Mathf.Abs(p.y) - h.y + r, Mathf.Abs(p.z) - h.z + r);
        return Vector3.Max(q, Vector3.zero).magnitude + Mathf.Min(Mathf.Max(q.x, Mathf.Max(q.y, q.z)), 0) - r;
    }
    public static float Capsula(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
    {
        Vector3 pa = p - a, ba = b - a;
        float h = Mathf.Clamp01(Vector3.Dot(pa, ba) / ba.sqrMagnitude);
        return (pa - ba * h).magnitude - Mathf.Lerp(ra, rb, h);
    }
    static float Azar(int x, int y, int z)
    {
        unchecked
        {
            uint n = (uint)(x * 374761393 + y * 668265263 + z * 1440662683);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xffffff) / 16777215f;
        }
    }
    /// <summary>Ruido suave entre -1 y 1.</summary>
    public static float Ruido(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        float fx = p.x - x, fy = p.y - y, fz = p.z - z;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy); fz = fz * fz * (3 - 2 * fz);
        float a = Mathf.Lerp(Mathf.Lerp(Azar(x, y, z), Azar(x + 1, y, z), fx), Mathf.Lerp(Azar(x, y + 1, z), Azar(x + 1, y + 1, z), fx), fy);
        float b = Mathf.Lerp(Mathf.Lerp(Azar(x, y, z + 1), Azar(x + 1, y, z + 1), fx), Mathf.Lerp(Azar(x, y + 1, z + 1), Azar(x + 1, y + 1, z + 1), fx), fy);
        return Mathf.Lerp(a, b, fz) * 2 - 1;
    }
    public static float Fbm(Vector3 p) => (Ruido(p) + Ruido(p * 2.1f) * 0.5f + Ruido(p * 4.3f) * 0.25f) / 1.75f;

    // ---------- Arco dental ----------
    public class Arco
    {
        const float Limite = 100;
        const int N = 1600;
        readonly Vector2[] puntos = new Vector2[N + 1];
        readonly Vector2[] tabla;
        const float X0 = -60, Z0 = -40, PasoTabla = 0.5f;
        const int TX = 241, TZ = 321;

        public Arco(float a, float b)
        {
            const int M = 4000;
            var largo = new float[M + 1];
            var curva = new Vector2[M + 1];
            curva[0] = Vector2.zero;
            for (int i = 1; i <= M; i++)
            {
                float t = Mathf.PI * 0.5f * i / M;
                curva[i] = new Vector2(a * Mathf.Sin(t), b * (1 - Mathf.Cos(t)));
                largo[i] = largo[i - 1] + (curva[i] - curva[i - 1]).magnitude;
            }
            int j = 0;
            for (int i = 0; i <= N; i++)
            {
                float s = Limite * i / N;
                while (j < M && largo[j] < s) j++;
                puntos[i] = largo[M] >= s ? curva[j] : curva[M] + new Vector2(0, s - largo[M]);
            }
            tabla = new Vector2[TX * TZ];
            System.Threading.Tasks.Parallel.For(0, TZ, z =>
            {
                for (int x = 0; x < TX; x++)
                {
                    var q = new Vector2(X0 + x * PasoTabla, Z0 + z * PasoTabla);
                    float signo = q.x < 0 ? -1 : 1;
                    q.x = Mathf.Abs(q.x);
                    int mejor = 0; float d2 = float.MaxValue;
                    for (int i = 0; i <= N; i += 2)
                    {
                        float d = (puntos[i] - q).sqrMagnitude;
                        if (d < d2) { d2 = d; mejor = i; }
                    }
                    var tg = Tangente(mejor);
                    var dif = q - puntos[mejor];
                    float lado = dif.x * tg.y - dif.y * tg.x;
                    tabla[x + TX * z] = new Vector2(signo * mejor * Limite / N, Mathf.Sqrt(d2) * (lado >= 0 ? 1 : -1));
                }
            });
        }

        Vector2 Tangente(int i)
        {
            int a = Mathf.Max(i - 4, 0), b = Mathf.Min(i + 4, N);
            return (puntos[b] - puntos[a]).normalized;
        }

        public Vector2 SU(Vector3 p)
        {
            float fx = Mathf.Clamp((p.x - X0) / PasoTabla, 0, TX - 1.01f), fz = Mathf.Clamp((p.z - Z0) / PasoTabla, 0, TZ - 1.01f);
            int x = (int)fx, z = (int)fz; fx -= x; fz -= z;
            int i = x + TX * z;
            return Vector2.Lerp(Vector2.Lerp(tabla[i], tabla[i + 1], fx), Vector2.Lerp(tabla[i + TX], tabla[i + TX + 1], fx), fz);
        }

        /// <summary>Punto del arco; "tan" crece con s y "fuera" apunta a la mejilla.</summary>
        public Vector3 Punto(float s, float u, float y, out Vector3 tan, out Vector3 fuera)
        {
            float signo = s < 0 ? -1 : 1;
            int i = Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(s) / Limite * N), 0, N);
            var t = Tangente(i);
            if (i < 6) t = new Vector2(1, 0);
            tan = new Vector3(t.x, 0, signo * t.y);
            fuera = new Vector3(signo * t.y, 0, -t.x);
            return new Vector3(signo * puntos[i].x, y, puntos[i].y) + fuera * u;
        }
        public Vector3 Punto(float s, float u, float y) => Punto(s, u, y, out _, out _);
    }

    public static readonly Arco Inferior = new Arco(28, 54);
    public static readonly Arco Superior = new Arco(31, 57);

    // ---------- Dientes ----------
    public enum Tipo { Incisivo, Canino, Premolar, Molar }

    public class Diente
    {
        public Tipo tipo;
        public float md, bl, h, raiz, s;
        public Vector3 pos, ex, ey, ez;   // ex = distal, ey = corona, ez = lingual
        public float semilla;

        public Vector3 ALocal(Vector3 p)
        {
            p -= pos;
            return new Vector3(Vector3.Dot(p, ex), Vector3.Dot(p, ey), Vector3.Dot(p, ez));
        }
        public Vector3 AMundo(Vector3 q) => pos + ex * q.x + ey * q.y + ez * q.z;
        public float Dist(Vector3 p) => Forma(ALocal(p));

        float Corona(Vector3 p)
        {
            float t = Mathf.Clamp01(p.y / h), hx = md * 0.5f, hz = bl * 0.5f, alto, ancho, grosor = 1, r = 3.2f;
            switch (tipo)
            {
                case Tipo.Molar:
                {
                    ancho = 0.85f + 0.15f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.75f)) - 0.05f * t;
                    float sg = md * 0.165f, H = h * 0.74f;
                    H += Cusp(p, -0.25f * md, 0.25f * bl, sg) * h * 0.27f;
                    H += Cusp(p, 0.23f * md, 0.25f * bl, sg) * h * 0.25f;
                    H += Cusp(p, -0.27f * md, -0.24f * bl, sg) * h * 0.24f;
                    H += Cusp(p, 0.09f * md, -0.26f * bl, sg) * h * 0.22f;
                    H += Cusp(p, 0.36f * md, -0.10f * bl, sg * 0.8f) * h * 0.18f;
                    H += Surcos(p);
                    alto = H;
                    break;
                }
                case Tipo.Premolar:
                {
                    ancho = 0.80f + 0.20f * Mathf.Sin(Mathf.PI * Mathf.Pow(t, 0.7f));
                    float sg = md * 0.24f;
                    alto = h * 0.70f + Cusp(p, 0, -0.24f * bl, sg) * h * 0.32f + Cusp(p, 0, 0.27f * bl, sg) * h * 0.22f;
                    alto -= 0.5f * Mathf.Exp(-Cuad((p.z - 0.3f + 0.3f * Mathf.Cos(p.x)) / 0.42f)) * Paso(0.42f * md, 0.25f * md, Mathf.Abs(p.x));
                    break;
                }
                case Tipo.Canino:
                    ancho = 0.78f + 0.22f * Mathf.Sin(Mathf.PI * 0.62f * Mathf.Pow(t, 0.8f));
                    grosor = Mathf.Lerp(1, 0.42f, Paso(0.25f, 1, t));
                    alto = h * 0.74f + h * 0.28f * Mathf.Exp(-Mathf.Abs(p.x) / (md * 0.3f));
                    r = 2.6f;
                    break;
                default:
                    ancho = Mathf.Lerp(0.70f, 1, Paso(0, 0.75f, t));
                    grosor = Mathf.Lerp(1, 0.30f, Paso(0.05f, 0.95f, t));
                    alto = h - 0.25f * Cuad(p.x / (md * 0.5f)) + 0.08f * Mathf.Cos(p.x * 3.6f);
                    r = 2.2f;
                    break;
            }
            float gz = hz * grosor * (tipo == Tipo.Molar || tipo == Tipo.Premolar ? ancho : 1);
            float gx = hx * ancho;
            float d = Caja2(p.x, p.z, gx, gz, Mathf.Min(r, Mathf.Min(gx, gz) * 0.96f));
            float red = tipo == Tipo.Molar ? 1.5f : tipo == Tipo.Premolar ? 1.6f : 0.7f;
            d = Max(d, (p.y - alto) * 0.72f, red);
            return Max(d, -(p.y + 2.5f), 1.5f);
        }

        static float Cuad(float x) => x * x;
        static float Cusp(Vector3 p, float x, float z, float s) => Mathf.Exp(-(Cuad(p.x - x) + Cuad(p.z - z)) / (2 * s * s));

        public float Surcos(Vector3 p)
        {
            if (tipo != Tipo.Molar) return 0;
            float borde = Paso(0.40f * md, 0.28f * md, Mathf.Abs(p.x));
            float central = Mathf.Exp(-Cuad((p.z - 0.25f * Mathf.Sin(p.x * 1.5f + semilla)) / 0.36f)) * borde;
            float borde2 = Paso(0.44f * bl, 0.30f * bl, Mathf.Abs(p.z));
            float x0 = p.z > 0 ? -0.02f * md : -0.09f * md;
            float trans = Mathf.Exp(-Cuad((p.x - x0 - 0.18f * p.z) / 0.33f)) * borde2;
            float dist = p.z < 0 ? Mathf.Exp(-Cuad((p.x - 0.22f * md - 0.2f * p.z) / 0.3f)) * borde2 : 0;
            return -0.6f * Mathf.Max(central, Mathf.Max(trans, dist * 0.8f));
        }

        float Raices(Vector3 p)
        {
            if (tipo != Tipo.Molar)
                return Capsula(new Vector3(p.x * 1.15f, p.y, p.z * 0.85f), new Vector3(0, 0, 0), new Vector3(0.6f, -raiz, 0),
                    Mathf.Min(md * 0.37f, bl * 0.34f), 0.8f) * 0.87f;
            var q = new Vector3(p.x, p.y, p.z * 0.62f);
            float curva = 0.10f * Cuad(Mathf.Max(0, -p.y - 4)) * 0.12f;
            q.x -= curva;
            float a = Capsula(q, new Vector3(-0.23f * md, -0.5f, 0), new Vector3(-0.21f * md, -raiz, 0), 2.35f, 0.9f);
            float b = Capsula(q, new Vector3(0.23f * md, -0.5f, 0), new Vector3(0.20f * md, -raiz * 0.94f, 0), 2.25f, 0.85f);
            return Min(a, b, 1.2f) * 0.85f;
        }

        public float Forma(Vector3 p)
        {
            float d = Min(Corona(p), Raices(p), 1.8f);
            return d + 0.05f * Ruido(p * 0.9f + Vector3.one * semilla);
        }

        /// <summary>Manga de encía alrededor del cuello.</summary>
        public float Collar(Vector3 p, float extra)
        {
            var q = ALocal(p);
            float a = md * 0.45f, b = bl * 0.43f;
            float e = new Vector2(q.x / a, q.z / b).magnitude;
            float d = (e - 1) * Mathf.Min(a, b) - extra;
            float tope = 0.5f + 1.7f * Mathf.Min(1.2f, Cuad(q.x / a));
            return Max(d, Mathf.Abs(q.y + 4) - 4 - tope, 1.1f);
        }

        /// <summary>Densidad para la radiografía.</summary>
        public float Densidad(Vector3 p)
        {
            var q = ALocal(p);
            if (q.sqrMagnitude > 500) return -1;
            float d = Forma(q);
            if (d > 0) return -1;
            float t = Mathf.Clamp01(q.y / h);
            if (q.y > 0 && d > -(0.05f + 1.85f * Paso(0, 0.75f, t))) return 2.3f;
            float pulpa = Elipsoide(q - new Vector3(0, h * 0.18f, 0), new Vector3(md * 0.24f, h * 0.19f, bl * 0.22f));
            if (tipo == Tipo.Molar)
            {
                pulpa = Mathf.Min(pulpa, Capsula(q, new Vector3(-0.22f * md, 1, 0), new Vector3(-0.21f * md, -raiz, 0), 0.75f, 0.2f));
                pulpa = Mathf.Min(pulpa, Capsula(q, new Vector3(0.22f * md, 1, 0), new Vector3(0.21f * md + 0.3f, -raiz, 0), 0.75f, 0.2f));
            }
            else pulpa = Mathf.Min(pulpa, Capsula(q, new Vector3(0, 1, 0), new Vector3(0.5f, -raiz, 0), 0.8f, 0.2f));
            return pulpa < 0 ? 0.35f : 1.15f;
        }

        public Color Color(Vector3 p, Vector3 n)
        {
            var q = ALocal(p);
            float t = Mathf.Clamp01(q.y / h);
            var raizC = new Color(0.85f, 0.74f, 0.55f);
            var cuello = new Color(0.89f, 0.79f, 0.58f);
            var cuerpo = new Color(0.93f, 0.88f, 0.76f);
            var punta = new Color(0.90f, 0.89f, 0.83f);
            var c = UnityEngine.Color.Lerp(raizC, cuello, Paso(-0.6f, 0.4f, q.y));
            c = UnityEngine.Color.Lerp(c, cuerpo, Paso(0.05f, 0.45f, t));
            c = UnityEngine.Color.Lerp(c, punta, Paso(0.6f, 1, t));
            float mancha = Fbm(q * 0.6f + Vector3.one * semilla);
            c *= 1 + 0.07f * mancha;
            if (q.y > h * 0.45f)
            {
                float surco = Mathf.Clamp01(-Surcos(q) / 0.6f);
                c = UnityEngine.Color.Lerp(c, new Color(0.45f, 0.29f, 0.15f), 0.55f * Mathf.Pow(surco, 5));
            }
            if (q.y < 0) c *= 1 + 0.12f * Ruido(new Vector3(q.x * 2, q.y * 0.6f, q.z * 2));
            c.a = 1;
            return c;
        }
    }

    public static Diente Crear(Arco arco, Tipo tipo, float s, float md, float bl, float h, float raiz, float inclina = 0, float y = 0, float giro = 0)
    {
        var d = new Diente { tipo = tipo, md = md, bl = bl, h = h, raiz = raiz, s = s, semilla = Mathf.Abs(s) * 1.7f + (s < 0 ? 31 : 0) };
        d.pos = arco.Punto(s, 0, y, out var tan, out var fuera);
        d.ex = s < 0 ? -tan : tan;
        d.ez = -fuera;
        d.ey = Vector3.up;
        var r = Quaternion.AngleAxis(giro, Vector3.up);
        d.ex = r * d.ex; d.ez = r * d.ez;
        // inclinación mesial: la corona se va hacia adelante
        float a = inclina * Mathf.Deg2Rad;
        Vector3 ex = d.ex, ey = d.ey;
        d.ey = ey * Mathf.Cos(a) - ex * Mathf.Sin(a);
        d.ex = ex * Mathf.Cos(a) + ey * Mathf.Sin(a);
        return d;
    }

    static Diente[] CrearArcada(Arco arco, float[] md, float[] bl, float[] h, float[] raiz, float k)
    {
        var lista = new System.Collections.Generic.List<Diente>();
        foreach (int lado in new[] { -1, 1 })
        {
            float s = 0;
            for (int i = 0; i < md.Length; i++)
            {
                var tipo = i < 2 ? Tipo.Incisivo : i == 2 ? Tipo.Canino : i < 5 ? Tipo.Premolar : Tipo.Molar;
                float ruido = Mathf.Sin(i * 12.9f + lado * 4.1f + k);
                lista.Add(Crear(arco, tipo, lado * (s + md[i] / 2), md[i] * 1.01f, bl[i], h[i], raiz[i],
                    2 * ruido + (i > 4 ? 3 : 0), 0.35f * Mathf.Cos(i * 7.3f + lado + k), (i < 3 ? 5 : 2) * ruido));
                s += md[i];
            }
        }
        return lista.ToArray();
    }

    /// <summary>Arcada inferior sin terceros molares.</summary>
    public static readonly Diente[] Abajo = CrearArcada(Inferior,
        new[] { 5.5f, 6, 7, 7, 7, 11, 10.5f }, new[] { 6, 6.3f, 7.4f, 7.6f, 8, 10.2f, 10 },
        new[] { 8.6f, 8.8f, 9.8f, 8.2f, 7.8f, 7.4f, 7.1f }, new[] { 12f, 13, 15, 14, 14, 13.5f, 12.5f }, 0);
    public static readonly Diente[] Arriba = CrearArcada(Superior,
        new[] { 8.6f, 6.6f, 7.6f, 7, 6.8f, 10.4f, 9.8f }, new[] { 7, 6.2f, 8, 9, 9, 11, 11 },
        new[] { 10.4f, 9.2f, 10, 8.4f, 8, 7.5f, 7.2f }, new[] { 13f, 13, 16, 13, 13, 12, 11 }, 2);

    public static float Proximo(Diente[] ds, Vector3 p)
    {
        float d = 1e3f;
        foreach (var t in ds) if ((t.pos - p).sqrMagnitude < 700) d = Mathf.Min(d, t.Dist(p));
        return d;
    }

    // ---------- Encía ----------
    public static float Reborde(Arco arco, Vector3 p, float rama)
    {
        var su = arco.SU(p);
        float a = Mathf.Abs(su.x);
        float medio = Mathf.Lerp(3.3f, 5.9f, Paso(8, 42, a));
        float y = p.y - rama * Paso(66, 92, a);
        medio += Mathf.Max(0, -y - 3) * 0.26f;
        float d = Caja2(su.y, y + 15, medio, 15, Mathf.Lerp(3.1f, 5.6f, Paso(60, 84, a)));
        // relieve de las raíces
        d -= 0.35f * Mathf.Cos(p.x * 0.5f) * Mathf.Cos(p.z * 0.55f) * Paso(0, -5, y);
        return d;
    }

    public static float Encia(Arco arco, Diente[] dientes, Diente tercero, float cubre, Vector3 p, float rama)
    {
        float d = Reborde(arco, p, rama);
        if (d > 9) return d;
        foreach (var t in dientes)
            if ((t.pos - p).sqrMagnitude < 230) d = Min(d, t.Collar(p, 1.15f), 1.3f);
        if (tercero != null)
        {
            if (cubre < 0) d = Min(d, tercero.Collar(p, 1.15f), 1.3f);
            else d = Min(d, Max(tercero.Dist(p) - 1.5f, p.y - cubre, 2.2f), 4.5f);
        }
        // la encía se funde con la mucosa de alrededor en vez de chocar con ella
        if (arco == Inferior) d = Min(d, Mathf.Max(Mucosa(p) + 1.2f, d - 7), 7);
        d += 0.16f * Ruido(p * 0.45f);
        return d;
    }

    // ---------- Terceros molares de cada caso ----------
    public static Diente TerceroErupcionado() => Crear(Inferior, Tipo.Molar, 59.4f, 10.2f, 9.6f, 6.8f, 10.5f, 4, -0.3f);
    public static Diente TerceroSemi() => Crear(Inferior, Tipo.Molar, 64.2f, 10.2f, 9.4f, 6.8f, 10.5f, 42, -5.4f);
    public static Diente TerceroIncluido() => Crear(Inferior, Tipo.Molar, 68.5f, 10.2f, 9.4f, 6.8f, 10.5f, 82, -12.5f);

    // ---------- Colgajo ----------
    /// <summary>Zona que se levanta: negativo dentro.</summary>
    public static float ZonaColgajo(Vector3 p)
    {
        var su = Inferior.SU(p);
        float mesial = 53.6f - Mathf.Max(0, su.y - 2) * 0.25f;
        float d = Mathf.Max(mesial - su.x, su.x - 70.5f);
        d = Max(d, -(su.y - LineaCorte(su.x)), 0.8f);
        return Max(d, -(p.y + 8.5f), 1.5f);
    }
    /// <summary>Por dónde pasa el corte sobre la cresta.</summary>
    public static float LineaCorte(float s) => -1.5f - 0.05f * (s - 60);
    public const float GrosorColgajo = 1.6f;

    public static float Hueso(System.Func<Vector3, float> encia, Diente tercero, float cresta, Vector3 p)
    {
        float d = encia(p) + GrosorColgajo + 0.25f;
        var su = Inferior.SU(p);
        d = Max(d, p.y - cresta - 8 * Paso(66, 92, su.x), 1.6f);
        d += 0.12f * Ruido(p * 1.1f);
        return tercero == null ? d : Max(d, -(tercero.Dist(p) - 0.3f), 0.3f);
    }

    // ---------- Boca ----------
    static readonly Vector3 CentroBoca = new Vector3(0, 18, 32);
    const float Bisagra = 20 * Mathf.Deg2Rad;

    public static Vector3 ASuperior(Vector3 p)
    {
        // gira alrededor de la articulación y voltea, para reutilizar las formas de abajo
        float y = p.y - 15, z = p.z - 98;
        float c = Mathf.Cos(Bisagra), s = Mathf.Sin(Bisagra);
        return new Vector3(p.x, -(y * c + z * s), -y * s + z * c + 98);
    }

    static float Cavidad(Vector3 p)
    {
        float d = Elipsoide(p - CentroBoca, new Vector3(41, 40, 64));
        d = Min(d, Elipsoide(p - new Vector3(33, 6, 40), new Vector3(17, 20, 30)), 8);
        d = Min(d, Elipsoide(p - new Vector3(0, 19, 0), new Vector3(47, 34, 20)), 6);
        return Min(d, (p - new Vector3(0, 10, 88)).magnitude - 17, 10);
    }

    public static float Mucosa(Vector3 p)
    {
        float c = Cavidad(p);
        c += 0.7f * Ruido(p * 0.12f) + 0.25f * Ruido(p * 0.4f);
        float d = Max(-c, c - 4, 1);
        d = Max(d, -(p.z + 7.5f - 0.0062f * p.x * p.x), 1.5f);
        // paladar blando, úvula y pilares
        float velo = Capsula(p, new Vector3(0, 34, 80), new Vector3(0, 19, 85), 5.5f, 2.6f);
        velo = Min(velo, Capsula(p, new Vector3(-3, 37, 82), new Vector3(-27, 8, 86), 7, 6), 9);
        velo = Min(velo, Capsula(p, new Vector3(3, 37, 82), new Vector3(27, 8, 86), 7, 6), 9);
        return Min(d, velo, 10);
    }

    public static float Lengua(Vector3 p)
    {
        var q = p - new Vector3(-6.5f, -4, 47);
        q = Quaternion.Euler(7, 0, 7) * q;
        float d = Elipsoide(q, new Vector3(16.5f, 12.5f, 38));
        d += 1.5f * Mathf.Exp(-q.x * q.x / 3.5f) * Paso(0, 6, q.y);
        d += 0.35f * Ruido(p * 0.35f) + 0.13f * Ruido(p * 1.5f);
        return d;
    }

    /// <summary>Labios y piel visible dentro del campo estéril.</summary>
    public static float Labios(Vector3 p)
    {
        const float A = 40, B = 28;
        var q = p - new Vector3(0, 19, -9);
        q.z -= 0.006f * q.x * q.x;
        float ang = Mathf.Atan2(q.y / B, q.x / A);
        float e = new Vector2(q.x / A, q.y / B).magnitude;
        float r = (e - 1) * Mathf.Lerp(B, A, Mathf.Abs(Mathf.Cos(ang)));
        float grosor = 1.7f + 2.5f * Mathf.Pow(Mathf.Abs(Mathf.Sin(ang)), 1.3f);
        if (q.y > 0) grosor -= 0.9f * Mathf.Exp(-q.x * q.x / 12);
        float labio = new Vector2((r - grosor) * 0.85f, q.z * 0.8f).magnitude - grosor;
        labio += (0.14f * Ruido(new Vector3(ang * 26, r * 0.12f, 3)) + 0.07f * Ruido(new Vector3(ang * 60, r * 0.3f, 7))) * Paso(9, 3, r);
        float piel = Mathf.Max(Mathf.Abs(q.z + 0.5f - 0.004f * Mathf.Max(0, r - 9) * r) - 2, grosor * 1.5f - r);
        return Min(labio, piel, 5);
    }
    public static float Bermellon(Vector3 p)
    {
        var q = p - new Vector3(0, 19, -9);
        float ang = Mathf.Atan2(q.y / 28, q.x / 40);
        float g = 1.7f + 2.5f * Mathf.Pow(Mathf.Abs(Mathf.Sin(ang)), 1.3f);
        float r = (new Vector2(q.x / 40, q.y / 28).magnitude - 1) * Mathf.Lerp(28, 40, Mathf.Abs(q.x) / Mathf.Max(1, new Vector2(q.x, q.y * 1.43f).magnitude));
        return Paso(1.9f * g + 1.2f, 1.9f * g - 0.4f, r + 0.5f * Ruido(p * 0.5f));
    }
}
