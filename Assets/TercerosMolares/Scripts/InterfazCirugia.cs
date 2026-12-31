using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>Conecta el juego con los textos y botones de Interfaz/Cirugia.uxml.</summary>
[RequireComponent(typeof(UIDocument))]
public partial class InterfazCirugia : MonoBehaviour
{
    VisualElement raiz, hud, menu, indicaciones, radiografia, resultado, avance, medidor, zona, aguja, bandeja, pacientes, estrellas;
    Label paso, paciente, titulo, instruccion, pulso, comodidad, precision, tiempo, aviso, medidorNombre;
    Button[] botones = Array.Empty<Button>();
    VisualElement agua;
    Label aguaTexto, camaraTexto;
    Button centrar, limpiar;
    GuiaGesto guia;
    GuiaGesto.Camara guiaCamara;
    string instruccionActual = "";
    bool dedos;
    float finAviso;

    public Action<int> AlElegirHerramienta;
    public Action<int> AlElegirPaciente;
    public Action<bool> AlDecidir;      // true = operar
    public Action<bool> AlCerrar;       // true = repetir
    public Action AlCentrar, AlLimpiar;
    public Action<int> AlIndicar;       // cuántas quedaron mal; 0 = todas bien

    void OnEnable()
    {
        raiz = GetComponent<UIDocument>().rootVisualElement;
        hud = raiz.Q("hud"); menu = raiz.Q("menu"); radiografia = raiz.Q("radiografia"); resultado = raiz.Q("resultado");
        avance = raiz.Q("avance"); medidor = raiz.Q("medidor"); zona = raiz.Q("medidor-zona"); aguja = raiz.Q("medidor-aguja");
        indicaciones = raiz.Q("indicaciones");
        PrepararIngreso();
        raiz.Q<Button>("entregar").clicked += Entregar;
        bandeja = raiz.Q("bandeja"); pacientes = raiz.Q("pacientes"); estrellas = raiz.Q("estrellas");
        paso = raiz.Q<Label>("paso"); paciente = raiz.Q<Label>("paciente"); titulo = raiz.Q<Label>("titulo");
        instruccion = raiz.Q<Label>("instruccion"); pulso = raiz.Q<Label>("pulso"); comodidad = raiz.Q<Label>("comodidad");
        precision = raiz.Q<Label>("precision"); tiempo = raiz.Q<Label>("tiempo"); aviso = raiz.Q<Label>("aviso");
        medidorNombre = raiz.Q<Label>("medidor-nombre");
        agua = raiz.Q("agua"); aguaTexto = raiz.Q<Label>("agua-texto"); camaraTexto = raiz.Q<Label>("camara-texto");
        guia = new GuiaGesto(); raiz.Q("gestos").Add(guia);
        guiaCamara = new GuiaGesto.Camara(); guiaCamara.style.flexGrow = 1; raiz.Q("camara-gesto").Add(guiaCamara);
        centrar = raiz.Q<Button>("centrar");
        centrar.clicked += () => AlCentrar?.Invoke();
        limpiar = raiz.Q<Button>("limpiar");
        limpiar.clicked += () => AlLimpiar?.Invoke();
        ConDedos(Application.isMobilePlatform);
        raiz.Q<Button>("volver").clicked += () => SceneManager.LoadScene("Atenciones");
        raiz.Q<Button>("operar").clicked += () => AlDecidir?.Invoke(true);
        raiz.Q<Button>("derivar").clicked += () => AlDecidir?.Invoke(false);
        raiz.Q<Button>("repetir").clicked += () => AlCerrar?.Invoke(true);
        raiz.Q<Button>("otro").clicked += () => AlCerrar?.Invoke(false);
    }

    static void Ver(VisualElement e, bool visible) => e.EnableInClassList("oculto", !visible);

    void Pantalla(VisualElement cual)
    {
        Ver(hud, cual == hud); Ver(menu, cual == menu); Ver(radiografia, cual == radiografia); Ver(resultado, cual == resultado);
        Ver(indicaciones, cual == indicaciones); Ver(ingreso, cual == ingreso);
        aviso.RemoveFromClassList("aviso-visible");
    }

    void Update()
    {
        if (finAviso > 0 && Time.time > finAviso) { finAviso = 0; aviso.RemoveFromClassList("aviso-visible"); }
        AvanzarLavado();
    }

    /// <summary>¿El cursor está sobre un botón? Posición en píxeles de pantalla.</summary>
    public bool SobreBoton(Vector2 pantalla)
    {
        var e = raiz.panel.Pick(APanel(pantalla));
        return e is Button || e?.GetFirstAncestorOfType<Button>() != null;
    }

    Vector2 APanel(Vector2 pantalla) => RuntimePanelUtils.ScreenToPanel(raiz.panel, new Vector2(pantalla.x, Screen.height - pantalla.y));

    // ---------- Mouse o dedos ----------
    /// <summary>Cambia textos y dibujos según con qué se esté jugando.</summary>
    public void ConDedos(bool si)
    {
        dedos = si;
        guiaCamara.Dedos = si;
        camaraTexto.text = si
            ? "Cámara: arrastra dos dedos. Sepáralos para acercar."
            : "Cámara: arrastra con clic derecho, o con el izquierdo lejos de la herida. Rueda para acercar.";
        aguaTexto.text = si ? "Agua" : "Espacio";
        agua.EnableInClassList("agua-dedo", si);
        Instruccion(instruccionActual);
    }

    // Los textos se escriben para el mouse; aquí está cómo se dicen con los dedos.
    static readonly string[,] ConLosDedos =
    {
        { "Lleva la punta de la aguja a cada punto verde y haz clic", "Arrastra hasta poner la punta de la aguja en cada punto verde y levanta el dedo" },
        { "Mantén el clic", "Mantén el dedo" }, { "mantén el clic", "mantén el dedo" },
        { "mueve el mouse", "muévelo" }, { "la barra espaciadora", "el botón Agua" }
    };
    string Decir(string texto)
    {
        if (dedos)
            for (int i = 0; i < ConLosDedos.GetLength(0); i++) texto = texto.Replace(ConLosDedos[i, 0], ConLosDedos[i, 1]);
        return texto;
    }

    /// <summary>Muestra animado el gesto del paso. Los puntos van en píxeles de pantalla.</summary>
    public void Guiar(bool ver, Gesto gesto, Vector2[] pantalla, float levante)
    {
        if (ver)
        {
            levante = (APanel(Vector2.zero) - APanel(Vector2.up * levante)).y;
            for (int i = 0; i < pantalla.Length; i++) pantalla[i] = APanel(pantalla[i]);
        }
        guia.Animar(ver, gesto, pantalla, dedos, levante);
    }

    /// <summary>Muestra el gesto de tocar un instrumento de la bandeja.</summary>
    public void GuiarInstrumento(int cual)
    {
        if (cual >= botones.Length || botones[cual] == null) return;
        var b = botones[cual].worldBound;
        guia.Animar(true, Gesto.Pulsar, new[] { new Vector2(b.center.x, b.yMin + b.height * 0.3f) }, dedos, 0);
    }

    public void Agua(bool visible, bool pide, bool activa)
    {
        Ver(agua, visible);
        agua.EnableInClassList("agua-pide", pide && !activa && Time.time % 0.6f < 0.36f);
        agua.EnableInClassList("agua-activa", activa);
    }
    /// <summary>¿El dedo está sobre el botón de agua? Posición en píxeles de pantalla.</summary>
    public bool SobreAgua(Vector2 pantalla) => dedos && !agua.ClassListContains("oculto") && agua.worldBound.Contains(APanel(pantalla));

    /// <summary>Botón para lavar la sangre; mientras se lava, sirve para terminar.</summary>
    public void Limpiar(bool visible, bool limpiando)
    {
        Ver(limpiar, visible);
        limpiar.EnableInClassList("limpiar-activo", limpiando);
        limpiar.text = (limpiando ? "Volver a la cirugía" : "Limpiar sangre") + (dedos ? "" : " (C)");
    }

    public void PuedeCentrar(bool si) => Ver(centrar, si);

    // ---------- Menú ----------
    public void MostrarMenu(CasoClinico[] casos, int[] logros)
    {
        pacientes.Clear();
        for (int i = 0; i < casos.Length; i++)
        {
            int indice = i;
            var b = new Button(() => AlElegirPaciente?.Invoke(indice));
            b.AddToClassList("paciente");
            b.Add(Texto(casos[i].paciente + ", " + casos[i].edad + " años", "paciente-nombre"));
            b.Add(Texto(casos[i].motivo, "paciente-motivo"));
            b.Add(Texto(logros[i] < 0 ? "Sin atender" : "Mejor resultado: " + logros[i] + " de 3 estrellas", "paciente-logro"));
            pacientes.Add(b);
        }
        Pantalla(menu);
    }

    static Label Texto(string contenido, string clase)
    {
        var l = new Label(contenido) { pickingMode = PickingMode.Ignore };
        l.AddToClassList(clase);
        return l;
    }

    // ---------- Radiografía ----------
    public void MostrarRadiografia(CasoClinico caso)
    {
        raiz.Q("placa").style.backgroundImage = new StyleBackground(caso.radiografia);
        raiz.Q<Label>("ficha-nombre").text = caso.paciente + ", " + caso.edad + " años";
        raiz.Q<Label>("ficha-motivo").text = caso.motivo;
        raiz.Q<Label>("ficha-hallazgo").text = caso.pista;
        Responder("");
        Pantalla(radiografia);
    }

    public void Responder(string texto)
    {
        var r = raiz.Q<Label>("ficha-respuesta");
        r.text = texto;
        Ver(r, texto.Length > 0);
    }

    // ---------- Cirugía ----------
    public void MostrarCirugia(CasoClinico caso, Herramienta[] herramientas)
    {
        paciente.text = caso.paciente + " · Cirugía";
        todas = herramientas;
        MostrarBandeja(new Instrumento[0]);
        OcultarMedidor();
        Pantalla(hud);
    }

    Herramienta[] todas;
    Instrumento[] enBandeja = Array.Empty<Instrumento>();
    /// <summary>Instrumento que ocupa un lugar de la bandeja, o -1.</summary>
    public int EnBandeja(int lugar) => lugar < enBandeja.Length ? (int)enBandeja[lugar] : -1;

    /// <summary>Deja a mano solo estos instrumentos. Los botones se guardan según el instrumento, no según su lugar.</summary>
    public void MostrarBandeja(Instrumento[] cuales)
    {
        enBandeja = cuales;
        bandeja.Clear();
        botones = new Button[todas.Length];
        for (int n = 0; n < cuales.Length; n++)
        {
            int indice = (int)cuales[n], i = indice;
            var b = new Button(() => AlElegirHerramienta?.Invoke(indice)) { focusable = false };
            b.AddToClassList("herramienta");
            b.Add(Texto((n + 1).ToString(), "herramienta-numero"));
            var icono = new VisualElement { pickingMode = PickingMode.Ignore };
            icono.AddToClassList("herramienta-icono");
            icono.style.backgroundImage = new StyleBackground(todas[i].icono);
            b.Add(icono);
            b.Add(Texto(todas[i].nombre, "herramienta-nombre"));
            bandeja.Add(b);
            botones[i] = b;
        }
    }

    /// <summary>Durante la preparación la cámara está fija, así que se oculta su ayuda.</summary>
    /// <summary>Con el paciente de frente no hay bandeja: la barra baja para no tapar la cara.</summary>
    public void EnBox(bool si) => raiz.Q(className: "medidor").EnableInClassList("medidor-bajo", si);

    public void Preparando(bool si) => Ver(raiz.Q("camara"), !si);

    public void MarcarHerramienta(int cual)
    {
        for (int i = 0; i < botones.Length; i++) botones[i]?.EnableInClassList("herramienta-activa", i == cual);
    }

    public void Paso(int numero, int total, string nombre)
    {
        paso.text = "Paso " + numero + " de " + total;
        titulo.text = nombre;
        Avance(0);
    }
    public void Instruccion(string texto) { instruccionActual = texto; instruccion.text = Decir(texto); }
    public void Avance(float t) => avance.style.width = Length.Percent(Mathf.Clamp01(t) * 100);

    public void Signos(float latidos, float comodo, float preciso, float segundos)
    {
        pulso.text = Mathf.RoundToInt(latidos).ToString();
        comodidad.text = Mathf.RoundToInt(comodo) + " %";
        comodidad.EnableInClassList("alerta", comodo < 60);
        precision.text = Mathf.RoundToInt(preciso) + " %";
        precision.EnableInClassList("alerta", preciso < 60);
        tiempo.text = Reloj(segundos);
    }
    public static string Reloj(float s) => ((int)s / 60) + ":" + ((int)s % 60).ToString("00");

    public void Aviso(string texto, bool malo)
    {
        aviso.text = Decir(texto);
        aviso.EnableInClassList("aviso-malo", malo);
        aviso.AddToClassList("aviso-visible");
        finAviso = Time.time + 2.6f;
    }

    /// <summary>Medidor con una zona verde entre "desde" y "hasta" (0 a 1).</summary>
    public void Medidor(string nombre, float valor, float desde, float hasta)
    {
        medidor.AddToClassList("medidor-visible");
        medidorNombre.text = Decir(nombre);
        zona.style.left = Length.Percent(desde * 100);
        zona.style.right = Length.Percent((1 - hasta) * 100);
        aguja.style.left = Length.Percent(Mathf.Clamp01(valor) * 100);
    }
    public void OcultarMedidor() => medidor.RemoveFromClassList("medidor-visible");

    // ---------- Indicaciones ----------
    // Para cambiar una indicación basta con editar esta lista.
    // "Solo con puntos" son las que no aplican si no hubo sutura.
    static readonly (string texto, bool correcta, string porque)[] Lista =
    {
        ("Morder la gasa unos 30 minutos y repetir si sigue sangrando", true, "La presión frena el sangrado mientras se forma el coágulo."),
        ("Aplicar frío local en la mejilla durante el primer día", true, "Ayuda a que se hinche menos."),
        ("Tomar líquidos con bombilla", false, "La succión puede sacar el coágulo de su lugar."),
        ("Comer blando y evitar lo muy caliente", true, "Así no se golpea la herida ni vuelve a sangrar."),
        ("Enjuagarse con fuerza hoy mismo para limpiar la herida", false, "El primer día puede arrastrar el coágulo. Después, enjuagues suaves."),
        ("Tomar los analgésicos y antiinflamatorios como se indicaron", true, "Controlan el dolor y la inflamación de los primeros días."),
        ("Desde mañana, colutorio suave de clorhexidina al 0,12\u00A0%", true, "Mantiene limpia la herida sin arrastrar el coágulo."),
        ("No fumar en los próximos días", true, "Fumar aumenta el riesgo de alveolitis seca y retrasa la cicatrización."),
        ("Volver si el dolor aumenta entre el día 3 y el 5, o si hay mal sabor", true, "Puede ser alveolitis seca: el coágulo se perdió y el hueso quedó expuesto."),
        ("Volver a los 10 días para retirar los puntos de seda", true, "La seda no se reabsorbe, así que hay que retirarla.")
    };
    readonly System.Collections.Generic.List<Button> filas = new System.Collections.Generic.List<Button>();
    readonly bool[] marcadas = new bool[Lista.Length];
    bool entregadas;

    int cuantasIndicaciones;
    public void MostrarIndicaciones(CasoClinico caso, int numero, int total)
    {
        // la última es la de los puntos: sin sutura no se pregunta
        cuantasIndicaciones = caso.compleja ? Lista.Length : Lista.Length - 1;
        raiz.Q<Label>("indicaciones-paso").text = "Paso " + numero + " de " + total + " · Indicaciones y alta";
        raiz.Q<Label>("indicaciones-titulo").text = "¿Qué le indicas a " + caso.paciente + " para volver a casa?";
        var lista = raiz.Q("indicaciones-lista");
        lista.Clear();
        filas.Clear();
        entregadas = false;
        for (int i = 0; i < cuantasIndicaciones; i++)
        {
            int indice = i;
            marcadas[i] = false;
            var b = new Button(() => Marcar(indice)) { focusable = false };
            b.AddToClassList("indicacion");
            var casilla = new VisualElement { pickingMode = PickingMode.Ignore };
            casilla.AddToClassList("casilla");
            b.Add(casilla);
            var textos = new VisualElement { pickingMode = PickingMode.Ignore };
            textos.AddToClassList("indicacion-textos");
            textos.Add(Texto(Lista[i].texto, "indicacion-texto"));
            textos.Add(Texto("", "indicacion-porque"));
            b.Add(textos);
            lista.Add(b);
            filas.Add(b);
            Revisar(i, false);
        }
        raiz.Q<Button>("entregar").text = "Entregar indicaciones";
        Pantalla(indicaciones);
    }

    void Marcar(int i)
    {
        if (entregadas) return;
        marcadas[i] = !marcadas[i];
        Revisar(i, false);
    }

    void Revisar(int i, bool corrige)
    {
        bool bien = marcadas[i] == Lista[i].correcta;
        filas[i].EnableInClassList("indicacion-marcada", marcadas[i]);
        filas[i].EnableInClassList("indicacion-bien", corrige && bien);
        filas[i].EnableInClassList("indicacion-mal", corrige && !bien);
        var porque = filas[i].Q<Label>(className: "indicacion-porque");
        porque.text = corrige ? (bien ? "" : Lista[i].correcta ? "Falta esta. " : "Esta no. ") + Lista[i].porque : "";
        Ver(porque, corrige);
    }

    void Entregar()
    {
        if (entregadas) { AlIndicar?.Invoke(0); return; }
        int errores = 0;
        for (int i = 0; i < cuantasIndicaciones; i++) if (marcadas[i] != Lista[i].correcta) errores++;
        for (int i = 0; i < cuantasIndicaciones; i++) Revisar(i, errores == 0 || marcadas[i] != Lista[i].correcta);
        entregadas = errores == 0;
        raiz.Q<Button>("entregar").text = entregadas ? "Explicar, entregar por escrito y dar el alta" : "Corregir y entregar";
        AlIndicar?.Invoke(errores);
    }

    // ---------- Resultado ----------
    public void MostrarResultado(string encabezado, string datos, string texto, int cuantas)
    {
        estrellas.Clear();
        for (int i = 0; i < 3; i++) estrellas.Add(new Estrella(i < cuantas));
        raiz.Q<Label>("cierre-titulo").text = encabezado;
        raiz.Q<Label>("cierre-datos").text = datos;
        raiz.Q<Label>("cierre-texto").text = texto;
        Pantalla(resultado);
    }

    class Estrella : VisualElement
    {
        public Estrella(bool llena)
        {
            style.width = 76; style.height = 76; style.marginRight = 10;
            generateVisualContent += c =>
            {
                var g = c.painter2D;
                g.fillColor = llena ? new Color(1f, 0.80f, 0.36f) : new Color(1, 1, 1, 0.16f);
                g.BeginPath();
                for (int i = 0; i < 10; i++)
                {
                    float a = -Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? 36 : 16;
                    var p = new Vector2(38 + Mathf.Cos(a) * r, 38 + Mathf.Sin(a) * r);
                    if (i == 0) g.MoveTo(p); else g.LineTo(p);
                }
                g.ClosePath();
                g.Fill();
            };
        }
    }
}
