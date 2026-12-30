using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Convierte un volumen de distancias (negativo = dentro del sólido) en una malla suave
/// con el método "surface nets". Lo usan el constructor de la escena y el hueso que se talla.
/// </summary>
public static class RedesSuperficie
{
    static readonly int[] EsquinaA = { 0, 2, 4, 6, 0, 1, 4, 5, 0, 1, 2, 3 };
    static readonly int[] EsquinaB = { 1, 3, 5, 7, 2, 3, 6, 7, 4, 5, 6, 7 };

    public static void Extraer(float[] vol, int nx, int ny, int nz, Vector3 origen, float celda,
        List<Vector3> verts, List<int> tris, ref int[] indices)
    {
        verts.Clear();
        tris.Clear();
        if (indices == null || indices.Length != vol.Length) indices = new int[vol.Length];
        int capa = nx * ny;
        var e = new float[8];

        for (int z = 0; z < nz - 1; z++)
        for (int y = 0; y < ny - 1; y++)
        for (int x = 0; x < nx - 1; x++)
        {
            int i = x + nx * y + capa * z;
            int mascara = 0;
            for (int c = 0; c < 8; c++)
            {
                e[c] = vol[i + (c & 1) + ((c >> 1) & 1) * nx + (c >> 2) * capa];
                if (e[c] < 0) mascara |= 1 << c;
            }
            indices[i] = -1;
            if (mascara == 0 || mascara == 255) continue;

            Vector3 suma = Vector3.zero;
            int cruces = 0;
            for (int k = 0; k < 12; k++)
            {
                int a = EsquinaA[k], b = EsquinaB[k];
                if (((mascara >> a) & 1) == ((mascara >> b) & 1)) continue;
                float t = e[a] / (e[a] - e[b]);
                suma += Vector3.Lerp(Esquina(a), Esquina(b), t);
                cruces++;
            }
            indices[i] = verts.Count;
            verts.Add(origen + (new Vector3(x, y, z) + suma / cruces) * celda);
        }

        for (int z = 0; z < nz - 1; z++)
        for (int y = 0; y < ny - 1; y++)
        for (int x = 0; x < nx - 1; x++)
        {
            int i = x + nx * y + capa * z;
            bool dentro = vol[i] < 0;
            if (y > 0 && z > 0 && dentro != vol[i + 1] < 0)
                Cuadro(tris, indices, i - nx - capa, i - capa, i, i - nx, dentro);
            if (x > 0 && z > 0 && dentro != vol[i + nx] < 0)
                Cuadro(tris, indices, i - 1 - capa, i - 1, i, i - capa, dentro);
            if (x > 0 && y > 0 && dentro != vol[i + capa] < 0)
                Cuadro(tris, indices, i - 1 - nx, i - nx, i, i - 1, dentro);
        }
    }

    static Vector3 Esquina(int c) => new Vector3(c & 1, (c >> 1) & 1, c >> 2);

    static void Cuadro(List<int> tris, int[] idx, int a, int b, int c, int d, bool directo)
    {
        int va = idx[a], vb = idx[b], vc = idx[c], vd = idx[d];
        if (va < 0 || vb < 0 || vc < 0 || vd < 0) return;
        if (!directo) { int t = vb; vb = vd; vd = t; }
        tris.Add(va); tris.Add(vb); tris.Add(vc);
        tris.Add(va); tris.Add(vc); tris.Add(vd);
    }
}
