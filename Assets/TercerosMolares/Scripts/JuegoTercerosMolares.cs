using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Dirige el juego: menú, radiografía, pasos de la cirugía y resultado.
/// Los datos de cada paciente se editan en el Inspector, en la lista "Casos".
/// </summary>
public class JuegoTercerosMolares : MonoBehaviour
{
    [Header("Pacientes e instrumentos")]
    public CasoClinico[] casos;
    public Herramienta[] herramientas;

    [Header("Escena")]
    public Camera camara;
    public InterfazCirugia interfaz;
    public SonidosCirugia sonidos;
    public Volume efectos;
    [Tooltip("Paladar y dientes de arriba: se ocultan al acercarse")]
    public GameObject bocaSuperior;
    [Tooltip("Tela que se ve solo de cerca")]
    public GameObject campoCercano;
    public Transform vistaMenu, vistaAnestesia, vistaCirugia;
    public ParticleSystem agua, polvo;
    public Transform gasaColocada;

    [Header("Materiales de las guías")]
    public Material materialGuia;
    public Material materialCorte, materialHilo;

    // ---------- Estado ----------
    CasoClinico caso;
    int elegida = -1, numeroPaso, totalPasos;
    float precision, comodidad, tiempo, esfuerzo;
    bool operando;
    readonly int[] logros = { -1, -1, -1 };
    readonly List<Trazo> trazos = new List<Trazo>();
    readonly List<Vector4> sangre = new List<Vector4>();
    readonly List<float> sangreMeta = new List<float>();
    readonly Dictionary<Transform, Pose> reposo = new Dictionary<Transform, Pose>();
    readonly Vector4[] sangreGpu = new Vector4[24];

    Transform vista;
    Vector2 orbita;
    float zoom = 1, distanciaFoco = 10;
    float camFov = 35;
    Vector3 punta, puntaSuave;
    bool puntaFija, usando;
    float sacudida, proximoError, enfoqueCerca = 1;
    DepthOfField enfoque;
    Color fondoGeneral;

    // ---------- Entrada ----------
    readonly Puntero puntero = new Puntero();
    Vector3 objetivo;               // lo que se está trabajando: lejos de aquí, arrastrar mueve la cámara
    float radioObjetivo = 300;
    Vector2 orbitaSuave;
    float zoomSuave = 1;
    Vector3 focoSuave, brazoSuave;

    bool Presiona => puntero.Presiona;
    bool Clic => puntero.Clic;
    bool Riega => puntero.Agua;
    float EscalaPantalla => Screen.height / 1080f;
    float Margen => puntero.Tactil ? 1.5f : 1; // un dedo es menos preciso que el mouse

    Vector2 EnPantalla(Vector3 mundo) => camara.WorldToScreenPoint(mundo);
    float DistanciaCursor(Vector3 mundo) => (EnPantalla(mundo) - puntero.Posicion).magnitude / EscalaPantalla;

    bool ZonaLibre(Vector2 p)
    {
        if (!operando) return false;
        if (elegida < 0) return true;
        if (puntero.Tactil) p += Vector2.up * puntero.Levante * EscalaPantalla;
        return (EnPantalla(objetivo) - p).magnitude / EscalaPantalla > radioObjetivo / zoomSuave;
    }

    /// <summary>Deja listo dónde se trabaja y qué gesto enseñar. Los puntos van en píxeles de pantalla.</summary>
    void Ensenar(Gesto gesto, System.Func<Vector2[]> puntos, float levante = 0, float radio = 300)
    {
        gestoActual = gesto;
        puntosGesto = puntos;
        puntero.Levante = levante;
        radioObjetivo = radio;
        quieto = 0;
        esperaGesto = 0.3f;
        pasoNuevo = true;
    }
    void DejarDeEnsenar() { gestoActual = Gesto.Ninguno; puntero.Levante = 0; radioObjetivo = 300; pideAgua = usaAgua = false; }

    Gesto gestoActual;
    System.Func<Vector2[]> puntosGesto;
    float quieto, esperaGesto, ultimoAvance;
    int sugerido = -1;
    bool pasoNuevo, dedosAntes, usaAgua, pideAgua;
    const float LevanteDedo = 130;

    void Avance(float t)
    {
        // mientras se avanza no hace falta mostrar el gesto
        if (!pasoNuevo && Mathf.Abs(t - ultimoAvance) > 0.0005f) { quieto = 0; esperaGesto = 2.2f; }
        ultimoAvance = t;
        pasoNuevo = false;
        interfaz.Avance(t);
    }

    void MostrarGuia()
    {
        if (dedosAntes != puntero.Tactil) interfaz.ConDedos(dedosAntes = puntero.Tactil);
        interfaz.Agua(operando && usaAgua, pideAgua, Riega);
        quieto += Time.deltaTime;
        if (operando && sugerido >= 0)
        {
            if (quieto > 4) { interfaz.GuiarInstrumento(sugerido); return; }
        }
        else if (operando && gestoActual != Gesto.Ninguno && quieto > esperaGesto)
        {
            interfaz.Guiar(true, gestoActual, puntosGesto(), puntero.Tactil ? puntero.Levante * EscalaPantalla : 0);
            return;
        }
        interfaz.Guiar(false, Gesto.Ninguno, null, 0);
    }

    // ---------- Inicio ----------
    void Start()
    {
        if (camara == null) camara = Camera.main;
        if (efectos != null) efectos.profile.TryGet(out enfoque);
        foreach (var c in casos)
            foreach (var t in new[] { c.diente, c.mitadDistal, c.mitadMesial })
                if (t != null) reposo[t] = new Pose(t.position, t.rotation);
        fondoGeneral = camara.backgroundColor;
        interfaz.AlElegirHerramienta = Elegir;
        interfaz.AlCentrar = CentrarVista;
        puntero.SobreBoton = interfaz.SobreBoton;
        puntero.SobreAgua = interfaz.SobreAgua;
        puntero.ZonaLibre = ZonaLibre;
        if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.LandscapeLeft;
        PrepararAguja();
        vista = vistaMenu;
        focoSuave = vista.GetChild(0).position; brazoSuave = vista.position - focoSuave;
        StartCoroutine(Juego());
    }

    IEnumerator Juego()
    {
        yield return null;
        int indice = -1;
        while (true)
        {
            if (indice < 0)
            {
                Preparar(casos[0]);
                IrA(vistaMenu, true);
                interfaz.AlElegirPaciente = i => indice = i;
                interfaz.MostrarMenu(casos, logros);
                while (indice < 0) yield return null;
            }

            Preparar(casos[indice]);
            IrA(vistaMenu, true);
            precision = comodidad = 100; tiempo = 0; esfuerzo = 0;
            bool opera = false;
            yield return Diagnostico(r => opera = r);
            if (opera) yield return Cirugia();

            int estrellas = Estrellas(opera ? (precision + comodidad) / 2 : precision);
            logros[indice] = Mathf.Max(logros[indice], estrellas);
            MostrarCierre(opera, estrellas);
            bool? repite = null;
            interfaz.AlCerrar = r => repite = r;
            while (repite == null) yield return null;
            if (repite == false) indice = -1;
        }
    }

    static int Estrellas(float nota) => nota >= 88 ? 3 : nota >= 68 ? 2 : 1;

    void Preparar(CasoClinico nuevo)
    {
        caso = nuevo;
        foreach (var c in casos)
        {
            c.raiz.SetActive(c == nuevo);
            if (c != nuevo) continue;
            Mostrar(c.enciaIntacta, true);
            Mostrar(c.enciaAbierta, c.enciaIntacta == null);
            if (c.colgajo != null) { c.colgajo.gameObject.SetActive(true); c.colgajo.Abrir(0); c.colgajo.gameObject.SetActive(false); }
            if (c.hueso != null) { c.hueso.gameObject.SetActive(true); c.hueso.Reiniciar(); }
            foreach (var t in new[] { c.diente, c.mitadDistal, c.mitadMesial })
            {
                if (t == null) continue;
                t.SetPositionAndRotation(reposo[t].position, reposo[t].rotation);
                t.gameObject.SetActive(t == c.diente);
            }
        }
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        sangre.Clear(); sangreMeta.Clear();
        gasaColocada.gameObject.SetActive(false);
        Elegir(-1);
        operando = false;
        sonidos.Monitor = false;
        ApagarUso();
    }

    static void Mostrar(GameObject g, bool si) { if (g != null) g.SetActive(si); }

    // ---------- Radiografía ----------
    IEnumerator Diagnostico(System.Action<bool> listo)
    {
        interfaz.MostrarRadiografia(caso);
        while (true)
        {
            bool? decision = null;
            interfaz.AlDecidir = d => decision = d;
            while (decision == null) yield return null;
            if (decision.Value != caso.derivar) { sonidos.Bien(); listo(decision.Value); yield break; }
            precision -= 20;
            sonidos.Mal();
            interfaz.Responder(caso.derivar
                ? "Mejor no operar aquí. Mira la relación entre las raíces y el conducto oscuro del nervio."
                : "Este caso se puede resolver en el CESFAM. La muela está accesible y lejos del nervio.");
        }
    }

    // ---------- Cirugía ----------
    IEnumerator Cirugia()
    {
        totalPasos = caso.compleja ? 9 : 6;
        numeroPaso = 0;
        operando = true;
        sonidos.Monitor = true;
        interfaz.MostrarCirugia(caso, herramientas);
        IrA(vistaAnestesia, false);
        yield return Anestesia();
        IrA(vistaCirugia, false);

        if (caso.compleja)
        {
            yield return Incision();
            yield return LevantarColgajo();
            yield return Osteotomia();
            yield return Odontoseccion();
            yield return Extraccion("Luxación y extracción", true);
            yield return Lavado();
            yield return Sutura();
        }
        else
        {
            yield return Sindesmotomia();
            yield return Luxacion("Luxación", caso.diente, "Hazla girar en su sitio: mantén el clic y mueve el mouse de lado a lado, sin apuro.");
            yield return Extraccion("Extracción con fórceps", false);
            yield return Lavado();
        }
        yield return Compresion();
        operando = false;
        sonidos.Monitor = false;
        Elegir(-1);
        yield return new WaitForSeconds(0.8f);
    }

    /// <summary>Anuncia el paso y espera a que se tome el instrumento correcto.</summary>
    IEnumerator Paso(string titulo, string pide, Instrumento correcto, string instruccion)
    {
        numeroPaso++;
        interfaz.Paso(numeroPaso, totalPasos, titulo);
        yield return Tomar(pide, correcto, instruccion);
    }

    IEnumerator Tomar(string pide, Instrumento correcto, string instruccion)
    {
        interfaz.Instruccion(pide);
        Elegir(-1);
        DejarDeEnsenar();
        sugerido = (int)correcto;
        quieto = 0;
        int anterior = -1;
        while (elegida != (int)correcto)
        {
            if (elegida != anterior && elegida >= 0)
            {
                Fallo(herramientas[elegida].nombre + " no corresponde a este paso", 3, 0);
                anterior = elegida;
                quieto = 0;
            }
            yield return null;
        }
        sugerido = -1;
        interfaz.Instruccion(instruccion);
        // evita que el mismo clic del botón cuente como corte
        while (puntero.Ocupado) yield return null;
    }

    void Elegir(int i)
    {
        elegida = i;
        for (int k = 0; k < herramientas.Length; k++) herramientas[k].modelo.gameObject.SetActive(k == i);
        interfaz.MarcarHerramienta(i);
        puntaFija = false;
        if (i >= 0) puntaSuave = punta + camara.transform.right * 3 - camara.transform.up * 2;
    }

    void Logro(string texto) { sonidos.Bien(); interfaz.Aviso(texto, false); }

    void Fallo(string texto, float restaPrecision, float restaComodidad)
    {
        if (Time.time < proximoError) return;
        proximoError = Time.time + 1.1f;
        precision = Mathf.Max(0, precision - restaPrecision);
        comodidad = Mathf.Max(0, comodidad - restaComodidad);
        if (restaComodidad > 0) { esfuerzo = 1; sacudida = 0.05f; }
        sonidos.Mal();
        interfaz.Aviso(texto, true);
    }

    void ApagarUso()
    {
        usando = false;
        sonidos.Fresando = sonidos.Tocando = sonidos.Irrigando = false;
        Emitir(agua, false); Emitir(polvo, false);
        interfaz.OcultarMedidor();
        DejarDeEnsenar();
    }

    static void Emitir(ParticleSystem p, bool si) { var e = p.emission; e.enabled = si; }

    // ----- 1. Anestesia
    IEnumerator Anestesia()
    {
        yield return Paso("Anestesia local", "Toma la jeringa con anestesia.", Instrumento.Jeringa,
            "Mantén el clic sobre el punto verde para inyectar. Suelta de a poco para que la aguja quede en la zona verde.");
        string[] nervios = { "Nervio dentario inferior bloqueado", "Nervio bucal bloqueado" };
        for (int i = 0; i < caso.anestesia.Length; i++)
        {
            var punto = caso.anestesia[i];
            var marca = Marca(punto, 0.13f);
            float dosis = 0, presion = 0;
            bool dentro = false;
            objetivo = punto;
            Ensenar(Gesto.Mantener, () => new[] { EnPantalla(punto) });
            while (dosis < 1)
            {
                Latir(marca, 1 - dosis);
                if (Clic && DistanciaCursor(punto) < 60 * Margen) { dentro = true; sonidos.Crujido(); }
                puntaFija = dentro;
                if (dentro) punta = punto - (camara.transform.up * 0.08f);
                bool empuja = dentro && Presiona;
                usando = empuja;
                presion = Mathf.Clamp01(presion + (empuja ? 0.62f : -0.75f) * Time.deltaTime);
                if (presion > 0.38f && presion < 0.74f) dosis += Time.deltaTime / 2.6f;
                if (presion > 0.9f) { Fallo("Muy rápido: inyectar lento duele menos", 0, 7); presion = 0.55f; }
                interfaz.Medidor("Velocidad de inyección", presion, 0.38f, 0.74f);
                Avance((i + dosis) / caso.anestesia.Length);
                yield return null;
            }
            Destroy(marca);
            ApagarUso();
            puntaFija = false;
            AgregarSangre(punto, 0.10f);
            Logro(nervios[Mathf.Min(i, 1)]);
            yield return new WaitForSeconds(0.7f);
        }
    }

    // ----- 2. Incisión
    IEnumerator Incision()
    {
        yield return Paso("Incisión", "Toma el bisturí.", Instrumento.Bisturi,
            "Mantén el clic en el punto verde y sigue la línea punteada, sin salirte.");
        var fuera = caso.colgajo.haciaMejilla;
        yield return Trazar(caso.incision, 0.026f, materialCorte, t => { if (Random.value < 0.16f) AgregarSangre(EnRuta(caso.incision, t) + fuera * Random.Range(0f, 0.12f), Random.Range(0.14f, 0.26f)); }, false, "Te saliste de la línea de incisión");
        Logro("Incisión lista");
    }

    static Vector3 EnRuta(Vector3[] r, float t)
    {
        float f = Mathf.Clamp01(t) * (r.Length - 1);
        int i = Mathf.Min((int)f, r.Length - 2);
        return Vector3.Lerp(r[i], r[i + 1], f - i);
    }

    /// <summary>Seguir una línea manteniendo el clic. Con "fresa" también hay que controlar el calor.</summary>
    IEnumerator Trazar(Vector3[] ruta, float radio, Material material, System.Action<float> alAvanzar, bool fresa, string error)
    {
        var fina = Trazo.Suavizar(ruta, 0.04f);
        var guia = new Trazo("Guía", transform, materialGuia, fina, 0.022f, true);
        var hecho = new Trazo("Trazo", transform, material, fina, radio);
        trazos.Add(guia); trazos.Add(hecho);
        hecho.Dibujar(0, 0);
        var marca = Marca(fina[0], 0.11f);
        float pos = 0, calor = 0;
        objetivo = fina[0];
        Ensenar(Gesto.Recorrer, () =>
        {
            int desde = Mathf.FloorToInt(pos), tramos = Mathf.Clamp((fina.Length - desde) / 5, 1, 24);
            var v = new Vector2[tramos + 1];
            for (int k = 0; k <= tramos; k++) v[k] = EnPantalla(fina[Mathf.Min(desde + (fina.Length - 1 - desde) * k / tramos, fina.Length - 1)]);
            return v;
        });
        usaAgua = fresa;
        while (pos < fina.Length - 1)
        {
            int i = Mathf.FloorToInt(pos);
            var p = Vector3.Lerp(fina[i], fina[Mathf.Min(i + 1, fina.Length - 1)], pos - i);
            marca.transform.position = objetivo = p;
            Latir(marca, 1);
            float dist = DistanciaCursor(p);
            bool presiona = Presiona;
            bool cerca = dist < 75 * Margen;
            puntaFija = cerca && presiona;
            if (puntaFija) punta = p;
            usando = presiona;
            bool avanza = false;
            if (puntaFija)
            {
                // avanza mientras el siguiente tramo quede más cerca del cursor
                float limite = pos + Time.deltaTime * (fresa ? 9 : 42);
                while (pos < limite && pos < fina.Length - 1)
                {
                    int sig = Mathf.Min(Mathf.FloorToInt(pos) + 1, fina.Length - 1);
                    int mira = Mathf.Min(sig + 3, fina.Length - 1);
                    if (DistanciaCursor(fina[mira]) > DistanciaCursor(fina[sig]) + 0.5f && DistanciaCursor(fina[sig]) > 9) break;
                    pos = Mathf.Min(pos + 0.5f, fina.Length - 1);
                    avanza = true;
                }
                if (avanza)
                {
                    float t = pos / (fina.Length - 1);
                    hecho.Dibujar(0, t);
                    guia.Dibujar(t, 1);
                    Avance(t);
                    alAvanzar?.Invoke(t);
                }
            }
            else if (presiona && dist < 220 && pos > 2) Fallo(error, 4, 2);
            if (fresa) calor = Calentar(calor, presiona, puntaFija);
            yield return null;
        }
        guia.Borrar(); trazos.Remove(guia);
        Destroy(marca);
        ApagarUso();
        puntaFija = false;
    }

    float Calentar(float calor, bool presiona, bool toca)
    {
        calor = Mathf.Clamp01(calor + ((toca ? 0.42f : 0) - (Riega ? 0.85f : 0.12f)) * Time.deltaTime);
        pideAgua = calor > 0.4f;
        sonidos.Fresando = presiona;
        sonidos.Tocando = toca;
        sonidos.Irrigando = Riega;
        Emitir(agua, Riega);
        Emitir(polvo, toca);
        interfaz.Medidor(Riega ? "Temperatura (irrigando)" : "Temperatura: riega con la barra espaciadora", calor, 0, 0.65f);
        if (calor > 0.92f) Fallo("El hueso se está quemando. Riega con la barra espaciadora", 5, 6);
        return calor;
    }

    // ----- 3. Colgajo
    IEnumerator LevantarColgajo()
    {
        yield return Paso("Colgajo mucoperióstico", "Toma el periostótomo para despegar la encía.", Instrumento.Periostotomo,
            "Mantén el clic sobre la encía cortada y arrastra hacia la mejilla, siguiendo la flecha.");
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        Mostrar(caso.enciaIntacta, false);
        Mostrar(caso.enciaAbierta, true);
        caso.colgajo.gameObject.SetActive(true);
        var inicio = EnRuta(caso.incision, 0.45f);
        var fuera = caso.colgajo.haciaMejilla;
        var fin = inicio + fuera * 0.75f + Vector3.up * 0.15f;
        var flecha = Flecha(inicio + Vector3.up * 0.12f, fin + Vector3.up * 0.12f);
        float abre = 0;
        bool tomado = false;
        objetivo = inicio;
        Ensenar(Gesto.Recorrer, () => new[] { EnPantalla(Vector3.Lerp(inicio, fin, abre)), EnPantalla(fin + fuera * 0.35f) });
        while (abre < 1)
        {
            Vector2 a = camara.WorldToScreenPoint(inicio), b = camara.WorldToScreenPoint(fin);
            var dir = (b - a).normalized;
            if (Clic && DistanciaCursor(Vector3.Lerp(inicio, fin, abre)) < 110 * Margen) tomado = true;
            if (!Presiona) tomado = false;
            usando = puntaFija = tomado;
            if (tomado)
            {
                punta = Vector3.Lerp(inicio, fin, abre) + Vector3.up * 0.25f * Mathf.Sin(abre * Mathf.PI);
                float v = Vector2.Dot(puntero.Movimiento, dir);
                if (v > 4500 * Time.deltaTime) Fallo("Con más suavidad: el colgajo se puede desgarrar", 4, 4);
                abre = Mathf.Clamp01(abre + Mathf.Clamp(v, -600 * Time.deltaTime, 2400 * Time.deltaTime) / 260);
                if (Random.value < 0.04f) AgregarSangre(EnRuta(caso.incision, Random.value) + fuera * Random.Range(0.3f, 0.7f) - Vector3.up * 0.2f, 0.24f);
            }
            caso.colgajo.Abrir(abre);
            Avance(abre);
            yield return null;
        }
        Destroy(flecha);
        ApagarUso();
        puntaFija = false;
        Logro("Hueso a la vista");
    }

    // ----- 4. Osteotomía
    IEnumerator Osteotomia()
    {
        yield return Paso("Osteotomía", "Toma la pieza de mano con fresa.", Instrumento.Fresa,
            "Mantén el clic sobre el hueso verde para desgastarlo. Riega con la barra espaciadora para que no se caliente.");
        var hueso = caso.hueso;
        hueso.MostrarObjetivo = true;
        hueso.Repintar();
        float calor = 0, proximo = 0, afuera = 0, proximoCentro = 0;
        objetivo = hueso.CentroObjetivo();
        Ensenar(Gesto.Recorrer, () =>
        {
            if (Time.time > proximoCentro) { proximoCentro = Time.time + 1; objetivo = hueso.CentroObjetivo(); }
            var v = new Vector2[7];
            for (int k = 0; k < 7; k++) v[k] = EnPantalla(objetivo) + new Vector2(k % 2 == 0 ? -45 : 45, 42 - k * 14) * EscalaPantalla / zoomSuave;
            return v;
        }, LevanteDedo, 360);
        usaAgua = true;
        while (hueso.Avance < 0.80f)
        {
            bool presiona = Presiona, toca = false;
            var rayo = camara.ScreenPointToRay(puntero.Posicion);
            puntaFija = hueso.Rayo(rayo, out var p);
            if (puntaFija)
            {
                punta = p;
                if (presiona && hueso.CercaDelObjetivo(p, 2.2f))
                {
                    toca = true;
                    afuera = 0;
                    if (Time.time > proximo)
                    {
                        proximo = Time.time + 0.04f;
                        hueso.Tallar(p - rayo.direction * 0.03f, 1.15f);
                        if (Random.value < 0.05f) AgregarSangre(p, 0.12f);
                    }
                }
                else if (presiona && (afuera += Time.deltaTime) > 0.6f) Fallo("Fuera de la zona: cuida el nervio lingual y la muela vecina", 3, 1);
            }
            usando = presiona;
            calor = Calentar(calor, presiona, toca);
            Avance(hueso.Avance / 0.80f);
            yield return null;
        }
        hueso.Terminar();
        ApagarUso();
        puntaFija = false;
        Logro("Corona liberada");
        yield return new WaitForSeconds(0.6f);
    }

    // ----- 5. Odontosección
    IEnumerator Odontoseccion()
    {
        numeroPaso++;
        interfaz.Paso(numeroPaso, totalPasos, "Odontosección");
        interfaz.Instruccion("Con la misma fresa, corta la muela por la línea punteada. No olvides regar.");
        yield return Trazar(caso.seccion, 0.055f, materialCorte, null, true, "Mantén la fresa sobre la línea");
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        caso.diente.gameObject.SetActive(false);
        caso.mitadDistal.gameObject.SetActive(true);
        caso.mitadMesial.gameObject.SetActive(true);
        sonidos.Crujido();
        sacudida = 0.06f;
        Logro("Muela dividida en dos");
        yield return new WaitForSeconds(0.6f);
    }

    // ----- Sindesmotomía
    IEnumerator Sindesmotomia()
    {
        yield return Paso("Sindesmotomía", "Toma el periostótomo para soltar la encía.", Instrumento.Periostotomo,
            "Mantén el clic y rodea el cuello de la muela siguiendo la línea.");
        Mostrar(caso.enciaIntacta, false);
        Mostrar(caso.enciaAbierta, true);
        yield return Trazar(caso.cuello, 0.03f, materialCorte, t => { if (Random.value < 0.07f) AgregarSangre(EnRuta(caso.cuello, t), 0.12f); }, false, "Sigue el borde de la muela");
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        Logro("Encía desprendida");
    }

    // ----- Luxación
    IEnumerator Luxacion(string titulo, Transform pieza, string instruccion)
    {
        if (titulo != null) yield return Paso(titulo, "Toma el elevador recto.", Instrumento.Elevador, instruccion);
        else yield return Tomar("Toma el elevador recto.", Instrumento.Elevador, instruccion);
        yield return Mover(pieza, 0.35f);
    }

    IEnumerator Mover(Transform pieza, float desplaza)
    {
        var centro = CentroDe(pieza);
        var apoyo = centro + Vector3.up * 0.25f;
        var marca = Marca(apoyo, 0.13f);
        var origen = reposo[pieza];
        float suelta = 0, ritmo = 0, lado = 0, sentido = 0;
        bool tomado = false;
        objetivo = apoyo;
        Ensenar(Gesto.Vaiven, () => { var c = EnPantalla(apoyo); var l = Vector2.right * 125 * EscalaPantalla; return new[] { c - l, c + l }; });
        while (suelta < 1)
        {
            Latir(marca, tomado ? 0.2f : 1);
            if (Clic && DistanciaCursor(apoyo) < 90 * Margen) { tomado = true; sonidos.Crujido(); }
            if (!Presiona) tomado = false;
            float vel = tomado ? puntero.Movimiento.x / Mathf.Max(Time.deltaTime, 0.004f) : 0;
            ritmo = Mathf.Lerp(ritmo, Mathf.Clamp01(Mathf.Abs(vel) / 2600), Time.deltaTime * 5);
            lado = Mathf.Clamp(lado + (tomado ? puntero.Movimiento.x / 130 : 0), -1, 1);
            if (!tomado) lado = Mathf.Lerp(lado, 0, Time.deltaTime * 6);
            if (tomado && ritmo > 0.12f && ritmo < 0.66f) suelta += Time.deltaTime / 4.5f;
            if (ritmo > 0.8f) Fallo("Demasiada fuerza: puedes fracturar la raíz", 5, 6);
            if (Mathf.Abs(lado) > 0.9f && Mathf.Sign(lado) != sentido)
            {
                sentido = Mathf.Sign(lado);
                sonidos.Crujido();
                if (Random.value < 0.6f) AgregarSangre(centro + Random.insideUnitSphere * 0.35f, 0.16f);
            }
            // la pieza cede cada vez más
            var giro = Quaternion.AngleAxis(lado * (1.5f + 8 * suelta), camara.transform.forward);
            var pie = origen.position + origen.rotation * Vector3.down * 0.7f;
            pieza.SetPositionAndRotation(pie + giro * (origen.position - pie) + Vector3.up * suelta * desplaza * 0.35f, giro * origen.rotation);
            puntaFija = usando = tomado;
            if (tomado) punta = apoyo + camara.transform.right * lado * 0.1f;
            interfaz.Medidor("Fuerza", ritmo, 0.12f, 0.66f);
            Avance(suelta);
            yield return null;
        }
        Destroy(marca);
        ApagarUso();
        puntaFija = false;
    }

    static Vector3 CentroDe(Transform t) => t.GetComponent<Renderer>().bounds.center;

    // ----- Extracción
    IEnumerator Extraccion(string titulo, bool enPartes)
    {
        if (enPartes)
        {
            yield return Luxacion(titulo, caso.mitadDistal, "Suelta primero la mitad de atrás: mantén el clic y mueve el mouse de lado a lado.");
            yield return Tomar("Toma el fórceps.", Instrumento.Forceps, "Mantén el clic sobre la pieza y arrastra hacia arriba para sacarla.");
            yield return Sacar(caso.mitadDistal);
            yield return Luxacion(null, caso.mitadMesial, "Ahora suelta la mitad de adelante, con el mismo movimiento.");
            yield return Tomar("Toma el fórceps.", Instrumento.Forceps, "Mantén el clic sobre la pieza y arrastra hacia arriba para sacarla.");
            yield return Sacar(caso.mitadMesial);
        }
        else
        {
            yield return Paso(titulo, "Toma el fórceps.", Instrumento.Forceps, "Mantén el clic sobre la muela y arrastra hacia arriba con calma.");
            yield return Sacar(caso.diente);
        }
        Logro("Muela extraída completa");
    }

    IEnumerator Sacar(Transform pieza)
    {
        var desde = new Pose(pieza.position, pieza.rotation);
        var centro = CentroDe(pieza);
        var flecha = Flecha(centro + Vector3.up * 0.9f, centro + Vector3.up * 2f);
        float sale = 0;
        bool tomado = false;
        // las mitades salen girando hacia atrás para esquivar la muela vecina
        var atras = pieza == caso.diente ? Vector3.zero : Vector3.forward * 0.55f;
        objetivo = centro;
        Ensenar(Gesto.Recorrer, () => { var c = EnPantalla(objetivo); return new[] { c, c + Vector2.up * 250 * EscalaPantalla }; });
        while (sale < 1)
        {
            var actual = objetivo = centro + pieza.position - desde.position;
            if (Clic && DistanciaCursor(actual) < 120 * Margen) { tomado = true; sonidos.Crujido(); }
            if (!Presiona) tomado = false;
            usando = puntaFija = tomado;
            float v = tomado ? puntero.Movimiento.y : 0;
            if (v > 5000 * Time.deltaTime) Fallo("Sin tirones: arrastra con calma", 4, 5);
            sale = Mathf.Clamp01(sale + (tomado ? Mathf.Clamp(v, -300 * Time.deltaTime, 1800 * Time.deltaTime) / 340 : -0.25f * Time.deltaTime));
            pieza.position = desde.position + Vector3.up * sale * 1.7f + atras * Mathf.Sin(sale * Mathf.PI * 0.5f);
            pieza.rotation = Quaternion.AngleAxis(Mathf.Sin(sale * 9) * 5 * (1 - sale), Vector3.forward) * desde.rotation;
            if (tomado) punta = CentroDe(pieza) + Vector3.up * 0.1f;
            Avance(sale);
            yield return null;
        }
        Destroy(flecha);
        AgregarSangre(caso.alveolo, 0.55f);
        AgregarSangre(caso.alveolo - Vector3.up * 0.6f, 0.6f);
        ApagarUso();
        puntaFija = false;
        Elegir(-1);
        sonidos.Bien();

        // la pieza se muestra girando frente a la cámara
        var cam = camara.transform;
        var p0 = pieza.position; var r0 = pieza.rotation;
        for (float t = 0; t < 2.6f; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0, 1, t / 0.8f), fin = Mathf.SmoothStep(0, 1, (t - 2.1f) / 0.5f);
            var destino = cam.position + cam.forward * distanciaFoco * 0.55f + cam.up * 0.2f + cam.right * fin * 5;
            enfoqueCerca = Mathf.Lerp(1, 0.55f, k);
            pieza.SetPositionAndRotation(Vector3.Lerp(p0, destino, k), Quaternion.Slerp(r0, Quaternion.AngleAxis(t * 130, cam.up) * Quaternion.LookRotation(cam.right - cam.up * 0.2f, cam.up), k));
            yield return null;
        }
        enfoqueCerca = 1;
        pieza.gameObject.SetActive(false);
    }

    // ----- Lavado
    IEnumerator Lavado()
    {
        yield return Paso("Lavado del alvéolo", "Toma la jeringa con suero fisiológico.", Instrumento.Suero,
            "Mantén el clic y recorre la sangre para lavar el alvéolo.");
        float cantidadInicial = Mathf.Max(0.01f, SangreTotal());
        float lavado = 0, afuera = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Recorrer, () =>
        {
            var v = new List<Vector2>();
            for (int i = 0; i < sangre.Count; i++) if (sangreMeta[i] > 0.05f) v.Add(EnPantalla(sangre[i]));
            if (v.Count == 0) v.Add(EnPantalla(caso.alveolo));
            v.Sort((a, b) => a.x.CompareTo(b.x));
            while (v.Count > 6) for (int i = v.Count - 2; i > 0 && v.Count > 6; i -= 2) v.RemoveAt(i);
            return v.ToArray();
        }, LevanteDedo, 420);
        while (lavado < 1)
        {
            bool lava = Presiona;
            usando = lava;
            sonidos.Irrigando = lava;
            Emitir(agua, lava);
            if (lava)
            {
                bool cerca = false;
                for (int i = 0; i < sangre.Count; i++)
                {
                    if (DistanciaCursor(sangre[i]) > 95 * Margen) continue;
                    if (sangreMeta[i] > 0.03f) cerca = true;
                    sangreMeta[i] = Mathf.Max(0, sangreMeta[i] - Time.deltaTime * 0.24f);
                }
                afuera = cerca || DistanciaCursor(caso.alveolo) < 260 ? 0 : afuera + Time.deltaTime;
                if (afuera > 0.8f) Fallo("Apunta el suero hacia el alvéolo", 1, 0);
            }
            lavado = Mathf.Clamp01((1 - SangreTotal() / cantidadInicial) / 0.82f);
            Avance(lavado);
            yield return null;
        }
        for (int i = 0; i < sangreMeta.Count; i++) sangreMeta[i] = 0;
        AgregarSangre(caso.alveolo - Vector3.up * 0.55f, 0.42f); // coágulo en el fondo
        ApagarUso();
        Logro("Alvéolo limpio, con su coágulo");
        yield return new WaitForSeconds(0.5f);
    }

    float SangreTotal() { float s = 0; foreach (float r in sangreMeta) s += r; return s; }

    // ----- Sutura
    IEnumerator Sutura()
    {
        yield return Paso("Sutura", "Toma el portaagujas.", Instrumento.Portaagujas,
            "El colgajo vuelve a su lugar. Lleva la punta de la aguja a cada punto verde y haz clic: primero la entrada y luego la salida.");
        for (float t = 0; t < 1; t += Time.deltaTime / 1.2f) { caso.colgajo.Abrir(1 - Mathf.SmoothStep(0, 1, t)); yield return null; }
        caso.colgajo.Abrir(0);
        int puntos = caso.suturas.Length / 2;
        for (int i = 0; i < puntos; i++)
        {
            Vector3 a = caso.suturas[i * 2], b = caso.suturas[i * 2 + 1];
            Trazo hebra = null;
            foreach (var p in new[] { a, b })
            {
                var marca = Marca(p, 0.11f);
                objetivo = p;
                if (puntero.Tactil) Ensenar(Gesto.ArrastrarYSoltar, () => { var c = EnPantalla(p); return new[] { c + new Vector2(210, 60) * EscalaPantalla, c }; }, LevanteDedo);
                else Ensenar(Gesto.Pulsar, () => new[] { EnPantalla(p) });
                bool tactil = puntero.Tactil, puesto = false;
                while (!puesto)
                {
                    if (tactil != puntero.Tactil) { Destroy(marca); marca = Marca(p, 0.11f); tactil = puntero.Tactil; puntero.Levante = tactil ? LevanteDedo : 0; gestoActual = tactil ? Gesto.ArrastrarYSoltar : Gesto.Pulsar; }
                    Latir(marca, 1);
                    Hebra(hebra, a);
                    // con el mouse pincha al hacer clic; con el dedo, al levantarlo, para poder apuntar antes
                    if (elegida == (int)Instrumento.Portaagujas && (tactil ? puntero.Suelta : Clic))
                    {
                        puntaSuave = punta; // la punta ya alcanzó al cursor
                        float d = (EnPantalla(puntaSuave) - EnPantalla(p)).magnitude / EscalaPantalla;
                        quieto = 0; esperaGesto = 1.2f;
                        if (d < 48 * Margen) { puesto = true; if (d > 24 * Margen) precision = Mathf.Max(0, precision - 1); }
                        else if (tactil && puntero.Duracion < 0.25f) interfaz.Aviso("Arrastra el dedo hasta que la punta de la aguja toque el punto verde", false);
                        else if (d < 260) Fallo("La aguja entró lejos del punto", 3, 2);
                    }
                    yield return null;
                }
                gestoActual = Gesto.Ninguno;
                Destroy(marca);
                puntaFija = true;
                punta = p;
                // la muñeca gira y la aguja entra siguiendo su propia curva
                bool sono = false;
                for (float t = 0; t < 0.55f; t += Time.deltaTime)
                {
                    float k = t / 0.55f;
                    giroAguja = 62 * Mathf.Sin(k * Mathf.PI);
                    if (!sono && k > 0.15f) { sono = true; sonidos.Crujido(); }
                    Hebra(hebra, a);
                    yield return null;
                }
                giroAguja = 0;
                AgregarSangre(p, 0.05f);
                puntaFija = false;
                if (hebra == null) trazos.Add(hebra = new Trazo("Hebra", transform, materialHilo, new Vector3[14], 0.014f));
            }
            trazos.Remove(hebra);
            hebra.Borrar();
            yield return Anudar(a, b);
            Avance((i + 1f) / puntos);
        }
        DejarDeEnsenar();
        Logro("Herida cerrada");
        yield return new WaitForSeconds(0.5f);
    }

    // La aguja curva queda atravesada en el portaagujas, con la punta mirando hacia la encía.
    Vector3 agujaPunta, agujaCentro, agujaCola, agujaEje;
    float giroAguja;
    void PrepararAguja()
    {
        // medidas del modelo: media circunferencia de 5,5 mm de radio
        Vector3 centro = new Vector3(0, 0.55f, 0.06f), agarre = new Vector3(0.517f, 0.362f, 0.06f);
        Vector3 EnArco(float grados) => centro + new Vector3(Mathf.Sin(grados * Mathf.Deg2Rad), -Mathf.Cos(grados * Mathf.Deg2Rad), 0) * 0.55f;
        var q = Quaternion.AngleAxis(-90, Vector3.right);
        Vector3 Girar(Vector3 p) => agarre + q * (p - agarre);
        agujaPunta = Girar(EnArco(-95)); agujaCola = Girar(EnArco(80)); agujaCentro = Girar(centro); agujaEje = q * Vector3.forward;
        var aguja = herramientas[(int)Instrumento.Portaagujas].modelo.Find("Aguja curva");
        if (aguja != null) { aguja.localRotation = q; aguja.localPosition = agarre - q * agarre; }
    }

    /// <summary>Hilo que va colgando desde la entrada hasta la aguja.</summary>
    void Hebra(Trazo hebra, Vector3 desde)
    {
        if (hebra == null) return;
        bool enMano = elegida == (int)Instrumento.Portaagujas;
        hebra.objeto.SetActive(enMano);
        if (!enMano) return;
        var hasta = herramientas[elegida].modelo.TransformPoint(agujaCola);
        var arriba = Vector3.up * Mathf.Min(0.25f, (hasta - desde).magnitude * 0.25f);
        for (int i = 0; i < hebra.Ruta.Length; i++)
        {
            float k = i / (hebra.Ruta.Length - 1f);
            hebra.Ruta[i] = Vector3.Lerp(desde, hasta, k) + arriba * Mathf.Sin(k * Mathf.PI);
        }
        hebra.Dibujar(0, 1);
    }

    IEnumerator Anudar(Vector3 a, Vector3 b)
    {
        var medio = (a + b) / 2 + Vector3.up * 0.10f;
        var hilo = new Trazo("Hilo", transform, materialHilo, Trazo.Suavizar(new[] { a - Vector3.up * 0.05f, Vector3.Lerp(a, medio, 0.6f) + Vector3.up * 0.02f, medio, Vector3.Lerp(b, medio, 0.6f) + Vector3.up * 0.02f, b - Vector3.up * 0.05f }, 0.03f), 0.02f);
        trazos.Add(hilo);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.35f) { hilo.Dibujar(0, t); yield return null; }
        hilo.Dibujar(0, 1);
        // nudo y cabos
        var eje = (b - a).normalized;
        var lado = Vector3.Cross(eje, Vector3.up).normalized;
        var n = medio + Vector3.up * 0.02f;
        const float r = 0.045f;
        var vuelta = new List<Vector3>();
        for (int k = 0; k <= 16; k++)
        {
            float g = k * Mathf.PI * 0.25f;
            vuelta.Add(n + eje * Mathf.Cos(g) * r + Vector3.up * Mathf.Sin(g) * r + lado * (k - 8) * 0.004f);
        }
        trazos.Add(new Trazo("Nudo", transform, materialHilo, vuelta.ToArray(), 0.02f));
        foreach (int s in new[] { -1, 1 })
            trazos.Add(new Trazo("Cabo", transform, materialHilo, Trazo.Suavizar(new[] { n, n + lado * s * 0.10f + Vector3.up * 0.09f, n + lado * s * 0.24f + Vector3.up * 0.07f + eje * 0.05f }, 0.03f), 0.018f));
    }

    // ----- Compresión
    IEnumerator Compresion()
    {
        yield return Paso("Compresión con gasa", "Toma la gasa estéril.", Instrumento.Gasa,
            "Mantén el clic sobre la herida para comprimir y detener el sangrado.");
        var sitio = gasaColocada.position;
        var marca = Marca(caso.alveolo + Vector3.up * 0.5f, 0.13f);
        float t = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(caso.alveolo) });
        while (t < 1)
        {
            Latir(marca, 1 - t);
            bool aprieta = Presiona && DistanciaCursor(caso.alveolo) < 130 * Margen;
            usando = puntaFija = aprieta;
            if (aprieta) { t += Time.deltaTime / 2.2f; punta = sitio; }
            Avance(t);
            yield return null;
        }
        Destroy(marca);
        ApagarUso();
        puntaFija = false;
        Elegir(-1);
        gasaColocada.gameObject.SetActive(true);
        Logro("Hemostasia lograda");
        yield return new WaitForSeconds(1.4f);
    }

    // ---------- Cierre ----------
    void MostrarCierre(bool opero, int estrellas)
    {
        IrA(vistaMenu, true);
        if (!opero)
        {
            interfaz.MostrarResultado("Derivación correcta", "Precisión " + Mathf.RoundToInt(precision) + " %", caso.explicacion, estrellas);
            return;
        }
        interfaz.MostrarResultado("Cirugía terminada",
            "Precisión " + Mathf.RoundToInt(precision) + " %   ·   Comodidad " + Mathf.RoundToInt(comodidad) + " %   ·   Tiempo " + InterfazCirugia.Reloj(tiempo),
            caso.explicacion, estrellas);
    }

    // ---------- Marcas ----------
    GameObject Marca(Vector3 p, float radio)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(g.GetComponent<Collider>());
        g.name = "Marca";
        g.transform.position = p;
        g.transform.localScale = Vector3.one * radio * 2;
        var r = g.GetComponent<Renderer>();
        r.sharedMaterial = materialGuia;
        r.shadowCastingMode = ShadowCastingMode.Off;
        marcaBase = radio * 2;
        return g;
    }
    float marcaBase;
    void Latir(GameObject m, float k) => m.transform.localScale = Vector3.one * marcaBase * Mathf.Max(0.25f, k) * (0.85f + 0.2f * Mathf.Sin(Time.time * 6));

    GameObject Flecha(Vector3 a, Vector3 b)
    {
        var raizFlecha = new GameObject("Flecha");
        var dir = (b - a).normalized;
        var cuerpo = new Trazo("Cuerpo", raizFlecha.transform, materialGuia, Trazo.Suavizar(new[] { a, b }, 0.1f), 0.03f);
        var lado = Vector3.Cross(dir, camara.transform.forward).normalized;
        foreach (int s in new[] { -1, 1 })
            new Trazo("Punta", raizFlecha.transform, materialGuia, Trazo.Suavizar(new[] { b, b - dir * 0.22f + lado * s * 0.16f }, 0.05f), 0.03f);
        return raizFlecha;
    }

    // ---------- Sangre ----------
    void AgregarSangre(Vector3 p, float radio)
    {
        if (sangre.Count >= sangreGpu.Length)
        {
            // si no queda espacio, crece la mancha más cercana
            int cerca = 0;
            for (int i = 1; i < sangre.Count; i++)
                if (((Vector3)sangre[i] - p).sqrMagnitude < ((Vector3)sangre[cerca] - p).sqrMagnitude) cerca = i;
            sangreMeta[cerca] = Mathf.Max(sangreMeta[cerca], radio);
            return;
        }
        sangre.Add(new Vector4(p.x, p.y, p.z, 0.01f));
        sangreMeta.Add(radio);
    }

    // ---------- Cada cuadro ----------
    void IrA(Transform destino, bool conBocaSuperior)
    {
        vista = destino;
        CentrarVista();
        bocaSuperior.SetActive(conBocaSuperior);
        campoCercano.SetActive(!conBocaSuperior);
        camara.backgroundColor = conBocaSuperior ? fondoGeneral : new Color(0.10f, 0.015f, 0.015f);
    }

    void CentrarVista() { orbita = Vector2.zero; zoom = 1; }

    void Update()
    {
        puntero.Actualizar();
        if (operando)
        {
            tiempo += Time.deltaTime;
            esfuerzo = Mathf.MoveTowards(esfuerzo, 0, Time.deltaTime * 0.15f);
            float latidos = 70 + (100 - comodidad) * 0.35f + esfuerzo * 28 + 2 * Mathf.Sin(Time.time * 0.7f);
            sonidos.Pulso = latidos;
            interfaz.Signos(latidos, comodidad, precision, tiempo);
            var k = Keyboard.current;
            if (k != null)
                for (int i = 0; i < herramientas.Length; i++)
                    if (k[Key.Digit1 + i].wasPressedThisFrame && elegida != i) Elegir(i);
        }

        for (int i = 0; i < sangreGpu.Length; i++)
        {
            if (i < sangre.Count)
            {
                var s = sangre[i];
                s.w = Mathf.Lerp(s.w, sangreMeta[i], Time.deltaTime * 2.2f);
                sangre[i] = s;
                sangreGpu[i] = s;
            }
            else sangreGpu[i] = Vector4.zero;
        }
        Shader.SetGlobalVectorArray("_Sangre", sangreGpu);
        Shader.SetGlobalFloat("_SangreCuenta", sangre.Count);
    }

    void LateUpdate()
    {
        MoverCamara();
        MoverInstrumento();
        MostrarGuia();
    }

    void MoverCamara()
    {
        if (operando)
        {
            orbita += puntero.Giro;
            orbita.x = Mathf.Clamp(orbita.x, -36, 40);
            // solo puede bajar mirando desde la lengua: desde los otros lados la taparían la tela o el labio
            orbita.y = Mathf.Clamp(orbita.y, -20, Mathf.Lerp(2, 20, orbita.x / 40));
            zoom = Mathf.Clamp(zoom * puntero.Zoom, 0.6f, 1.15f);
            if (puntero.Centrar) CentrarVista();
            interfaz.PuedeCentrar(orbita.sqrMagnitude > 4 || Mathf.Abs(zoom - 1) > 0.05f);
        }
        // lo que mueve la persona responde de inmediato; solo el cambio de una vista a otra es lento
        float rapido = 1 - Mathf.Exp(-Time.deltaTime * 24), k = 1 - Mathf.Exp(-Time.deltaTime * 3.2f);
        orbitaSuave = Vector2.Lerp(orbitaSuave, orbita, rapido);
        zoomSuave = Mathf.Lerp(zoomSuave, zoom, rapido);
        // el objeto hijo "Foco" marca el punto que se mira
        var foco = vista.GetChild(0).position;
        // con los dedos, la escena sube un poco para que la mano no quede sobre la bandeja
        var sube = operando && puntero.Tactil && puntero.Levante > 0
            ? camara.transform.up * (0.30f * brazoSuave.magnitude * Mathf.Tan(camFov * 0.5f * Mathf.Deg2Rad)) : Vector3.zero;
        focoSuave = Vector3.Lerp(focoSuave, foco - sube, k);
        brazoSuave = Vector3.Lerp(brazoSuave, vista.position - foco, k);
        var derecha = Vector3.Cross(Vector3.up, -brazoSuave).normalized;
        var giro = Quaternion.AngleAxis(orbitaSuave.x, Vector3.up) * Quaternion.AngleAxis(-orbitaSuave.y, derecha);
        var brazo = giro * brazoSuave * zoomSuave;
        float t = Time.time;
        var pulso = new Vector3(Mathf.PerlinNoise(t * 0.3f, 1) - 0.5f, Mathf.PerlinNoise(2, t * 0.3f) - 0.5f, 0) * 0.02f;
        sacudida = Mathf.MoveTowards(sacudida, 0, Time.deltaTime * 0.15f);
        var mira = Quaternion.LookRotation(-brazo, Vector3.up);
        camara.transform.SetPositionAndRotation(focoSuave + brazo + mira * pulso + Random.insideUnitSphere * sacudida * 0.3f, mira);
        camFov = Mathf.Lerp(camFov, vista.localScale.x, k); // la escala X de la vista guarda el campo visual
        camara.fieldOfView = camFov;
        distanciaFoco = brazo.magnitude;
        if (enfoque != null) enfoque.focusDistance.Override(distanciaFoco * enfoqueCerca);
    }

    void MoverInstrumento()
    {
        if (elegida < 0) return;
        var h = herramientas[elegida];
        if (!puntaFija)
        {
            // la aguja apunta justo sobre la encía; el resto queda a media altura
            bool cose = elegida == (int)Instrumento.Portaagujas && gestoActual != Gesto.Ninguno;
            var plano = new Plane(-camara.transform.forward, cose ? objetivo + Vector3.up * 0.12f : caso.alveolo + Vector3.up * 0.7f);
            var rayo = camara.ScreenPointToRay(puntero.Posicion);
            if (plano.Raycast(rayo, out float d)) punta = rayo.GetPoint(d);
        }
        puntaSuave = Vector3.Lerp(puntaSuave, punta, 1 - Mathf.Exp(-Time.deltaTime * 40));
        var c = camara.transform;
        var dir = (c.right * h.direccion.x + c.up * h.direccion.y - c.forward * h.direccion.z).normalized;
        // el eje del instrumento es Y; su cara ancha mira a la cámara
        var rota = Quaternion.LookRotation(Vector3.Cross(Vector3.Cross(dir, -c.forward), dir), dir);
        // lo que sigue al cursor es la punta que trabaja, no el origen del modelo
        var local = elegida == (int)Instrumento.Portaagujas ? agujaPunta : elegida == (int)Instrumento.Suero ? new Vector3(-0.3f, 0, 0) : Vector3.zero;
        var sitio = puntaSuave - rota * local;
        if (elegida == (int)Instrumento.Portaagujas && giroAguja > 0)
        {
            var centro = sitio + rota * agujaCentro;
            var avanza = Quaternion.AngleAxis(-giroAguja, rota * agujaEje);
            sitio = centro + avanza * (sitio - centro);
            rota = avanza * rota;
        }
        if (usando && elegida == (int)Instrumento.Fresa) sitio += Random.insideUnitSphere * 0.008f;
        h.modelo.SetPositionAndRotation(sitio, rota);
        if (h.giratoria != null && usando) h.giratoria.Rotate(0, 2300 * Time.deltaTime, 0, Space.Self);
        agua.transform.SetPositionAndRotation(puntaSuave + dir * 0.25f, Quaternion.LookRotation(-dir));
        polvo.transform.position = puntaSuave;
    }
}
