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
                    // la mejilla es más abultada cerca del cuello; la lengua, a media altura
                    float panza = p.z < 0 ? Mathf.Pow(t, 0.62f) : Mathf.Pow(t, 0.95f);
                    ancho = 0.86f + 0.14f * Mathf.Sin(Mathf.PI * panza) - 0.05f * t;
                    // bajo el esmalte se angosta hacia el tronco de la raíz
                    ancho -= 0.018f * Paso(0.16f, -0.20f, p.y - Cuello(p)) + 0.10f * Paso(0, -3.5f, p.y);
                    alto = Oclusal(p, out _);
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
            if (tipo == Tipo.Molar)
            {
                // surcos que bajan por la cara de la mejilla y de la lengua
                float baja = Paso(0.30f, 0.75f, t);
                float x0 = p.z < 0 ? -0.075f * md : -0.02f * md;
                d += 0.42f * baja * Mathf.Exp(-Cuad((p.x - x0) / 0.62f)) * Paso(0.22f * bl, 0.42f * bl, Mathf.Abs(p.z));
                if (p.z < 0) d += 0.28f * baja * Mathf.Exp(-Cuad((p.x - 0.25f * md) / 0.5f)) * Paso(0.22f * bl, 0.38f * bl, -p.z);
                d = Max(d, (p.y - alto) * 0.80f, 1.0f);
                return Max(d, -(p.y + 3.4f), 1.6f);
            }
            float red = tipo == Tipo.Premolar ? 1.6f : 0.7f;
            d = Max(d, (p.y - alto) * 0.72f, red);
            return Max(d, -(p.y + 2.5f), 1.5f);
        }

        /// <summary>Altura del límite entre esmalte y raíz: sube entre los dientes y baja en las caras libres.</summary>
        public float Cuello(Vector3 p) => tipo == Tipo.Molar
            ? 1.15f * Cuad(p.x / (md * 0.5f)) - 0.65f + 0.06f * Ruido(p * 1.3f) : 0;

        /// <summary>Cara que mastica: cinco cúspides que se encuentran y dejan las fisuras entre ellas.</summary>
        float Oclusal(Vector3 p, out float fisura)
        {
            float uno = -99, dos = -99;
            // las fisuras no son rectas
            var q = new Vector2(p.x + 0.30f * Ruido(new Vector3(p.x * 0.8f, semilla, p.z * 0.8f)), p.z + 0.30f * Ruido(new Vector3(p.z * 0.8f, p.x * 0.8f, semilla + 5)));
            Cono(q, -0.24f, 0.25f, 1.06f, ref uno, ref dos);
            Cono(q, 0.20f, 0.25f, 1.03f, ref uno, ref dos);
            Cono(q, -0.26f, -0.25f, 1.00f, ref uno, ref dos);
            Cono(q, 0.10f, -0.27f, 0.98f, ref uno, ref dos);
            Cono(q, 0.35f, -0.08f, 0.93f, ref uno, ref dos);
            fisura = Mathf.Exp(-Cuad((uno - dos) / 0.26f)) * Paso(0.46f * md, 0.36f * md, Mathf.Abs(p.x)) * Paso(0.49f * bl, 0.40f * bl, Mathf.Abs(p.z));
            float cresta = 0.55f * h * 0.16f * Paso(0.30f * md, 0.42f * md, Mathf.Abs(p.x)) * Paso(0.36f * bl, 0.12f * bl, Mathf.Abs(p.z));
            return uno + cresta - 0.34f * fisura;
        }
        void Cono(Vector2 q, float x, float z, float alto, ref float uno, ref float dos)
        {
            float dx = q.x - x * md, dz = q.y - z * bl;
            float r = Mathf.Sqrt(dx * dx + dz * dz + 0.55f);
            // rebordes que bajan desde la punta, más suaves hacia el centro
            float cara = Mathf.Cos(3 * Mathf.Atan2(dz, dx) + semilla) * 0.10f * Mathf.Min(r, 2.2f);
            float v = h * alto - 0.62f * (r - 0.74f) + cara;
            if (v > uno) { dos = uno; uno = v; } else if (v > dos) dos = v;
        }

        static float Cuad(float x) => x * x;
        static float Cusp(Vector3 p, float x, float z, float s) => Mathf.Exp(-(Cuad(p.x - x) + Cuad(p.z - z)) / (2 * s * s));

        public float Surcos(Vector3 p)
        {
            if (tipo != Tipo.Molar) return 0;
            Oclusal(p, out float f);
            return -0.6f * f;
        }

        float Raices(Vector3 p)
        {
            if (tipo != Tipo.Molar)
                return Capsula(new Vector3(p.x * 1.15f, p.y, p.z * 0.85f), new Vector3(0, 0, 0), new Vector3(0.6f, -raiz, 0),
                    Mathf.Min(md * 0.37f, bl * 0.34f), 0.8f) * 0.87f;
            float a = Raiz(p, -0.235f * md, 2.15f, bl * 0.37f, raiz, 0.24f);
            float b = Raiz(p, 0.215f * md, 2.10f, bl * 0.32f, raiz * 0.93f, 0.12f);
            return Min(a, b, 1.0f);
        }

        /// <summary>Las raíces se curvan hacia atrás al llegar a la punta.</summary>
        float Curva(float y) => 1.5f * Mathf.Pow(Mathf.Clamp01((-y - 2.5f) / (raiz - 2.5f)), 2);

        /// <summary>Raíz aplanada, con el surco que la recorre a lo largo.</summary>
        float Raiz(Vector3 p, float x, float rx, float rz, float largo, float surco)
        {
            float t = Mathf.Clamp01((-p.y - 1) / (largo - 1));
            float punta = Mathf.Sqrt(1 - Cuad(Mathf.Clamp((-p.y - largo + 1.6f) / 1.6f, 0, 0.995f)));
            float gx = Mathf.Lerp(rx, 0.95f, Mathf.Pow(t, 1.35f)) * punta, gz = Mathf.Lerp(rz, 1.15f, Mathf.Pow(t, 1.25f)) * punta;
            float dx = p.x - x * (1 - 0.12f * t) - Curva(p.y), dz = p.z;
            gx *= 1 - surco * Mathf.Exp(-Cuad(dz / (gz * 0.42f))) * Paso(0, 0.25f, t);
            float e = Mathf.Sqrt(Cuad(dx / gx) + Cuad(dz / gz));
            float d = (e - 1) * Mathf.Min(gx, gz) * 0.8f;
            return Max(Max(d, -(p.y + largo), 0.3f), p.y - 0.5f, 1);
        }

        public float Forma(Vector3 p)
        {
            float d = Min(Corona(p), Raices(p), 1.8f);
            // vetas a lo largo de la raíz
            float veta = p.y < 0 ? 0.045f * Ruido(new Vector3(p.x * 2.4f, p.y * 0.5f, p.z * 2.4f)) * Paso(0, -1, p.y) : 0;
            return d + 0.05f * Ruido(p * 0.9f + Vector3.one * semilla) + veta;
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
            float pulpa = Elipsoide(q - new Vector3(0, h * 0.10f, 0), new Vector3(md * 0.23f, h * 0.15f, bl * 0.22f));
            if (tipo == Tipo.Molar)
            {
                var c = new Vector3(q.x - Curva(q.y), q.y, q.z);
                // cuernos hacia las cúspides y un conducto por raíz, unidos a la cámara
                foreach (int l in new[] { -1, 1 })
                {
                    pulpa = Min(pulpa, Capsula(q, new Vector3(l * 0.15f * md, h * 0.12f, 0), new Vector3(l * 0.21f * md, h * 0.40f, 0), 0.8f, 0.25f), 0.8f);
                    pulpa = Min(pulpa, Capsula(c, new Vector3(l * 0.17f * md, 0.3f, 0), new Vector3(l * 0.21f * md, -raiz, 0), 0.85f, 0.2f), 0.9f);
                }
            }
            else pulpa = Mathf.Min(pulpa, Capsula(q, new Vector3(0, 1, 0), new Vector3(0.5f, -raiz, 0), 0.8f, 0.2f));
            return pulpa < 0 ? 0.2f : 1.15f;
        }

        public Color Color(Vector3 p, Vector3 n)
        {
            var q = ALocal(p);
            float t = Mathf.Clamp01(q.y / h);
            float borde = q.y - Cuello(q);
            var raizC = new Color(0.80f, 0.67f, 0.46f);
            var cuello = new Color(0.90f, 0.79f, 0.58f);
            var cuerpo = new Color(0.94f, 0.89f, 0.78f);
            var punta = new Color(0.88f, 0.90f, 0.88f);
            var c = UnityEngine.Color.Lerp(raizC, cuello, Paso(-0.18f, 0.12f, borde));
            c = UnityEngine.Color.Lerp(c, cuerpo, Paso(0.05f, 0.45f, t));
            c = UnityEngine.Color.Lerp(c, punta, Paso(0.68f, 1, t) * 0.9f);
            c *= 1 + 0.07f * Fbm(q * 0.6f + Vector3.one * semilla);
            // línea fina donde termina el esmalte
            c *= 1 - 0.14f * Mathf.Exp(-Cuad((borde + 0.05f) / 0.16f));
            if (q.y > h * 0.45f)
            {
                float surco = Mathf.Clamp01(-Surcos(q) / 0.6f);
                c = UnityEngine.Color.Lerp(c, new Color(0.76f, 0.62f, 0.42f), 0.30f * surco * surco);
                c = UnityEngine.Color.Lerp(c, new Color(0.34f, 0.20f, 0.10f), 0.55f * Mathf.Pow(surco, 9));
            }
            if (borde < 0)
            {
                c *= 1 + 0.13f * Ruido(new Vector3(q.x * 2, q.y * 0.6f, q.z * 2));
                c = UnityEngine.Color.Lerp(c, new Color(0.66f, 0.47f, 0.29f), 0.4f * Paso(-0.55f * raiz, -raiz, q.y));
            }
            c.a = 1;
            return c;
        }
    }

    /// <summary>El esmalte brilla y la raíz es mate.</summary>
    public static float Pulido(Diente d, Vector3 q) => Mathf.Lerp(0.62f, 1, Paso(-0.2f, 0.2f, q.y - d.Cuello(q))) - 0.25f * Mathf.Clamp01(-d.Surcos(q) / 0.6f) * Paso(0.45f, 0.6f, q.y / d.h);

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
    /// <summary>Cuánto sube la encía detrás de la última muela.</summary>
    public const float Rama = 2.5f;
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
        if (arco == Inferior)
        {
            // misma superficie que la mucosa: en el borde del territorio una se hunde bajo la otra y no se nota la unión
            float reborde = Reborde(arco, p, rama);
            d = Max(Min(d, MucosaTotal(p), 5), reborde - 5, 0.5f) + Hundido(p);
        }
        d += 0.16f * Ruido(p * 0.45f);
        return d;
    }

    // ---------- Terceros molares de cada caso ----------
    public static Diente TerceroErupcionado() => Crear(Inferior, Tipo.Molar, 59.4f, 10.2f, 9.6f, 6.8f, 10.5f, 4, -0.3f);
    public static Diente TerceroSemi() => Crear(Inferior, Tipo.Molar, 61.0f, 10.2f, 9.4f, 6.8f, 10.5f, 42, -5.4f);
    public static Diente TerceroIncluido() => Crear(Inferior, Tipo.Molar, 60.5f, 10.2f, 9.4f, 6.8f, 10.5f, 82, -12.5f);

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
    /// <summary>Borde del otro lado del corte, que se separa hacia la lengua.</summary>
    public static float ZonaLingual(Vector3 p)
    {
        var su = Inferior.SU(p);
        float linea = LineaCorte(su.x), d = Mathf.Max(55.5f - su.x, su.x - 69.5f);
        d = Max(d, su.y - linea, 0.8f);
        d = Max(d, linea - AnchoLingual - su.y, 3.2f);
        return Max(d, -(p.y + 5), 1);
    }
    public const float AnchoLingual = 4.2f;
    /// <summary>Por dónde pasa el corte sobre la cresta.</summary>
    public static float LineaCorte(float s) => -1.5f - 0.05f * (s - 60);
    public const float GrosorColgajo = 1.6f;

    public static float Hueso(System.Func<Vector3, float> encia, Diente tercero, float cresta, Vector3 p)
    {
        float d = encia(p) + GrosorColgajo + 0.25f;
        var su = Inferior.SU(p);
        d = Max(d, p.y - cresta - Rama * Paso(66, 92, su.x), 1.6f);
        d += 0.12f * Ruido(p * 1.1f);
        return tercero == null ? d : Max(d, -(tercero.Dist(p) - 0.3f), 0.3f);
    }

    // ---------- Boca ----------
    static readonly Vector3 CentroBoca = new Vector3(0, 18, 32);
    /// <summary>Grados que está abierta la boca, y los que quedan al morder la gasa.</summary>
    public const float Apertura = 20, Mordida = 3.2f;
    /// <summary>Articulación de la mandíbula.</summary>
    public static readonly Vector3 Articulacion = new Vector3(0, 15, 98);

    public static Vector3 ASuperior(Vector3 p, float grados = Apertura)
    {
        // gira alrededor de la articulación y voltea, para reutilizar las formas de abajo
        float y = p.y - 15, z = p.z - 98;
        float c = Mathf.Cos(grados * Mathf.Deg2Rad), s = Mathf.Sin(grados * Mathf.Deg2Rad);
        return new Vector3(p.x, -(y * c + z * s), -y * s + z * c + 98);
    }

    public static float Cavidad(Vector3 p)
    {
        float d = Elipsoide(p - CentroBoca, new Vector3(41, 40, 64));
        d = Min(d, Elipsoide(p - new Vector3(33, 6, 40), new Vector3(17, 20, 30)), 8);
        d = Min(d, Elipsoide(p - new Vector3(0, 19, 0), new Vector3(47, 34, 20)), 6);
        return Min(d, Elipsoide(p - new Vector3(0, 13, 91), new Vector3(21, 25, 14)), 7); // faringe
    }

    static readonly Vector3 PliegueAbajo = Inferior.Punto(84, -1, -4), PliegueArriba = Inferior.Punto(85, -1, 34);
    /// <summary>Mejillas, piso y fondo, sin los arcos de la garganta.</summary>
    static float Paredes(Vector3 p)
    {
        float c = Cavidad(p);
        c += 1.2f * Ruido(p * 0.075f) + 0.6f * Ruido(p * 0.15f) + 0.25f * Ruido(p * 0.4f);
        // paladar duro: rafe al medio y arrugas detrás de los incisivos
        float techo = Paso(33, 42, p.y);
        if (techo > 0)
        {
            float ax = Mathf.Abs(p.x), arrugas = Paso(6, 11, p.z) * (1 - Paso(26, 36, p.z)) * Paso(1, 4, ax) * (1 - Paso(13, 21, ax));
            c += techo * (0.8f * arrugas * Mathf.Sin((p.z - 0.22f * ax + 1.4f * Ruido(p * 0.13f)) * 1.45f) + 0.6f * Mathf.Exp(-p.x * p.x / 2.5f) * (1 - Paso(60, 74, p.z)));
        }
        float d = Max(-c, c - 4, 1);
        d = Max(d, -(p.z + 7.5f - 0.0062f * p.x * p.x), 1.5f);
        // adelante no puede salirse de los labios
        float e = Mathf.Sqrt(Cuadrado(p.x / 35) + Cuadrado((p.y - 20) / 32));
        d = Max(d, (e - 1) * 32 - 2.2f * Mathf.Max(0, p.z + 6), 1.5f);
        return d;
    }

    /// <summary>Cuánto se mete la encía bajo la mucosa fuera de su territorio.</summary>
    public static float Hundido(Vector3 p) => 3.5f * Mathf.Max(0, 0.5f - Territorio(p));
    /// <summary>1 donde manda la encía, 0 donde manda la mucosa.</summary>
    public static float Territorio(Vector3 p) =>
        (1 - Paso(0.5f, 6.5f, Reborde(Inferior, p, Rama))) * (1 - Paso(70, 82, Mathf.Abs(Inferior.SU(p).x)));

    /// <summary>Detrás, el hueso se ensancha: la encía baja en rampa hacia la mejilla y hacia el piso de la boca.</summary>
    static float Falda(Vector3 p)
    {
        var su = Inferior.SU(p);
        float a = Mathf.Abs(su.x), y = p.y - Rama * Paso(66, 92, a);
        float medio = 5 + 1.15f * Mathf.Max(0, -y - 1.5f);
        return Max((Mathf.Abs(su.y) - medio) * 0.65f, y + 0.8f, 3) + 6 * (1 - Paso(46, 66, a)) + 1.5f * Mathf.Max(0, 50 - a) + 0.35f * Ruido(p * 0.22f);
    }
    public static float MucosaTotal(Vector3 p) => Min(MucosaConPliegue(p), Falda(p), 9);
    /// <summary>Encía y mucosa juntas, sin dientes. Sirve para que las dos mallas reciban la misma sombra.</summary>
    public static float Tejidos(Vector3 p) => Min(Reborde(Inferior, p, Rama), MucosaTotal(p), 5);
    /// <summary>La malla de la mucosa se hunde donde la tapa la encía.</summary>
    public static float MucosaVisible(Vector3 p) =>
        Mathf.Max(Tejidos(p) + 7 * Paso(0.5f, 1, Territorio(p)) + 3.5f * Mathf.Max(0, Territorio(p) - 0.5f), -(Reborde(Inferior, p, Rama) + 1.5f));

    /// <summary>La mucosa con el pliegue que baja desde detrás de la última muela de arriba hasta la de abajo.</summary>
    public static float MucosaConPliegue(Vector3 p) =>
        Min(Mucosa(p), Pliegue(new Vector3(Mathf.Abs(p.x), p.y, p.z)), 11);
    /// <summary>Cordón curvo: sale de la encía, se mete hacia la garganta y vuelve hacia fuera al llegar arriba.</summary>
    static float Pliegue(Vector3 p)
    {
        float t = Mathf.Clamp01((p.y - PliegueAbajo.y) / (PliegueArriba.y - PliegueAbajo.y));
        var eje = Vector3.Lerp(PliegueAbajo, PliegueArriba, t);
        eje.x += -4.5f * Mathf.Sin(t * Mathf.PI) + 5 * t * t;
        eje.z += 5 * Mathf.Sin(t * Mathf.PI) - 7 * t * t;
        float radio = Mathf.Lerp(8.5f, 1.2f, Paso(0, 0.55f, t));
        return ((p - eje).magnitude - radio) * 0.85f + 0.5f * Ruido(p * 0.2f);
    }
    public static float Mucosa(Vector3 p)
    {
        float d = Paredes(p);
        // paladar blando: dos arcos a cada lado, uno detrás del otro, y la úvula al centro
        d = Min(d, Arcada(p, 21.5f, 31, 80, 1.5f, 0.017f), 8);
        d = Min(d, Arcada(p, 15, 28, 88, 1.2f, 0.012f), 7);
        float uvula = Min(Capsula(p, new Vector3(0, 33, 79), new Vector3(0, 23, 80.5f), 4.2f, 2.7f), (p - new Vector3(0, 20.5f, 81)).magnitude - 3.3f, 3);
        d = Min(d, uvula, 7);
        // amígdalas: metidas entre los dos arcos, apenas asoman
        var t = new Vector3(Mathf.Abs(p.x) - 19.5f, p.y - 13, p.z - 79.5f);
        float amigdala = Elipsoide(t, new Vector3(3.6f, 7.5f, 3)) + 0.45f * Mathf.Abs(Ruido(p * 0.7f)) + 0.2f * Ruido(p * 1.6f);
        return Min(d, amigdala, 1.6f);
    }

    /// <summary>Cortina del paladar con el borde de abajo en forma de arco.</summary>
    static float Arcada(Vector3 p, float ancho, float alto, float z, float borde, float curva)
    {
        const float Centro = 13;
        // óvalo: los pilares se abren al medio y se cierran hacia la lengua; el borde ondula un poco
        float ax = Mathf.Abs(p.x + 0.9f * Ruido(new Vector3(p.x * 0.05f, p.y * 0.13f, z)));
        float b = p.y > Centro ? alto - Centro : 21;
        float x = ax / ancho, y = Mathf.Abs(p.y - Centro) / b;
        float e = Mathf.Pow(Mathf.Pow(x, 2.15f) + Mathf.Pow(y, 2.15f), 1 / 2.15f);
        float hueco = (e - 1) * Mathf.Lerp(ancho, b, y / (x + y + 0.001f)) * 0.9f;
        // el velo es una bóveda: arriba y a los lados viene hacia delante
        float sube = Mathf.Clamp(p.y - alto + 9, 0, 21);
        float dz = (p.z - (z - 0.045f * sube * sube - curva * Mathf.Min(ax * ax, 900))) * 0.8f;
        float grosor = borde + 0.05f * Mathf.Clamp(hueco, 0, 20);
        float filo = Mathf.Sqrt(hueco * hueco + dz * dz) - borde;
        return Min(filo, Mathf.Max(-hueco, Mathf.Abs(dz) - grosor * 0.8f), 1.5f);
    }

    public static float Lengua(Vector3 p)
    {
        var q = p - new Vector3(-6.5f, -4, 47);
        q = Quaternion.Euler(7, 0, 7) * q;
        float d = Elipsoide(q, new Vector3(16.5f, 12.5f, 38));
        d += 0.9f * Mathf.Exp(-q.x * q.x / 7) * Paso(0, 6, q.y);
        d += 0.40f * Ruido(p * 0.22f) + 0.05f * Ruido(p * 1.5f);
        return d;
    }

    // ---------- Labios ----------
    /// <summary>A la altura de las comisuras.</summary>
    public static readonly Vector3 CentroLabios = new Vector3(0, 20, -9);

    /// <summary>r = distancia al borde de la abertura, hacia fuera; ancho = lo que mide el rojo del labio ahí.</summary>
    static void Contorno(Vector3 p, out float r, out float ancho, out float z, out float ang)
    {
        var q = p - CentroLabios;
        // la comisura izquierda queda estirada por el separador
        float a = q.x > 0 ? 30 : 26, b = q.y > 0 ? 30 : 23;
        float x = q.x / a, y = q.y / b, e = Mathf.Sqrt(x * x + y * y) + 1e-5f;
        ang = Mathf.Atan2(y, x);
        float sen = Mathf.Abs(y) / e;
        r = (e - 1) * Mathf.Lerp(a, b, sen);
        // abierto se estira: delgado en las comisuras y más lleno al centro
        ancho = 2.6f + (q.y > 0 ? 5.6f : 6.6f) * Mathf.Pow(sen, 1.4f);
        if (q.y > 0) ancho += 0.9f * Mathf.Exp(-Cuadrado(Mathf.Abs(q.x) - 4.5f) / 8) - 0.5f * Mathf.Exp(-q.x * q.x / 5);
        // la cara es curva: las comisuras quedan más atrás
        z = q.z - 9 * (1 - Mathf.Exp(-q.x * q.x / 900));
    }
    static float Cuadrado(float x) => x * x;
    /// <summary>Pliegues finos que cruzan el labio, de 0 a 1.</summary>
    static float Pliegues(float ang, float r) => Mathf.Max(
        Mathf.Pow(1 - Mathf.Abs(Ruido(new Vector3(ang * 15, r * 0.10f, 3))), 7),
        0.6f * Mathf.Pow(1 - Mathf.Abs(Ruido(new Vector3(ang * 27, r * 0.16f, 9))), 6));
    static float Fondo(float ancho) => 1.2f + 0.17f * ancho;

    /// <summary>Rojo del labio.</summary>
    public static float Labio(Vector3 p)
    {
        Contorno(p, out float r, out float w, out float z, out float ang);
        if (r > 25 || z > 25) return Mathf.Max(r - 12, z - 12);
        float h = w * 0.5f, f = Fondo(w), x = (r - h) / h, y = z / f;
        float d = (Mathf.Sqrt(x * x + y * y) - 1) * Mathf.Min(h, f);
        float centro = Mathf.Clamp01(1 - x * x);
        return d + 0.09f * Pliegues(ang, r) * centro + 0.05f * Ruido(p * 0.35f);
    }

    /// <summary>Piel alrededor de la boca: surco sobre el labio, pliegues de las mejillas y mentón.</summary>
    public static float Piel(Vector3 p)
    {
        Contorno(p, out float r, out float w, out float z, out _);
        var q = p - CentroLabios;
        float frente = FrentePiel(p, q, r, w, Mathf.Abs(q.x), 1);
        float hoja = Mathf.Abs(z - frente - 1.5f) - 1.5f;
        // termina debajo de la tela
        float tela = (Mathf.Sqrt(Cuadrado(p.x / 56) + Cuadrado((p.y - 22) / 54)) - 1) * 54;
        return Mathf.Max(Max(hoja, w * 0.55f - r, 1), tela);
    }
    /// <summary>Relieve de la piel hacia el frente.</summary>
    static float FrentePiel(Vector3 p, Vector3 q, float r, float w, float ax, float mejilla)
    {
        float fuera = Mathf.Max(0, r - w);
        float frente = -0.68f * Fondo(w) * Mathf.Exp(-fuera / 9) - 0.12f * Mathf.Exp(-Cuadrado((r - w - 0.8f) / 1.0f));
        float sobre = Paso(20, 30, q.y) * Paso(0.3f, 4, r - w);
        frente += sobre * (0.8f * Mathf.Exp(-q.x * q.x / 7) - 0.7f * Mathf.Exp(-Cuadrado(ax - 4.8f) / 3.5f));
        frente += 1.8f * Mathf.Exp(-Cuadrado(q.y + 35 - 0.012f * q.x * q.x) / 16) * Mathf.Exp(-q.x * q.x / 420);
        frente -= 2.6f * Mathf.Exp(-Cuadrado(q.y + 47) / 90) * Mathf.Exp(-q.x * q.x / 500);
        float surco = ax - (41 - 0.42f * Mathf.Max(0, q.y - 4) - (q.x < 0 ? 4 : 0));
        frente += mejilla * Paso(-14, 4, q.y) * (1.3f * Mathf.Exp(-surco * surco / 5) - 1.5f * Mathf.Exp(-Cuadrado(surco - 6) / 40));
        return frente + 0.12f * Ruido(p * 0.25f);
    }

    public static float Labios(Vector3 p) => Mathf.Min(Labio(p), Piel(p));

    public static Color ColorLabio(Vector3 p)
    {
        Contorno(p, out float r, out float w, out _, out float ang);
        var c = Color.Lerp(new Color(0.68f, 0.34f, 0.34f), new Color(0.72f, 0.47f, 0.46f), Paso(-0.3f, 2.2f, r));
        c = Color.Lerp(c, new Color(0.74f, 0.52f, 0.45f), Paso(w - 2.2f, w + 0.2f, r) * 0.8f);
        c *= 1 - 0.13f * Pliegues(ang, r) + 0.06f * Fbm(p * 0.4f);
        return c;
    }
    public static Color ColorPiel(Vector3 p)
    {
        Contorno(p, out float r, out float w, out _, out _);
        var piel = new Color(0.745f, 0.555f, 0.455f);
        // más rosada cerca de la boca, con un filo claro justo en el borde
        var c = Color.Lerp(new Color(0.73f, 0.47f, 0.405f), piel, Paso(0, 9, r - w));
        c = Color.Lerp(c, new Color(0.80f, 0.61f, 0.52f), 0.5f * Mathf.Exp(-Cuadrado((r - w - 1.2f) / 0.8f)));
        return c * (1 + 0.06f * Fbm(p * 0.16f) + 0.05f * Fbm(p * 0.8f));
    }
}
