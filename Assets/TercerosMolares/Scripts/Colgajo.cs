using UnityEngine;

/// <summary>Trozo de encía que se levanta hacia la mejilla y se vuelve a cerrar.</summary>
[RequireComponent(typeof(MeshFilter))]
public class Colgajo : MonoBehaviour
{
    [Tooltip("Dos puntos del borde que no se despega")]
    public Vector3 bisagraA, bisagraB;
    [Tooltip("Dirección hacia la mejilla")]
    public Vector3 haciaMejilla = Vector3.right;
    public float alto = 0.9f;
    [Tooltip("Con más de 66 grados la punta empieza a meterse en la mejilla")]
    public float anguloMaximo = 66;

    Mesh malla;
    Vector3[] reposo, normales, p, n;
    float actual = -1;

    void Awake() => Preparar();

    void Preparar()
    {
        if (malla != null) return;
        var original = GetComponent<MeshFilter>().sharedMesh;
        reposo = original.vertices;
        normales = original.normals;
        malla = Instantiate(original);
        malla.MarkDynamic();
        p = new Vector3[reposo.Length];
        n = new Vector3[reposo.Length];
        GetComponent<MeshFilter>().sharedMesh = malla;
    }

    /// <summary>0 = cerrado, 1 = totalmente levantado.</summary>
    public void Abrir(float cuanto)
    {
        Preparar();
        if (Mathf.Approximately(cuanto, actual)) return;
        actual = cuanto;
        var eje = Vector3.Cross(Vector3.up, haciaMejilla).normalized;
        var linea = (bisagraB - bisagraA).normalized;
        for (int i = 0; i < p.Length; i++)
        {
            var r = reposo[i] - bisagraA;
            var pie = bisagraA + linea * Vector3.Dot(r, linea);
            var brazo = reposo[i] - pie;
            float k = Mathf.Clamp01(brazo.magnitude / alto);
            k = k * k * (3 - 2 * k);
            var giro = Quaternion.AngleAxis(anguloMaximo * cuanto * k, eje);
            p[i] = pie + giro * brazo;
            n[i] = giro * normales[i];
        }
        malla.vertices = p;
        malla.normals = n;
        malla.RecalculateBounds();
    }

    void OnDestroy() { if (malla != null) Destroy(malla); }
}
