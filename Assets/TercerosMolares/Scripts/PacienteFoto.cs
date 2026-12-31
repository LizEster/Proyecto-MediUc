using System.Collections;
using UnityEngine;

/// <summary>
/// Paciente visto de frente en el sillón: ficha, ingreso, enjuague y limpieza de la piel.
/// Aquí la cámara no gira, así que basta una foto del modelo 3D con capas para sus gestos.
/// </summary>
public partial class JuegoTercerosMolares
{
    [Header("Paciente en el sillón")]
    public Transform vistaPaciente;
    public MeshRenderer paciente;
    [Tooltip("Ilumina de frente el vaso y la gasa, como el box claro de la foto")]
    public GameObject luzBox;
    [Tooltip("Manos con guante: una lleva la gasa y la otra acerca el vaso")]
    public Transform manoGasa, manoVaso;
    public Material materialManga, materialBrazo;

    // la foto mide 2400 x 1040 y abarca 31 cm de alto; la boca queda 4,3 cm bajo el centro
    public const float AltoFoto = 16.05f, Cm = AltoFoto / 31f, AnchoFoto = AltoFoto * 2400 / 1040;
    static readonly Vector4 Zona = new Vector4(880 / 2400f, 0, 660 / 2400f, 660 / 1040f);
    static readonly Vector3 CentroFoto = new Vector3(0, 2.2f, 0);
    public static readonly Vector3 BocaFoto = CentroFoto + Vector3.down * 4.3f * Cm;

    const int Celdas = 128;
    Material foto;
    Texture2D pintura;
    byte[] pinturaDatos;
    bool conFoto;
    float abre;
    Vector2 mejillas, vaiven; // mejillas: izquierda y derecha en la foto; vaiven: mandíbula, en fracción de la zona de la cara
    Vector3 gestoCabeza;
    // la tira de los ojos ocupa 460 x 160 puntos de la foto, desde (970, 370)
    static readonly Vector4 ZonaOjos = new Vector4(970 / 2400f, (1040 - 530) / 1040f, 460 / 2400f, 160 / 1040f);
    float parpadeo = 9, proximoParpadeo, cambioMirada, viveza = 1;
    bool doble;
    Vector2 mirada, miraA;
    Vector3 cabeza;

    bool TieneFoto => caso.foto != null;

    /// <summary>Muestra al paciente en vez de la boca modelada.</summary>
    void MostrarPaciente(bool si)
    {
        bool sinCara = si && !TieneFoto; // todavía no hay retrato: queda solo el fondo
        si &= TieneFoto;
        conFoto = si;
        paciente.gameObject.SetActive(si);
        luzBox.SetActive(si);
        if (enfoque != null) enfoque.active = !si && !EnCelular; // la foto ya trae su desenfoque
        interfaz.EnBox(si);
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (!EsDeLaFoto(r.transform)) r.forceRenderingOff = si || sinCara;
        if (!si) { manoGasa.gameObject.SetActive(false); manoVaso.gameObject.SetActive(false); return; }
        // en el pabellón el brazo va con bata; en el box dental, descubierto
        foreach (var m in new[] { manoGasa, manoVaso }) m.Find("Manga").GetComponent<Renderer>().sharedMaterial = caso.compleja ? materialManga : materialBrazo;
        if (foto == null)
        {
            foto = paciente.material;
            foto.SetVector("_Zona", Zona);
            foto.SetVector("_ZonaOjos", ZonaOjos);
            pintura = new Texture2D(Celdas, Celdas, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp };
            pinturaDatos = new byte[Celdas * Celdas];
            foto.SetTexture("_Yodo", pintura);
        }
        paciente.GetComponent<MeshFilter>().sharedMesh = caso.relieve;
        foto.SetTexture("_Foto", caso.foto);
        foto.SetTexture("_Abierta", caso.fotoAbierta);
        foto.SetTexture("_Inflada", caso.fotoInflada);
        foto.SetTexture("_Parpadeo", caso.fotoParpadeo);
        foto.SetTexture("_Flujo", caso.fotoFlujo);
        System.Array.Clear(pinturaDatos, 0, pinturaDatos.Length);
        SubirPintura();
        abre = 0; mejillas = vaiven = Vector2.zero; gestoCabeza = Vector3.zero;
        AcercarFoto(0);
    }

    bool EsDeLaFoto(Transform t)
    {
        if (t.IsChildOf(paciente.transform) || t.IsChildOf(vaso) || t.IsChildOf(campo) || t.IsChildOf(manoGasa) || t.IsChildOf(manoVaso)) return true;
        foreach (var h in herramientas) if (t.IsChildOf(h.modelo)) return true;
        return false;
    }

    void SubirPintura() { pintura.LoadRawTextureData(pinturaDatos); pintura.Apply(false); }

    void MoverPaciente()
    {
        if (!conFoto) return;
        float t = Time.time;
        // con la gasa o el vaso cerca se queda casi quieto, y al abrir la boca se detiene
        bool cerca = EnMano == (int)Instrumento.Gasa || vaso.gameObject.activeSelf && (vaso.position - BocaFoto).magnitude < 5;
        viveza = Mathf.MoveTowards(viveza, cerca ? 0.2f : 1, Time.deltaTime * 1.2f);
        float vive = viveza * (1 - Mathf.Clamp01(abre * 2));

        // mirada: salta de un punto a otro; a veces sigue al cursor, a veces mira al frente
        if (t > cambioMirada)
        {
            cambioMirada = t + Random.Range(1.1f, 3.2f);
            var antes = miraA;
            Vector2 c = new Vector2(puntero.Posicion.x / Screen.width, puntero.Posicion.y / Screen.height) * 2 - Vector2.one;
            miraA = Random.value < 0.45f ? Vector2.zero : Random.value < 0.6f ? Vector2.ClampMagnitude(c, 1) : new Vector2(Random.Range(-1f, 1f), Random.Range(-0.5f, 0.4f));
            // con los cambios grandes de mirada casi siempre se pestañea
            if ((miraA - antes).magnitude > 0.7f && parpadeo > 1.2f) proximoParpadeo = t;
        }
        mirada = Vector2.Lerp(mirada, miraA, 1 - Mathf.Exp(-Time.deltaTime * 28));
        var tiembla = new Vector2(Mathf.PerlinNoise(t * 1.7f, 3) - 0.5f, Mathf.PerlinNoise(7, t * 1.7f) - 0.5f) * 0.12f;

        // la cabeza acompaña a los ojos, más lento, y nunca queda del todo quieta
        var meta = new Vector3(
            miraA.x * 0.075f + (Mathf.PerlinNoise(t * 0.23f, 0) - 0.5f) * 0.11f,
            miraA.y * 0.035f + (Mathf.PerlinNoise(0, t * 0.27f) - 0.5f) * 0.06f,
            -miraA.x * 0.006f + (Mathf.PerlinNoise(t * 0.17f, 9) - 0.5f) * 0.030f);
        cabeza = Vector3.Lerp(cabeza, meta, 1 - Mathf.Exp(-Time.deltaTime * 2.6f));
        float aire = Mathf.Sin(t * 1.55f) * 0.5f + 0.5f; // unas 15 respiraciones por minuto
        foto.SetVector("_Cabeza", new Vector4(cabeza.x * vive + gestoCabeza.x, cabeza.y * vive + gestoCabeza.y, cabeza.z * vive + gestoCabeza.z, aire * aire * 0.16f * vive));
        var ve = (mirada + tiembla) * vive;
        foto.SetVector("_Mirada", new Vector4(ve.x * 9f / 2400, ve.y * 3.5f / 1040, 0, 0));
        foto.SetVector("_Gesto", new Vector4(Mathf.SmoothStep(0, 1, abre), 0, Parpado(t) * 4, 0));
        foto.SetVector("_Mejillas", new Vector4(mejillas.x, mejillas.y, vaiven.x, vaiven.y));
    }

    /// <summary>Párpado de 0 (abierto) a 1 (cerrado): baja rápido, se queda un instante y sube más lento.</summary>
    float Parpado(float t)
    {
        const float baja = 0.09f, cerrado = 0.045f, sube = 0.23f;
        parpadeo += Time.deltaTime;
        if (t >= proximoParpadeo && parpadeo > baja + cerrado + sube)
        {
            parpadeo = 0;
            // cada tanto pestañea dos veces seguidas
            doble = !doble && Random.value < 0.16f;
            proximoParpadeo = t + (doble ? 0.42f : Random.Range(2.4f, 6f));
        }
        if (parpadeo < baja) { float k = parpadeo / baja; return k * k * (3 - 2 * k); }
        if (parpadeo < baja + cerrado) return 1;
        float s = Mathf.Clamp01((parpadeo - baja - cerrado) / sube);
        return (1 - s) * (1 - s) * (1 + 0.6f * s);
    }

    // después de mover el instrumento y el vaso, para que la mano no se atrase
    void MoverManos()
    {
        if (!conFoto) return;
        bool gasa = EnMano == (int)Instrumento.Gasa, bebe = vaso.gameObject.activeSelf;
        if (manoGasa.gameObject.activeSelf != gasa) manoGasa.gameObject.SetActive(gasa);
        if (manoVaso.gameObject.activeSelf != bebe) manoVaso.gameObject.SetActive(bebe);
        if (gasa)
        {
            // los dedos toman la gasa y el brazo sale hacia abajo, a la derecha
            var dedos = new Vector3(0.6f, 0.5f, -0.6f).normalized;
            var brazo = Vector3.ProjectOnPlane(new Vector3(0.72f, -0.72f, -0.1f), dedos).normalized;
            manoGasa.SetPositionAndRotation(herramientas[(int)Instrumento.Gasa].modelo.position - Vector3.forward * 0.25f, Quaternion.LookRotation(Vector3.Cross(brazo, dedos), dedos));
        }
        // la muñeca acompaña solo en parte la inclinación del vaso
        if (bebe) manoVaso.SetPositionAndRotation(vaso.TransformPoint(0, 2.4f, 0), Quaternion.Slerp(Quaternion.identity, vaso.rotation, 0.6f) * Quaternion.Euler(0, 20, -14));
    }

    /// <summary>De 0 (se ve la cara completa) a 1 (la boca queda donde está la boca modelada).</summary>
    void AcercarFoto(float k)
    {
        float s = Mathf.Lerp(1, 2.3f, k);
        paciente.transform.localScale = new Vector3(AnchoFoto * s, AltoFoto * s, 1);
        paciente.transform.position = Vector3.Lerp(BocaFoto, new Vector3(0, 2, 0), k) - (BocaFoto - CentroFoto) * s;
    }

    IEnumerator AbrirBoca()
    {
        interfaz.Instruccion("El paciente abre la boca para comenzar.");
        for (float t = 0; t < 1; t += Time.deltaTime / 1.1f)
        {
            abre = Mathf.Clamp01(t * 1.8f);
            AcercarFoto(Mathf.SmoothStep(0, 1, t * 1.3f - 0.3f));
            yield return null;
        }
    }

    // ----- Piel: del centro hacia afuera
    const int Sectores = 12;
    const float AnchoLimpio = 2.4f; // cm alrededor de los labios

    /// <summary>Distancia al borde de los labios, en cm, y dirección, de 0 a 1.</summary>
    static float DesdeLabios(Vector2 cm, out float giro)
    {
        giro = Mathf.Repeat(Mathf.Atan2(cm.y, cm.x) / (2 * Mathf.PI), 1);
        return cm.magnitude - BordeLabios(giro);
    }
    static float BordeLabios(float giro)
    {
        float a = Mathf.Cos(giro * 2 * Mathf.PI) / 2.7f, b = Mathf.Sin(giro * 2 * Mathf.PI) / 1.2f;
        return 1 / Mathf.Sqrt(a * a + b * b);
    }
    /// <summary>Punto de la piel a cierta distancia del borde de los labios.</summary>
    public static Vector3 PuntoPiel(float giro, float cm)
    {
        float g = giro * 2 * Mathf.PI;
        return BocaFoto + new Vector3(Mathf.Cos(g), Mathf.Sin(g), 0) * (BordeLabios(giro) + cm) * Cm;
    }

    /// <summary>Centro de una celda de la pintura, en cm desde la boca.</summary>
    static Vector2 CeldaEnCm(int i)
    {
        float x = Zona.x + (i % Celdas + 0.5f) / Celdas * Zona.z, y = Zona.y + (i / Celdas + 0.5f) / Celdas * Zona.w;
        return new Vector2((x - 0.5f) * AnchoFoto, (y - 0.5f) * AltoFoto) / Cm + Vector2.up * 4.3f;
    }

    IEnumerator LimpiarPiel()
    {
        interfaz.Instruccion("Limpia la piel con povidona yodada. Parte junto a los labios y arrastra la gasa hacia afuera, en todas las direcciones.");
        int n = Celdas * Celdas;
        var sitio = new Vector2[n];
        var sector = new int[n];
        var veta = new float[n];
        var yodo = new float[n];
        int[] cuenta = new int[Sectores], limpio = new int[Sectores];
        var piel = caso.fotoPiel;
        for (int i = 0; i < n; i++)
        {
            var c = sitio[i] = CeldaEnCm(i);
            float es = piel.GetPixelBilinear((i % Celdas + 0.5f) / Celdas, (i / Celdas + 0.5f) / Celdas).r;
            veta[i] = es * Mathf.Clamp01(0.62f + 0.30f * Mathf.PerlinNoise(c.x * 0.6f + 20, c.y * 0.6f + 20) + 0.12f * Mathf.PerlinNoise(c.x * 2.6f + 9, c.y + 9));
            float r = DesdeLabios(c, out float g);
            sector[i] = es > 0.5f && r > 0.1f && r < AnchoLimpio ? Mathf.Min(Sectores - 1, (int)(g * Sectores)) : -1;
            if (sector[i] >= 0) cuenta[sector[i]]++;
        }
        Tenir(Instrumento.Gasa, new Color(0.96f, 0.70f, 0.42f));
        Elegir((int)Instrumento.Gasa);

        int falta = 2;
        Ensenar(Gesto.Recorrer, () => { float g = (falta + 0.5f) / Sectores; return new[] { EnPantalla(PuntoPiel(g, 0.2f)), EnPantalla(PuntoPiel(g, AnchoLimpio)) }; });
        var plano = new Plane(Vector3.back, BocaFoto);
        float mas = 0, avance = 0;
        bool frota = false;
        while (avance < 0.9f)
        {
            var rayo = camara.ScreenPointToRay(puntero.Posicion);
            plano.Raycast(rayo, out float lejos);
            var toque = rayo.GetPoint(lejos);
            Vector2 cm = (toque - BocaFoto) / Cm;
            float r = DesdeLabios(cm, out _);
            bool toca = r < 6;
            if (Clic)
            {
                frota = r < 1.3f;
                mas = r;
                if (toca && !frota) Fallo("Empieza junto a los labios y avanza hacia afuera", 2, 0);
            }
            if (!Presiona || !toca) frota = false;
            if (frota && r < mas - 0.9f) { frota = false; Fallo("Siempre hacia afuera: volver arrastra gérmenes a la boca", 2, 0); }
            mas = Mathf.Max(mas, r);
            puntaFija = usando = frota;
            if (frota) punta = toque + Vector3.back * 0.3f;
            if (frota && puntero.Movimiento.sqrMagnitude > 0.05f)
            {
                bool cambio = false;
                for (int i = 0; i < n; i++)
                {
                    float d = (sitio[i] - cm).sqrMagnitude;
                    if (d > 1.7f) continue;
                    float nuevo = Mathf.Clamp01((1.7f - d) * 1.6f);
                    if (nuevo <= yodo[i]) continue;
                    if (yodo[i] < 0.5f && nuevo >= 0.5f && sector[i] >= 0) limpio[sector[i]]++;
                    yodo[i] = nuevo;
                    pinturaDatos[i] = (byte)(255 * nuevo * veta[i]);
                    cambio = true;
                }
                if (cambio) SubirPintura();
            }
            avance = 0;
            float peor = 2;
            for (int s = 0; s < Sectores; s++)
            {
                float k = cuenta[s] == 0 ? 1 : Mathf.Clamp01(limpio[s] / (0.85f * cuenta[s]));
                avance += k / Sectores;
                if (k < peor && !frota) { peor = k; falta = s; }
            }
            Avance(0.3f + 0.3f * avance / 0.9f);
            yield return null;
        }
        // la zona queda pareja
        for (float t = 0; t < 1; t += Time.deltaTime / 0.4f) yield return null;
        for (int i = 0; i < n; i++)
        {
            float parejo = Mathf.Clamp01((AnchoLimpio + 0.3f - DesdeLabios(sitio[i], out _)) / 0.5f);
            pinturaDatos[i] = (byte)(255 * Mathf.Max(yodo[i], parejo) * veta[i]);
        }
        SubirPintura();
        puntaFija = false;
        ApagarUso();
        Elegir(-1);
        Tenir(Instrumento.Gasa, Color.white);
        Logro("Piel desinfectada");
        while (puntero.Ocupado) yield return null;
    }
}
