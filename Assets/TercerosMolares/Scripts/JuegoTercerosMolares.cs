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
public partial class JuegoTercerosMolares : MonoBehaviour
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
    [Tooltip("Dentro de la boca, la mejilla separada reemplaza a las paredes")]
    public GameObject paredes, carneDeCerca;
    [Tooltip("Labios, piel y campo estéril: se ocultan al entrar en la boca")]
    public GameObject[] fueraDeLaBoca;
    [Tooltip("Tela que rodea la boca mientras la cámara se acerca")]
    public Transform telaCercana;
    public Transform vistaMenu, vistaAnestesia, vistaCirugia;
    public ParticleSystem agua, polvo;
    public Transform gasaColocada, esponjaColocada;

    [Header("Mordida")]
    public Transform vistaMordida;
    public Transform articulacion, labiosMordida;
    public GameObject escenaMordida;
    public GameObject[] ocultarAlMorder;
    public float gradosMordida = 15.5f;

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
    static bool EnCelular => Application.isMobilePlatform || QualitySettings.names[QualitySettings.GetQualityLevel()] == "Mobile";
    Color fondoGeneral;

    // ---------- Entrada ----------
    readonly Puntero puntero = new Puntero();
    Vector3 objetivo;               // lo que se está trabajando: lejos de aquí, arrastrar mueve la cámara
    float radioObjetivo = 300;
    Vector2 orbitaSuave;
    float zoomSuave = 1;
    Vector3 focoSuave, brazoSuave;

    // mientras se limpia, el paso de la cirugía queda en pausa
    bool Presiona => puntero.Presiona && !enPausa;
    bool Clic => puntero.Clic && !enPausa;
    bool Suelta => puntero.Suelta && !enPausa;
    bool Riega => puntero.Agua && !enPausa;
    float EscalaPantalla => Screen.height / 1080f;
    float Margen => puntero.Tactil ? 1.5f : 1; // un dedo es menos preciso que el mouse

    Vector2 EnPantalla(Vector3 mundo) => camara.WorldToScreenPoint(mundo);
    float DistanciaCursor(Vector3 mundo) => (EnPantalla(mundo) - puntero.Posicion).magnitude / EscalaPantalla;

    bool ZonaLibre(Vector2 p)
    {
        if (!operando || preparando) return false;
        if (elegida < 0 && !limpiando && gestoActual == Gesto.Ninguno) return true;
        if (puntero.Tactil) p += Vector2.up * puntero.Levante * EscalaPantalla;
        if (limpiando)
        {
            foreach (var q in PuntosSangre()) if ((q - p).magnitude / EscalaPantalla < 260) return false;
            return true;
        }
        return (EnPantalla(objetivo) - p).magnitude / EscalaPantalla > radioObjetivo / zoomSuave;
    }

    /// <summary>Deja listo dónde se trabaja y qué gesto enseñar. Los puntos van en píxeles de pantalla.</summary>
    void Ensenar(Gesto gesto, System.Func<Vector2[]> puntos, float levante = 0, float radio = 300)
    {
        gestoActual = gesto;
        puntosGesto = puntos;
        levantePaso = levante;
        radioObjetivo = radio;
        quieto = 0;
        esperaGesto = 0.3f;
        pasoNuevo = true;
    }
    void DejarDeEnsenar() { gestoActual = Gesto.Ninguno; levantePaso = 0; radioObjetivo = 300; pideAgua = usaAgua = false; }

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
        if (limpiando)
        {
            if (quieto > 0.5f) interfaz.Guiar(true, Gesto.Recorrer, PuntosSangre(), puntero.Tactil ? puntero.Levante * EscalaPantalla : 0);
            else interfaz.Guiar(false, Gesto.Ninguno, null, 0);
            return;
        }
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
        if (EnCelular)
        {
            // el desenfoque y el suavizado por posproceso son lo más caro en un celular: a cambio, su calidad
            // gráfica (Mobile_RPAsset) usa MSAA y da sombra a la lámpara, que se nota mucho más
            if (enfoque != null) enfoque.active = false;
            camara.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.None;
        }
        foreach (var c in casos)
            foreach (var t in new[] { c.diente, c.mitadDistal, c.mitadMesial })
                if (t != null) reposo[t] = new Pose(t.position, t.rotation);
        fondoGeneral = camara.backgroundColor;
        interfaz.AlElegirHerramienta = Pedir;
        interfaz.AlLimpiar = AlternarLimpieza;
        interfaz.AlCentrar = CentrarVista;
        puntero.SobreBoton = interfaz.SobreBoton;
        puntero.SobreAgua = interfaz.SobreAgua;
        puntero.ZonaLibre = ZonaLibre;
        if (Application.isMobilePlatform) Screen.orientation = ScreenOrientation.LandscapeLeft;
        PrepararAguja();
        CrearCharco();
        vista = vistaMenu;
        focoSuave = vista.GetChild(0).position; brazoSuave = vista.position - focoSuave;
        StartCoroutine(Juego());
    }

    /// <summary>Detrás de la ficha se ve al paciente en el sillón.</summary>
    void Recibir()
    {
        MostrarPaciente(true);
        IrA(TieneFoto ? vistaPaciente : vistaMenu, true);
        campo.gameObject.SetActive(false); // la tela se pone recién al preparar la cirugía
        SaltarAVista();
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
                Recibir();
                interfaz.AlElegirPaciente = i => indice = i;
                interfaz.MostrarMenu(casos, logros);
                while (indice < 0) yield return null;
            }

            Preparar(casos[indice]);
            Recibir();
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
            foreach (var g in new[] { c.colgajo, c.colgajoLingual })
                if (g != null) { g.gameObject.SetActive(true); g.Abrir(0); g.gameObject.SetActive(false); }
            if (c.saco != null)
            {
                if (!reposo.ContainsKey(c.saco)) reposo[c.saco] = new Pose(c.saco.position, c.saco.rotation);
                c.saco.SetPositionAndRotation(reposo[c.saco].position, reposo[c.saco].rotation);
                c.saco.localScale = Vector3.one;
                c.saco.gameObject.SetActive(false);
            }
            if (c.hueso != null) { c.hueso.gameObject.SetActive(true); c.hueso.Reiniciar(); }
            foreach (var t in new[] { c.diente, c.mitadDistal, c.mitadMesial })
            {
                if (t == null) continue;
                t.SetPositionAndRotation(reposo[t].position, reposo[t].rotation);
                t.gameObject.SetActive(t == c.diente);
                Manchar(t, 0);
            }
        }
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        sangre.Clear(); sangreMeta.Clear();
        charcoMeta = charcoNivel = 0;
        limpiando = enPausa = lavandoAlveolo = false;
        coagulo = Vector3.one * 999;
        gasaColocada.gameObject.SetActive(false);
        VerMordida(false);
        TerminarPreparacion(false);
        esponjaColocada.gameObject.SetActive(false);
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
        // los 12 pasos de una muela incluida; en una extracción simple se saltan los que no hacen falta
        totalPasos = caso.compleja ? 12 : 9;
        numeroPaso = 0;
        yield return Ingreso();
        operando = true;
        sonidos.Monitor = true;
        interfaz.MostrarCirugia(caso, herramientas);
        yield return CampoQuirurgico();
        interfaz.MostrarBandeja(caso.compleja ? BandejaAcceso : BandejaSimple);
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
            interfaz.MostrarBandeja(BandejaCierre);
            yield return Legrado();
            yield return ControlarSangrado();
            yield return Limar();
            yield return Lavado();
            yield return Esponja();
            yield return Sutura();
        }
        else
        {
            yield return Sindesmotomia();
            yield return Luxacion("Luxación", caso.diente, "Hazla ceder en su sitio, sobre todo hacia la mejilla: mantén el clic y mueve el mouse de lado a lado, sin apuro.");
            yield return Extraccion("Extracción con fórceps", false);
            yield return Legrado();
            yield return Lavado();
        }
        yield return Compresion();
        operando = false;
        sonidos.Monitor = false;
        Elegir(-1);
        yield return new WaitForSeconds(0.8f);
        yield return Indicaciones();
    }

    /// <summary>La persona elige qué indicarle al paciente para que no pierda el coágulo.</summary>
    IEnumerator Indicaciones()
    {
        numeroPaso++;
        interfaz.MostrarIndicaciones(caso, numeroPaso, totalPasos);
        bool primera = true, listo = false;
        while (!listo)
        {
            int? errores = null;
            interfaz.AlIndicar = e => errores = e;
            while (errores == null) yield return null;
            listo = errores == 0;
            if (listo) { sonidos.Bien(); continue; }
            sonidos.Mal();
            // solo cuenta el primer intento: después se corrige aprendiendo
            if (primera) precision = Mathf.Max(0, precision - 2 * errores.Value);
            primera = false;
        }
        yield return new WaitForSeconds(0.4f);
        bool sigue = false;
        interfaz.AlIndicar = _ => sigue = true;
        while (!sigue) yield return null;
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
        MostrarEnMano();
        puntaFija = false;
        if (i >= 0) puntaSuave = punta + camara.transform.right * 3 - camara.transform.up * 2;
    }

    /// <summary>Lo que se ve en la mano: al limpiar, la jeringa con suero reemplaza un momento al instrumento.</summary>
    int EnMano => limpiando ? (int)Instrumento.Suero : elegida;
    void MostrarEnMano()
    {
        for (int k = 0; k < herramientas.Length; k++) herramientas[k].modelo.gameObject.SetActive(k == EnMano);
        interfaz.MarcarHerramienta(EnMano);
    }

    /// <summary>La persona toma un instrumento de la bandeja.</summary>
    void Pedir(int i)
    {
        bool suero = i == (int)Instrumento.Suero;
        if (suero && (limpiando || PuedeLimpiar)) { AlternarLimpieza(); return; }
        if (limpiando) AlternarLimpieza();
        Elegir(i);
    }

    // ----- Limpiar la sangre en cualquier momento
    bool limpiando, enPausa, lavandoAlveolo;
    float levantePaso, sucioInicial;
    Vector3 coagulo; // el coágulo protege el alvéolo: no se lava

    bool SeLava(int i) => sangreMeta[i] > 0.02f && ((Vector3)sangre[i] - coagulo).sqrMagnitude > 0.05f;
    bool ALaVista(Vector3 mundo)
    {
        var p = camara.WorldToViewportPoint(mundo);
        return p.z > 0 && p.x > 0.02f && p.x < 0.98f && p.y > 0.02f && p.y < 0.98f;
    }
    float Suciedad()
    {
        float s = charcoMeta * 0.5f;
        for (int i = 0; i < sangre.Count; i++) if (SeLava(i) && ALaVista(sangre[i])) s += sangreMeta[i];
        return s;
    }
    bool PuedeLimpiar => operando && !lavandoAlveolo && !viendoMordida && Suciedad() > 0.15f;

    void AlternarLimpieza()
    {
        if (!limpiando && !PuedeLimpiar) return;
        limpiando = !limpiando;
        if (limpiando)
        {
            enPausa = true;
            sucioInicial = Suciedad();
            interfaz.Aviso("Pasa el suero sobre la sangre", false);
            puntaSuave = punta + camara.transform.right * 3 - camara.transform.up * 2;
        }
        else
        {
            sonidos.Irrigando = false;
            Emitir(agua, false);
            esperaGesto = 0.3f;
        }
        quieto = 0;
        MostrarEnMano();
    }

    void Limpiar()
    {
        interfaz.Limpiar(limpiando || PuedeLimpiar, limpiando);
        // al terminar, el instrumento no actúa hasta soltar el clic o el dedo
        if (!limpiando) { if (enPausa && !puntero.Ocupado && !puntero.Suelta) enPausa = false; return; }
        if (!operando) { AlternarLimpieza(); return; }
        bool lava = puntero.Presiona;
        sonidos.Irrigando = lava;
        Emitir(agua, lava);
        if (lava)
        {
            quieto = 0;
            LavarCerca(puntero.Posicion, 150 * Margen, 0.5f);
            if (charcoMeta > 0 && DistanciaCursor(caso.alveolo) < 170 * Margen) charcoMeta = Mathf.Max(0, charcoMeta - Time.deltaTime * 0.9f);
        }
        if (Suciedad() > sucioInicial * 0.15f) return;
        for (int i = 0; i < sangre.Count; i++) if (SeLava(i) && ALaVista(sangre[i])) sangreMeta[i] = 0;
        charcoMeta = 0;
        AlternarLimpieza();
        Logro("Campo limpio");
    }

    void LavarCerca(Vector2 pantalla, float radio, float ritmo)
    {
        for (int i = 0; i < sangre.Count; i++)
            if (SeLava(i) && (EnPantalla(sangre[i]) - pantalla).magnitude / EscalaPantalla < radio)
                sangreMeta[i] = Mathf.Max(0, sangreMeta[i] - Time.deltaTime * ritmo);
    }

    Vector2[] PuntosSangre()
    {
        var v = new List<Vector2>();
        for (int i = 0; i < sangre.Count; i++) if (SeLava(i) && ALaVista(sangre[i])) v.Add(EnPantalla(sangre[i]));
        if (v.Count == 0 || charcoMeta > 0.1f) v.Add(EnPantalla(caso.alveolo));
        v.Sort((a, b) => a.x.CompareTo(b.x));
        while (v.Count > 6) for (int i = v.Count - 2; i > 0 && v.Count > 6; i -= 2) v.RemoveAt(i);
        return v.ToArray();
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

    // ----- Anestesia
    IEnumerator Anestesia()
    {
        yield return AnestesicoEnGel();
        yield return Tomar("Ahora toma la jeringa con anestesia.", Instrumento.Jeringa,
            "Mantén el clic sobre el punto verde para inyectar. Suelta de a poco para que la aguja quede en la zona verde.");
        string[] nervios = { "Nervios dentario inferior y lingual bloqueados", "Vestíbulo anestesiado", "Trígono retromolar anestesiado" };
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
            Logro(nervios[Mathf.Min(i, 2)]);
            yield return new WaitForSeconds(0.7f);
        }
        interfaz.Aviso(caso.paciente + " no se duerme: sentirá presión y movimiento, pero no dolor", false);
        yield return new WaitForSeconds(1.6f);
    }

    // ----- Incisión
    IEnumerator Incision()
    {
        yield return Paso("Incisión", "Toma el bisturí.", Instrumento.Bisturi,
            "Desde la rama de la mandíbula hasta la muela vecina, con una descarga hacia la mejilla. Mantén el clic en el punto verde y sigue la línea.");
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
        if (Riega) LavarCerca(EnPantalla(puntaSuave), 110, 0.10f); // el agua de la fresa también despeja
        interfaz.Medidor(Riega ? "Temperatura (irrigando)" : "Temperatura: riega con la barra espaciadora", calor, 0, 0.65f);
        if (calor > 0.92f) Fallo("El hueso se está quemando. Riega con la barra espaciadora", 5, 6);
        return calor;
    }

    // ----- Colgajo
    IEnumerator LevantarColgajo()
    {
        yield return Paso("Colgajo mucoperióstico", "Toma el periostótomo para despegar la encía.", Instrumento.Periostotomo,
            "Primero el colgajo vestibular: mantén el clic sobre la encía cortada y arrastra hacia la mejilla, siguiendo la flecha.");
        foreach (var t in trazos) t.Borrar();
        trazos.Clear();
        Mostrar(caso.enciaIntacta, false);
        Mostrar(caso.enciaAbierta, true);
        caso.colgajo.gameObject.SetActive(true);
        caso.colgajoLingual.gameObject.SetActive(true);
        var inicio = EnRuta(caso.incision, 0.45f);
        yield return Despegar(caso.colgajo, inicio, 0.75f, 260, 0, 0.6f);
        Logro("Colgajo vestibular levantado");
        yield return new WaitForSeconds(0.5f);
        interfaz.Instruccion("Ahora el colgajo lingual: mantén el clic en el borde y arrastra un poco hacia la lengua. Con cuidado, por ahí pasa el nervio lingual.");
        while (puntero.Ocupado) yield return null;
        yield return Despegar(caso.colgajoLingual, EnRuta(caso.incision, 0.28f) + caso.colgajoLingual.haciaMejilla * 0.05f, 0.45f, 170, 0.6f, 1);
        Logro("Hueso a la vista");
    }

    IEnumerator Despegar(Colgajo colgajo, Vector3 inicio, float largo, float pixeles, float desde, float hasta)
    {
        var fuera = colgajo.haciaMejilla;
        var fin = inicio + fuera * largo + Vector3.up * 0.15f;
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
                abre = Mathf.Clamp01(abre + Mathf.Clamp(v, -600 * Time.deltaTime, 2400 * Time.deltaTime) / pixeles);
                if (Random.value < 0.04f) AgregarSangre(EnRuta(caso.incision, Random.value) + fuera * Random.Range(0.3f, 0.7f) - Vector3.up * 0.2f, 0.24f);
            }
            colgajo.Abrir(abre);
            Avance(Mathf.Lerp(desde, hasta, abre));
            yield return null;
        }
        Destroy(flecha);
        ApagarUso();
        puntaFija = false;
    }

    // ----- Osteotomía
    IEnumerator Osteotomia()
    {
        yield return Paso("Osteotomía", "Toma la pieza de mano con fresa.", Instrumento.Fresa,
            "Mantén el clic sobre el hueso verde para desgastarlo. Riega con la barra espaciadora: el suero enfría y limpia.");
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
            bool cerca = puntaFija && hueso.CercaDelObjetivo(p, 2.2f);
            // si lo que falta quedó detrás de otra cosa, la fresa igual llega
            if (presiona && !cerca && hueso.ObjetivoBajo(rayo, 1.5f, out var oculto)) { p = oculto; puntaFija = cerca = true; }
            if (puntaFija)
            {
                punta = p;
                if (presiona && cerca)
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

    // ----- Odontosección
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
            yield return Luxacion(titulo, caso.mitadDistal, "Suelta primero la mitad de atrás, sobre todo hacia la mejilla: mantén el clic y mueve el mouse de lado a lado.");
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
        if (caso.saco != null) caso.saco.gameObject.SetActive(true);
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
            Manchar(pieza, Mathf.SmoothStep(0, 1, sale * 2.5f));
            Avance(sale);
            yield return null;
        }
        Destroy(flecha);
        AgregarSangre(caso.alveolo, 0.55f);
        AgregarSangre(caso.alveolo - Vector3.up * 0.6f, 0.6f);
        charcoMeta = 1;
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
        if (limpiando) AlternarLimpieza();
        lavandoAlveolo = true; // aquí la jeringa con suero es el instrumento del paso
        yield return Tomar("Toma la jeringa con suero fisiológico para irrigar el alvéolo.", Instrumento.Suero,
            "Mantén el clic y recorre la sangre: el suero arrastra los restos de diente y hueso.");
        float cantidadInicial = Mathf.Max(0.01f, SangreTotal());
        float lavado = 0, afuera = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Recorrer, PuntosSangre, LevanteDedo, 420);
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
            charcoMeta = Mathf.Min(charcoMeta, 1 - lavado);
            Avance(caso.compleja ? 0.75f + 0.15f * lavado : 0.5f + 0.5f * lavado);
            yield return null;
        }
        for (int i = 0; i < sangreMeta.Count; i++) sangreMeta[i] = 0;
        AgregarSangre(coagulo = caso.alveolo - Vector3.up * 0.55f, 0.42f); // coágulo en el fondo
        lavandoAlveolo = false;
        ApagarUso();
        Logro("Alvéolo limpio, con su coágulo");
        yield return new WaitForSeconds(0.5f);
    }

    float SangreTotal() { float s = 0; foreach (float r in sangreMeta) s += r; return s; }

    // ----- Esponja hemostática
    IEnumerator Esponja()
    {
        yield return Tomar("Toma la esponja de colágeno. Se usa solo en algunos casos, como apoyo cuando la herida es más grande.", Instrumento.Esponja,
            "Mantén el clic sobre el alvéolo para dejarla adentro. Absorbe sangre, ayuda a formar el coágulo y se reabsorbe sola.");
        var sitio = esponjaColocada.position;
        var arriba = caso.alveolo + Vector3.up * 0.55f;
        var marca = Marca(arriba, 0.13f);
        float baja = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(caso.alveolo) });
        while (baja < 1)
        {
            Latir(marca, 1 - baja);
            bool pone = Presiona && DistanciaCursor(caso.alveolo) < 130 * Margen;
            baja = Mathf.Clamp01(baja + (pone ? Time.deltaTime / 1.4f : -Time.deltaTime));
            usando = puntaFija = pone;
            if (pone) punta = Vector3.Lerp(arriba, sitio, Mathf.SmoothStep(0, 1, baja));
            Avance(0.9f + 0.1f * baja);
            yield return null;
        }
        Destroy(marca);
        ApagarUso();
        puntaFija = false;
        Elegir(-1);
        esponjaColocada.gameObject.SetActive(true);
        coagulo = sitio;
        // se empapa de a poco
        AgregarSangre(sitio - Vector3.up * 0.10f, 0.40f);
        Logro("La esponja se empapa y sostiene el coágulo");
        yield return new WaitForSeconds(1.8f);
    }

    // ----- Sutura
    IEnumerator Sutura()
    {
        yield return Paso("Reposición y sutura", "Toma el portaagujas con seda 3-0.", Instrumento.Portaagujas,
            "El colgajo vuelve a su lugar. Lleva la punta de la aguja a cada punto verde y haz clic: primero la entrada y luego la salida.");
        for (float t = 0; t < 1; t += Time.deltaTime / 1.2f) { float k = 1 - Mathf.SmoothStep(0, 1, t); caso.colgajo.Abrir(k); caso.colgajoLingual.Abrir(k); yield return null; }
        caso.colgajo.Abrir(0); caso.colgajoLingual.Abrir(0);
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
                    if (tactil != puntero.Tactil) { Destroy(marca); marca = Marca(p, 0.11f); tactil = puntero.Tactil; levantePaso = tactil ? LevanteDedo : 0; gestoActual = tactil ? Gesto.ArrastrarYSoltar : Gesto.Pulsar; }
                    Latir(marca, 1);
                    Hebra(hebra, a);
                    // con el mouse pincha al hacer clic; con el dedo, al levantarlo, para poder apuntar antes
                    if (elegida == (int)Instrumento.Portaagujas && (tactil ? Suelta : Clic))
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
        bool enMano = EnMano == (int)Instrumento.Portaagujas;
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
        yield return Paso("Gasa y mordida", "Toma la gasa estéril.", Instrumento.Gasa,
            "Mantén el clic sobre la herida para dejar la gasa encima.");
        var sitio = gasaColocada.position;
        var marca = Marca(caso.alveolo + Vector3.up * 0.5f, 0.13f);
        float t = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(caso.alveolo) });
        while (t < 1)
        {
            Latir(marca, 1 - t);
            bool pone = Presiona && DistanciaCursor(caso.alveolo) < 130 * Margen;
            usando = puntaFija = pone;
            if (pone) { t += Time.deltaTime / 0.8f; punta = sitio; }
            Avance(t * 0.3f);
            yield return null;
        }
        Destroy(marca);
        puntaFija = false;
        Elegir(-1);
        gasaColocada.gameObject.SetActive(true);

        yield return new WaitForSeconds(0.5f);

        // el paciente muerde: la presión es lo que frena el sangrado
        VerMordida(true);
        interfaz.Instruccion("Pídele que muerda: mantén el clic sobre la gasa hasta completar 30 minutos.");
        while (puntero.Ocupado) yield return null;
        float minutos = 0, cierre = 0, velocidad = 0;
        objetivo = gasaColocada.position;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(gasaColocada.position) });
        while (minutos < 30)
        {
            bool muerde = Presiona && DistanciaCursor(gasaColocada.position) < 260 * Margen;
            // al soltar, la mandíbula se relaja y se entreabre
            cierre = Mathf.SmoothDamp(cierre, muerde ? 1 : minutos > 0 ? 0.55f : 0, ref velocidad, muerde ? 0.28f : 0.4f);
            Morder(cierre, muerde);
            if (muerde && cierre > 0.9f) minutos += Time.deltaTime * 9;
            interfaz.Medidor("Mordiendo la gasa: " + Mathf.Min(30, Mathf.FloorToInt(minutos)) + " de 30 minutos", minutos / 30, 0, 1);
            Avance(0.3f + 0.7f * minutos / 30);
            yield return null;
        }
        ApagarUso();
        Logro("Sangrado controlado: el coágulo ya protege el hueso");
        for (float k = 0; k < 1.6f; k += Time.deltaTime)
        {
            cierre = Mathf.SmoothDamp(cierre, 1, ref velocidad, 0.28f);
            Morder(cierre, false);
            yield return null;
        }
    }

    // ----- Mordida
    bool viendoMordida;

    /// <summary>Cambia a la vista de lado, con la mejilla separada, o vuelve a dejar la boca abierta.</summary>
    void VerMordida(bool si)
    {
        if (viendoMordida == si) return;
        viendoMordida = si;
        Morder(0, false);
        foreach (var g in ocultarAlMorder) g.SetActive(!si);
        escenaMordida.SetActive(si);
        // de lado asomaría el borde del hueso, que ya quedó cubierto por la encía
        if (caso.hueso != null) caso.hueso.gameObject.SetActive(!si);
        if (!si) return;
        vista = vistaMordida;
        CentrarVista();
        bocaSuperior.SetActive(true);
        camara.backgroundColor = new Color(0.20f, 0.035f, 0.03f);
        // corte directo, para no atravesar los dientes, y un acercamiento suave
        focoSuave = vista.GetChild(0).position;
        brazoSuave = (vista.position - focoSuave) * 1.18f;
        camFov = vista.localScale.x;
        orbitaSuave = Vector2.zero; zoomSuave = 1;
    }

    /// <summary>cierre: 0 boca abierta, 1 dientes apretando la gasa.</summary>
    void Morder(float cierre, bool aprieta)
    {
        // pequeños apretones, como al mantener la fuerza
        float fuerza = aprieta ? 0.25f * Mathf.Sin(Time.time * 5) * Mathf.Clamp01(cierre * 5 - 4) : 0;
        var giro = Quaternion.Euler(-gradosMordida * cierre - fuerza, 0, 0);
        var eje = articulacion.position;
        bocaSuperior.transform.SetPositionAndRotation(eje - giro * eje, giro);
        // la gasa se aplasta solo al final, cuando los dientes la tocan
        gasaColocada.GetComponent<SkinnedMeshRenderer>().SetBlendShapeWeight(0, 100 * Mathf.Clamp01(Mathf.InverseLerp(0.62f, 1, cierre) + fuerza * 0.1f));
        labiosMordida.localScale = new Vector3(1.45f, Mathf.Lerp(1.15f, 0.9f, cierre), 1);
    }

    // ---------- Cierre ----------
    void MostrarCierre(bool opero, int estrellas)
    {
        VerMordida(false);
        IrA(vistaMenu, true);
        if (!opero)
        {
            campo.gameObject.SetActive(false);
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
        // una mancha ya lavada deja su lugar
        for (int i = 0; i < sangre.Count; i++)
            if (sangreMeta[i] <= 0.02f && sangre[i].w < 0.04f)
            {
                sangre[i] = new Vector4(p.x, p.y, p.z, 0.01f);
                sangreMeta[i] = radio;
                return;
            }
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

    static readonly int Mancha = Shader.PropertyToID("_Mancha");
    /// <summary>Deja sangre pegada en la raíz de la pieza que sale.</summary>
    static void Manchar(Transform pieza, float cuanto) => pieza.GetComponent<Renderer>().material.SetFloat(Mancha, cuanto);

    // Superficie líquida que llena el alvéolo; las paredes le dan el contorno
    Transform charco;
    Mesh mallaDisco;
    float charcoNivel, charcoMeta;

    void CrearCharco()
    {
        const int Lados = 40, Anillos = 6;
        var v = new List<Vector3>(); var n = new List<Vector3>(); var c = new List<Color>(); var mm = new List<Vector4>(); var t = new List<int>();
        for (int r = 0; r <= Anillos; r++)
        for (int l = 0; l < Lados; l++)
        {
            float a = l * Mathf.PI * 2 / Lados, k = (float)r / Anillos;
            var p = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * k;
            v.Add(p); n.Add((Vector3.up + p * (0.55f * k * k)).normalized); mm.Add(new Vector4(p.x * 5, 0, p.z * 5, 1));
            var tono = new Color(0.17f, 0.003f, 0.005f); tono.a = 1;
            c.Add(tono);
            if (r == Anillos) continue;
            int i = r * Lados + l, j = r * Lados + (l + 1) % Lados;
            t.AddRange(new[] { i, j, j + Lados, i, j + Lados, i + Lados });
        }
        var malla = new Mesh { name = "Charco" };
        malla.SetVertices(v); malla.SetNormals(n); malla.SetColors(c); malla.SetUVs(0, mm); malla.SetTriangles(t, 0);
        malla.RecalculateBounds();
        mallaDisco = malla;
        var g = new GameObject("Charco de sangre", typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(transform, false);
        g.GetComponent<MeshFilter>().sharedMesh = malla;
        var r0 = g.GetComponent<MeshRenderer>();
        r0.material = casos[0].diente.GetComponent<Renderer>().sharedMaterial;
        var m = r0.material;
        m.SetFloat("_RecibeSangre", 0); m.SetFloat("_Suavidad", 0.97f); m.SetFloat("_Relieve", 0.7f); m.SetFloat("_Escala", 0.45f);
        m.SetColor("_Interior", new Color(1, 0.05f, 0.03f)); m.SetFloat("_Translucidez", 0.5f);
        r0.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        charco = g.transform;
        g.SetActive(false);
    }

    void MoverCharco()
    {
        charcoNivel = Mathf.MoveTowards(charcoNivel, charcoMeta, Time.deltaTime * 0.55f);
        bool hay = charcoNivel > 0.01f;
        if (charco.gameObject.activeSelf != hay) charco.gameObject.SetActive(hay);
        if (!hay) return;
        // sube con cada latido y se inclina apenas, como un líquido
        float late = Mathf.Sin(Time.time * 7.5f) * 0.006f;
        charco.position = caso.alveolo + Vector3.up * (Mathf.Lerp(-0.85f, -0.22f, charcoNivel) + late);
        charco.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 1.7f) * 1.6f, 0, Mathf.Cos(Time.time * 1.3f) * 1.6f);
        charco.localScale = Vector3.one * 0.5f;
    }

    // ---------- Cada cuadro ----------
    void IrA(Transform destino, bool conBocaSuperior)
    {
        vista = destino;
        CentrarVista();
        bocaSuperior.SetActive(conBocaSuperior);
        deCerca = !conBocaSuperior;
        campoCercano.SetActive(deCerca);
        paredes.SetActive(!deCerca);
        if (!deCerca)
        {
            telaRetirada = 0;
            foreach (var g in fueraDeLaBoca) if (!preparando || g != campo.gameObject) g.SetActive(true);
        }
        camara.backgroundColor = conBocaSuperior ? fondoGeneral : new Color(0.10f, 0.015f, 0.015f);
    }

    bool deCerca;
    float telaRetirada; // 0 mientras la cámara se acerca, 1 cuando ya está dentro de la boca

    /// <summary>La tela verde y los labios acompañan el acercamiento y se apartan al entrar: dentro de la boca solo se ve tejido.</summary>
    void RetirarTela()
    {
        if (!deCerca || viendoMordida) return;
        bool entra = (focoSuave + brazoSuave - vista.position).magnitude < 5 || (camara.transform.position - EntradaBoca).magnitude < 8.5f;
        if (telaRetirada > 0 || entra) telaRetirada = Mathf.MoveTowards(telaRetirada, 1, Time.deltaTime / 0.8f);
        bool dentro = telaRetirada > 0;
        float abre = 1 + 2 * Mathf.SmoothStep(0, 1, telaRetirada);
        telaCercana.localScale = new Vector3(abre, abre, 1);
        Poner(telaCercana.gameObject, telaRetirada < 1);
        Poner(carneDeCerca, dentro);
        Poner(paredes, !dentro);
        foreach (var g in fueraDeLaBoca) Poner(g, !dentro);
    }
    static readonly Vector3 EntradaBoca = new Vector3(0, 2, -1);
    static void Poner(GameObject g, bool si) { if (g.activeSelf != si) g.SetActive(si); }

    void CentrarVista() { orbita = Vector2.zero; zoom = 1; }

    void Update()
    {
        puntero.Levante = limpiando ? LevanteDedo : levantePaso;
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
                    if (i < 10 && k[Key.Digit1 + i].wasPressedThisFrame && interfaz.EnBandeja(i) is int cual && cual >= 0 && EnMano != cual) Pedir(cual);
            if (k != null && k.cKey.wasPressedThisFrame) AlternarLimpieza();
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
        Limpiar();
        MoverCamara();
        RetirarTela();
        MoverCharco();
        MoverPaciente();
        MoverInstrumento();
        MoverManos();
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
            // de lado, los labios dejan poco espacio para girar
            if (viendoMordida) orbita = new Vector2(Mathf.Clamp(orbita.x, -10, 10), Mathf.Clamp(orbita.y, -8, 8));
            if (puntero.Centrar || preparando) CentrarVista();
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
        int mano = EnMano;
        if (mano < 0) return;
        var h = herramientas[mano];
        if (!puntaFija || limpiando)
        {
            // la aguja apunta justo sobre la encía; el resto queda a media altura
            bool cose = mano == (int)Instrumento.Portaagujas && gestoActual != Gesto.Ninguno;
            var plano = new Plane(-camara.transform.forward, cose ? objetivo + Vector3.up * 0.12f : preparando ? new Vector3(0, 2, -2.2f) : caso.alveolo + Vector3.up * 0.7f);
            var rayo = camara.ScreenPointToRay(puntero.Posicion);
            // con el cursor lejos (por ejemplo, sobre el botón) la jeringa espera a un lado sin tapar la vista
            if (limpiando && !puntero.Presiona && ZonaLibre(puntero.Posicion)) rayo = camara.ScreenPointToRay(EnPantalla(caso.alveolo) + new Vector2(230, 40) * EscalaPantalla);
            if (plano.Raycast(rayo, out float d)) punta = rayo.GetPoint(d);
        }
        puntaSuave = Vector3.Lerp(puntaSuave, punta, 1 - Mathf.Exp(-Time.deltaTime * 40));
        var c = camara.transform;
        var dir = (c.right * h.direccion.x + c.up * h.direccion.y - c.forward * h.direccion.z).normalized;
        // el eje del instrumento es Y; su cara ancha mira a la cámara
        var rota = Quaternion.LookRotation(Vector3.Cross(Vector3.Cross(dir, -c.forward), dir), dir);
        // lo que sigue al cursor es la punta que trabaja, no el origen del modelo
        var local = mano == (int)Instrumento.Portaagujas ? agujaPunta : mano == (int)Instrumento.Suero ? new Vector3(-0.3f, 0, 0) : Vector3.zero;
        var sitio = puntaSuave - rota * local;
        if (mano == (int)Instrumento.Portaagujas && giroAguja > 0)
        {
            var centro = sitio + rota * agujaCentro;
            var avanza = Quaternion.AngleAxis(-giroAguja, rota * agujaEje);
            sitio = centro + avanza * (sitio - centro);
            rota = avanza * rota;
        }
        if (usando && mano == (int)Instrumento.Fresa) sitio += Random.insideUnitSphere * 0.008f;
        h.modelo.SetPositionAndRotation(sitio, rota);
        if (h.giratoria != null && usando) h.giratoria.Rotate(0, 2300 * Time.deltaTime, 0, Space.Self);
        agua.transform.SetPositionAndRotation(puntaSuave + dir * 0.25f, Quaternion.LookRotation(-dir));
        polvo.transform.position = puntaSuave;
    }
}
