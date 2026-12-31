using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Crea mallas a partir de funciones de distancia o de secciones. Entra en mm y sale en unidades de Unity (1 = 10 mm).</summary>
public static class Modelador
{
    public const float Escala = 0.1f;
    /// <summary>Mayor que 1 genera modelos más toscos, útil para probar rápido.</summary>
    public static float Tosco = 1;

    public static float[] Volumen(Func<Vector3, float> f, Vector3 min, Vector3 max, float celda,
        out int nx, out int ny, out int nz, out Vector3 origen)
    {
        // la grilla siempre cae en los mismos puntos, así las piezas vecinas calzan
        var o = new Vector3(Mathf.Floor(min.x / celda), Mathf.Floor(min.y / celda), Mathf.Floor(min.z / celda)) * celda;
        int X = Mathf.CeilToInt((max.x - o.x) / celda) + 1, Y = Mathf.CeilToInt((max.y - o.y) / celda) + 1, Z = Mathf.CeilToInt((max.z - o.z) / celda) + 1;
        var vol = new float[X * Y * Z];
        const int B = 6;
        int bz = (Z + B - 1) / B;
        Parallel.For(0, bz, k =>
        {
            for (int j = 0; j < Y; j += B)
            for (int i = 0; i < X; i += B)
            {
                var c = o + new Vector3(i + B * 0.5f, j + B * 0.5f, k * B + B * 0.5f) * celda;
                float d = f(c);
                bool lejos = Mathf.Abs(d) > B * celda * 1.9f + 0.6f;
                for (int z = k * B; z < Mathf.Min(Z, k * B + B); z++)
                for (int y = j; y < Mathf.Min(Y, j + B); y++)
                for (int x = i; x < Mathf.Min(X, i + B); x++)
                    vol[x + X * (y + Y * z)] = lejos ? d : f(o + new Vector3(x, y, z) * celda);
            }
        });
        nx = X; ny = Y; nz = Z; origen = o;
        return vol;
    }

    public static Vector3 Gradiente(Func<Vector3, float> f, Vector3 p, float e)
    {
        var g = new Vector3(
            f(p + new Vector3(e, 0, 0)) - f(p - new Vector3(e, 0, 0)),
            f(p + new Vector3(0, e, 0)) - f(p - new Vector3(0, e, 0)),
            f(p + new Vector3(0, 0, e)) - f(p - new Vector3(0, 0, e)));
        return g.sqrMagnitude < 1e-12f ? Vector3.up : g / (2 * e);
    }

    public static Mesh Malla(string nombre, Func<Vector3, float> f, Vector3 min, Vector3 max, float celda,
        Func<Vector3, Vector3, Color> color, Func<Vector3, float> oclusion = null, Vector3 pivote = default, float ao = 1, Func<Vector3, float> pulido = null, Func<Vector3, float> luz = null)
    {
        celda *= Tosco;
        var vol = Volumen(f, min, max, celda, out int nx, out int ny, out int nz, out var o);
        var verts = new List<Vector3>(); var tris = new List<int>(); int[] idx = null;
        RedesSuperficie.Extraer(vol, nx, ny, nz, o, celda, verts, tris, ref idx);
        int n = verts.Count;
        var p = verts.ToArray(); var nor = new Vector3[n]; var col = new Color32[n]; var mm = new Vector4[n];
        oclusion = oclusion ?? f;
        luz = luz ?? f; // forma que decide hacia dónde mira la superficie
        Parallel.For(0, n, i =>
        {
            var q = p[i];
            for (int k = 0; k < 2; k++)
            {
                var g = Gradiente(f, q, celda * 0.35f);
                float paso = Mathf.Clamp(f(q) / Mathf.Max(g.sqrMagnitude, 0.2f), -celda * 0.35f, celda * 0.35f);
                q -= g * paso;
            }
            var nn = Gradiente(luz, q, luz == f ? celda * 0.5f : 0.3f).normalized;
            float oc = 0, peso = 1;
            for (int k = 1; k <= 5; k++)
            {
                float h = 0.7f * k * k * 0.45f + 0.25f;
                oc += Mathf.Clamp01((h - oclusion(q + nn * h)) / h) * peso;
                peso *= 0.72f;
            }
            var c = color(q, nn).linear;
            c.a = Mathf.Lerp(1, Mathf.Clamp01(1 - oc * 0.42f), ao);
            nor[i] = nn; mm[i] = new Vector4(q.x, q.y, q.z, pulido == null ? 1 : pulido(q)); col[i] = c;
            p[i] = (q - pivote) * Escala;
        });
        return Compacta(nombre, p, nor, col, mm, tris);
    }

    // Vértice de 32 bytes: normales y milímetros en 16 bits. Pesa menos en el archivo y en la memoria del celular.
    struct Vertice
    {
        public Vector3 p; public short nx, ny, nz, nw; public Color32 c; public ushort x, y, z, w;
    }

    static Mesh Compacta(string nombre, Vector3[] p, Vector3[] nor, Color32[] col, Vector4[] mm, List<int> tris)
    {
        var v = new Vertice[p.Length];
        for (int i = 0; i < v.Length; i++)
            v[i] = new Vertice
            {
                p = p[i], c = col[i],
                nx = (short)(nor[i].x * 32767), ny = (short)(nor[i].y * 32767), nz = (short)(nor[i].z * 32767),
                x = Mathf.FloatToHalf(mm[i].x), y = Mathf.FloatToHalf(mm[i].y), z = Mathf.FloatToHalf(mm[i].z), w = Mathf.FloatToHalf(mm[i].w)
            };
        var m = new Mesh { name = nombre, indexFormat = p.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertexBufferParams(v.Length,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm16, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 4));
        m.SetVertexBufferData(v, 0, 0, v.Length);
        m.SetTriangles(tris, 0);
        m.Optimize();
        m.RecalculateBounds();
        return m;
    }

    static Mesh Armar(string nombre, Vector3[] p, Vector3[] nor, Color32[] col, Vector3[] mm, List<int> tris)
    {
        var m = new Mesh { name = nombre, indexFormat = p.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(p);
        m.SetNormals(nor);
        if (col != null) m.SetColors(col);
        if (mm != null) m.SetUVs(0, mm);
        m.SetTriangles(tris, 0);
        m.Optimize();
        m.RecalculateBounds();
        return m;
    }

    // ---------- Secciones elípticas: sirve para mangos, agujas, hojas y tubos ----------
    public struct Seccion
    {
        public Vector3 c; public float rx, rz;
        public Seccion(float x, float y, float z, float rx, float rz) { c = new Vector3(x, y, z); this.rx = rx; this.rz = rz; }
    }
    public static Seccion S(float y, float r) => new Seccion(0, y, 0, r, r);
    public static Seccion S(float x, float y, float z, float rx, float rz) => new Seccion(x, y, z, rx, rz);

    /// <summary>Agrega secciones intermedias para que la pieza se curve con suavidad.</summary>
    public static Seccion[] Suave(int n, params Seccion[] s)
    {
        var r = new List<Seccion>();
        for (int i = 0; i < s.Length - 1; i++)
        {
            Vector3 a = s[Mathf.Max(i - 1, 0)].c, b = s[i].c, c = s[i + 1].c, d = s[Mathf.Min(i + 2, s.Length - 1)].c;
            for (int k = 0; k < n; k++)
            {
                float t = (float)k / n;
                var p = 0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);
                r.Add(new Seccion(p.x, p.y, p.z, Mathf.Lerp(s[i].rx, s[i + 1].rx, t), Mathf.Lerp(s[i].rz, s[i + 1].rz, t)));
            }
        }
        r.Add(s[s.Length - 1]);
        return r.ToArray();
    }

    public class Pieza
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<int> t = new List<int>();

        /// <summary>Une las secciones en orden. Cada tramo conserva sus bordes si "duro" es verdadero.</summary>
        public Pieza Unir(int lados, bool duro, params Seccion[] s) => Unir(lados, duro, Matrix4x4.identity, s);

        public Pieza Unir(int lados, bool duro, Matrix4x4 m, params Seccion[] s)
        {
            int k = s.Length;
            var pos = new Vector3[k, lados];
            for (int i = 0; i < k; i++)
            {
                var dir = (s[Mathf.Min(i + 1, k - 1)].c - s[Mathf.Max(i - 1, 0)].c);
                if (dir.sqrMagnitude < 1e-9f) dir = Vector3.up;
                var q = Quaternion.FromToRotation(Vector3.up, dir.normalized);
                for (int j = 0; j < lados; j++)
                {
                    float a = 2 * Mathf.PI * j / lados;
                    pos[i, j] = m.MultiplyPoint3x4(s[i].c + q * new Vector3(Mathf.Cos(a) * s[i].rx, 0, Mathf.Sin(a) * s[i].rz));
                }
            }
            if (duro)
            {
                for (int i = 0; i < k - 1; i++) Banda(pos, i, i + 1, lados);
            }
            else Banda(pos, 0, k - 1, lados);
            Tapa(pos, 0, lados, true);
            Tapa(pos, k - 1, lados, false);
            return this;
        }

        void Banda(Vector3[,] pos, int a, int b, int lados)
        {
            int ini = v.Count;
            for (int i = a; i <= b; i++)
                for (int j = 0; j < lados; j++) { v.Add(pos[i, j]); n.Add(Vector3.zero); }
            for (int i = 0; i < b - a; i++)
                for (int j = 0; j < lados; j++)
                {
                    int j2 = (j + 1) % lados;
                    Tri(ini + i * lados + j, ini + (i + 1) * lados + j, ini + (i + 1) * lados + j2);
                    Tri(ini + i * lados + j, ini + (i + 1) * lados + j2, ini + i * lados + j2);
                }
        }

        void Tapa(Vector3[,] pos, int i, int lados, bool abajo)
        {
            int ini = v.Count;
            var c = Vector3.zero;
            for (int j = 0; j < lados; j++) { v.Add(pos[i, j]); n.Add(Vector3.zero); c += pos[i, j]; }
            v.Add(c / lados); n.Add(Vector3.zero);
            for (int j = 0; j < lados; j++)
            {
                int j2 = (j + 1) % lados;
                if (abajo) Tri(ini + lados, ini + j, ini + j2); else Tri(ini + lados, ini + j2, ini + j);
            }
        }

        void Tri(int a, int b, int c)
        {
            var nn = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            n[a] += nn; n[b] += nn; n[c] += nn;
            t.Add(a); t.Add(b); t.Add(c);
        }

        public Mesh Malla(string nombre)
        {
            var p = new Vector3[v.Count]; var nn = new Vector3[v.Count];
            for (int i = 0; i < p.Length; i++) { p[i] = v[i] * Escala; nn[i] = n[i].normalized; }
            return Armar(nombre, p, nn, null, null, t);
        }
    }

    /// <summary>Tela del campo estéril con abertura ovalada.</summary>
    public static Mesh Tela(string nombre, Vector3 centro, float ax, float ay, float radio)
    {
        const int A = 220, R = 90;
        var p = new Vector3[A * R]; var mm = new Vector3[A * R]; var col = new Color32[A * R]; var t = new List<int>();
        for (int r = 0; r < R; r++)
        for (int a = 0; a < A; a++)
        {
            float k = (float)r / (R - 1), g = 2 * Mathf.PI * a / A;
            float w = k * k * radio;
            var dir = new Vector3(Mathf.Cos(g), Mathf.Sin(g), 0);
            var q = new Vector3(dir.x * (ax + w), dir.y * (ay + w), 0);
            var ru = q * 0.022f;
            float pliegue = Mathf.Abs(Anatomia.Ruido(new Vector3(dir.x * 2.6f, dir.y * 2.6f, w * 0.006f + 3))) * 9 + Anatomia.Fbm(ru + Vector3.one * 9) * 9;
            q.z = -3.5f - pliegue * Anatomia.Paso(0, 45, w) + 0.0016f * q.x * q.x + w * 0.16f;
            // dobladillo
            q.z -= 1.4f * Mathf.Sin(Mathf.Clamp01(w / 5) * Mathf.PI);
            p[r * A + a] = (centro + q) * Escala; mm[r * A + a] = q;
            float s = 0.92f + 0.10f * Anatomia.Fbm(ru * 3);
            Color c = new Color(0.10f * s, 0.42f * s, 0.47f * s).linear; c.a = 1;
            col[r * A + a] = c;
            if (r == R - 1) continue;
            int a2 = (a + 1) % A, i = r * A + a, j = r * A + a2;
            t.AddRange(new[] { i, j, j + A, i, j + A, i + A });
        }
        var m = new Mesh { name = nombre };
        m.vertices = p; m.SetUVs(0, mm); m.colors32 = col; m.SetTriangles(t, 0);
        m.RecalculateNormals();
        if (m.normals[A * R / 2].z > 0) { t.Reverse(); m.SetTriangles(t, 0); m.RecalculateNormals(); }
        m.RecalculateBounds();
        return m;
    }
}
