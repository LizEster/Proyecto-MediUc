using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Pantalla del ingreso: se prepara al paciente y al equipo, en orden, y el dibujo se va vistiendo.</summary>
public partial class InterfazCirugia
{
    [Flags]
    enum Prenda { Ninguna = 0, Cubrecalzado = 1, Bata = 2, Gorro = 4, Sillon = 8, Mascarilla = 16, Lentes = 32, Lavado = 64, Guantes = 128 }

    class Accion
    {
        public string nombre, tarjeta, logro;
        public Prenda prenda;
        public Accion(string nombre, Prenda prenda, string tarjeta, string logro) { this.nombre = nombre; this.prenda = prenda; this.tarjeta = tarjeta; this.logro = logro; }
    }

    /// <summary>Lo que se hace junto. Dentro de una etapa el orden da igual; entre etapas, no.</summary>
    class Etapa
    {
        public string titulo, porque, falta;
        public Accion[] acciones;
        public Etapa(string titulo, string porque, string falta, params Accion[] acciones) { this.titulo = titulo; this.porque = porque; this.falta = falta; this.acciones = acciones; }
    }

    static readonly Accion
        Gorro = new Accion("Gorro", Prenda.Gorro, "gorro", "Gorro puesto: ningún pelo cae sobre la herida."),
        Mascarilla = new Accion("Mascarilla", Prenda.Mascarilla, "mascarilla", "Mascarilla puesta: el aliento no llega a la herida."),
        Lentes = new Accion("Protección ocular", Prenda.Lentes, "lentes", "Ojos protegidos de las salpicaduras.");

    static readonly Etapa[] PacientePabellon =
    {
        new Etapa("Vestirlo", "Así no entra suciedad de la calle al pabellón.", "",
            new Accion("Cubrecalzado", Prenda.Cubrecalzado, "cubrecalzado", "Cubrecalzado puesto: tapa la suela de los zapatos."),
            new Accion("Bata", Prenda.Bata, "paciente_bata", "Bata puesta: cubre la ropa de calle."),
            new Accion("Gorro", Prenda.Gorro, "paciente_gorro", "Gorro puesto: el pelo queda recogido.")),
        new Etapa("Sentarlo", "Ya vestido, pasa al sillón quirúrgico.", "Todavía no: antes de entrar al pabellón necesita cubrecalzado, bata y gorro.",
            new Accion("Ubicarlo en el sillón", Prenda.Sillon, "sillon", "Paciente listo en el sillón."))
    };
    static readonly Etapa[] EquipoPabellon =
    {
        new Etapa("Primero, la cabeza", "Después de lavarse ya no se puede tocar la cara.", "", Gorro, Mascarilla, Lentes),
        new Etapa("Después, las manos", "Se lavan hasta el codo, con jabón antiséptico.", "Todavía no se lavan: antes van el gorro, la mascarilla y la protección ocular, porque después ya no se puede tocar la cara.",
            new Accion("Lavado quirúrgico", Prenda.Lavado, "lavado", "Manos lavadas: se mantienen en alto, sin tocar nada.")),
        new Etapa("Luego, la bata", "Es estéril: se toca solo con las manos limpias.", "Todavía no va la bata: es estéril y se toca solo después del lavado quirúrgico.",
            new Accion("Bata estéril", Prenda.Bata, "bata", "Bata puesta: cubre los brazos hasta el puño.")),
        new Etapa("Al final, los guantes", "Cubren los puños de la bata y cierran la barrera.", "Todavía no van los guantes: son lo último, sobre los puños de la bata.",
            new Accion("Guantes estériles", Prenda.Guantes, "guantes", "Guantes puestos: ya pueden tocar la herida."))
    };
    static readonly Etapa[] PacienteSimple =
    {
        new Etapa("Sentarlo", "Para una extracción simple no necesita ropa especial.", "", new Accion("Ubicarlo en el sillón", Prenda.Sillon, "sillon", "Paciente listo en el sillón."))
    };
    static readonly Etapa[] EquipoSimple =
    {
        new Etapa("Primero, la cara", "Después de lavarse ya no se puede tocar la cara.", "", Mascarilla, Lentes),
        new Etapa("Después, las manos", "Se lavan con agua y jabón.", "Todavía no se lavan: antes van la mascarilla y la protección ocular, porque después ya no se puede tocar la cara.",
            new Accion("Lavado de manos", Prenda.Lavado, "lavado", "Manos lavadas y limpias.")),
        new Etapa("Al final, los guantes", "Se ponen con las manos recién lavadas.", "Todavía no van los guantes: primero hay que lavarse las manos.",
            new Accion("Guantes", Prenda.Guantes, "guantes", "Guantes puestos: ya pueden atender."))
    };
    // las tarjetas salen siempre en este orden, que no es el correcto
    static readonly Prenda[] Revueltas = { Prenda.Guantes, Prenda.Sillon, Prenda.Mascarilla, Prenda.Bata, Prenda.Lavado, Prenda.Cubrecalzado, Prenda.Gorro, Prenda.Lentes };

    public Action<bool> AlIngresar;   // true = todo listo; false = se equivocó de orden
    public Action AlVestir;
    public bool LavandoManos => lavando && Time.time - ultimoLavado < 0.1f;

    VisualElement ingreso, etapasIngreso, listaIngreso;
    Dibujo dibujo;
    Label respuestaIngreso, quienIngreso, guiaIngreso;
    Button seguirIngreso, botonLavado;
    VisualElement avanceLavado;
    bool lavando, conEquipo, pabellon;
    float lavado, ultimoLavado = -1, desdeCuando;
    int etapa, orden;
    Prenda puestas;
    readonly List<VisualElement> filasEtapa = new List<VisualElement>();
    readonly Dictionary<Prenda, Button> tarjetas = new Dictionary<Prenda, Button>();

    void PrepararIngreso()
    {
        ingreso = raiz.Q("ingreso"); listaIngreso = raiz.Q("ingreso-lista"); etapasIngreso = raiz.Q("ingreso-etapas");
        respuestaIngreso = raiz.Q<Label>("ingreso-respuesta"); quienIngreso = raiz.Q<Label>("ingreso-quien"); guiaIngreso = raiz.Q<Label>("ingreso-guia");
        dibujo = new Dibujo(figuras);
        raiz.Q("ingreso-dibujo").Add(dibujo);
        seguirIngreso = raiz.Q<Button>("ingreso-seguir");
        seguirIngreso.clicked += () => { if (conEquipo) AlIngresar?.Invoke(true); else Turno(true); };
        // el lavado sigue mientras no se suelte, aunque el dedo se mueva
        raiz.RegisterCallback<PointerUpEvent>(_ => lavando = false, TrickleDown.TrickleDown);
        raiz.RegisterCallback<PointerCancelEvent>(_ => lavando = false, TrickleDown.TrickleDown);
        // si pasa un rato sin avanzar, laten las tarjetas que siguen
        ingreso.schedule.Execute(() =>
        {
            if (ingreso.ClassListContains("oculto")) return;
            bool late = Time.time - desdeCuando > 7 && (int)(Time.time * 1.6f) % 2 == 0;
            foreach (var t in tarjetas) t.Value.EnableInClassList("carta-pista", late && !lavando && (puestas & t.Key) == 0 && Toca(t.Key));
        }).Every(150);
    }

    public void MostrarIngreso(CasoClinico caso, int numero, int total)
    {
        pabellon = caso.compleja;
        nombrePaciente = caso.paciente;
        raiz.Q<Label>("ingreso-paso").text = "Paso " + numero + " de " + total + (pabellon ? " · Ingreso al pabellón ambulatorio" : " · Preparación en el box dental");
        dibujo.Reiniciar(pabellon, caso.paciente);
        Turno(false);
        Pantalla(ingreso);
    }
    string nombrePaciente;

    Etapa[] Etapas => conEquipo ? (pabellon ? EquipoPabellon : EquipoSimple) : pabellon ? PacientePabellon : PacienteSimple;
    bool Toca(Prenda p) => etapa < Etapas.Length && Array.Exists(Etapas[etapa].acciones, a => a.prenda == p);

    void Turno(bool equipo)
    {
        conEquipo = equipo;
        puestas = Prenda.Ninguna;
        lavando = false; lavado = 0; botonLavado = null; etapa = 0; orden = 0; desdeCuando = Time.time;
        quienIngreso.text = equipo ? "Prepara al cirujano y a la ayudante" : "Prepara a " + nombrePaciente;
        guiaIngreso.text = equipo ? "Los dos se preparan igual y en el mismo orden." : pabellon ? "Primero el paciente; después, el equipo." : "Es una extracción simple: basta con la protección habitual.";
        Decir_("¿Qué va primero? Toca una tarjeta.", "");
        Ver(seguirIngreso, false); Ver(listaIngreso, true);
        dibujo.Equipo = equipo;
        dibujo.Puestas = puestas;

        etapasIngreso.Clear(); filasEtapa.Clear();
        var acciones = new List<Accion>();
        for (int e = 0; e < Etapas.Length; e++)
        {
            var fila = Caja("etapa");
            var numero = Caja("etapa-numero");
            numero.Add(Texto((e + 1).ToString(), "etapa-cifra"));
            fila.Add(numero);
            var textos = Caja("etapa-textos");
            textos.Add(Texto(Etapas[e].titulo, "etapa-titulo"));
            textos.Add(Texto(Etapas[e].porque, "etapa-porque"));
            fila.Add(textos);
            foreach (var a in Etapas[e].acciones) { fila.Add(Caja("hueco")); acciones.Add(a); }
            etapasIngreso.Add(fila);
            filasEtapa.Add(fila);
        }
        MarcarEtapas();

        listaIngreso.Clear(); tarjetas.Clear();
        acciones.Sort((a, b) => Array.IndexOf(Revueltas, a.prenda).CompareTo(Array.IndexOf(Revueltas, b.prenda)));
        foreach (var a in acciones)
        {
            var accion = a;
            var b = new Button { focusable = false };
            b.AddToClassList("carta");
            if (a.prenda == Prenda.Lavado)
            {
                botonLavado = b;
                avanceLavado = Caja("prenda-avance");
                b.Add(avanceLavado);
                b.RegisterCallback<PointerDownEvent>(_ => { if ((puestas & Prenda.Lavado) == 0 && Puede(accion)) { lavando = true; Decir_("Sigue apretando mientras se lavan…", ""); } }, TrickleDown.TrickleDown);
            }
            else b.clicked += () => { if ((puestas & accion.prenda) == 0 && Puede(accion)) Poner(accion); };
            b.Add(Dibujada(a, "carta-imagen"));
            var textos = Caja("carta-textos");
            textos.Add(Texto(a.nombre, "carta-nombre"));
            if (a.prenda == Prenda.Lavado) textos.Add(Texto("Mantén apretado", "carta-modo"));
            b.Add(textos);
            listaIngreso.Add(b);
            tarjetas[a.prenda] = b;
        }
    }

    static VisualElement Caja(string clase)
    {
        var v = new VisualElement { pickingMode = PickingMode.Ignore };
        v.AddToClassList(clase);
        return v;
    }

    VisualElement Dibujada(Accion a, string clase)
    {
        var v = Caja(clase);
        v.style.backgroundImage = dibujo.Tarjeta(a.tarjeta);
        return v;
    }

    void Decir_(string texto, string clase)
    {
        respuestaIngreso.text = texto;
        foreach (var c in new[] { "dicho-bien", "dicho-mal" }) respuestaIngreso.EnableInClassList(c, c == clase);
    }

    void MarcarEtapas()
    {
        for (int e = 0; e < filasEtapa.Count; e++)
        {
            filasEtapa[e].EnableInClassList("etapa-actual", e == etapa);
            filasEtapa[e].EnableInClassList("etapa-lista", e < etapa);
        }
    }

    bool Puede(Accion a)
    {
        if (Toca(a.prenda)) return true;
        Decir_(Array.Find(Etapas, e => Array.IndexOf(e.acciones, a) >= 0).falta, "dicho-mal");
        desdeCuando = Time.time - 6; // la pista aparece enseguida
        AlIngresar?.Invoke(false);
        return false;
    }

    void Poner(Accion a)
    {
        // la tarjeta pasa al primer hueco libre de su etapa, con su número de orden
        var hueco = filasEtapa[etapa].Query(className: "hueco").Where(h => h.childCount == 0).First();
        var imagen = Dibujada(a, "hueco-imagen");
        hueco.Add(imagen);
        var cifra = Caja("hueco-orden"); cifra.Add(Texto((++orden).ToString(), "hueco-cifra")); hueco.Add(cifra);
        hueco.AddToClassList("hueco-lleno");
        imagen.AddToClassList("chica");
        imagen.schedule.Execute(() => imagen.RemoveFromClassList("chica")).StartingIn(30);

        puestas |= a.prenda;
        desdeCuando = Time.time;
        tarjetas[a.prenda].AddToClassList("carta-usada");
        dibujo.Puestas = puestas;
        Decir_(a.logro, "dicho-bien");
        AlVestir?.Invoke();
        if (!Array.TrueForAll(Etapas[etapa].acciones, x => (puestas & x.prenda) != 0)) return;
        etapa++;
        MarcarEtapas();
        if (etapa < Etapas.Length) return;
        if (conEquipo) Decir_(pabellon ? "¡Eso! Cabeza, manos, bata y guantes: siempre de lo más sucio a lo más limpio." : "¡Eso! Cara, manos y guantes: siempre en ese orden.", "dicho-bien");
        seguirIngreso.text = conEquipo ? "Comenzar" : "Seguir con el equipo";
        dibujo.Listos = conEquipo;
        Ver(listaIngreso, false);
        Ver(seguirIngreso, true);
    }

    void AvanzarLavado()
    {
        dibujo.Espuma = LavandoManos;
        if (botonLavado == null || !lavando) return;
        ultimoLavado = desdeCuando = Time.time;
        lavado = Mathf.Min(1, lavado + Time.deltaTime / 2.4f);
        avanceLavado.style.width = Length.Percent(lavado * 100);
        if (lavado < 1) return;
        lavando = false;
        avanceLavado.style.width = 0;
        botonLavado = null;
        Poner(Array.Find(Etapas[etapa].acciones, a => a.prenda == Prenda.Lavado));
    }

    [Tooltip("Imágenes del ingreso: cada persona y, aparte, cada prenda")]
    public Texture2D[] figuras;

    /// <summary>Paciente, cirujano y ayudante. Cada prenda es una imagen que se pone encima de la persona.</summary>
    class Dibujo : VisualElement
    {
        class Figura : VisualElement
        {
            public readonly Dictionary<string, VisualElement> capas = new Dictionary<string, VisualElement>();
            public float centro = 0.5f, ancho = 0.5f; // el ancho es proporción del alto
            // las prendas llegan con un movimiento corto
            public void Ver(string capa, bool si)
            {
                var v = capas[capa];
                bool estaba = v.style.display.value == DisplayStyle.Flex;
                if (si == estaba && v.style.display.keyword == StyleKeyword.Undefined) return;
                v.style.display = si ? DisplayStyle.Flex : DisplayStyle.None;
                if (!si || capa.EndsWith("_abajo") || capa.EndsWith("_arriba")) return;
                v.AddToClassList("prenda-llega");
                v.schedule.Execute(() => v.RemoveFromClassList("prenda-llega")).StartingIn(30);
            }
        }

        // altura y separación de las manos en alto, en proporción del alto del dibujo
        static readonly Vector2[] Manos = { new Vector2(0.115f, 0.27f), new Vector2(0.100f, 0.29f) };

        readonly Dictionary<string, Texture2D> fotos = new Dictionary<string, Texture2D>();
        readonly Figura cirujano, ayudante, sillon;
        readonly Dictionary<string, Figura> dePie = new Dictionary<string, Figura>(), sentados = new Dictionary<string, Figura>();
        readonly VisualElement burbujas, letreros;
        public Texture2D Tarjeta(string nombre) => fotos["tarjeta_" + nombre];
        Prenda paciente, puestas;
        bool equipo, listos, espuma, pabellon;
        float mueve; // 0 = de pie, solos; 1 = junto al sillón

        public Prenda Puestas { set { if (equipo) puestas = value; else paciente = value; Actualizar(); } }
        public bool Equipo { set { equipo = value; Actualizar(); } }
        public bool Listos { set { listos = value; } }
        public bool Espuma
        {
            set
            {
                if (espuma != value) { espuma = value; Actualizar(); }
                if (value) burbujas.MarkDirtyRepaint();
            }
        }

        public Dibujo(Texture2D[] figuras)
        {
            foreach (var t in figuras) fotos[t.name] = t;
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.left = style.right = style.top = style.bottom = 0;
            style.overflow = Overflow.Hidden;
            var sala = Imagen("sala");
            sala.style.unityBackgroundScaleMode = ScaleMode.ScaleAndCrop;
            Add(sala);

            cirujano = Nueva(0.5f, "cirujano_abajo", "cirujano_arriba", "cirujano_bata", "cirujano_mascarilla", "cirujano_gorro", "cirujano_lentes", "cirujano_guantes");
            ayudante = Nueva(0.5f, "ayudante_abajo", "ayudante_arriba", "ayudante_bata", "ayudante_mascarilla", "ayudante_gorro", "ayudante_lentes", "ayudante_guantes");
            sillon = Nueva(0.7f, "sillon");
            dePie["Camila"] = Nueva(0.5f, "camila_pie");
            sentados["Camila"] = Nueva(0.7f, "camila_sentado");
            dePie["Diego"] = Nueva(0.5f, "diego_pie", "diego_pie_cubrecalzado", "diego_pie_bata", "diego_pie_gorro");
            sentados["Diego"] = Nueva(0.7f, "diego_sentado", "diego_sentado_cubrecalzado", "diego_sentado_bata", "diego_sentado_gorro");

            burbujas = new VisualElement { pickingMode = PickingMode.Ignore };
            burbujas.style.position = Position.Absolute;
            burbujas.style.left = burbujas.style.right = burbujas.style.top = burbujas.style.bottom = 0;
            burbujas.generateVisualContent += c => { if (espuma) Burbujas(c.painter2D); };
            Add(burbujas);

            letreros = new VisualElement { pickingMode = PickingMode.Ignore };
            letreros.AddToClassList("letreros");
            foreach (var par in new[] { ("Cirujano", "Opera"), ("Ayudante", "Separa, aspira y pasa los instrumentos") })
            {
                var l = Caja("letrero");
                l.Add(Texto(par.Item1, "letrero-quien")); l.Add(Texto(par.Item2, "letrero-que"));
                letreros.Add(l);
            }
            Add(letreros);

            RegisterCallback<GeometryChangedEvent>(_ => Ubicar());
            schedule.Execute(() =>
            {
                Respirar();
                float meta = listos ? 1 : 0;
                if (Mathf.Approximately(mueve, meta)) return;
                mueve = Mathf.MoveTowards(mueve, meta, 0.045f);
                Actualizar();
            }).Every(33);
        }

        // respiran y se balancean apenas: solo cambia la transformación, no se vuelve a dibujar nada
        void Respirar()
        {
            if (panel == null || resolvedStyle.width < 10) return;
            float t = Time.time;
            int n = 0;
            foreach (var hijo in Children())
            {
                if (!(hijo is Figura f)) continue;
                n++;
                if (f == sillon || f.style.display.value == DisplayStyle.None) continue;
                float aire = Mathf.Sin(t * 1.6f + n * 1.9f);
                bool sentado = f.ancho > 0.6f;
                f.style.scale = new Scale(new Vector2(1 + aire * 0.0025f, 1 + aire * (sentado ? 0.0015f : 0.0035f)));
                if (!sentado) f.style.rotate = new Rotate(Angle.Degrees(Mathf.Sin(t * 0.55f + n * 2.3f) * 0.45f));
            }
        }

        VisualElement Imagen(string nombre)
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore };
            v.style.position = Position.Absolute;
            v.style.left = v.style.right = v.style.top = v.style.bottom = 0;
            v.style.backgroundImage = fotos[nombre];
            return v;
        }

        Figura Nueva(float ancho, params string[] capas)
        {
            var f = new Figura { ancho = ancho, pickingMode = PickingMode.Ignore };
            f.style.position = Position.Absolute;
            f.style.top = f.style.bottom = 0;
            f.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(96));
            f.usageHints = UsageHints.DynamicTransform;
            var sombra = Imagen("sombra");
            sombra.style.top = Length.Percent(91.5f); sombra.style.bottom = Length.Percent(0.5f);
            sombra.style.left = sombra.style.right = Length.Percent(12);
            f.Add(sombra);
            foreach (var n in capas) { var c = Imagen(n); c.AddToClassList("figura-capa"); f.capas[n] = c; f.Add(c); }
            Add(f);
            return f;
        }

        string quien = "Diego";

        public void Reiniciar(bool enPabellon, string nombre)
        {
            pabellon = enPabellon;
            quien = dePie.ContainsKey(nombre) ? nombre : "Diego";
            paciente = puestas = Prenda.Ninguna;
            equipo = listos = espuma = false;
            mueve = 0;
            Actualizar();
        }

        static void Mostrar(VisualElement v, bool si, float alfa = 1)
        {
            v.style.display = si ? DisplayStyle.Flex : DisplayStyle.None;
            v.style.opacity = alfa;
        }

        void Actualizar()
        {
            float m = Mathf.SmoothStep(0, 1, mueve);
            bool sentado = (paciente & Prenda.Sillon) != 0;
            foreach (var p in dePie) Mostrar(p.Value, !equipo && !sentado && p.Key == quien);
            foreach (var p in sentados) Mostrar(p.Value, sentado && p.Key == quien && (!equipo || m > 0.02f), equipo ? m : 1);
            Mostrar(sillon, !equipo && !sentado);
            Mostrar(cirujano, equipo); Mostrar(ayudante, equipo); Mostrar(letreros, equipo);
            if (pabellon)
                foreach (var par in new[] { ("diego_pie", dePie["Diego"]), ("diego_sentado", sentados["Diego"]) })
                {
                    par.Item2.Ver(par.Item1 + "_cubrecalzado", (paciente & Prenda.Cubrecalzado) != 0);
                    par.Item2.Ver(par.Item1 + "_bata", (paciente & Prenda.Bata) != 0);
                    par.Item2.Ver(par.Item1 + "_gorro", (paciente & Prenda.Gorro) != 0);
                }
            // después del lavado las manos se mantienen en alto, a la vista
            bool arriba = espuma || (puestas & Prenda.Lavado) != 0;
            foreach (var par in new[] { ("cirujano", cirujano), ("ayudante", ayudante) })
            {
                var f = par.Item2;
                f.Ver(par.Item1 + "_abajo", !arriba); f.Ver(par.Item1 + "_arriba", arriba);
                f.Ver(par.Item1 + "_bata", (puestas & Prenda.Bata) != 0);
                f.Ver(par.Item1 + "_mascarilla", (puestas & Prenda.Mascarilla) != 0);
                f.Ver(par.Item1 + "_gorro", (puestas & Prenda.Gorro) != 0);
                f.Ver(par.Item1 + "_lentes", (puestas & Prenda.Lentes) != 0);
                f.Ver(par.Item1 + "_guantes", (puestas & Prenda.Guantes) != 0);
            }
            foreach (var p in dePie.Values) p.centro = 0.22f;
            foreach (var p in sentados.Values) p.centro = equipo ? 0.51f : 0.56f;
            sillon.centro = 0.66f;
            cirujano.centro = Mathf.Lerp(0.29f, 0.17f, m);
            ayudante.centro = Mathf.Lerp(0.73f, 0.85f, m);
            Ubicar();
            burbujas.MarkDirtyRepaint();
        }

        void Ubicar()
        {
            float W = contentRect.width, H = contentRect.height;
            if (float.IsNaN(W) || W < 10) return;
            foreach (var hijo in Children())
                if (hijo is Figura f) { f.style.width = f.ancho * H; f.style.left = f.centro * W - f.ancho * H / 2; }
        }

        void Burbujas(Painter2D g)
        {
            float W = contentRect.width, H = contentRect.height, t = Time.time;
            for (int q = 0; q < 2; q++)
                foreach (int s in new[] { -1, 1 })
                {
                    var mano = new Vector2((q == 0 ? cirujano : ayudante).centro * W + s * Manos[q].x * H, Manos[q].y * H);
                    for (int k = 0; k < 11; k++)
                    {
                        float giro = k * 0.9f + t * 2.4f, r = (0.009f + k % 3 * 0.005f) * H;
                        var c = mano + new Vector2(Mathf.Cos(giro) * 0.026f, Mathf.Sin(giro * 1.3f) * 0.055f) * H;
                        g.fillColor = new Color(1, 1, 1, 0.80f);
                        g.BeginPath(); g.Arc(c, r, 0, 360); g.Fill();
                        g.fillColor = new Color(0.80f, 0.92f, 0.98f, 0.9f);
                        g.BeginPath(); g.Arc(c + new Vector2(r, r) * 0.2f, r * 0.6f, 0, 360); g.Fill();
                    }
                }
        }
    }
}
