using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pasos que rodean a la extracción: ingreso al pabellón, campo quirúrgico, anestésico en gel y limpieza del alvéolo.
/// </summary>
public partial class JuegoTercerosMolares
{
    [Header("Preparación")]
    public Transform vistaMesa;
    public MeshFilter piel;
    public Transform campo, vaso, panoMesa;
    public GameObject mesa;
    public GameObject[] separadores;

    // En cada etapa la bandeja muestra solo lo que puede servir: así los botones caben grandes en un celular
    static readonly Instrumento[] BandejaAcceso = { Instrumento.Hisopo, Instrumento.Jeringa, Instrumento.Bisturi, Instrumento.Periostotomo, Instrumento.Fresa, Instrumento.Elevador, Instrumento.Forceps, Instrumento.Suero };
    static readonly Instrumento[] BandejaCierre = { Instrumento.Cureta, Instrumento.Gasa, Instrumento.Lima, Instrumento.Suero, Instrumento.Esponja, Instrumento.Portaagujas, Instrumento.Elevador, Instrumento.Bisturi };
    static readonly Instrumento[] BandejaSimple = { Instrumento.Hisopo, Instrumento.Jeringa, Instrumento.Periostotomo, Instrumento.Elevador, Instrumento.Forceps, Instrumento.Cureta, Instrumento.Suero, Instrumento.Gasa };

    bool preparando;
    Mesh mallaPiel;
    Color[] coloresPiel;
    static readonly Color Yodo = new Color(0.50f, 0.21f, 0.06f);

    // ----- Ingreso al pabellón
    IEnumerator Ingreso()
    {
        numeroPaso++;
        bool listo = false;
        interfaz.AlIngresar = bien =>
        {
            if (bien) { listo = true; return; }
            precision = Mathf.Max(0, precision - 2);
            sonidos.Mal();
        };
        interfaz.AlVestir = () => sonidos.Bien();
        interfaz.MostrarIngreso(caso, numeroPaso, totalPasos);
        while (!listo) { sonidos.Irrigando = interfaz.LavandoManos; yield return null; }
        sonidos.Irrigando = false;
        while (puntero.Ocupado) yield return null;
    }

    // ----- Campo quirúrgico
    IEnumerator CampoQuirurgico()
    {
        preparando = true;
        interfaz.Preparando(true);
        interfaz.MostrarBandeja(new Instrumento[0]);
        numeroPaso++;
        interfaz.Paso(numeroPaso, totalPasos, caso.compleja ? "Campo quirúrgico" : "Enjuague antiséptico");
        foreach (var g in separadores) g.SetActive(false);
        campo.gameObject.SetActive(false);
        MostrarPaciente(true);
        IrA(vistaPaciente, true);
        SaltarAVista();
        yield return Enjuague();
        if (caso.compleja)
        {
            yield return LimpiarPiel();
            yield return PonerCampos();
            yield return OrdenarMesa();
        }
        else yield return AbrirBoca();
        TerminarPreparacion(caso.compleja);
    }

    /// <summary>Deja la boca lista para operar. Con "yodada" la piel que queda a la vista sigue teñida.</summary>
    void TerminarPreparacion(bool yodada)
    {
        preparando = false;
        interfaz.Preparando(false);
        foreach (var g in separadores) g.SetActive(true);
        MostrarPaciente(false);
        campo.gameObject.SetActive(true);
        campo.localPosition = Vector3.zero;
        vaso.gameObject.SetActive(false);
        mesa.SetActive(false);
        TenirPiel(yodada);
        Tenir(Instrumento.Gasa, Color.white);
    }

    void TenirPiel(bool yodada)
    {
        if (mallaPiel == null)
        {
            var original = piel.sharedMesh;
            mallaPiel = Instantiate(original);
            coloresPiel = mallaPiel.colors;
            // la vista de la mordida usa la misma piel
            foreach (var m in FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (m.sharedMesh == original) m.sharedMesh = mallaPiel;
        }
        var c = (Color[])coloresPiel.Clone();
        if (yodada) { var v = mallaPiel.vertices; for (int i = 0; i < c.Length; i++) c[i] = ConYodo(c[i], v[i], 1); }
        mallaPiel.colors = c;
    }

    static readonly int Tinte = Shader.PropertyToID("_Tinte");
    void Tenir(Instrumento cual, Color color)
    {
        foreach (var r in herramientas[(int)cual].modelo.GetComponentsInChildren<Renderer>(true)) r.material.SetColor(Tinte, color);
    }

    /// <summary>La povidona yodada deja la piel color ámbar, con vetas.</summary>
    static Color ConYodo(Color c, Vector3 v, float cuanto)
    {
        float veta = 0.62f + 0.30f * Mathf.PerlinNoise(v.x * 1.1f + 20, v.y * 1.1f + 20) + 0.12f * Mathf.PerlinNoise(v.x * 5 + 9, v.y * 2 + 9);
        var t = Color.Lerp(c, new Color(c.r * Yodo.r * 1.55f, c.g * Yodo.g * 1.75f, c.b * Yodo.b * 1.9f), Mathf.Clamp01(cuanto * veta));
        t.a = c.a;
        return t;
    }

    IEnumerator Enjuague()
    {
        interfaz.Instruccion("El paciente se enjuaga 60 segundos con clorhexidina al 0,12\u00A0%. Mantén el clic sobre la boca hasta completar el tiempo.");
        Vector3 boca = BocaFoto, lejos = boca + new Vector3(6.6f, -2.4f, -2.5f), cerca = boca + new Vector3(1.75f, -0.35f, -2.5f);
        vaso.localScale = Vector3.one * 0.62f;
        vaso.gameObject.SetActive(true);
        vaso.SetPositionAndRotation(lejos, Quaternion.identity);
        objetivo = boca;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(boca) });
        float acerca = 0, nivel = 0, segundos = 0, agita = 0, fase = 0;
        while (segundos < 60)
        {
            bool bebe = Presiona && DistanciaCursor(boca) < 330 * Margen;
            // primero toma el sorbo; después se enjuaga
            if (nivel < 1)
            {
                acerca = Mathf.MoveTowards(acerca, bebe ? 1 : 0, Time.deltaTime * 1.4f);
                if (acerca >= 1) nivel = Mathf.Min(1, nivel + Time.deltaTime * 1.3f);
            }
            else acerca = Mathf.MoveTowards(acerca, 0, Time.deltaTime * 1.4f);
            bool enjuaga = bebe && nivel >= 1;
            if (enjuaga) segundos += Time.deltaTime * 15;
            agita = Mathf.MoveTowards(agita, enjuaga ? 1 : 0, Time.deltaTime * 3);
            sonidos.Irrigando = enjuaga;
            MoverVaso(lejos, cerca, acerca);
            // abre para recibir el sorbo; después cierra y mueve el líquido entre las mejillas
            abre = Mathf.MoveTowards(abre, nivel < 1 ? Mathf.InverseLerp(0.45f, 0.9f, acerca) * 0.75f : 0, Time.deltaTime * 4);
            fase += Time.deltaTime * (7.2f + 1.6f * Mathf.PerlinNoise(Time.time * 0.8f, 5));
            MoverEnjuague(fase, agita * (1 - abre), Mathf.InverseLerp(0.4f, 1, acerca) * (nivel < 1 ? 1 : 0));
            interfaz.Medidor("Enjuague: " + Mathf.Min(60, Mathf.FloorToInt(segundos)) + " de 60 segundos", segundos / 60, 0, 1);
            Avance(segundos / 60 * (caso.compleja ? 0.3f : 1));
            yield return null;
        }
        ApagarUso();
        Logro("Boca enjuagada");
        for (float t = 0; t < 1; t += Time.deltaTime / 0.8f)
        {
            MoverVaso(lejos, cerca, Mathf.MoveTowards(acerca, 0, t));
            fase += Time.deltaTime * 6;
            agita = Mathf.MoveTowards(agita, 0, Time.deltaTime * 2);
            MoverEnjuague(fase, agita, 0);
            abre = Mathf.MoveTowards(abre, 0, Time.deltaTime * 4);
            yield return null;
        }
        vaso.gameObject.SetActive(false);
        while (puntero.Ocupado) yield return null;
    }

    /// <summary>El líquido pasa de una mejilla a la otra: se inflan por turnos, y la mandíbula y la cabeza acompañan.</summary>
    void MoverEnjuague(float fase, float fuerza, float sorbo)
    {
        fuerza = Mathf.SmoothStep(0, 1, fuerza);
        float lado = Mathf.Sin(fase), otro = Mathf.Sin(fase * 2 + 0.6f);
        // entre una y otra siempre queda algo de líquido, así que nunca se vacían del todo
        float izquierda = 0.66f - 0.74f * lado, derecha = 0.66f + 0.74f * lado, k = 1 - Mathf.Exp(-Time.deltaTime * 18);
        mejillas = Vector2.Lerp(mejillas, new Vector2(Mathf.Max(0, izquierda), Mathf.Max(0, derecha)) * fuerza, k);
        vaiven = Vector2.Lerp(vaiven, new Vector2(0.014f * Mathf.Sin(fase - 0.5f), 0.009f * otro) * fuerza, k);
        // al tomar el sorbo levanta un poco el mentón
        var meta = new Vector3(0.05f * Mathf.Sin(fase - 0.8f), 0.012f * otro, -0.012f * Mathf.Sin(fase - 0.8f)) * fuerza + new Vector3(0, 0.09f, 0) * Mathf.SmoothStep(0, 1, sorbo);
        gestoCabeza = Vector3.Lerp(gestoCabeza, meta, 1 - Mathf.Exp(-Time.deltaTime * 7));
    }

    void MoverVaso(Vector3 lejos, Vector3 cerca, float k)
    {
        k = Mathf.SmoothStep(0, 1, k);
        vaso.SetPositionAndRotation(Vector3.Lerp(lejos, cerca, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 0.6f, Quaternion.Euler(0, 0, 52 * Mathf.SmoothStep(0, 1, k * 2 - 1)));
    }

    /// <summary>Cuánto se arrastró hacia una dirección de la pantalla, de 0 a 1.</summary>
    IEnumerator Arrastrar(Vector2 direccion, float pixeles, System.Func<Vector2> desde, System.Action<float> alMover)
    {
        float k = 0;
        bool tomado = false;
        Ensenar(Gesto.Recorrer, () => { var a = desde(); return new[] { a, a + direccion * 300 * EscalaPantalla }; });
        while (k < 1)
        {
            if (Clic) tomado = true;
            if (!Presiona) tomado = false;
            if (tomado) k = Mathf.Clamp01(k + Mathf.Clamp(Vector2.Dot(puntero.Movimiento, direccion), 0, 1600 * Time.deltaTime) / pixeles);
            alMover(k);
            yield return null;
        }
        ApagarUso();
        while (puntero.Ocupado) yield return null;
    }

    IEnumerator PonerCampos()
    {
        interfaz.Instruccion("Cubre al paciente con el campo estéril: mantén el clic y arrastra hacia abajo. Solo queda a la vista la zona de la boca.");
        var arriba = new Vector3(0, 37, -7);
        campo.localPosition = arriba;
        campo.gameObject.SetActive(true);
        yield return Arrastrar(Vector2.down, 420, () => new Vector2(Screen.width * 0.5f, Screen.height * 0.72f), k =>
        {
            float s = Mathf.SmoothStep(0, 1, k);
            // baja por delante de la cara y al final se apoya
            campo.localPosition = new Vector3(0, arriba.y * (1 - Mathf.Clamp01(s * 1.25f)), arriba.z * (1 - Mathf.Clamp01(s * 1.9f - 0.9f)));
            // bajo la tela el paciente abre la boca, y la foto deja paso a la boca modelada
            abre = Mathf.Clamp01(s * 3 - 0.6f);
            if (conFoto) AcercarFoto(Mathf.SmoothStep(0, 1, s * 1.7f - 0.35f));
            if (campo.localPosition.z > -2.4f && conFoto) { MostrarPaciente(false); TenirPiel(true); }
            Avance(0.6f + 0.2f * k);
        });
        campo.localPosition = Vector3.zero;
        Logro("Paciente cubierto");
        yield return new WaitForSeconds(0.9f);
    }

    IEnumerator OrdenarMesa()
    {
        interfaz.Instruccion("Cubre la mesa con un campo estéril: mantén el clic y arrastra hacia la derecha.");
        mesa.SetActive(true);
        foreach (var h in herramientas) h.modelo.gameObject.SetActive(false);
        void Desplegar(float k)
        {
            k = Mathf.Lerp(0.02f, 1, Mathf.SmoothStep(0, 1, k));
            panoMesa.localScale = new Vector3(k, Mathf.Lerp(3, 1, k), 1);
            panoMesa.localPosition = new Vector3(-19.9f * (1 - k), 0, 0);
        }
        Desplegar(0);
        IrA(vistaMesa, true);
        SaltarAVista();
        yield return Arrastrar(Vector2.right, 420, () => new Vector2(Screen.width * 0.36f, Screen.height * 0.45f), k => { Desplegar(k); Avance(0.8f + 0.1f * k); });
        interfaz.Instruccion("El instrumental estéril queda ordenado sobre el campo.");
        var orden = new List<int>();
        for (int i = 0; i < herramientas.Length; i++) orden.Add((int)OrdenMesa[i]);
        for (int n = 0; n < orden.Count; n++)
        {
            var m = herramientas[orden[n]].modelo;
            m.gameObject.SetActive(true);
            bool chica = orden[n] == (int)Instrumento.Gasa;
            var sitio = mesa.transform.position + new Vector3(-16.2f + n * 2.7f, chica ? 0.62f : 0.95f, chica ? 1.5f : 5.4f);
            var giro = Quaternion.LookRotation(Vector3.up, Vector3.back);
            for (float t = 0; t < 1; t += Time.deltaTime / 0.16f)
            {
                m.SetPositionAndRotation(sitio + Vector3.up * 2.5f * (1 - t) * (1 - t), giro);
                yield return null;
            }
            m.SetPositionAndRotation(sitio, giro);
            sonidos.Crujido();
            Avance(0.9f + 0.1f * (n + 1) / orden.Count);
        }
        Logro("Mesa lista");
        yield return new WaitForSeconds(1.5f);
        foreach (var h in herramientas) h.modelo.gameObject.SetActive(false);
        mesa.SetActive(false);
        IrA(vistaAnestesia, false);
        SaltarAVista();
    }
    static readonly Instrumento[] OrdenMesa = { Instrumento.Hisopo, Instrumento.Jeringa, Instrumento.Bisturi, Instrumento.Periostotomo, Instrumento.Fresa, Instrumento.Elevador, Instrumento.Forceps, Instrumento.Cureta, Instrumento.Lima, Instrumento.Suero, Instrumento.Portaagujas, Instrumento.Esponja, Instrumento.Gasa };

    /// <summary>Corte directo a la vista, sin viaje de la cámara.</summary>
    void SaltarAVista()
    {
        telaRetirada = deCerca ? 1 : 0;
        focoSuave = vista.GetChild(0).position;
        brazoSuave = vista.position - focoSuave;
        camFov = vista.localScale.x;
    }

    // ----- Anestésico en la encía, antes de inyectar
    IEnumerator AnestesicoEnGel()
    {
        yield return Paso("Anestesia local", "Toma el hisopo con anestésico en gel.", Instrumento.Hisopo,
            "Mantén el clic sobre cada punto verde para adormecer la encía antes de inyectar.");
        for (int i = 0; i < caso.anestesia.Length; i++)
        {
            var punto = caso.anestesia[i];
            var marca = Marca(punto, 0.13f);
            float gel = 0;
            objetivo = punto;
            Ensenar(Gesto.Mantener, () => new[] { EnPantalla(punto) });
            while (gel < 1)
            {
                Latir(marca, 1 - gel);
                bool toca = Presiona && DistanciaCursor(punto) < 80 * Margen;
                usando = puntaFija = toca;
                if (toca)
                {
                    gel += Time.deltaTime / 1.1f;
                    float g = Time.time * 7;
                    punta = punto + (camara.transform.right * Mathf.Cos(g) + camara.transform.up * Mathf.Sin(g)) * 0.08f;
                }
                Avance((i + gel) / caso.anestesia.Length);
                yield return null;
            }
            Destroy(marca);
            ApagarUso();
            puntaFija = false;
            sonidos.Bien();
        }
        interfaz.Aviso("Encía adormecida", false);
        while (puntero.Ocupado) yield return null;
    }

    // ----- Limpieza del alvéolo
    IEnumerator Legrado()
    {
        if (limpiando) AlternarLimpieza();
        yield return Paso("Limpieza del alvéolo", "Toma la cureta para el legrado.", Instrumento.Cureta,
            "Mantén el clic dentro del alvéolo y raspa sus paredes en círculos, con suavidad.");
        var saco = caso.saco;
        float raspado = 0, desdeSonido = 0;
        var fondo = caso.alveolo - Vector3.up * 0.30f;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Recorrer, () => Circulo(caso.alveolo, 62));
        var inicio = saco != null ? new Pose(saco.position, saco.rotation) : default;
        while (raspado < 1)
        {
            bool raspa = Presiona && DistanciaCursor(caso.alveolo) < 150 * Margen;
            usando = puntaFija = raspa;
            if (raspa)
            {
                punta = fondo + EnPlano(fondo, 0.38f);
                float v = puntero.Movimiento.magnitude;
                if (v > 5200 * Time.deltaTime) Fallo("Más suave: al fondo está el nervio", 3, 4);
                raspado += Mathf.Min(v, 1500 * Time.deltaTime) / (saco != null ? 2600 : 1800);
                desdeSonido += v;
                if (desdeSonido > 260) { desdeSonido = 0; sonidos.Crujido(); }
                if (saco != null) saco.rotation = Quaternion.Euler(Mathf.Sin(Time.time * 11) * 7 * raspado, 0, Mathf.Cos(Time.time * 9) * 7 * raspado) * inicio.rotation;
            }
            charcoMeta = Mathf.Min(charcoMeta, 1 - 0.75f * raspado);
            Avance(raspado * (saco != null ? 0.3f : 0.5f));
            yield return null;
        }
        ApagarUso();
        puntaFija = false;
        if (saco == null) { Logro("Alvéolo legrado"); yield return new WaitForSeconds(0.5f); yield break; }

        Logro("El saco pericoronario se soltó");
        interfaz.Instruccion("Retira el saco pericoronario, el tejido que rodeaba la corona: mantén el clic sobre él y arrastra hacia arriba.");
        charcoMeta = 0;
        while (puntero.Ocupado) yield return null;
        var flecha = Flecha(inicio.position + Vector3.up * 0.5f, inicio.position + Vector3.up * 1.5f);
        float sale = 0;
        bool tomado = false;
        Ensenar(Gesto.Recorrer, () => { var c = EnPantalla(saco.position); return new[] { c, c + Vector2.up * 230 * EscalaPantalla }; });
        while (sale < 1)
        {
            objetivo = saco.position;
            if (Clic && DistanciaCursor(saco.position) < 130 * Margen) tomado = true;
            if (!Presiona) tomado = false;
            usando = puntaFija = tomado;
            float v = tomado ? puntero.Movimiento.y : 0;
            sale = Mathf.Clamp01(sale + (tomado ? Mathf.Clamp(v, -300 * Time.deltaTime, 1500 * Time.deltaTime) / 300 : -0.4f * Time.deltaTime));
            // se estira antes de desprenderse
            float estira = Mathf.Sin(Mathf.Clamp01(sale * 1.6f) * Mathf.PI);
            saco.position = inicio.position + Vector3.up * sale * 1.9f;
            saco.localScale = new Vector3(1 - 0.18f * estira, 1 + 0.45f * estira, 1 - 0.18f * estira);
            if (tomado) punta = saco.position + Vector3.up * 0.12f;
            Avance(0.3f + 0.15f * sale);
            yield return null;
        }
        Destroy(flecha);
        sonidos.Crujido();
        AgregarSangre(caso.alveolo - Vector3.up * 0.45f, 0.5f);
        var desde = saco.position;
        for (float t = 0; t < 1; t += Time.deltaTime / 0.6f)
        {
            puntaFija = true;
            saco.position = desde + (camara.transform.right * 6 + camara.transform.up * 2) * t * t;
            punta = saco.position + Vector3.up * 0.12f;
            yield return null;
        }
        saco.gameObject.SetActive(false);
        charcoMeta = 0.8f; // al retirarlo, sangra
        ApagarUso();
        puntaFija = false;
        Logro("Saco pericoronario retirado");
        yield return new WaitForSeconds(0.6f);
    }

    Vector2[] Circulo(Vector3 centro, float radio)
    {
        var v = new Vector2[17];
        var c = EnPantalla(centro);
        for (int i = 0; i < 17; i++) { float g = i * Mathf.PI / 8; v[i] = c + new Vector2(Mathf.Cos(g), Mathf.Sin(g)) * radio * EscalaPantalla / zoomSuave; }
        return v;
    }

    /// <summary>Hacia dónde está el cursor desde un punto, en horizontal y con un límite.</summary>
    Vector3 EnPlano(Vector3 centro, float limite)
    {
        var rayo = camara.ScreenPointToRay(puntero.Posicion);
        return new Plane(Vector3.up, centro).Raycast(rayo, out float d) ? Vector3.ClampMagnitude(rayo.GetPoint(d) - centro, limite) : Vector3.zero;
    }

    IEnumerator ControlarSangrado()
    {
        yield return Tomar("Toma una gasa para controlar el sangrado.", Instrumento.Gasa, "Mantén el clic sobre el alvéolo para comprimir hasta que deje de sangrar.");
        float firme = 0;
        objetivo = caso.alveolo;
        Ensenar(Gesto.Mantener, () => new[] { EnPantalla(caso.alveolo) });
        while (firme < 1)
        {
            bool aprieta = Presiona && DistanciaCursor(caso.alveolo) < 130 * Margen;
            usando = puntaFija = aprieta;
            if (aprieta) { firme += Time.deltaTime / 2.2f; punta = caso.alveolo + Vector3.up * (0.12f + 0.02f * Mathf.Sin(Time.time * 8)); }
            charcoMeta = Mathf.Min(charcoMeta, 0.8f * (1 - firme));
            Tenir(Instrumento.Gasa, Color.Lerp(Color.white, new Color(0.80f, 0.30f, 0.28f), firme));
            interfaz.Medidor("Comprimiendo", firme, 0, 1);
            Avance(0.45f + 0.15f * firme);
            yield return null;
        }
        charcoMeta = 0;
        ApagarUso();
        puntaFija = false;
        Logro("Sangrado controlado");
        yield return new WaitForSeconds(0.5f);
        Elegir(-1);
        Tenir(Instrumento.Gasa, Color.white); // la próxima gasa es nueva
    }

    IEnumerator Limar()
    {
        yield return Tomar("Toma la lima de hueso.", Instrumento.Lima, "Regulariza los bordes del hueso: mantén el clic sobre cada punto verde y lima con movimientos cortos de ida y vuelta.");
        var puntos = BordesDelHueso();
        for (int i = 0; i < puntos.Count; i++)
        {
            var p = puntos[i];
            var marca = Marca(p, 0.13f);
            float liso = 0, desdeSonido = 0, proximo = 0;
            objetivo = p;
            Ensenar(Gesto.Vaiven, () => { var c = EnPantalla(p); var l = Vector2.right * 80 * EscalaPantalla; return new[] { c - l, c + l }; });
            while (liso < 1)
            {
                Latir(marca, 1 - liso);
                bool lima = Presiona && DistanciaCursor(p) < 140 * Margen;
                usando = puntaFija = lima;
                float v = lima ? puntero.Movimiento.magnitude : 0;
                if (lima) punta = p + EnPlano(p, 0.22f) + Vector3.up * 0.09f;
                liso += Mathf.Min(v, 1500 * Time.deltaTime) / 1300;
                desdeSonido += v;
                if (desdeSonido > 170) { desdeSonido = 0; sonidos.Crujido(); }
                Emitir(polvo, v > 60 * Time.deltaTime);
                if (v > 0 && Time.time > proximo) { proximo = Time.time + 0.07f; caso.hueso.Alisar(Vector3.Lerp(p, punta, 0.6f), 2.4f); }
                Avance(0.6f + 0.15f * (i + liso) / puntos.Count);
                yield return null;
            }
            Destroy(marca);
            ApagarUso();
            puntaFija = false;
            sonidos.Bien();
        }
        Logro("Bordes del hueso regulares");
        yield return new WaitForSeconds(0.5f);
    }

    /// <summary>Tres puntos del borde del alvéolo: atrás, atrás hacia la mejilla y hacia la mejilla.</summary>
    List<Vector3> BordesDelHueso()
    {
        var fuera = caso.colgajo.haciaMejilla.normalized;
        var atras = Vector3.Cross(fuera, Vector3.up);
        if (atras.z < 0) atras = -atras;
        var lista = new List<Vector3>();
        foreach (var dir in new[] { atras, (atras + fuera).normalized, fuera })
        {
            var mejor = caso.alveolo + dir * 0.5f;
            float alto = -99;
            for (float r = 0.35f; r < 0.85f; r += 0.05f)
                if (caso.hueso.Rayo(new Ray(caso.alveolo + dir * r + Vector3.up * 1.6f, Vector3.down), out var p) && p.y > alto + 0.02f) { alto = p.y; mejor = p; }
            lista.Add(mejor);
        }
        return lista;
    }
}
