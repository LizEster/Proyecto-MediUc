using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Anima el fondo del menú: los órganos se van alternando mientras giran, los instrumentos los rodean
/// y todo se inclina con el mouse. El orden y los segundos se cambian aquí, en el Inspector.
/// </summary>
public class Vitrina3D : MonoBehaviour
{
    [Serializable]
    public class Organo
    {
        public Transform modelo;
        [Tooltip("Se contrae como un corazón")] public bool late;
    }

    [SerializeField] Organo[] organos;
    [SerializeField, Min(2)] float segundosPorOrgano = 7;
    [SerializeField] Transform instrumentos;
    [SerializeField] float giroOrgano = 20;
    [SerializeField] float giroInstrumentos = 5;
    [SerializeField] float inclinacion = 7;

    const float Cambio = 0.5f; // lo que tarda en aparecer o irse
    const float AnguloInicial = 55; // así pasa de frente a la mitad de su turno

    Quaternion inicial;
    Vector2 suave;
    int actual;
    float tiempo;

    void Awake()
    {
        inicial = transform.localRotation;
        for (int i = 0; i < organos.Length; i++) organos[i].modelo.gameObject.SetActive(i == 0);
        tiempo = Cambio; // el primero ya está a la vista al abrir el menú
    }

    void Update()
    {
        MoverOrgano();
        instrumentos.Rotate(0, 0, -giroInstrumentos * Time.deltaTime, Space.Self);

        Vector2 meta = Vector2.zero;
        if (Mouse.current != null)
        {
            var m = Mouse.current.position.ReadValue();
            meta = new Vector2(Mathf.Clamp(m.x / Screen.width * 2 - 1, -1, 1), Mathf.Clamp(m.y / Screen.height * 2 - 1, -1, 1));
        }
        suave = Vector2.Lerp(suave, meta, 1 - Mathf.Exp(-3 * Time.deltaTime));
        transform.localRotation = Quaternion.Euler(suave.y * inclinacion, -suave.x * inclinacion, 0) * inicial;
    }

    void MoverOrgano()
    {
        if (organos.Length == 0) return;
        tiempo += Time.deltaTime;
        if (tiempo >= segundosPorOrgano && organos.Length > 1)
        {
            organos[actual].modelo.gameObject.SetActive(false);
            actual = (actual + 1) % organos.Length;
            organos[actual].modelo.gameObject.SetActive(true);
            tiempo = 0;
        }

        var o = organos[actual];
        float entra = Mathf.Clamp01(tiempo / Cambio);
        float sale = organos.Length > 1 ? Mathf.Clamp01((segundosPorOrgano - tiempo) / Cambio) : 1;
        float tam = Mathf.SmoothStep(0, 1, Mathf.Min(entra, sale));
        // al aparecer y al irse da un giro más rápido
        float impulso = 90 * ((1 - sale) * (1 - sale) - (1 - entra) * (1 - entra));
        if (o.late) tam *= 1 + 0.045f * Latido(Time.time);

        o.modelo.localScale = Vector3.one * Mathf.Max(tam, 0.001f);
        o.modelo.localRotation = Quaternion.Euler(0, AnguloInicial - giroOrgano * tiempo - impulso, 0);
        o.modelo.localPosition = new Vector3(0, Mathf.Sin(Time.time * 1.1f) * 0.18f, 0);
    }

    // dos golpes seguidos y una pausa, unas 65 veces por minuto
    static float Latido(float t)
    {
        t = Mathf.Repeat(t, 0.92f);
        return Golpe(t - 0.10f) + 0.6f * Golpe(t - 0.32f);
    }
    static float Golpe(float t) => Mathf.Exp(-t * t / 0.0032f);
}
