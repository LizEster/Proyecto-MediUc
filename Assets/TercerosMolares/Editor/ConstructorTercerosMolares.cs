using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static Modelador;
using Object = UnityEngine.Object;

/// <summary>
/// Genera los modelos, materiales, radiografías y la escena de terceros molares.
/// Menú: MediUc > Reconstruir escena de terceros molares.
/// </summary>
public static class ConstructorTercerosMolares
{
    const string Escena = "Assets/Scenes/Escena Terceros Molares.unity";
    const string Base = "Assets/TercerosMolares/";
    const string Generado = Base + "Generado/";
    const string NombreRaiz = "Terceros Molares";

    static ModelosBoca modelos;
    static Shader tejido;

    [MenuItem("MediUc/Reconstruir escena de terceros molares")]
    static void DesdeMenu()
    {
        if (!EditorUtility.DisplayDialog("Reconstruir escena",
            "Se volverán a crear los modelos y todo lo que está dentro del objeto \"" + NombreRaiz + "\". Los cambios que hayas hecho ahí se perderán.",
            "Reconstruir", "Cancelar")) return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Construir();
    }

    public static void Construir()
    {
        Directory.CreateDirectory(Generado);
        AssetDatabase.Refresh();
        tejido = AssetDatabase.LoadAssetAtPath<Shader>(Base + "Shaders/Tejido.shader");
        AssetDatabase.DeleteAsset(Generado + "Modelos.asset");
        modelos = ScriptableObject.CreateInstance<ModelosBoca>();
        AssetDatabase.CreateAsset(modelos, Generado + "Modelos.asset");

        var escena = EditorSceneManager.OpenScene(Escena);
        foreach (var g in escena.GetRootGameObjects()) if (g.name == NombreRaiz) Object.DestroyImmediate(g);
        var raiz = new GameObject(NombreRaiz).transform;
        var juego = raiz.gameObject.AddComponent<JuegoTercerosMolares>();

        Boca(raiz, juego);
        Casos(raiz, juego);
        Instrumentos(raiz, juego);
        LucesYCamara(escena, raiz, juego);
        Interfaz(raiz, juego);

        // en el editor se ve el caso complejo
        for (int i = 0; i < juego.casos.Length; i++) juego.casos[i].raiz.SetActive(i == 1);

        modelos.cantidad = AssetDatabase.LoadAllAssetsAtPath(Generado + "Modelos.asset").Length - 1;
        EditorUtility.SetDirty(modelos);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
        Debug.Log("Escena de terceros molares lista: " + modelos.cantidad + " mallas");
    }

    // ---------- Ayudas ----------
    static Mesh Guardar(Mesh m) { AssetDatabase.AddObjectToAsset(m, modelos); return m; }

    static T GuardarArchivo<T>(T nuevo, string archivo) where T : Object
    {
        string ruta = Generado + archivo;
        var viejo = AssetDatabase.LoadAssetAtPath<T>(ruta);
        if (viejo == null) { AssetDatabase.CreateAsset(nuevo, ruta); return nuevo; }
        EditorUtility.CopySerialized(nuevo, viejo);
        EditorUtility.SetDirty(viejo);
        return viejo;
    }

    static Material Tejido(string nombre, float brillo, float relieve, float escala, Color interior, float translucido, float venas = 0, float sangre = 1, float resalte = 0)
    {
        var m = new Material(tejido) { name = nombre };
        m.SetFloat("_Suavidad", brillo); m.SetFloat("_Relieve", relieve); m.SetFloat("_Escala", escala);
        m.SetColor("_Interior", interior); m.SetFloat("_Translucidez", translucido); m.SetFloat("_Venas", venas); m.SetFloat("_RecibeSangre", sangre);
        return GuardarArchivo(m, nombre + ".mat");
    }

    static Material Liso(string nombre, Color color, float metal, float brillo)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = nombre };
        m.SetColor("_BaseColor", color); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", brillo);
        return GuardarArchivo(m, nombre + ".mat");
    }

    static GameObject Objeto(string nombre, Transform padre, Mesh malla, Material material)
    {
        var g = new GameObject(nombre, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(padre, false);
        g.GetComponent<MeshFilter>().sharedMesh = malla;
        g.GetComponent<MeshRenderer>().sharedMaterial = material;
        return g;
    }

    static Transform Grupo(string nombre, Transform padre)
    {
        var t = new GameObject(nombre).transform;
        t.SetParent(padre, false);
        return t;
    }

    static Color Mezcla(Color a, Color b, float t) => Color.Lerp(a, b, t);

    static void Caja(Anatomia.Diente d, out Vector3 min, out Vector3 max, bool local)
    {
        min = Vector3.one * 1e9f; max = -min;
        for (int i = 0; i < 8; i++)
        {
            var q = new Vector3((i & 1) == 0 ? -d.md * 0.62f : d.md * 0.72f, (i & 2) == 0 ? -d.raiz - 1.5f : d.h * 1.12f, (i & 4) == 0 ? -d.bl * 0.62f : d.bl * 0.62f);
            if (!local) q = d.AMundo(q);
            min = Vector3.Min(min, q); max = Vector3.Max(max, q);
        }
    }

    // ---------- Encía ----------
    static readonly Color EnciaClara = new Color(0.83f, 0.52f, 0.49f), EnciaMargen = new Color(0.78f, 0.40f, 0.39f);
    static readonly Color MucosaRoja = new Color(0.70f, 0.30f, 0.29f), Carne = new Color(0.50f, 0.075f, 0.07f), CarneClara = new Color(0.66f, 0.20f, 0.16f);

    static Color ColorMucosa(Vector3 p)
    {
        var k = Mezcla(new Color(0.80f, 0.44f, 0.41f), new Color(0.80f, 0.42f, 0.39f), Anatomia.Paso(35, 85, p.z));
        // la pared del fondo es más clara y con manchas
        k = Mezcla(k, new Color(0.74f, 0.40f, 0.36f) * (1 + 0.25f * Anatomia.Fbm(p * 0.5f)), Anatomia.Paso(92, 101, p.z));
        k = Mezcla(k, new Color(0.84f, 0.55f, 0.52f), Anatomia.Paso(38, 50, p.y) * 0.6f) * (1 + 0.12f * Anatomia.Fbm(p * 0.15f));
        // algo de luz alcanza a llegar al centro de la pared del fondo; abajo y a los lados se pierde
        float penumbra = Mathf.Max(Anatomia.Paso(24, 4, p.y), Anatomia.Paso(5, 17, Mathf.Abs(p.x)));
        var fondo = Mezcla(new Color(0.62f, 0.27f, 0.24f), new Color(0.31f, 0.065f, 0.058f), penumbra) * (1 + 0.3f * Anatomia.Fbm(p * 0.35f));
        return Mezcla(k, fondo, Garganta(p));
    }

    /// <summary>0 en la boca, 1 donde la garganta se pierde en la sombra: detrás de los arcos y hacia abajo, detrás de la lengua.</summary>
    static float Garganta(Vector3 p)
    {
        float hondo = p.z + 0.35f * Mathf.Clamp(16 - p.y, 0, 30) + 1.5f * Anatomia.Ruido(p * 0.12f);
        return 0.96f * Anatomia.Paso(80, 101, hondo) * (1 - Anatomia.Paso(20, 31, Mathf.Abs(p.x)));
    }

    /// <summary>Encía de abajo: hacia los bordes toma el color de la mucosa.</summary>
    static Color ColorEnciaInferior(Vector3 p, float profundidad, float y)
    {
        var c = ColorEncia(p, profundidad, y);
        return profundidad > 0.18f ? c : Mezcla(ColorMucosa(p), c, Anatomia.Paso(0.5f, 0.97f, Anatomia.Territorio(p)));
    }

    static Color ColorEncia(Vector3 p, float profundidad, float y)
    {
        var c = Mezcla(MucosaRoja, EnciaClara, Anatomia.Paso(-9, -4.5f, y + Anatomia.Ruido(p * 0.3f)));
        c = Mezcla(c, EnciaMargen, Anatomia.Paso(0.2f, 1.6f, y) * 0.7f);
        c *= 1 + 0.10f * Anatomia.Fbm(p * 0.35f);
        if (profundidad > 0.18f)
            c = Mezcla(c, Mezcla(Carne, CarneClara, 0.5f + 0.5f * Anatomia.Ruido(p * 1.6f)), Anatomia.Paso(0.18f, 0.5f, profundidad));
        return c;
    }

    const float CeldaEncia = 0.45f;

    static void Boca(Transform raiz, JuegoTercerosMolares juego)
    {
        var boca = Grupo("Boca", raiz);
        var superior = Grupo("Boca superior", boca);
        juego.bocaSuperior = superior.gameObject;

        var encia = Tejido("Encia", 0.66f, 0.24f, 1.5f, new Color(1f, 0.34f, 0.28f), 0.8f, 0.18f);
        var mucosa = Tejido("Mucosa", 0.66f, 0.24f, 1.5f, new Color(1f, 0.34f, 0.28f), 0.8f, 0.18f);
        var lengua = Tejido("Lengua", 0.48f, 0.55f, 3.4f, new Color(1f, 0.28f, 0.22f), 0.7f);
        var esmalte = Tejido("Diente", 0.90f, 0.05f, 1.2f, new Color(1f, 0.78f, 0.52f), 0.42f, 0, 0.8f);
        var piel = Tejido("Piel", 0.42f, 0.42f, 2.3f, new Color(1f, 0.35f, 0.22f), 0.6f, 0, 0);
        var tela = Tejido("Campo esteril", 0.18f, 0.5f, 3.2f, new Color(0.5f, 0.8f, 0.8f), 0.15f, 0, 0);
        var metal = Liso("Acero", new Color(0.80f, 0.81f, 0.83f), 1, 0.86f);
        var plastico = Liso("Plastico", new Color(0.86f, 0.90f, 0.92f), 0, 0.8f);

        // Encía inferior compartida: lado derecho y frente
        Func<Vector3, float> inf = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, null, 0, p, Anatomia.Rama);
        Func<Vector3, float> infLuz = p => inf(p) - Anatomia.Hundido(p);
        Func<Vector3, float> infConDientes = p => Mathf.Min(Mathf.Min(inf(p), Anatomia.MucosaVisible(p)), Anatomia.Proximo(Anatomia.Abajo, p));
        Func<Vector3, Vector3, Color> color = (p, n) => ColorEnciaInferior(p, 0, p.y);
        const float c = CeldaEncia;
        Objeto("Encía inferior derecha", boca, Guardar(Malla("Encia inferior derecha", inf, new Vector3(-43 * c * 2, -26, -12), new Vector3(0, 24, 95), c, color, infConDientes, luz: infLuz)), encia).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; // queda al otro lado de la lengua: no le da sombra a nada
        Objeto("Encía inferior frente", boca, Guardar(Malla("Encia inferior frente", inf, new Vector3(-c, -26, -12), new Vector3(43 * c * 2, 24, 49 * c), c, color, infConDientes, luz: infLuz)), encia);

        // Dientes
        var abajo = Grupo("Dientes inferiores", boca);
        foreach (var d in Anatomia.Abajo) DienteEn(abajo, d, esmalte, inf);

        // Boca superior: mismas formas, volteadas
        Func<Vector3, float> sup = p => Anatomia.Encia(Anatomia.Superior, Anatomia.Arriba, null, 0, Anatomia.ASuperior(p), 0);
        Objeto("Encía superior", superior, Guardar(Malla("Encia superior", sup, new Vector3(-46, 18, -14), new Vector3(46, 74, 92), 0.75f,
            (p, n) => ColorEncia(p, 0, Anatomia.ASuperior(p).y), p => Mathf.Min(sup(p), Anatomia.Proximo(Anatomia.Arriba, Anatomia.ASuperior(p))))), encia);
        var arriba = Grupo("Dientes superiores", superior);
        foreach (var d in Anatomia.Arriba)
        {
            Caja(d, out var a, out var b, false);
            // límites en el mundo: se invierte la transformación superior
            Vector3 min = Vector3.one * 1e9f, max = -min;
            for (int i = 0; i < 8; i++)
            {
                var w = DeSuperior(new Vector3((i & 1) == 0 ? a.x : b.x, (i & 2) == 0 ? -5 : b.y, (i & 4) == 0 ? a.z : b.z));
                min = Vector3.Min(min, w); max = Vector3.Max(max, w);
            }
            Objeto("Diente", arriba, Guardar(Malla("Diente superior", p => d.Dist(Anatomia.ASuperior(p)), min, max, 0.36f,
                (p, n) => d.Color(Anatomia.ASuperior(p), n), p => Mathf.Min(d.Dist(Anatomia.ASuperior(p)), sup(p)), default, 0.8f, p => Anatomia.Pulido(d, d.ALocal(Anatomia.ASuperior(p))))), esmalte);
        }

        // Paredes de la boca, en dos mitades para poder ocultar el paladar
        Func<Vector3, Vector3, Color> cm = (p, n) => ColorMucosa(p);
        const float cb = 0.9f;
        // de cerca se oculta lo de arriba: a los lados se corta bajo la tela, y al fondo más alto para que no se vea hueco
        Func<Vector3, float> division = p => 19.5f + 17.5f * Anatomia.Paso(58, 76, p.z);
        // las dos mallas se cruzan en diagonal: cada una se hunde un poco antes de terminar y la unión no se nota
        Func<Vector3, float> cruce = p => Anatomia.Paso(-3, 0.8f, p.y - division(p));
        var mejillas = Objeto("Mejillas y piso", boca, Guardar(Malla("Mejillas y piso", p => Anatomia.Max(Anatomia.MucosaVisible(p) + 0.8f * cruce(p), p.y - division(p) - 1.2f, 1), new Vector3(-60, -30, -14), new Vector3(60, 43 * cb, 112), cb, cm, Anatomia.Tejidos, pulido: p => 1 - 0.8f * Garganta(p), luz: p => Anatomia.Max(Anatomia.Tejidos(p), p.y - division(p) - 0.6f, 2))), mucosa);
        var paladar = Objeto("Paladar", superior, Guardar(Malla("Paladar", p => Mathf.Max(Anatomia.MucosaVisible(p) + 0.8f * (1 - cruce(p)), division(p) - 3.4f - p.y), new Vector3(-60, 18 * cb, -14), new Vector3(60, 66, 112), cb, cm, Anatomia.Tejidos, pulido: p => 1 - 0.8f * Garganta(p), luz: Anatomia.Tejidos)), mucosa);

        Objeto("Lengua", boca, Guardar(Malla("Lengua", Anatomia.Lengua, new Vector3(-28, -22, 4), new Vector3(16, 18, 90), 0.5f, (p, n) =>
        {
            var k = Mezcla(new Color(0.74f, 0.36f, 0.36f), new Color(0.85f, 0.56f, 0.53f), Anatomia.Paso(0.1f, 0.9f, n.y) * (0.6f + 0.4f * Anatomia.Fbm(p * 0.5f)));
            k *= 1 + 0.18f * Mathf.Pow(Mathf.Clamp01(Anatomia.Ruido(p * 1.5f)), 2);
            return Mezcla(k, new Color(0.10f, 0.015f, 0.015f), 0.85f * Anatomia.Paso(62, 86, p.z)); // la base baja hacia la garganta
        })), lengua);

        var labio = Tejido("Labio", 0.46f, 0.20f, 2.2f, new Color(1f, 0.42f, 0.38f), 0.6f, 0, 0);
        var labios = Objeto("Labios", boca, Guardar(Malla("Labios", Anatomia.Labio, new Vector3(-37, -12, -17), new Vector3(42, 60, 6), 0.5f, (p, n) => Anatomia.ColorLabio(p), Anatomia.Labios)), labio);
        var caraPiel = Objeto("Piel", boca, Guardar(Malla("Piel", Anatomia.Piel, new Vector3(-62, -40, -18), new Vector3(62, 82, 14), 0.8f, (p, n) => Anatomia.ColorPiel(p), Anatomia.Labios)), piel);

        // Preparación: el paciente de frente, vaso de colutorio y mesa
        juego.piel = caraPiel.GetComponent<MeshFilter>();
        var colutorio = Liso("Colutorio", new Color(0.86f, 0.24f, 0.40f), 0, 0.95f);
        juego.vaso = Grupo("Vaso de colutorio", boca);
        Objeto("Vaso", juego.vaso, Guardar(new Pieza().Unir(40, true, S(0, 15), S(1, 16), S(44, 20), S(45, 20.4f), S(46, 20), S(45, 19), S(41, 18.6f)).Malla("Vaso")), Tejido("Vaso", 0.72f, 0, 1, new Color(0.9f, 0.95f, 1f), 0.8f, 0, 0));
        Objeto("Líquido", juego.vaso, Guardar(new Pieza().Unir(40, true, S(38, 18.2f), S(41.6f, 18.8f)).Malla("Liquido del vaso")), colutorio);
        juego.vaso.gameObject.SetActive(false);
        PacienteEnElSillon(raiz, juego);
        MesaDeInstrumental(raiz, juego, tela, metal);

        var campo = Objeto("Campo estéril", boca, Guardar(Tela("Campo esteril", new Vector3(0, 22, -9), 51, 49, 230)), tela);

        // De cerca, sin el paladar, la mejilla sigue hacia fuera como si estuviera separada: alrededor de la herida solo se ve boca
        juego.campoCercano = Grupo("Boca de cerca", boca).gameObject;
        juego.paredes = mejillas;
        juego.carneDeCerca = Grupo("Mejilla", juego.campoCercano.transform).gameObject;
        Func<Vector3, float> borde = p =>
        {
            // de la altura del corte sube apenas hacia fuera, con pliegues anchos
            float fuera = Mathf.Max(0, Anatomia.Cavidad(new Vector3(p.x, 18, p.z)));
            float ancho = Anatomia.Paso(0, 26, fuera);
            float y = 19.5f + 17.5f * Anatomia.Paso(58 - 26 * ancho, 76 + 14 * ancho, p.z) - 7 * Anatomia.Paso(4, -10, p.z);
            // por delante y hacia el lado baja, para dejar pasar el mango de los instrumentos
            float baja = Anatomia.Paso(76, 56, p.z);
            y += Mathf.Lerp(0.07f * fuera, -9 - 11 * (1 - Mathf.Exp(-fuera * 0.045f)), baja);
            return y + ancho * (1.8f * Anatomia.Ruido(new Vector3(p.x, 0, p.z) * 0.045f) + 0.7f * Anatomia.Ruido(new Vector3(p.x, 7, p.z) * 0.11f));
        };
        Func<Vector3, float> corte = p => division(p) - 9 * Anatomia.Paso(76, 56, p.z);
        Func<Vector3, float> hoja = p => Anatomia.Max(0.85f * (p.y - borde(p)), 1.2f - Anatomia.Cavidad(p), 3);
        Func<Vector3, float> carne = p => Mathf.Min(Anatomia.Max(Anatomia.MucosaVisible(p), p.y - corte(p) - 0.6f, 2), hoja(p));
        Func<Vector3, float> carneLuz = p => Anatomia.Min(Anatomia.Max(Anatomia.Tejidos(p), p.y - corte(p) - 0.6f, 2), hoja(p), 1.5f);
        Func<Vector3, Vector3, Color> colorCarne = (p, n) => ColorMucosa(p) * Mathf.Lerp(1, 0.5f, Anatomia.Paso(3, 45, Anatomia.Cavidad(p)));
        // hacia fuera queda cerca de la lámpara: menos brillo, para que la vista se vaya a la herida
        Func<Vector3, float> mate = p => (1 - 0.75f * Anatomia.Paso(3, 30, Anatomia.Cavidad(p))) * (1 - 0.8f * Garganta(p));
        Objeto("Mejilla separada", juego.carneDeCerca.transform, Guardar(Malla("Mejilla separada", carne, new Vector3(-60, -30, -14), new Vector3(60, 52 * cb, 112), cb, colorCarne, carneLuz, pulido: mate, luz: carneLuz)), mucosa);
        // más lejos basta con una malla gruesa
        Func<Vector3, float> lejos = p => Mathf.Max(p.y - borde(p) + 0.15f, Mathf.Min(57 - Mathf.Abs(p.x), 60 - Mathf.Abs(p.z - 49)));
        Objeto("Mejilla lejana", juego.carneDeCerca.transform, Guardar(Malla("Mejilla lejana", lejos, new Vector3(-150, -12, -70), new Vector3(150, 62, 190), 3, colorCarne, p => p.y - borde(p), pulido: mate, luz: p => p.y - borde(p))), mucosa).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

        // Tela que rodea la boca mientras la cámara se acerca; al llegar se retira hacia los lados
        juego.telaCercana = Objeto("Campo cercano", juego.campoCercano.transform, Guardar(Tela("Campo cercano", Vector3.zero, 40, 58, 170)), tela).transform;
        juego.telaCercana.SetPositionAndRotation(new Vector3(0, 2.3f, 3.4f), Quaternion.Euler(90, 0, 0));
        juego.campoCercano.SetActive(false);

        // Separador de mejilla (solo en la vista general, de cerca taparía el campo) y aspiración
        var separador = Objeto("Separador de mejilla", superior, Guardar(new Pieza().Unir(28, false, Suave(9,
            // la hoja aparta la mejilla por dentro, sale por la comisura y se dobla por delante del labio
            S(42, 3, 42, 0.25f, 3), S(41.5f, 6, 37, 0.6f, 4.4f), S(38.5f, 13, 25, 0.7f, 4.8f), S(32.5f, 18.5f, 13, 0.7f, 4.8f), S(28.6f, 20, 4, 0.7f, 4.8f),
            S(28, 20, -5, 0.7f, 4.8f), S(30.5f, 19.5f, -14, 0.7f, 4.8f), S(40, 17.5f, -21, 0.7f, 5), S(60, 12, -29, 0.7f, 5.4f), S(90, 3, -43, 0.8f, 6), S(130, -12, -64, 0.8f, 6), S(210, -52, -108, 0.8f, 6))).Malla("Separador")), metal);
        var aspiracion = Objeto("Aspiración", boca, Guardar(new Pieza().Unir(20, false, Suave(8,
            // la punta queda entre la mejilla y las muelas, sin tocar los dientes
            S(-36.5f, 6, 39, 1.6f, 1.6f), S(-36, 9, 31, 1.9f, 1.9f), S(-32.5f, 13, 19, 1.9f, 1.9f), S(-27, 16, 7, 1.9f, 1.9f), S(-23.3f, 17, -3, 1.9f, 1.9f), S(-24.5f, 15.5f, -14, 1.9f, 1.9f), S(-34, 7, -27, 1.9f, 1.9f),
            S(-52, -14, -40, 2.4f, 2.4f), S(-74, -46, -48, 2.4f, 2.4f), S(-110, -110, -60, 2.4f, 2.4f))).Malla("Aspiracion")), plastico);

        juego.campo = campo.transform;
        juego.separadores = new[] { separador, aspiracion };

        // Mordida: se mira de lado, con la mejilla separada, así que se quita todo lo que taparía las muelas
        juego.fueraDeLaBoca = new[] { labios, caraPiel, campo };
        juego.ocultarAlMorder = new[] { mejillas, paladar, labios, caraPiel, campo, separador, aspiracion, juego.campoCercano };
        juego.escenaMordida = Grupo("Mordida", boca).gameObject;
        Objeto("Fondo de la boca", juego.escenaMordida.transform, Guardar(Malla("Fondo de la boca",
            // se abre en curva, sin caras planas
            p => Anatomia.Max(Anatomia.MucosaVisible(p), 0.6f * (p.x - 13 - 1.3f * Mathf.Max(0, p.z - 70) - 20 * Anatomia.Paso(56, 76, p.z) * (1 - Anatomia.Paso(-6, 16, p.y))) + 1.2f * Anatomia.Ruido(p * 0.12f), 6), new Vector3(-60, -30, -14), new Vector3(60, 66, 112), 1.3f, cm)), mucosa);
        // los mismos labios, estirados hacia el lado
        juego.labiosMordida = Grupo("Labios separados", juego.escenaMordida.transform);
        juego.labiosMordida.position = new Vector3(62, 11, 12) * Escala;
        juego.labiosMordida.rotation = Quaternion.LookRotation(new Vector3(-78, 0, 47));
        foreach (var o in new[] { labios, caraPiel, campo })
        {
            var copia = Objeto(o.name, juego.labiosMordida, o.GetComponent<MeshFilter>().sharedMesh, o.GetComponent<MeshRenderer>().sharedMaterial);
            copia.transform.localPosition = -Anatomia.CentroLabios * Escala;
        }
        juego.escenaMordida.SetActive(false);
        juego.articulacion = Grupo("Articulación", raiz);
        juego.articulacion.position = Anatomia.Articulacion * Escala;
        juego.gradosMordida = Anatomia.Apertura - Anatomia.Mordida;
    }

    /// <summary>Mesa auxiliar, lejos de la boca: se ve solo mientras se ordena el instrumental.</summary>
    static void MesaDeInstrumental(Transform raiz, JuegoTercerosMolares juego, Material tela, Material metal)
    {
        var mesa = Grupo("Mesa de instrumental", raiz);
        mesa.position = new Vector3(0, -60, 0);
        juego.mesa = mesa.gameObject;
        const float X = 185, Z = 108;
        Objeto("Bandeja de acero", mesa, Guardar(Malla("Bandeja de acero", p => Mathf.Max(Anatomia.Caja(p + Vector3.up * 5, new Vector3(X + 8, 5, Z + 8), 4), -Anatomia.Caja(p - Vector3.up * 3, new Vector3(X, 5, Z), 3)),
            new Vector3(-X - 12, -12, -Z - 12), new Vector3(X + 12, 3, Z + 12), 2.6f, (p, n) => Color.white)), Liso("Acero de la mesa", new Color(0.50f, 0.52f, 0.55f), 1, 0.48f));
        // paño con dobleces marcados, como recién desplegado
        const int A = 150, B = 96;
        var v = new Vector3[A * B]; var mm = new Vector3[A * B]; var col = new Color32[A * B]; var t = new List<int>();
        for (int j = 0; j < B; j++)
        for (int i = 0; i < A; i++)
        {
            float x = Mathf.Lerp(-X - 14, X + 14, i / (A - 1f)), z = Mathf.Lerp(-Z - 14, Z + 14, j / (B - 1f));
            float cae = Mathf.Max(0, Mathf.Abs(x) - X - 6) + Mathf.Max(0, Mathf.Abs(z) - Z - 6);
            float doblez = Mathf.Exp(-Mathf.Abs(Mathf.Repeat(x + 62, 124) - 62) / 2.5f) + Mathf.Exp(-Mathf.Abs(z) / 2.5f);
            var p = new Vector3(x, 1.6f + 1.1f * doblez + 1.3f * Anatomia.Fbm(new Vector3(x, 0, z) * 0.02f) - cae * 0.9f, z);
            int k = j * A + i;
            v[k] = p * Escala; mm[k] = p;
            float s = 0.95f + 0.10f * Anatomia.Fbm(p * 0.05f);
            Color c = new Color(0.10f * s, 0.42f * s, 0.47f * s).linear; c.a = 1; col[k] = c;
            if (i == A - 1 || j == B - 1) continue;
            t.AddRange(new[] { k, k + A, k + A + 1, k, k + A + 1, k + 1 });
        }
        var malla = new Mesh { name = "Paño de la mesa", vertices = v, colors32 = col };
        malla.SetUVs(0, mm); malla.SetTriangles(t, 0); malla.RecalculateNormals(); malla.RecalculateBounds();
        juego.panoMesa = Objeto("Paño estéril", mesa, Guardar(malla), tela).transform;
        var luz = Grupo("Luz de la mesa", mesa).gameObject.AddComponent<Light>();
        luz.type = LightType.Spot;
        luz.transform.localPosition = new Vector3(-9, 32, 10);
        luz.transform.rotation = Quaternion.LookRotation(new Vector3(9, -32, -10));
        luz.spotAngle = 75; luz.innerSpotAngle = 40; luz.range = 70; luz.intensity = 850; luz.color = new Color(1f, 0.97f, 0.92f);
        luz.shadows = LightShadows.Soft; luz.shadowStrength = 0.75f;
        juego.mesa.SetActive(false);
    }

    static void PacienteEnElSillon(Transform raiz, JuegoTercerosMolares juego)
    {
        var m = GuardarArchivo(new Material(Shader.Find("MediUc/Paciente")) { name = "Paciente" }, "Paciente.mat");
        var hoja = new Mesh { name = "Foto del paciente", vertices = new[] { new Vector3(-0.5f, -0.5f), new Vector3(0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 } };
        hoja.RecalculateNormals(); hoja.RecalculateBounds();
        juego.paciente = Objeto("Paciente en el sillón", raiz, Guardar(hoja), m).GetComponent<MeshRenderer>();
        juego.paciente.shadowCastingMode = ShadowCastingMode.Off;
        juego.paciente.gameObject.SetActive(false);

        var guante = DeGuante("Guante", new Color(0.24f, 0.50f, 0.86f), 1);
        juego.materialManga = DeGuante("Manga", new Color(0.36f, 0.66f, 0.76f), 0.12f);
        juego.materialBrazo = DeGuante("Brazo", new Color(0.80f, 0.58f, 0.46f), 0.25f);
        juego.manoGasa = Mano("Mano con gasa", raiz, guante, juego.materialManga, 1);
        juego.manoVaso = Mano("Mano con vaso", raiz, guante, juego.materialManga, -1);
    }

    static Material DeGuante(string nombre, Color color, float brillo)
    {
        var m = new Material(Shader.Find("MediUc/Guante")) { name = nombre };
        m.SetColor("_Color", color); m.SetFloat("_Brillo", brillo);
        return GuardarArchivo(m, nombre + ".mat");
    }

    /// <summary>Copia de la malla con la sombra de contacto (entre los dedos, bajo la palma) guardada en los vértices.</summary>
    static Mesh ConSombra(Mesh original)
    {
        const int Rayos = 36; const float Lejos = 1.6f;
        var m = Object.Instantiate(original); m.name = original.name;
        var v = m.vertices; var n = m.normals; var t = m.triangles;
        var col = new Color[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            var o = v[i] + n[i] * 0.03f;
            // solo los triángulos cercanos
            var cerca = new List<int>();
            for (int k = 0; k < t.Length; k += 3) if (((v[t[k]] + v[t[k + 1]] + v[t[k + 2]]) / 3 - o).sqrMagnitude < (Lejos + 0.5f) * (Lejos + 0.5f)) cerca.Add(k);
            float libre = 0, total = 0;
            for (int r = 0; r < Rayos; r++)
            {
                float y = 1 - (r + 0.5f) / Rayos * 2, g = r * 2.39996f, s = Mathf.Sqrt(1 - y * y);
                var d = new Vector3(Mathf.Cos(g) * s, y, Mathf.Sin(g) * s);
                float peso = Vector3.Dot(d, n[i]);
                if (peso < 0.08f) continue;
                total += peso;
                float choca = Lejos;
                foreach (int k in cerca) { float c = Corta(o, d, v[t[k]], v[t[k + 1]], v[t[k + 2]]); if (c < choca) choca = c; }
                libre += peso * choca / Lejos;
            }
            float ao = total > 0 ? libre / total : 1;
            col[i] = new Color(ao, ao, ao, 1);
        }
        m.colors = col;
        return m;
    }
    static float Corta(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 e = b - a, f = c - a, p = Vector3.Cross(d, f);
        float det = Vector3.Dot(e, p);
        if (Mathf.Abs(det) < 1e-9f) return 99;
        var s = o - a; float u = Vector3.Dot(s, p) / det;
        if (u < 0 || u > 1) return 99;
        var q = Vector3.Cross(s, e); float w = Vector3.Dot(d, q) / det;
        if (w < 0 || u + w > 1) return 99;
        float x = Vector3.Dot(f, q) / det;
        return x > 0.01f ? x : 99;
    }

    static Transform Mano(string nombre, Transform raiz, Material guante, Material manga, int lado)
    {
        string ruta = Base + "Personas/Manos/" + nombre + ".obj";
        var imp = (ModelImporter)AssetImporter.GetAtPath(ruta);
        imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.importAnimation = false; imp.isReadable = false;
        imp.SaveAndReimport();
        var g = Grupo(nombre, raiz);
        foreach (var m in AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Mesh>())
            Objeto(m.name, g, Guardar(ConSombra(m)), m.name == "Manga" ? manga : guante).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        if (g.Find("Manga") == null || g.Find("Mano") == null) throw new System.Exception("Faltan las mallas Mano y Manga en " + ruta);
        // las manos miden lo mismo que en la foto: 1 cm de la foto son "Cm" unidades
        g.localScale = new Vector3(lado, 1, 1) * JuegoTercerosMolares.Cm;
        g.gameObject.SetActive(false);
        return g;
    }

    /// <summary>Fotos hechas en Blender a partir de los modelos 3D de los pacientes.</summary>
    static Texture2D Foto(string nombre, bool datos = false)
    {
        string ruta = Base + "Personas/" + nombre + (datos ? ".png" : ".jpg");
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.mipmapEnabled = false; imp.npotScale = TextureImporterNPOTScale.None; imp.wrapMode = TextureWrapMode.Clamp;
        imp.maxTextureSize = 4096; imp.sRGBTexture = !datos; imp.isReadable = datos;
        imp.textureCompression = datos ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    static Texture2D Figura(string ruta)
    {
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.textureType = TextureImporterType.Default; imp.mipmapEnabled = false; imp.npotScale = TextureImporterNPOTScale.None; imp.wrapMode = TextureWrapMode.Clamp;
        imp.alphaIsTransparency = true; imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    static void PonerFotos(CasoClinico c)
    {
        c.foto = Foto(c.paciente); c.fotoAbierta = Foto(c.paciente + " abierta"); c.fotoInflada = Foto(c.paciente + " inflada");
        c.fotoParpadeo = Foto(c.paciente + " parpadeo"); c.fotoPiel = Foto(c.paciente + " piel", true); c.fotoFlujo = Foto(c.paciente + " flujo", true);
        c.relieve = Guardar(Relieve(c.paciente));
    }

    /// <summary>Malla plana con el relieve de la cara guardado en cada vértice: densa en la cabeza y suelta en el fondo.</summary>
    static Mesh Relieve(string nombre)
    {
        var mapa = new Texture2D(2, 2, TextureFormat.RGB24, false, true);
        mapa.LoadImage(System.IO.File.ReadAllBytes(Base + "Personas/Fuentes~/" + nombre + " relieve.png"));
        const float W = 2400, H = 1040;
        var xs = new List<float>(); var ys = new List<float>();
        for (float x = 0; x < 640; x += 80) xs.Add(x);
        for (float x = 640; x < 1760; x += 14) xs.Add(x);
        for (float x = 1760; x < W; x += 80) xs.Add(x);
        xs.Add(W);
        for (float y = 0; y < H; y += 14) ys.Add(y);
        ys.Add(H);
        int nx = xs.Count, ny = ys.Count;
        var pos = new Vector3[nx * ny]; var uv = new Vector2[nx * ny]; var rel = new List<Vector4>(); var tri = new List<int>();
        for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                var q = new Vector2(xs[i] / W, ys[j] / H);
                var c = mapa.GetPixelBilinear(q.x, q.y);
                pos[j * nx + i] = new Vector3(q.x - 0.5f, q.y - 0.5f); uv[j * nx + i] = q;
                // w = hacia qué lado mira la cara en ese punto, para que la luz cambie al girar
                float lado = mapa.GetPixelBilinear(q.x - 0.008f, q.y).r - mapa.GetPixelBilinear(q.x + 0.008f, q.y).r;
                rel.Add(new Vector4(c.r, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 1, c.g)), c.b, Mathf.Clamp(lado * 4, -1, 1) * c.b));
                if (i == 0 || j == 0) continue;
                int a = (j - 1) * nx + i - 1, b = a + nx;
                tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        Object.DestroyImmediate(mapa);
        var m = new Mesh { name = "Relieve " + nombre, vertices = pos, uv = uv, triangles = tri.ToArray() };
        m.SetUVs(1, rel);
        m.RecalculateBounds();
        return m;
    }

    static Vector3 DeSuperior(Vector3 q)
    {
        const float a = 20 * Mathf.Deg2Rad;
        float c = Mathf.Cos(a), s = Mathf.Sin(a), yr = -q.y, zr = q.z - 98;
        return new Vector3(q.x, yr * c - zr * s + 15, yr * s + zr * c + 98);
    }

    static GameObject DienteEn(Transform padre, Anatomia.Diente d, Material m, Func<Vector3, float> encia)
    {
        Caja(d, out var a, out var b, false);
        a.y = Mathf.Max(a.y, d.pos.y - 6);
        return Objeto("Diente", padre, // los del lado que se opera se ven de cerca
            Guardar(Malla("Diente", d.Dist, a, b, d.s > 25 ? 0.22f : 0.36f, d.Color, p => Mathf.Min(d.Dist(p), encia(p)), default, 0.8f, p => Anatomia.Pulido(d, d.ALocal(p)))), m);
    }

    // ---------- Casos ----------
    const string Pista = "Muela por evaluar: 38, tercer molar inferior izquierdo. Ya no tiene las otras tres muelas del juicio.\n\nObserva su posición, cuánto hueso la cubre y a qué distancia pasa el nervio dentario inferior.";

    static void Casos(Transform raiz, JuegoTercerosMolares juego)
    {
        var encia = AssetDatabase.LoadAssetAtPath<Material>(Generado + "Encia.mat");
        var esmalte = AssetDatabase.LoadAssetAtPath<Material>(Generado + "Diente.mat");
        var hueso = Tejido("Hueso", 0.62f, 0.8f, 2.4f, new Color(1f, 0.5f, 0.35f), 0.35f);
        var grupo = Grupo("Pacientes", raiz);

        var t1 = Anatomia.TerceroErupcionado();
        var t2 = Anatomia.TerceroSemi();
        var t3 = Anatomia.TerceroIncluido();

        juego.casos = new[]
        {
            new CasoClinico
            {
                paciente = "Camila", edad = 24,
                motivo = "Se muerde la mejilla y le cuesta limpiar la muela del juicio.",
                pista = Pista,
                explicacion = "La muela estaba erupcionada, así que bastó una exodoncia simple. En estos casos suele bastar con morder una gasa: el coágulo se forma solo, con la propia sangre del alvéolo, y es la base para que se rellene de tejido y luego de hueso."
            },
            new CasoClinico
            {
                paciente = "Diego", edad = 27, compleja = true,
                motivo = "Dolor y encía inflamada detrás de la última muela.",
                pista = Pista,
                explicacion = "Era un tercer molar semi-incluido e inclinado hacia adelante. Se resolvió con colgajo, osteotomía, odontosección y sutura. La esponja es un apoyo que se usa solo en algunos casos: ayuda a formar el coágulo y se reabsorbe sola. Falta un control para revisar la herida y los puntos."
            },
            new CasoClinico
            {
                paciente = "Rosa", edad = 31, derivar = true, compleja = true,
                motivo = "Molestia ocasional. En la boca no se ve la muela.",
                pista = Pista,
                explicacion = "La muela está acostada, incluida en el hueso, y sus raíces se superponen al conducto del nervio dentario inferior. Operarla en el CESFAM arriesga una pérdida de sensibilidad, por eso corresponde Cirugía Maxilofacial en el hospital."
            }
        };

        PonerFotos(juego.casos[0]); PonerFotos(juego.casos[1]);

        // --- Camila: erupcionada
        Func<Vector3, float> e1 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, t1, -1, p, Anatomia.Rama);
        Func<Vector3, float> e1a = p => Anatomia.Max(e1(p), -t1.Dist(p), 0.2f);
        var c1 = juego.casos[0];
        c1.raiz = Grupo("Camila (erupcionada)", grupo).gameObject;
        c1.enciaAbierta = Encia("Encía", c1.raiz.transform, "Encia Camila", e1a, e1, t1, encia);
        c1.enciaIntacta = null;
        c1.diente = Tercero("Tercer molar", c1.raiz.transform, t1, 0, esmalte);
        c1.anestesia = Anestesia(e1).Take(2).ToArray();
        c1.cuello = Enumerable.Range(0, 19).Select(i =>
        {
            float g = (i * 17.5f + 20) * Mathf.Deg2Rad;
            var fuera = new Vector3(Mathf.Cos(g) * t1.md * 0.45f, 0, Mathf.Sin(g) * t1.bl * 0.43f);
            var q = t1.AMundo(fuera * 1.02f + Vector3.up * 5);
            for (int k = 0; k < 160 && Mathf.Min(e1(q), t1.Dist(q)) > 0.05f; k++) q += t1.ey * -0.05f;
            // baja por la corona hasta tocar la encía
            for (int k = 0; k < 160 && e1(q) > 0.2f; k++) { q -= t1.ey * 0.06f; float d = t1.Dist(q); q += Gradiente(t1.Dist, q, 0.1f) * -d; }
            return q * Escala;
        }).ToArray();
        c1.alveolo = t1.AMundo(new Vector3(0, 0.5f, 0)) * Escala;

        // --- Diego: semi-incluida, inclinada
        Func<Vector3, float> e2 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, t2, 0.9f, p, Anatomia.Rama);
        Func<Vector3, float> zona = p => Mathf.Min(Anatomia.ZonaColgajo(p), Anatomia.ZonaLingual(p));
        float G = Anatomia.GrosorColgajo;
        Func<Vector3, float> e2i = e2;
        Func<Vector3, float> e2a = p => { float e = e2(p); return Mathf.Max(Mathf.Max(e, -Mathf.Max(zona(p), -(e + 8))), -(t2.Dist(p) - Mathf.Lerp(0.1f, 0.7f, Anatomia.Paso(-4, -1, p.y)))); };
        Func<Vector3, float> e2c = p => { float e = e2(p); return Mathf.Max(Anatomia.Max(e, -(e + G), 0.4f), Mathf.Max(Anatomia.ZonaColgajo(p) + 0.05f, -(t2.Dist(p) - 0.15f))); };
        Func<Vector3, float> e2l = p => { float e = e2(p); var su = Anatomia.Inferior.SU(p);
            // junto a la bisagra sigue un poco por debajo de la encía, para que no se note la unión
            float hunde = 0.1f * Anatomia.Paso(0.35f, -0.35f, su.y - Anatomia.LineaCorte(su.x) + Anatomia.AnchoLingual - 0.5f);
            return Mathf.Max(Anatomia.Max(e + hunde, -(e + 1.3f), 0.4f), Mathf.Max(Anatomia.ZonaLingual(p) - 0.9f * Anatomia.Paso(1.2f, -0.4f, su.y - Anatomia.LineaCorte(su.x) + Anatomia.AnchoLingual - 0.8f) + 0.05f, -(t2.Dist(p) - 0.15f))); };
        var c2 = juego.casos[1];
        c2.raiz = Grupo("Diego (semi-incluida)", grupo).gameObject;
        c2.enciaIntacta = Encia("Encía intacta", c2.raiz.transform, "Encia Diego", e2i, e2, t2, encia);
        c2.enciaAbierta = Encia("Encía abierta", c2.raiz.transform, "Encia Diego abierta", e2a, e2, t2, encia);
        c2.enciaAbierta.SetActive(false);
        var colgajo = Objeto("Colgajo", c2.raiz.transform, Guardar(Malla("Colgajo", e2c, new Vector3(16, -11, 34), new Vector3(46, 14, 72), 0.3f,
            (p, n) => ColorEnciaInferior(p, -e2(p), p.y), e2c)), encia);
        c2.colgajo = colgajo.AddComponent<Colgajo>();
        c2.colgajo.bisagraA = SobreEncia(e2, 54, 9.5f, -8.2f);
        c2.colgajo.bisagraB = SobreEncia(e2, 72, 9.5f, -8.2f);
        colgajo.SetActive(false);
        var lingual = Objeto("Colgajo lingual", c2.raiz.transform, Guardar(Malla("Colgajo lingual", e2l, new Vector3(8, -9, 34), new Vector3(40, 14, 74), 0.3f,
            (p, n) => ColorEnciaInferior(p, -e2(p), p.y), e2l)), encia);
        c2.colgajoLingual = lingual.AddComponent<Colgajo>();
        c2.colgajoLingual.bisagraA = DesdeArriba(e2, 57, Anatomia.LineaCorte(57) - Anatomia.AnchoLingual);
        c2.colgajoLingual.bisagraB = DesdeArriba(e2, 68.5f, Anatomia.LineaCorte(68.5f) - Anatomia.AnchoLingual);
        Anatomia.Inferior.Punto(63, 0, 0, out _, out var haciaFuera);
        c2.colgajoLingual.haciaMejilla = -haciaFuera;
        c2.colgajoLingual.alto = 0.42f;
        c2.colgajoLingual.anguloMaximo = 48;
        lingual.SetActive(false);
        c2.hueso = Hueso(c2.raiz.transform, e2, t2, hueso);
        c2.diente = Tercero("Tercer molar", c2.raiz.transform, t2, 0, esmalte);
        c2.mitadDistal = Tercero("Mitad distal", c2.raiz.transform, t2, 1, esmalte);
        c2.mitadMesial = Tercero("Mitad mesial", c2.raiz.transform, t2, -1, esmalte);
        c2.mitadDistal.gameObject.SetActive(false);
        c2.mitadMesial.gameObject.SetActive(false);
        c2.anestesia = Anestesia(e2);
        // corte: desde atrás, por la cresta, y descarga hacia la mejilla
        var corte = new List<Vector3>();
        Func<Vector3, float> sup2 = p => Mathf.Min(e2i(p), t2.Dist(p));
        for (float s = 69.6f; s > 54.2f; s -= 1.4f) corte.Add(DesdeArriba(sup2, s, Anatomia.LineaCorte(s)));
        for (float u = -0.2f; u < 7.4f; u += 1.1f) corte.Add(DesdeArriba(sup2, 53.6f - Mathf.Max(0, u - 2) * 0.25f, u));
        c2.incision = corte.ToArray();
        // surco para dividir la corona, de lado a lado
        c2.seccion = Enumerable.Range(0, 9).Select(i =>
        {
            float z = Mathf.Lerp(0.40f, -0.40f, i / 8f) * t2.bl;
            var q = new Vector3(0.2f, t2.h * 1.3f, z);
            while (t2.Forma(q) > 0 && q.y > 0) q.y -= 0.03f;
            return t2.AMundo(q) * Escala;
        }).ToArray();
        c2.suturas = new[] { 57.2f, 62.6f, 67.6f }.SelectMany(s =>
        {
            float u0 = Anatomia.LineaCorte(s);
            return new[] { DesdeArriba(sup2, s, u0 - 2.1f), DesdeArriba(sup2, s, u0 + 2.1f) };
        }).ToArray();
        c2.alveolo = t2.AMundo(new Vector3(0, 2.5f, 0)) * Escala;
        // saco pericoronario: bolsa blanda y arrugada que queda pegada a la pared de atrás
        Func<Vector3, float> bolsa = q =>
        {
            float d = Anatomia.Elipsoide(q + Vector3.one * 0.5f * Anatomia.Ruido(q * 0.55f), new Vector3(3.3f, 2.5f, 2.7f)) + 0.22f * Anatomia.Ruido(q * 1.5f);
            return Anatomia.Max(Mathf.Abs(d + 0.45f) - 0.45f, q.y - 0.9f - 0.8f * Anatomia.Ruido(q * 0.7f + Vector3.one * 4), 0.4f);
        };
        var sacoTejido = Tejido("Saco", 0.88f, 0.5f, 2.2f, new Color(1f, 0.42f, 0.34f), 0.9f, 0.6f, 0.3f);
        c2.saco = Objeto("Saco pericoronario", c2.raiz.transform, Guardar(Malla("Saco pericoronario", bolsa, Vector3.one * -4.6f, Vector3.one * 4.6f, 0.26f,
            (q, n) => Mezcla(new Color(0.88f, 0.62f, 0.55f), new Color(0.70f, 0.28f, 0.25f), 0.5f + 0.7f * Anatomia.Ruido(q * 0.8f)))), sacoTejido).transform;
        c2.saco.position = c2.alveolo + new Vector3(0.02f, -0.36f, 0.12f);
        c2.saco.gameObject.SetActive(false);

        // --- Rosa: incluida
        Func<Vector3, float> e3 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, null, 0, p, Anatomia.Rama);
        var c3 = juego.casos[2];
        c3.raiz = Grupo("Rosa (incluida)", grupo).gameObject;
        c3.enciaIntacta = Encia("Encía", c3.raiz.transform, "Encia Rosa", e3, e3, null, encia);
        c3.alveolo = Anatomia.Inferior.Punto(60, 0, 0) * Escala;

        c1.radiografia = Radiografia("Radiografia Camila", t1, s => -21.5f + 20 * Anatomia.Paso(70, 94, s));
        c2.radiografia = Radiografia("Radiografia Diego", t2, s => -22f + 20 * Anatomia.Paso(72, 94, s));
        c3.radiografia = Radiografia("Radiografia Rosa", t3, s => -20f + 23 * Anatomia.Paso(56, 88, s));

        // Gasa colocada al final
        juego.gasaColocada = GasaDoblada(raiz, p => Mathf.Min(Mathf.Min(e1(p), e2(p)), Anatomia.Proximo(Anatomia.Abajo, p)));
    }

    /// <summary>Gasa apoyada sobre la herida y la última muela. La forma "Mordida" la aplasta contra los dientes de arriba.</summary>
    static Transform GasaDoblada(Transform raiz, Func<Vector3, float> abajo)
    {
        const float S0 = 55, U0 = 0.6f, Ancho = 5.8f, Medio = 3, Largo = 10.5f, Grosor = 7.5f;
        Func<Vector3, float> caja = p => Anatomia.Caja(p + new Vector3(0.5f * Anatomia.Ruido(p * 0.25f), 0, 0.5f * Anatomia.Ruido(p * 0.3f)), new Vector3(Ancho, Medio, Largo), 1.7f)
            + 0.30f * Mathf.Abs(Mathf.Sin(p.y * 2.1f + 0.6f * Anatomia.Ruido(p * 0.4f))) + 0.10f * Anatomia.Ruido(p * 1.4f);
        var m = Malla("Gasa mordida", caja, new Vector3(-7, -5, -13), new Vector3(7, 5, 13), 0.42f, (p, n) => Color.white * (0.90f + 0.06f * Anatomia.Ruido(p)));
        Func<Vector3, float> arriba = p =>
        {
            var q = Anatomia.ASuperior(p, Anatomia.Mordida);
            return Mathf.Min(Anatomia.Encia(Anatomia.Superior, Anatomia.Arriba, null, 0, q, 0), Anatomia.Proximo(Anatomia.Arriba, q));
        };
        float Piso(float s, float u)
        {
            var p = Anatomia.Inferior.Punto(s, u, 14);
            while (p.y > 2 && abajo(p) > 0.1f) p.y -= 0.1f;
            return p.y;
        }
        float Techo(float s, float u, float y)
        {
            var p = Anatomia.Inferior.Punto(s, u, y + 0.8f);
            while (p.y < y + Grosor && arriba(p) > 0.15f) p.y += 0.1f;
            return p.y - y;
        }
        var viejos = m.vertices; var centro = Anatomia.Inferior.Punto(S0, U0, 8);
        var suelta = new Vector3[viejos.Length]; var mordida = new Vector3[viejos.Length];
        Parallel.For(0, viejos.Length, i =>
        {
            var v = viejos[i] / Escala;
            float s = S0 + v.z, u = U0 + v.x, k = Mathf.Clamp01(v.y / (2 * Medio) + 0.5f), y = 0, alto = 0;
            // la tela no copia cada surco: promedia lo que tiene cerca
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) y += Piso(s + a * 1.3f, u + b * 1.1f) / 9;
            for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) alto += Techo(s + a * 0.7f, u + b * 0.7f, y) / 9;
            suelta[i] = (Anatomia.Inferior.Punto(s, u, y + k * Grosor) - centro) * Escala;
            float apriete = 1 - alto / Grosor;
            mordida[i] = (Anatomia.Inferior.Punto(s, U0 + v.x * (1 + 0.16f * apriete), y + k * Mathf.Max(alto, 0.9f)) - centro) * Escala;
        });
        // malla simple: las formas que se mezclan necesitan normales sin comprimir
        var g = new Mesh { name = "Gasa mordida", vertices = suelta, triangles = m.triangles, colors32 = m.colors32 };
        var mm = new List<Vector4>(); m.GetUVs(0, mm); g.SetUVs(0, mm);
        g.vertices = mordida; g.RecalculateNormals(); var nm = g.normals;
        g.vertices = suelta; g.RecalculateNormals(); var ns = g.normals;
        for (int i = 0; i < suelta.Length; i++) { mordida[i] -= suelta[i]; nm[i] -= ns[i]; }
        g.AddBlendShapeFrame("Mordida", 100, mordida, nm, null);
        g.RecalculateBounds();
        Object.DestroyImmediate(m);
        var o = Grupo("Gasa colocada", raiz);
        o.position = centro * Escala;
        var r = o.gameObject.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = Guardar(g);
        r.localBounds = g.bounds;
        return o;
    }

    static GameObject Encia(string nombre, Transform padre, string malla, Func<Vector3, float> f, Func<Vector3, float> entera, Anatomia.Diente tercero, Material m)
    {
        const float c = CeldaEncia;
        return Objeto(nombre, padre, Guardar(Malla(malla, f, new Vector3(-c, -26, 48 * c), new Vector3(43 * c * 2, 24, 95), c,
            (p, n) => ColorEnciaInferior(p, -entera(p), p.y - Anatomia.Rama * Anatomia.Paso(66, 92, Anatomia.Inferior.SU(p).x)),
            p => Mathf.Min(f(p), Mathf.Min(Anatomia.MucosaVisible(p), Anatomia.Proximo(Anatomia.Abajo, p))), luz: p => f(p) - Anatomia.Hundido(p))), m);
    }

    /// <summary>parte: 0 entera, 1 mitad distal, -1 mitad mesial.</summary>
    static Transform Tercero(string nombre, Transform padre, Anatomia.Diente d, int parte, Material m)
    {
        Caja(d, out var a, out var b, true);
        Func<Vector3, float> corte = q => parte == 0 ? -99 : 0.35f - parte * (q.x - 0.2f - 0.25f * Anatomia.Ruido(q * 0.8f));
        Func<Vector3, float> f = q => Mathf.Max(d.Forma(q), corte(q));
        var g = Objeto(nombre, padre, Guardar(Malla(nombre, f, a, b, 0.18f, (q, n) =>
        {
            if (parte != 0 && d.Forma(q) < -0.12f)
            {
                float pulpa = Anatomia.Elipsoide(q - new Vector3(0, d.h * 0.15f, 0), new Vector3(3, 1.5f, 2.2f));
                var k = Mezcla(new Color(0.88f, 0.76f, 0.54f), new Color(0.55f, 0.13f, 0.11f), Anatomia.Paso(0.3f, -0.2f, pulpa));
                return d.Forma(q) > -1.3f && q.y > 0.5f ? new Color(0.94f, 0.91f, 0.84f) : k;
            }
            return d.Color(d.AMundo(q), n);
        }, null, default, 0.8f, q => parte != 0 && d.Forma(q) < -0.12f ? 0.75f : Anatomia.Pulido(d, q))), m);
        g.transform.position = d.pos * Escala;
        // ex × ey = ez en el lado izquierdo, así que es una rotación pura
        g.transform.rotation = Quaternion.LookRotation(d.ez, d.ey);
        return g.transform;
    }

    static HuesoTallable Hueso(Transform padre, Func<Vector3, float> encia, Anatomia.Diente t, Material m)
    {
        Func<Vector3, float> f = p => Anatomia.Hueso(encia, t, 0.6f, p);
        const float celda = 0.36f;
        var v = ScriptableObject.CreateInstance<VolumenHueso>();
        v.valores = Volumen(f, new Vector3(17, -18, 37), new Vector3(40, 7, 72), celda, out v.nx, out v.ny, out v.nz, out v.origen);
        v.celda = celda;
        v.objetivo = new byte[v.valores.Length];
        var vecina = Anatomia.Abajo.Last();
        Parallel.For(0, v.nz, z =>
        {
            for (int y = 0; y < v.ny; y++)
            for (int x = 0; x < v.nx; x++)
            {
                int i = x + v.nx * (y + v.ny * z);
                if (v.valores[i] >= 0) continue;
                var p = v.origen + new Vector3(x, y, z) * celda;
                var q = t.ALocal(p);
                // hueso que tapa la corona por arriba, por detrás y por la mejilla
                bool tapa = q.y > -0.6f && t.Forma(q) < 3.2f && Anatomia.ZonaColgajo(p) < -0.4f && vecina.Dist(p) > 1.1f;
                bool encima = p.y > t.pos.y - 2.2f;
                if (!tapa || !encima || Anatomia.Inferior.SU(p).y > 5.8f) continue;
                // solo se pide desgastar lo que la fresa alcanza: nada escondido debajo de una corona
                var haciaCamara = (new Vector3(15, 90, 14) - p).normalized;
                bool alcanza = true;
                for (float l = 0.6f; l < 13 && alcanza; l += 0.4f) { var w = p + haciaCamara * l; alcanza = vecina.Dist(w) > 0.5f && t.Dist(w) > 0; }
                if (alcanza) v.objetivo[i] = 1;
            }
        });
        // tampoco lo que queda detrás de hueso que no se desgasta
        var marcadas = (byte[])v.objetivo.Clone();
        Parallel.For(0, marcadas.Length, i =>
        {
            if (marcadas[i] == 0) return;
            var p = v.origen + new Vector3(i % v.nx, i / v.nx % v.ny, i / (v.nx * v.ny)) * celda;
            var haciaCamara = (new Vector3(15, 90, 14) - p).normalized;
            for (float l = 1.4f; l < 16; l += 0.3f)
            {
                var g = (p + haciaCamara * l - v.origen) / celda;
                int x = Mathf.RoundToInt(g.x), y = Mathf.RoundToInt(g.y), z = Mathf.RoundToInt(g.z);
                if (x < 0 || y < 0 || z < 0 || x >= v.nx || y >= v.ny || z >= v.nz) break;
                int k = x + v.nx * (y + v.ny * z);
                if (v.valores[k] < 0 && marcadas[k] == 0) { v.objetivo[i] = 0; break; }
            }
        });
        Debug.Log("Hueso objetivo: " + v.objetivo.Count(b => b == 1) + " celdas de " + v.valores.Count(d => d < 0));
        v = GuardarArchivo(v, "Hueso Diego.asset");
        // la zona marcada en turquesa se pinta al llegar a la osteotomía
        var g = Objeto("Hueso", padre, Guardar(Malla("Hueso", f, new Vector3(17, -18, 37), new Vector3(40, 7, 72), celda, (p, n) => new Color(0.90f, 0.82f, 0.68f))), m);
        var h = g.AddComponent<HuesoTallable>();
        h.datos = v;
        return h;
    }

    static Vector3 DesdeArriba(Func<Vector3, float> f, float s, float u)
    {
        var p = Anatomia.Inferior.Punto(s, u, 18);
        for (int i = 0; i < 700 && f(p) > 0.05f; i++) p.y -= 0.05f;
        return p * Escala;
    }

    static Vector3 SobreEncia(Func<Vector3, float> f, float s, float u, float y)
    {
        var p = Anatomia.Inferior.Punto(s, 14, y, out _, out var fuera);
        for (int i = 0; i < 500 && f(p) > 0.05f; i++) p -= fuera * 0.05f;
        return p * Escala;
    }

    static Vector3[] Anestesia(Func<Vector3, float> f) => new[] { DesdeArriba(f, 77, -4.2f), SobreEncia(f, 56, 0, -4), DesdeArriba(f, 70.5f, -0.5f) };

    // ---------- Radiografía ----------
    static Texture2D Radiografia(string nombre, Anatomia.Diente tercero, Func<float, float> nervio)
    {
        const int W = 880, H = 692;
        if (Tosco > 1)
        {
            var lista = AssetDatabase.LoadAssetAtPath<Texture2D>(Generado + nombre + ".png");
            if (lista != null) return lista;
        }
        // recorte de una panorámica: lado izquierdo, de los premolares a la rama de la mandíbula
        const float s0 = 27, mm = 0.0745f, y0 = -34.5f;
        var dientes = Anatomia.Abajo.Where(d => d.s > 18).Append(tercero).ToArray();
        var arriba = Anatomia.Arriba.Where(d => d.s > 18).ToArray();
        var luz = new float[W * H]; var hueso = new float[W * H]; var raices = new bool[W * H];
        // tabiques finos del hueso esponjoso
        float Red(Vector3 p) => Mathf.Pow(1 - Mathf.Abs(Anatomia.Ruido(p)), 5);
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                float s = s0 + i * mm, y = y0 + j * mm, suma = 0, sumaHueso = 0;
                float can = nervio(s) + 0.003f * Mathf.Pow(Mathf.Max(0, 58 - s), 2) + 0.35f * Mathf.Sin(s * 0.33f);
                float borde = -30.5f - 1.3f * Anatomia.Paso(50, 78, s) + 7 * Anatomia.Paso(80, 100, s) + 0.12f * Mathf.Sin(s * 0.23f);
                float cresta = -1.9f + 17 * Anatomia.Paso(64, 90, s) + 0.7f * Anatomia.Ruido(new Vector3(s * 0.30f, 4, 2));
                float trama = 0.55f * Red(new Vector3(s * 0.55f + y * 0.15f, y * 0.95f, 1)) + 0.45f * Red(new Vector3(s * 1.25f, y * 0.8f - s * 0.3f, 7)) + 0.3f * Red(new Vector3(s * 1.9f, y * 2.1f, 11));
                float nube = Anatomia.Fbm(new Vector3(s * 0.16f, y * 0.22f, 21));
                float cortical = 0.55f + 0.45f * Anatomia.Ruido(new Vector3(s * 0.22f, y > can ? 3 : 9, 5));
                float salto = Mathf.Repeat(i * 0.754877f + j * 0.569840f, 1) * 0.5f;
                for (float u = -13 + salto; u <= 13; u += 0.5f)
                {
                    var p = Anatomia.Inferior.Punto(s, u, y);
                    float dens = -1;
                    foreach (var d in dientes) if ((d.pos - p).sqrMagnitude < 420) dens = Mathf.Max(dens, d.Densidad(p));
                    float rn = new Vector2(u, y - can).magnitude;
                    // el conducto cruza la raíz: la oscurece y pierde su línea blanca
                    if (dens > 0) { suma += rn < 3.2f ? dens * 0.45f : dens; if (y < 2) raices[i + W * j] = true; continue; }
                    if (y > 6)
                    {
                        var q = Anatomia.Superior.Punto(s + 2.5f, u, 17.6f - y);
                        foreach (var d in arriba) if ((d.pos - q).sqrMagnitude < 420) dens = Mathf.Max(dens, d.Densidad(q));
                        if (dens > 0) { suma += dens; continue; }
                    }
                    float medio = 6 + 0.12f * Mathf.Max(0, -y);
                    float e = Anatomia.Max(Anatomia.Max(Mathf.Abs(u) - medio, y - cresta, 5), borde - y, 3);
                    if (e > 1.6f) continue;
                    if (e > 0) { suma += 0.10f; continue; }
                    float k = e > -1.1f ? 0.80f : y - borde < 2.6f ? 0.42f + 0.25f * Anatomia.Paso(2.6f, 0.8f, y - borde) : 0.27f + 0.20f * trama + 0.10f * nube;
                    sumaHueso += k;
                }
                // conducto del nervio: banda oscura con un borde blanco arriba y otro abajo
                float dc = Mathf.Abs(y - can);
                sumaHueso *= 1 - 0.40f * Anatomia.Paso(1.75f, 1.15f, dc);
                if (sumaHueso > 0.5f && !raices[i + W * j]) sumaHueso += 5f * cortical * Mathf.Exp(-Mathf.Pow((dc - 1.75f) / 0.24f, 2));
                // tejidos blandos: casi nada entre los dientes, más hacia la mejilla y la garganta
                suma += 0.8f + 2.6f * Anatomia.Paso(66, 92, s) * Anatomia.Paso(cresta - 2, cresta + 2, y) + 1.2f * Anatomia.Paso(3.5f, -1, y);
                // línea oblicua: refuerzo que baja desde la rama por fuera de las muelas
                float obl = y - (cresta - 3.5f - 0.10f * Mathf.Max(0, 78 - s));
                sumaHueso += 2.2f * Mathf.Exp(-obl * obl / 0.7f) * Anatomia.Paso(58, 72, s);
                luz[i + W * j] = suma; hueso[i + W * j] = sumaHueso;
            }
        });
        // alrededor de cada raíz: ligamento oscuro y lámina dura blanca
        const int Radio = 9;
        var placa = new float[W * H];
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                float h = hueso[i + W * j];
                if (!raices[i + W * j] && h > 0.5f)
                {
                    int cerca = 999;
                    for (int b = -Radio; b <= Radio; b++) for (int a = -Radio; a <= Radio; a++)
                    {
                        int x = i + a, y = j + b;
                        if (x >= 0 && y >= 0 && x < W && y < H && raices[x + W * y]) cerca = Mathf.Min(cerca, a * a + b * b);
                    }
                    float d = Mathf.Sqrt(cerca) * mm;
                    h *= 1 - 0.28f * Anatomia.Paso(0.42f, 0.18f, d);
                    h += 1.7f * Mathf.Exp(-Mathf.Pow((d - 0.50f) / 0.15f, 2));
                }
                placa[i + W * j] = 1 - Mathf.Exp(-(luz[i + W * j] + h) * 0.5f * 0.125f);
            }
        });
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var px = new Color[W * H];
        var azar = new System.Random(5);
        var grano = new float[W * H];
        for (int i = 0; i < grano.Length; i++) grano[i] = (float)(azar.NextDouble() + azar.NextDouble() - 1);
        for (int j = 0; j < H; j++)
        for (int i = 0; i < W; i++)
        {
            float v = 0, g = 0;
            for (int b = -2; b <= 2; b++) for (int a = -2; a <= 2; a++) v += placa[Mathf.Clamp(i + a, 0, W - 1) + W * Mathf.Clamp(j + b, 0, H - 1)] / 25;
            for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
            {
                int x = Mathf.Clamp(i + a, 0, W - 1), y = Mathf.Clamp(j + b, 0, H - 1);
                g += grano[x + W * y] / 9;
            }
            v = Mathf.Pow(Mathf.Clamp01((v - 0.04f) * 1.16f), 1.25f);
            v += (g * 0.16f + grano[i + W * j] * 0.018f) * (0.35f + 0.65f * Mathf.Sqrt(Mathf.Clamp01(v)));
            float dx = (i - W / 2f) / W, dy = (j - H / 2f) / H;
            v *= 1 - 0.45f * (dx * dx + dy * dy);
            // marca del lado izquierdo, como en las placas reales
            int lx = i - (W - 58), ly = j - 34;
            if (lx >= 0 && lx < 24 && ly >= 0 && ly < 36 && (lx < 6 || ly < 6)) v = 0.95f;
            px[i + W * j] = new Color(v * 0.97f, v * 0.99f, v);
        }
        tex.SetPixels(px);
        return GuardarImagen(tex, nombre);
    }

    static Texture2D GuardarImagen(Texture2D tex, string nombre)
    {
        string ruta = Generado + nombre + ".png";
        File.WriteAllBytes(ruta, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(ruta);
        var imp = (TextureImporter)AssetImporter.GetAtPath(ruta);
        imp.mipmapEnabled = false;
        imp.npotScale = TextureImporterNPOTScale.None;
        imp.alphaIsTransparency = true;
        imp.wrapMode = TextureWrapMode.Clamp;
        imp.textureCompression = TextureImporterCompression.CompressedHQ;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // ---------- Instrumentos: la punta está en el origen y el mango sube por Y ----------
    static void Instrumentos(Transform raiz, JuegoTercerosMolares juego)
    {
        var metal = AssetDatabase.LoadAssetAtPath<Material>(Generado + "Acero.mat");
        var plastico = AssetDatabase.LoadAssetAtPath<Material>(Generado + "Plastico.mat");
        var mate = Liso("Acero satinado", new Color(0.62f, 0.64f, 0.67f), 1, 0.62f);
        var dorado = Liso("Carburo", new Color(0.85f, 0.66f, 0.34f), 1, 0.7f);
        var liquido = Liso("Anestesia", new Color(0.62f, 0.83f, 0.90f), 0, 0.95f);
        var suero = Liso("Suero", new Color(0.70f, 0.86f, 0.95f), 0, 0.92f);
        var goma = Liso("Goma", new Color(0.08f, 0.09f, 0.10f), 0, 0.45f);
        var tela = Tejido("Gasa", 0.05f, 1.6f, 3.5f, new Color(0.9f, 0.85f, 0.8f), 0.3f);
        var grupo = Grupo("Instrumentos", raiz);
        var lista = new List<Herramienta>();

        Transform Nueva(string nombre, Vector3 dir)
        {
            var t = Grupo(nombre, grupo);
            lista.Add(new Herramienta { nombre = nombre, modelo = t, direccion = dir });
            return t;
        }
        void Parte(Transform t, string n, Material m, Pieza p) => Objeto(n, t, Guardar(p.Malla(n)), m);
        Seccion[] Anillo(Vector3 c, float r, float grosor)
        {
            var s = new Seccion[25];
            for (int i = 0; i < 25; i++) { float a = i * Mathf.PI / 12; s[i] = S(c.x + Mathf.Cos(a) * r, c.y + Mathf.Sin(a) * r, c.z, grosor, grosor); }
            return s;
        }
        var normal = new Vector3(0.75f, -0.30f, 0.80f);

        var j = Nueva("Jeringa", normal);
        Parte(j, "Aguja", metal, new Pieza().Unir(12, true, S(0, 0.04f), S(1.2f, 0.24f), S(26, 0.24f)));
        Parte(j, "Conector", plastico, new Pieza().Unir(24, true, S(26, 1.2f), S(29, 2.0f), S(34, 2.6f), S(36, 2.6f)));
        Parte(j, "Tubo", liquido, new Pieza().Unir(32, true, S(38, 3.6f), S(76, 3.6f)));
        Parte(j, "Émbolo", goma, new Pieza().Unir(32, true, S(71, 3.7f), S(76.2f, 3.7f)));
        Parte(j, "Cuerpo", metal, new Pieza().Unir(32, true, S(35, 3.4f), S(37, 5), S(42, 5)).Unir(32, true, S(76, 5), S(86, 5), S(86.5f, 5.6f), S(88, 5.6f))
            .Unir(16, true, S(4.4f, 41, 0, 0.9f, 2.2f), S(4.4f, 77, 0, 0.9f, 2.2f)).Unir(16, true, S(-4.4f, 41, 0, 0.9f, 2.2f), S(-4.4f, 77, 0, 0.9f, 2.2f))
            .Unir(32, true, S(0, 88, 0, 13, 5), S(0, 90, 0, 13, 5)).Unir(16, true, S(76, 1.5f), S(114, 1.5f)).Unir(14, false, Anillo(new Vector3(0, 123, 0), 9, 1.5f)));

        var b = Nueva("Bisturí", normal);
        Parte(b, "Hoja", metal, new Pieza().Unir(20, false, S(0.9f, 0, 0, 0.05f, 0.02f), S(0.35f, 1.2f, 0, 1.0f, 0.12f), S(0.1f, 3.5f, 0, 1.7f, 0.2f), S(0.1f, 7, 0, 1.9f, 0.24f), S(0.3f, 11, 0, 1.6f, 0.24f), S(0.3f, 22, 0, 1.6f, 0.24f)));
        Parte(b, "Mango", mate, new Pieza().Unir(28, false, S(0, 17, 0, 1.3f, 0.7f), S(0, 19, 0, 2.1f, 1.0f), S(0, 26, 0, 2.5f, 1.3f), S(0, 34, 0, 3.6f, 1.5f), S(0, 90, 0, 3.8f, 1.5f), S(0, 124, 0, 3.0f, 1.4f), S(0, 130, 0, 1.6f, 1.0f)));

        var p1 = Nueva("Periostótomo", normal);
        var estrias = new Pieza();
        for (int i = 0; i < 13; i++) estrias.Unir(28, true, S(42 + i * 4, 3.7f), S(44 + i * 4, 3.7f));
        Parte(p1, "Hoja y mango", metal, new Pieza().Unir(28, false, S(0, 0, 0, 0.8f, 0.1f), S(0, 1, 0, 2.0f, 0.3f), S(0, 4, 0, 2.9f, 0.55f), S(0, 8, 0, 2.6f, 0.8f), S(0, 13, 0, 1.4f, 1.1f), S(0, 24, 0, 1.3f, 1.3f), S(0, 34, 0, 2.2f, 2.2f), S(0, 40, 0, 3.3f, 3.3f), S(0, 98, 0, 3.3f, 3.3f), S(0, 104, 0, 2, 2), S(0, 122, 0, 1.2f, 1.2f), S(0, 128, 0, 2.2f, 0.5f), S(0, 132, 0, 0.6f, 0.2f)));
        Parte(p1, "Estrías", mate, estrias);

        var f = Nueva("Pieza de mano", normal);
        var fresa = Grupo("Fresa", f);
        var filo = new Pieza().Unir(18, false, S(0, 0.15f), S(0.25f, 0.65f), S(0.8f, 0.85f), S(4.6f, 0.9f), S(5.2f, 0.55f));
        for (int i = 0; i < 6; i++)
            filo.Unir(6, false, Matrix4x4.Rotate(Quaternion.Euler(0, i * 60, 0)), S(0.72f, 0.5f, 0, 0.16f, 0.16f), S(0.78f, 2.5f, 0.35f, 0.18f, 0.18f), S(0.72f, 4.6f, 0.7f, 0.16f, 0.16f));
        Objeto("Filo", fresa, Guardar(filo.Malla("Filo")), dorado);
        Objeto("Vástago", fresa, Guardar(new Pieza().Unir(18, true, S(5, 0.6f), S(8, 0.8f), S(22, 0.8f)).Malla("Vastago")), metal);
        Parte(f, "Cabezal", metal, new Pieza().Unir(36, true, S(17, 1.6f), S(20, 2.6f), S(32, 3.6f), S(33, 4.4f), S(46, 5.2f), S(47, 5.2f)));
        Parte(f, "Cuerpo de la pieza", mate, new Pieza().Unir(36, false, S(47, 5.0f), S(49, 7.2f), S(60, 7.8f), S(100, 8.2f), S(128, 7.4f), S(134, 6.2f)));
        Parte(f, "Anillo", dorado, new Pieza().Unir(36, true, S(56, 8.0f), S(58, 8.1f)));
        Parte(f, "Manguera", goma, new Pieza().Unir(20, false, Suave(8, S(0, 133, 0, 4, 4), S(0, 150, 0, 4, 4), S(6, 180, 0, 4, 4), S(22, 220, 0, 4, 4), S(50, 270, 0, 4, 4))));
        lista[lista.Count - 1].giratoria = fresa;

        var e = Nueva("Elevador", normal);
        Parte(e, "Hoja del elevador", metal, new Pieza().Unir(24, false, S(0, 0, 0, 1.2f, 0.15f), S(0, 1, 0, 1.6f, 0.4f), S(0, 8, 0, 1.8f, 0.9f), S(0, 16, 0, 1.6f, 1.4f), S(0, 30, 0, 1.9f, 1.9f), S(0, 47, 0, 2.2f, 2.2f)));
        Parte(e, "Mango del elevador", mate, new Pieza().Unir(8, true, S(45, 3), S(50, 6), S(66, 8.6f), S(90, 9.2f), S(104, 8), S(110, 5)));

        var fo = Nueva("Fórceps", new Vector3(0.55f, 0.10f, 0.85f));
        foreach (int s in new[] { -1, 1 })
            Parte(fo, s < 0 ? "Rama izquierda" : "Rama derecha", metal, new Pieza().Unir(24, false, Suave(6,
                S(s * 3.6f, 0, 0, 0.5f, 2.0f), S(s * 4.6f, 2, 0, 0.9f, 2.6f), S(s * 5.6f, 7, 0, 1.3f, 2.9f), S(s * 5.0f, 14, 0, 2.0f, 3.0f), S(s * 2.6f, 22, 0, 3.0f, 3.0f),
                S(0, 29, s * 1.2f, 4.4f, 2.2f), S(-s * 4, 38, 0, 3.4f, 2.8f), S(-s * 8.5f, 58, 0, 3.0f, 3.0f), S(-s * 11, 88, 0, 3.4f, 3.6f), S(-s * 9.5f, 122, 0, 3.4f, 3.6f), S(-s * 10.5f, 140, 0, 2.4f, 2.6f))));
        Parte(fo, "Perno", mate, new Pieza().Unir(28, true, Matrix4x4.TRS(new Vector3(0, 29, 0), Quaternion.Euler(90, 0, 0), Vector3.one), S(-4.4f, 2.6f), S(4.4f, 2.6f)));

        var su = Nueva("Suero", normal);
        Parte(su, "Aguja roma", metal, new Pieza().Unir(14, false, S(-3, 0, 0, 0.55f, 0.55f), S(-1.6f, 3, 0, 0.55f, 0.55f), S(-0.3f, 8, 0, 0.55f, 0.55f), S(0, 14, 0, 0.55f, 0.55f), S(0, 26, 0, 0.55f, 0.55f)));
        Parte(su, "Líquido", suero, new Pieza().Unir(32, true, S(24, 1.8f), S(32, 2.4f), S(34, 7.6f), S(84, 7.6f)));
        Parte(su, "Marcas", goma, Enumerable.Range(0, 9).Aggregate(new Pieza(), (q, i) => q.Unir(32, true, S(38 + i * 4.5f, 7.66f), S(38.5f + i * 4.5f, 7.66f))));
        Parte(su, "Cilindro", plastico, new Pieza().Unir(32, true, S(84, 7.8f), S(100, 7.8f)).Unir(32, true, S(0, 100, 0, 15, 8), S(0, 102, 0, 15, 8)).Unir(16, true, S(102, 3), S(134, 3)).Unir(32, true, S(134, 8.5f), S(136.5f, 8.5f)));

        var po = Nueva("Portaagujas", normal);
        var arco = Enumerable.Range(0, 15).Select(i => { float a = Mathf.Lerp(-95, 80, i / 14f) * Mathf.Deg2Rad; float g = i == 0 ? 0.04f : 0.28f; return S(Mathf.Sin(a) * 5.5f, 5.5f - Mathf.Cos(a) * 5.5f, 0.6f, g, g); }).ToArray();
        Parte(po, "Aguja curva", metal, new Pieza().Unir(10, false, arco));
        foreach (int s in new[] { -1, 1 })
            Parte(po, s < 0 ? "Mango izquierdo" : "Mango derecho", mate, new Pieza().Unir(20, false,
                S(s * 0.8f + 4, 2, 0.6f, 0.7f, 0.9f), S(s * 1.1f + 3.6f, 10, 0.6f, 1.1f, 1.4f), S(s * 1.2f + 3, 20, 0.6f, 1.5f, 1.8f), S(3, 26, 0.6f, 2.8f, 1.8f), S(-s * 2 + 3, 36, 0.6f, 1.7f, 1.6f), S(-s * 5 + 3, 70, 0.6f, 1.6f, 1.5f), S(-s * 7 + 3, 108, 0.6f, 1.6f, 1.5f))
                .Unir(14, false, Anillo(new Vector3(-s * 11.5f + 3, 118, 0.6f), 9, 1.6f)));

        var ga = Nueva("Gasa", new Vector3(0.75f, -0.25f, 0.8f));
        Func<Vector3, float> fg = p => Anatomia.Caja(p + new Vector3(0.7f * Anatomia.Ruido(p * 0.25f), 0.5f * Anatomia.Ruido(p * 0.3f + Vector3.one * 5), 0), new Vector3(4.4f, 3.0f, 7.5f), 1.6f)
            + 0.35f * Mathf.Abs(Mathf.Sin(p.y * 1.9f + 0.6f * Anatomia.Ruido(p * 0.4f))) + 0.12f * Anatomia.Ruido(p * 1.4f);
        var mallaGasa = Guardar(Malla("Gasa", fg, new Vector3(-7, -5, -10), new Vector3(7, 5, 10), 0.35f, (p, n) => Color.white * (0.90f + 0.06f * Anatomia.Ruido(p))));
        Objeto("Gasa doblada", ga, mallaGasa, tela).transform.localRotation = Quaternion.Euler(20, 0, 60);
        juego.gasaColocada.GetComponent<SkinnedMeshRenderer>().sharedMaterial = tela;
        juego.gasaColocada.gameObject.SetActive(false);

        // Esponja de gelatina o colágeno: porosa, se deja dentro del alvéolo y se reabsorbe
        var esponja = Tejido("Esponja", 0.12f, 1.4f, 2.2f, new Color(1f, 0.85f, 0.65f), 0.55f);
        var es = Nueva("Esponja", normal);
        Func<Vector3, float> fe = p =>
        {
            float d = Anatomia.Caja(p + Vector3.one * 0.25f * Anatomia.Ruido(p * 0.5f), new Vector3(2.7f, 2.1f, 2.7f), 0.7f);
            float poro = Mathf.Max(Anatomia.Ruido(p * 1.25f + Vector3.one * 7), Anatomia.Ruido(p * 2.1f + Vector3.one * 3) * 0.8f);
            return d + 0.75f * Anatomia.Paso(0.18f, 0.55f, poro);
        };
        var mallaEsponja = Guardar(Malla("Esponja", fe, new Vector3(-4, -3.4f, -4), new Vector3(4, 3.4f, 4), 0.22f, (p, n) => new Color(0.93f, 0.86f, 0.72f) * (0.95f + 0.05f * Anatomia.Ruido(p * 2))));
        Objeto("Esponja en la pinza", es, mallaEsponja, esponja);
        foreach (int s in new[] { -1, 1 })
            Parte(es, s < 0 ? "Pinza izquierda" : "Pinza derecha", metal, new Pieza().Unir(18, false, Suave(6,
                S(s * 2.5f, 0.2f, 0, 0.30f, 0.8f), S(s * 2.7f, 3, 0, 0.45f, 0.9f), S(s * 3.4f, 14, 0, 0.7f, 1.3f), S(s * 5.6f, 45, 0, 0.8f, 2.4f), S(s * 5.0f, 80, 0, 0.8f, 2.8f), S(s * 0.9f, 118, 0, 0.8f, 2.2f), S(s * 0.5f, 124, 0, 0.8f, 1.8f))));
        var puesta = Objeto("Esponja colocada", raiz, mallaEsponja, esponja);
        puesta.transform.position = juego.casos[1].alveolo + new Vector3(0, -0.42f, 0);
        puesta.transform.rotation = Quaternion.Euler(8, 25, -6);
        puesta.SetActive(false);
        juego.esponjaColocada = puesta.transform;

        // Algodón con anestésico en gel
        var algodon = Tejido("Algodon", 0.25f, 1.1f, 3f, new Color(1f, 0.92f, 0.85f), 0.5f);
        var hi = Nueva("Hisopo", normal);
        Objeto("Algodón", hi, Guardar(Malla("Algodon", p => Anatomia.Elipsoide(p - Vector3.up * 5, new Vector3(2.5f, 5.2f, 2.5f)) + 0.25f * Anatomia.Ruido(p * 1.3f), new Vector3(-3.4f, -1.4f, -3.4f), new Vector3(3.4f, 11, 3.4f), 0.3f,
            (p, n) => Mezcla(new Color(0.98f, 0.70f, 0.74f), new Color(0.95f, 0.94f, 0.91f), Anatomia.Paso(3.5f, 7, p.y)))), algodon);
        Parte(hi, "Varilla", plastico, new Pieza().Unir(16, true, S(8, 1.1f), S(130, 1.1f)));

        // Cureta: una cucharita en cada punta
        var cu = Nueva("Cureta", normal);
        Parte(cu, "Cucharas y cuello", metal, new Pieza().Unir(22, false, Suave(5, S(-1.2f, 0, 0, 0.5f, 0.3f), S(-1.3f, 0.8f, 0, 1.5f, 0.55f), S(-1.2f, 2.6f, 0, 1.9f, 0.7f), S(-0.8f, 4.6f, 0, 1.2f, 0.7f), S(0.4f, 8, 0, 0.75f, 0.75f), S(1.6f, 14, 0, 0.9f, 0.9f), S(0.6f, 24, 0, 1.2f, 1.2f), S(0, 34, 0, 2.2f, 2.2f), S(0, 38, 0, 3, 3)))
            .Unir(22, false, Suave(5, S(0, 100, 0, 3, 3), S(0, 104, 0, 2.2f, 2.2f), S(-0.6f, 114, 0, 1.2f, 1.2f), S(-1.6f, 124, 0, 0.9f, 0.9f), S(-0.4f, 130, 0, 0.75f, 0.75f), S(0.8f, 133.6f, 0, 1.3f, 0.7f), S(1.2f, 135.6f, 0, 1.9f, 0.7f), S(1.3f, 137.6f, 0, 0.5f, 0.3f))));
        Parte(cu, "Mango de la cureta", mate, new Pieza().Unir(8, true, S(37, 3.2f), S(39, 3.7f), S(99, 3.7f), S(101, 3.2f)));

        // Lima de hueso: hoja plana con dientes cruzados
        var li = Nueva("Lima de hueso", new Vector3(0.30f, -0.62f, 0.80f));
        Parte(li, "Hoja de la lima", metal, new Pieza().Unir(26, false, Suave(5, S(0, 0, 0, 1.2f, 0.4f), S(0, 1, 0, 2.6f, 0.7f), S(0, 5, 0, 3.1f, 0.8f), S(0, 14, 0, 2.9f, 0.8f), S(0, 18, 0, 1.5f, 1.1f), S(0, 30, 0, 1.4f, 1.4f), S(0, 40, 0, 3.0f, 2.6f), S(0, 98, 0, 3.6f, 2.9f), S(0, 108, 0, 1.6f, 1.6f), S(0, 124, 0, 1.4f, 1.2f), S(0, 128, 0, 2.6f, 0.8f), S(0, 140, 0, 2.6f, 0.8f), S(0, 143, 0, 1.0f, 0.4f))));
        var dientes = new Pieza();
        for (int i = 0; i < 13; i++) dientes.Unir(6, false, S(-2.6f, 1.6f + i, 0.75f, 0.16f, 0.22f), S(2.6f, 2.0f + i, 0.75f, 0.16f, 0.22f)).Unir(6, false, S(-2.6f, 1.6f + i, -0.75f, 0.16f, 0.22f), S(2.6f, 2.0f + i, -0.75f, 0.16f, 0.22f));
        Parte(li, "Dientes de la lima", mate, dientes);

        juego.herramientas = lista.ToArray();
        Iconos(lista, juego);
        foreach (var h in lista) h.modelo.gameObject.SetActive(false);

        // Guías, hilo y corte
        var guia = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = "Guia" };
        guia.SetColor("_BaseColor", new Color(0.12f, 1f, 0.72f));
        juego.materialGuia = GuardarArchivo(guia, "Guia.mat");
        juego.materialCorte = Liso("Corte", new Color(0.42f, 0.03f, 0.03f), 0, 0.9f);
        juego.materialHilo = Liso("Hilo", new Color(0.02f, 0.025f, 0.05f), 0, 0.55f);

        juego.agua = Particulas("Agua", raiz, new Color(0.80f, 0.92f, 1f, 0.30f), 0.035f, 9, 0.35f, 220, 7, 2.0f);
        juego.polvo = Particulas("Polvo de hueso", raiz, new Color(0.93f, 0.86f, 0.74f, 0.65f), 0.03f, 2.2f, 0.45f, 70, 60, 1.2f);
    }

    static ParticleSystem Particulas(string nombre, Transform padre, Color color, float tamano, float velocidad, float vida, float cantidad, float angulo, float gravedad)
    {
        string ruta = "Gota";
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Generado + ruta + ".png");
        if (tex == null)
        {
            var t = new Texture2D(64, 64, TextureFormat.RGBA32, false);
            for (int y = 0; y < 64; y++) for (int x = 0; x < 64; x++)
                t.SetPixel(x, y, new Color(1, 1, 1, Anatomia.Paso(1, 0.35f, new Vector2(x - 31.5f, y - 31.5f).magnitude / 31.5f)));
            tex = GuardarImagen(t, ruta);
        }
        var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = nombre };
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Surface", 1);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = 3000;
        m = GuardarArchivo(m, nombre + ".mat");

        var g = new GameObject(nombre);
        g.transform.SetParent(padre, false);
        var p = g.AddComponent<ParticleSystem>();
        var main = p.main;
        main.startColor = color; main.startSize = new ParticleSystem.MinMaxCurve(tamano * 0.6f, tamano * 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(velocidad * 0.6f, velocidad); main.startLifetime = vida;
        main.gravityModifier = gravedad; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 600;
        var em = p.emission; em.rateOverTime = cantidad; em.enabled = false;
        var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = angulo; sh.radius = 0.02f;
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.03f; r.lengthScale = 1;
        r.shadowCastingMode = ShadowCastingMode.Off;
        return p;
    }

    /// <summary>Fotografía cada instrumento para la bandeja.</summary>
    static void Iconos(List<Herramienta> lista, JuegoTercerosMolares juego)
    {
        AmbienteClinico();
        var lejos = new Vector3(0, 500, 0);
        var gCam = new GameObject("CamaraIconos");
        var cam = gCam.AddComponent<Camera>();
        cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.clear;
        cam.allowHDR = false; cam.nearClipPlane = 0.1f; cam.farClipPlane = 100;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        var luz = new GameObject("LuzIconos").AddComponent<Light>();
        luz.type = LightType.Directional; luz.intensity = 1.6f; luz.transform.rotation = Quaternion.Euler(40, 30, 0);
        var rt = new RenderTexture(300, 264, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        cam.targetTexture = rt;
        foreach (var h in lista)
        {
            foreach (var o in lista) o.modelo.gameObject.SetActive(o == h);
            h.modelo.SetPositionAndRotation(lejos, Quaternion.Euler(0, 0, h.nombre == "Gasa" ? 0 : -52));
            bool chica = h.nombre == "Esponja";
            bool grande = h.nombre == "Gasa";
            // se encuadra la punta, que es lo que distingue a cada instrumento
            float alto = grande ? 0.95f : chica ? 1.15f : h.nombre == "Fórceps" || h.nombre == "Suero" || h.nombre == "Jeringa" ? 4.6f : h.nombre == "Elevador" ? 3.9f : 2.9f;
            var centro = lejos + (grande ? Vector3.zero : h.modelo.up * alto * (chica ? 0.65f : 1.18f));
            cam.orthographicSize = alto;
            gCam.transform.position = centro + new Vector3(0, 0, -30);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(300, 264, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, 300, 264), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            h.icono = GuardarImagen(tex, "Icono " + h.nombre);
            h.modelo.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(gCam); Object.DestroyImmediate(luz.gameObject); rt.Release();
    }

    // ---------- Ambiente ----------
    static void AmbienteClinico()
    {
        const int N = 128;
        var cubo = new Cubemap(N, TextureFormat.RGBAHalf, true) { name = "Reflejos" };
        foreach (CubemapFace cara in new[] { CubemapFace.PositiveX, CubemapFace.NegativeX, CubemapFace.PositiveY, CubemapFace.NegativeY, CubemapFace.PositiveZ, CubemapFace.NegativeZ })
        {
            var px = new Color[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float a = 2 * (x + 0.5f) / N - 1, b = 2 * (y + 0.5f) / N - 1;
                Vector3 d = cara switch
                {
                    CubemapFace.PositiveX => new Vector3(1, -b, -a), CubemapFace.NegativeX => new Vector3(-1, -b, a),
                    CubemapFace.PositiveY => new Vector3(a, 1, b), CubemapFace.NegativeY => new Vector3(a, -1, -b),
                    CubemapFace.PositiveZ => new Vector3(a, -b, 1), _ => new Vector3(-a, -b, -1)
                };
                d.Normalize();
                var c = Color.Lerp(new Color(0.22f, 0.20f, 0.20f), new Color(0.52f, 0.56f, 0.59f), Anatomia.Paso(-0.5f, 0.9f, d.y));
                // lámpara de quirófano: anillo de focos
                var eje = new Vector3(0.05f, 0.84f, -0.54f).normalized;
                float ang = Mathf.Acos(Mathf.Clamp(Vector3.Dot(d, eje), -1, 1)) * Mathf.Rad2Deg;
                var lado = Vector3.Cross(eje, Vector3.right).normalized; var lado2 = Vector3.Cross(eje, lado);
                float g = Mathf.Atan2(Vector3.Dot(d, lado), Vector3.Dot(d, lado2));
                if (ang < 5) c += Color.white * 9;
                else if (ang > 8 && ang < 16 && Mathf.Cos(g * 6) > 0.1f) c += Color.white * 9;
                // lámparas verticales: dan vetas al acero
                float az = Mathf.Atan2(d.x, d.z);
                c += Color.white * 1.3f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(az * 3 + 0.6f)), 10) * Anatomia.Paso(-0.2f, 0.15f, d.y) * Anatomia.Paso(0.85f, 0.5f, d.y);
                // panel lateral suave
                c += new Color(1.0f, 1.15f, 1.25f) * 1.1f * Anatomia.Paso(0.45f, 0.95f, -d.x) * Anatomia.Paso(0.5f, 0.1f, Mathf.Abs(d.y - 0.25f));
                c += new Color(1.1f, 1.0f, 0.9f) * 0.8f * Anatomia.Paso(0.5f, 0.95f, d.x) * Anatomia.Paso(0.45f, 0.05f, Mathf.Abs(d.y - 0.3f));
                c.a = 1;
                px[y * N + x] = c;
            }
            cubo.SetPixels(px, cara);
        }
        cubo.Apply(true);
        cubo.SmoothEdges(2);
        cubo = GuardarArchivo(cubo, "Reflejos.cubemap");
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = cubo;
        RenderSettings.reflectionIntensity = 0.9f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.40f, 0.43f, 0.46f);
        RenderSettings.ambientEquatorColor = new Color(0.27f, 0.25f, 0.25f);
        RenderSettings.ambientGroundColor = new Color(0.16f, 0.09f, 0.08f);
    }

    static Transform Vista(string nombre, Transform padre, Vector3 desde, Vector3 hacia, float campo)
    {
        var t = Grupo(nombre, padre);
        t.position = desde * Escala;
        t.rotation = Quaternion.LookRotation(hacia - desde);
        var foco = Grupo("Foco", t);
        foco.position = hacia * Escala;
        var guardado = foco.position;
        t.localScale = new Vector3(campo, 1, 1); // la escala X guarda el campo visual en grados
        foco.position = guardado;
        return t;
    }

    static void LucesYCamara(UnityEngine.SceneManagement.Scene escena, Transform raiz, JuegoTercerosMolares juego)
    {
        AmbienteClinico();
        var vistas = Grupo("Vistas de la cámara", raiz);
        juego.vistaMenu = Vista("Vista general", vistas, new Vector3(4, 58, -212), new Vector3(-17, 3, 10), 31);
        juego.vistaAnestesia = Vista("Vista anestesia", vistas, new Vector3(4, 80, 8), new Vector3(25, 1, 60), 32);
        juego.vistaCirugia = Vista("Vista cirugía", vistas, new Vector3(15, 90, 14), new Vector3(27, -1, 54), 26);
        juego.vistaMordida = Vista("Vista mordida", vistas, new Vector3(150, 24, -32), new Vector3(28, 13, 40), 25.5f);
        juego.vistaPaciente = Vista("Vista paciente", vistas, new Vector3(0, 22, -300), new Vector3(0, 22, 0), 28);
        juego.vistaMesa = Vista("Vista mesa", vistas, new Vector3(0, -600 + 330, -190), new Vector3(0, -600, 4), 34);

        var cam = escena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>()).First();
        juego.camara = cam;
        cam.transform.SetPositionAndRotation(juego.vistaMenu.position, juego.vistaMenu.rotation);
        cam.fieldOfView = 30; cam.nearClipPlane = 0.3f; cam.farClipPlane = 200;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.07f, 0.085f);
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true;
        extra.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        extra.antialiasingQuality = AntialiasingQuality.High;

        var sol = escena.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>()).First(l => l.type == LightType.Directional);
        sol.intensity = 0.35f; sol.color = new Color(0.85f, 0.93f, 1f); sol.shadows = LightShadows.None;
        sol.transform.rotation = Quaternion.Euler(48, 35, 0);

        var luces = Grupo("Luces", raiz);
        Foco("Lámpara quirúrgica", luces, new Vector3(-6, 170, -90), new Vector3(14, 0, 48), 50, 520, new Color(1f, 0.965f, 0.90f), true);
        Foco("Relleno", luces, new Vector3(-110, 90, -120), new Vector3(0, 10, 20), 55, 170, new Color(0.80f, 0.92f, 1f), false);
        Foco("Contraluz", luces, new Vector3(110, 110, 120), new Vector3(20, 0, 40), 60, 150, new Color(1f, 0.90f, 0.82f), false);
        var box = Grupo("Luz del box", luces);
        Foco("Luz de frente", box, new Vector3(-40, 90, -220), new Vector3(20, 0, 0), 60, 420, new Color(1f, 0.98f, 0.95f), false);
        juego.luzBox = box.gameObject; box.gameObject.SetActive(false);
        Foco("Luz de la mordida", juego.escenaMordida.transform, new Vector3(150, 60, -60), new Vector3(27, 10, 44), 45, 190, new Color(1f, 0.97f, 0.92f), false);

        var perfil = ScriptableObject.CreateInstance<VolumeProfile>();
        string ruta = Generado + "Efectos.asset";
        AssetDatabase.DeleteAsset(ruta);
        AssetDatabase.CreateAsset(perfil, ruta);
        T Efecto<T>() where T : VolumeComponent
        {
            var c = perfil.Add<T>(true);
            AssetDatabase.AddObjectToAsset(c, perfil);
            return c;
        }
        Efecto<Tonemapping>().mode.Override(TonemappingMode.ACES);
        var bloom = Efecto<Bloom>(); bloom.threshold.Override(1.1f); bloom.intensity.Override(0.25f); bloom.scatter.Override(0.6f);
        var vin = Efecto<Vignette>(); vin.intensity.Override(0.26f); vin.smoothness.Override(0.5f);
        var col = Efecto<ColorAdjustments>(); col.postExposure.Override(0.25f); col.contrast.Override(6); col.saturation.Override(-4);
        var dof = Efecto<DepthOfField>(); dof.mode.Override(DepthOfFieldMode.Bokeh); dof.focusDistance.Override(20); dof.focalLength.Override(150); dof.aperture.Override(2.8f);
        EditorUtility.SetDirty(perfil);
        var v = Grupo("Efectos de cámara", raiz).gameObject.AddComponent<Volume>();
        v.isGlobal = true; v.sharedProfile = perfil; v.priority = 5;
        juego.efectos = v;
    }

    static void Foco(string nombre, Transform padre, Vector3 desde, Vector3 hacia, float angulo, float fuerza, Color color, bool sombra)
    {
        var l = Grupo(nombre, padre).gameObject.AddComponent<Light>();
        l.type = LightType.Spot;
        l.transform.position = desde * Escala;
        l.transform.rotation = Quaternion.LookRotation(hacia - desde);
        l.spotAngle = angulo; l.innerSpotAngle = angulo * 0.6f; l.range = 60; l.intensity = fuerza; l.color = color;
        l.shadows = sombra ? LightShadows.Soft : LightShadows.None;
        l.shadowStrength = 0.6f; l.shadowNearPlane = 2;
        if (sombra) l.gameObject.AddComponent<UniversalAdditionalLightData>().softShadowQuality = SoftShadowQuality.High;
    }

    static void Interfaz(Transform raiz, JuegoTercerosMolares juego)
    {
        var panel = ScriptableObject.CreateInstance<PanelSettings>();
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(Base + "Interfaz/TemaMediUc.tss");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 0.5f;
        panel = GuardarArchivo(panel, "Panel.asset");
        var g = Grupo("Interfaz", raiz).gameObject;
        var doc = g.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(Base + "Interfaz/Cirugia.uxml");
        juego.interfaz = g.AddComponent<InterfazCirugia>();
        // cada prenda del ingreso es una imagen aparte
        juego.interfaz.figuras = Directory.GetFiles(Base + "Personas/Ingreso", "*.png").OrderBy(r => r, StringComparer.Ordinal).Select(r => Figura(r.Replace('\\', '/'))).ToArray();
        var eventos = Grupo("EventSystem", raiz).gameObject;
        eventos.AddComponent<EventSystem>();
        eventos.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        juego.sonidos = Grupo("Sonidos", raiz).gameObject.AddComponent<SonidosCirugia>();
    }
}
