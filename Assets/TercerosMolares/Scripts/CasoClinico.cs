using System;
using UnityEngine;

/// <summary>Orden de los instrumentos en la bandeja.</summary>
public enum Instrumento { Jeringa, Bisturi, Periostotomo, Fresa, Elevador, Forceps, Suero, Portaagujas, Gasa, Esponja, Hisopo, Cureta, Lima }

[Serializable]
public class Herramienta
{
    public string nombre;
    public Texture2D icono;
    public Transform modelo;
    [Tooltip("Parte que gira al usarla (solo la fresa)")]
    public Transform giratoria;
    [Tooltip("Desde dónde llega a la mano: x derecha, y arriba, z hacia la cámara")]
    public Vector3 direccion = new Vector3(0.75f, -0.35f, 0.75f);
}

[Serializable]
public class CasoClinico
{
    [Header("Ficha")]
    public string paciente;
    public int edad;
    [TextArea] public string motivo;
    [TextArea] public string pista;
    [TextArea] public string explicacion;
    public Texture2D radiografia;
    [Tooltip("Paciente en el sillón, de frente, y la cara con cada gesto")]
    public Texture2D foto, fotoAbierta, fotoInflada, fotoParpadeo;
    [Tooltip("Cuánto se desplaza cada punto de la piel al inflar las mejillas y al abrir la boca")]
    public Texture2D fotoFlujo;
    public Mesh relieve;
    [Tooltip("Blanco donde hay piel")]
    public Texture2D fotoPiel;
    [Tooltip("La decisión correcta es derivar al hospital")]
    public bool derivar;
    [Tooltip("Necesita colgajo, osteotomía, odontosección y sutura")]
    public bool compleja;

    [Header("Modelos")]
    public GameObject raiz;
    public GameObject enciaIntacta, enciaAbierta;
    public Colgajo colgajo, colgajoLingual;
    [Tooltip("Tejido que rodeaba la corona: se retira al limpiar el alvéolo")]
    public Transform saco;
    public HuesoTallable hueso;
    public Transform diente, mitadDistal, mitadMesial;

    [Header("Guías (posiciones en el mundo)")]
    public Vector3[] anestesia;
    public Vector3[] incision;
    public Vector3[] seccion;
    public Vector3[] cuello;
    [Tooltip("Pares: entrada y salida de cada punto")]
    public Vector3[] suturas;
    public Vector3 alveolo;
}
