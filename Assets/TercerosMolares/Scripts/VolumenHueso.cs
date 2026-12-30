using UnityEngine;

/// <summary>Hueso guardado como volumen de distancias (milímetros) para poder tallarlo con la fresa.</summary>
[PreferBinarySerialization]
public class VolumenHueso : ScriptableObject
{
    public int nx, ny, nz;
    public float celda;
    public Vector3 origen;
    public float[] valores;
    /// <summary>1 = hueso que hay que retirar para liberar la corona.</summary>
    public byte[] objetivo;
}
