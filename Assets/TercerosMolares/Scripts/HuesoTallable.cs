using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Hueso que se desgasta de verdad: guarda un volumen y rehace la malla cuando la fresa lo toca.</summary>
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
public class HuesoTallable : MonoBehaviour
{
    public VolumenHueso datos;
    [Tooltip("Color de la zona que hay que retirar")]
    public Color colorObjetivo = new Color(0.25f, 0.85f, 0.75f);

    const float Mm = 0.1f; // 1 mm = 0.1 unidades
    static readonly Color Cortical = new Color(0.90f, 0.82f, 0.68f);
    static readonly Color Esponjoso = new Color(0.72f, 0.36f, 0.27f);

    float[] vol;
    int[] indices;
    int total, quitados;
    bool sucio;
    float proximaMalla;
    Mesh malla;
    readonly List<Vector3> verts = new List<Vector3>();
    readonly List<Vector3> mm = new List<Vector3>();
    readonly List<Vector3> normales = new List<Vector3>();
    readonly List<Color> colores = new List<Color>();
    readonly List<int> tris = new List<int>();

    /// <summary>Parte del hueso objetivo ya retirada, de 0 a 1.</summary>
    public float Avance => total == 0 ? 1 : (float)quitados / total;
    public bool MostrarObjetivo { get; set; }

    void Awake() => Reiniciar();

    public void Reiniciar()
    {
        vol = (float[])datos.valores.Clone();
        total = quitados = 0;
        foreach (byte b in datos.objetivo) total += b;
        MostrarObjetivo = false;
        Remallar();
    }

    public void Repintar() => sucio = true;

    void LateUpdate()
    {
        if (!sucio || Time.time < proximaMalla) return;
        proximaMalla = Time.time + 0.05f;
        Remallar();
    }

    Vector3 AVoxel(Vector3 mundo) => (transform.InverseTransformPoint(mundo) / Mm - datos.origen) / datos.celda;

    float Muestra(float[] v, Vector3 g)
    {
        int nx = datos.nx, ny = datos.ny, nz = datos.nz;
        if (g.x < 0 || g.y < 0 || g.z < 0 || g.x >= nx - 1 || g.y >= ny - 1 || g.z >= nz - 1) return 5;
        int x = (int)g.x, y = (int)g.y, z = (int)g.z;
        float fx = g.x - x, fy = g.y - y, fz = g.z - z;
        int i = x + nx * (y + ny * z), c = nx * ny;
        float a = Mathf.Lerp(Mathf.Lerp(v[i], v[i + 1], fx), Mathf.Lerp(v[i + nx], v[i + nx + 1], fx), fy);
        i += c;
        float b = Mathf.Lerp(Mathf.Lerp(v[i], v[i + 1], fx), Mathf.Lerp(v[i + nx], v[i + nx + 1], fx), fy);
        return Mathf.Lerp(a, b, fz);
    }

    /// <summary>Busca el hueso bajo el cursor.</summary>
    public bool Rayo(Ray rayo, out Vector3 punto)
    {
        for (float t = 0; t < 30; t += 0.03f)
        {
            punto = rayo.GetPoint(t);
            if (Muestra(vol, AVoxel(punto)) < 0) return true;
        }
        punto = default;
        return false;
    }

    /// <summary>Centro del hueso que falta retirar, en el mundo.</summary>
    public Vector3 CentroObjetivo()
    {
        var suma = Vector3.zero;
        int n = 0;
        for (int i = 0; i < vol.Length; i++)
        {
            if (datos.objetivo[i] == 0 || vol[i] >= 0) continue;
            suma += new Vector3(i % datos.nx, i / datos.nx % datos.ny, i / (datos.nx * datos.ny));
            n++;
        }
        return n == 0 ? transform.position : transform.TransformPoint((suma / n * datos.celda + datos.origen) * Mm);
    }

    /// <summary>¿Queda hueso por retirar cerca de este punto? Radio en mm.</summary>
    public bool CercaDelObjetivo(Vector3 mundo, float radio)
    {
        bool cerca = false;
        Recorrer(mundo, radio, (i, d) => { if (datos.objetivo[i] == 1 && vol[i] < 0) cerca = true; });
        return cerca;
    }

    /// <summary>Hueso por retirar que queda bajo el cursor aunque algo lo tape. Radio en mm.</summary>
    public bool ObjetivoBajo(Ray rayo, float radio, out Vector3 punto)
    {
        var o = AVoxel(rayo.origin);
        var dir = (AVoxel(rayo.origin + rayo.direction) - o).normalized;
        float mejor = radio / datos.celda;
        mejor *= mejor;
        int cual = -1;
        for (int i = 0; i < vol.Length; i++)
        {
            if (datos.objetivo[i] == 0 || vol[i] >= 0) continue;
            var g = new Vector3(i % datos.nx, i / datos.nx % datos.ny, i / (datos.nx * datos.ny)) - o;
            float d = (g - dir * Vector3.Dot(g, dir)).sqrMagnitude;
            if (d < mejor) { mejor = d; cual = i; }
        }
        punto = cual < 0 ? default : transform.TransformPoint((new Vector3(cual % datos.nx, cual / datos.nx % datos.ny, cual / (datos.nx * datos.ny)) * datos.celda + datos.origen) * Mm);
        return cual >= 0;
    }

    /// <summary>Desgasta una esfera. Solo retira hueso de la zona marcada y su borde inmediato.</summary>
    public void Tallar(Vector3 mundo, float radio)
    {
        Recorrer(mundo, radio + datos.celda, (i, d) =>
        {
            float nuevo = Mathf.Max(vol[i], radio - d);
            if (nuevo <= vol[i]) return;
            if (vol[i] < 0 && nuevo >= 0 && datos.objetivo[i] == 1) quitados++;
            vol[i] = nuevo;
        });
        sucio = true;
    }

    /// <summary>Redondea los bordes, como una lima. Radio en mm.</summary>
    public void Alisar(Vector3 mundo, float radio)
    {
        int nx = datos.nx, c = nx * datos.ny;
        cambios.Clear();
        Recorrer(mundo, radio, (i, d) =>
        {
            if (i < c || i >= vol.Length - c || Mathf.Abs(vol[i]) > 1.5f) return;
            float medio = (vol[i - 1] + vol[i + 1] + vol[i - nx] + vol[i + nx] + vol[i - c] + vol[i + c]) / 6;
            cambios.Add((i, Mathf.Lerp(vol[i], medio, 0.6f * (1 - d / radio)) + 0.004f));
        });
        foreach (var (i, v) in cambios) vol[i] = v;
        sucio = true;
    }
    readonly List<(int, float)> cambios = new List<(int, float)>();

    /// <summary>Limpia las astillas que queden al terminar.</summary>
    public void Terminar()
    {
        for (int i = 0; i < vol.Length; i++)
            if (datos.objetivo[i] == 1 && vol[i] < 0.2f) vol[i] = 0.2f;
        quitados = total;
        MostrarObjetivo = false;
        sucio = true;
    }

    void Recorrer(Vector3 mundo, float radio, System.Action<int, float> accion)
    {
        var g = AVoxel(mundo);
        float r = radio / datos.celda;
        int x0 = Mathf.Max(0, Mathf.CeilToInt(g.x - r)), x1 = Mathf.Min(datos.nx - 1, Mathf.FloorToInt(g.x + r));
        int y0 = Mathf.Max(0, Mathf.CeilToInt(g.y - r)), y1 = Mathf.Min(datos.ny - 1, Mathf.FloorToInt(g.y + r));
        int z0 = Mathf.Max(0, Mathf.CeilToInt(g.z - r)), z1 = Mathf.Min(datos.nz - 1, Mathf.FloorToInt(g.z + r));
        for (int z = z0; z <= z1; z++)
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            float d = (new Vector3(x, y, z) - g).magnitude * datos.celda;
            if (d <= radio) accion(x + datos.nx * (y + datos.ny * z), d);
        }
    }

    void Remallar()
    {
        sucio = false;
        RedesSuperficie.Extraer(vol, datos.nx, datos.ny, datos.nz, datos.origen, datos.celda, verts, tris, ref indices);
        mm.Clear(); normales.Clear(); colores.Clear();
        for (int i = 0; i < verts.Count; i++)
        {
            var p = verts[i];
            var g = (p - datos.origen) / datos.celda;
            mm.Add(p);
            var n = new Vector3(
                Muestra(vol, g + Vector3.right * 0.9f) - Muestra(vol, g - Vector3.right * 0.9f),
                Muestra(vol, g + Vector3.up * 0.9f) - Muestra(vol, g - Vector3.up * 0.9f),
                Muestra(vol, g + Vector3.forward * 0.9f) - Muestra(vol, g - Vector3.forward * 0.9f)).normalized;
            normales.Add(n);

            float profundidad = -Muestra(datos.valores, g);
            float poros = Mathf.PerlinNoise(p.x * 1.7f + p.y, p.z * 1.7f - p.y);
            var c = Color.Lerp(Cortical, Esponjoso, Mathf.Clamp01(profundidad * 0.9f - 0.15f) * (0.35f + 0.8f * poros));
            c *= 0.92f + 0.12f * poros;
            if (MostrarObjetivo)
            {
                int x = Mathf.RoundToInt(g.x - n.x * 1.2f), y = Mathf.RoundToInt(g.y - n.y * 1.2f), z = Mathf.RoundToInt(g.z - n.z * 1.2f);
                if (x >= 0 && y >= 0 && z >= 0 && x < datos.nx && y < datos.ny && z < datos.nz &&
                    datos.objetivo[x + datos.nx * (y + datos.ny * z)] == 1)
                    c = Color.Lerp(c, colorObjetivo, 0.5f);
            }
            c = c.linear;
            c.a = 1;
            colores.Add(c);
            verts[i] = p * Mm;
        }
        if (malla == null)
        {
            malla = new Mesh { name = "Hueso (en vivo)", indexFormat = IndexFormat.UInt32 };
            malla.MarkDynamic();
        }
        malla.Clear();
        malla.SetVertices(verts);
        malla.SetNormals(normales);
        malla.SetColors(colores);
        malla.SetUVs(0, mm);
        malla.SetTriangles(tris, 0);
        GetComponent<MeshFilter>().sharedMesh = malla;
    }

    void OnDestroy() { if (malla != null) Destroy(malla); }
}
