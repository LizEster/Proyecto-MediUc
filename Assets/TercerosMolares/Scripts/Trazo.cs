using System.Collections.Generic;
using UnityEngine;

/// <summary>Tubo delgado que sigue una ruta: sirve para la guía, el corte, el surco y los hilos.</summary>
public class Trazo
{
    public readonly GameObject objeto;
    readonly Mesh malla = new Mesh();
    readonly Vector3[] ruta;
    readonly float radio;
    readonly bool punteado;
    const int Lados = 8;

    /// <summary>Puntos del trazo. Se pueden mover y luego llamar a Dibujar.</summary>
    public Vector3[] Ruta => ruta;

    public Trazo(string nombre, Transform padre, Material material, Vector3[] ruta, float radio, bool punteado = false)
    {
        this.ruta = ruta; this.radio = radio; this.punteado = punteado;
        objeto = new GameObject(nombre, typeof(MeshFilter), typeof(MeshRenderer));
        objeto.transform.SetParent(padre, false);
        objeto.GetComponent<MeshFilter>().sharedMesh = malla;
        var r = objeto.GetComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        malla.MarkDynamic();
        Dibujar(0, 1);
    }

    /// <summary>Dibuja solo el tramo entre dos fracciones de la ruta (0 a 1).</summary>
    public void Dibujar(float desde, float hasta)
    {
        malla.Clear();
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
        int a = Mathf.CeilToInt(desde * (ruta.Length - 1)), b = Mathf.FloorToInt(hasta * (ruta.Length - 1));
        for (int i = a; i <= b; i++)
        {
            var dir = (ruta[Mathf.Min(i + 1, ruta.Length - 1)] - ruta[Mathf.Max(i - 1, 0)]).normalized;
            var q = dir.sqrMagnitude < 0.5f ? Quaternion.identity : Quaternion.FromToRotation(Vector3.up, dir);
            float r = i == a || i == b ? radio * 0.25f : radio;
            for (int j = 0; j < Lados; j++)
            {
                float g = 2 * Mathf.PI * j / Lados;
                var nn = q * new Vector3(Mathf.Cos(g), 0, Mathf.Sin(g));
                v.Add(ruta[i] + nn * r); n.Add(nn); c.Add(Color.white);
            }
            if (i == a || (punteado && i / 3 % 2 == 0)) continue;
            int k = v.Count - Lados;
            for (int j = 0; j < Lados; j++)
            {
                int j2 = (j + 1) % Lados;
                t.Add(k - Lados + j); t.Add(k + j); t.Add(k + j2);
                t.Add(k - Lados + j); t.Add(k + j2); t.Add(k - Lados + j2);
            }
        }
        malla.SetVertices(v); malla.SetNormals(n); malla.SetColors(c); malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
    }

    public void Borrar()
    {
        if (objeto != null) Object.Destroy(objeto);
        Object.Destroy(malla);
    }

    /// <summary>Reparte puntos parejos a lo largo de una ruta.</summary>
    public static Vector3[] Suavizar(IList<Vector3> puntos, float paso)
    {
        var fino = new List<Vector3>();
        for (int i = 0; i < puntos.Count - 1; i++)
        {
            Vector3 p0 = puntos[Mathf.Max(i - 1, 0)], p1 = puntos[i], p2 = puntos[i + 1], p3 = puntos[Mathf.Min(i + 2, puntos.Count - 1)];
            int n = Mathf.Max(2, Mathf.CeilToInt((p2 - p1).magnitude / paso));
            for (int k = 0; k < n; k++)
            {
                float t = (float)k / n;
                fino.Add(0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t * t * t));
            }
        }
        fino.Add(puntos[puntos.Count - 1]);
        return fino.ToArray();
    }
}
