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

        var encia = Tejido("Encia", 0.74f, 0.30f, 1.9f, new Color(1f, 0.30f, 0.22f), 0.75f, 0.35f);
        var mucosa = Tejido("Mucosa", 0.78f, 0.25f, 0.8f, new Color(1f, 0.22f, 0.16f), 0.8f, 0.7f);
        var lengua = Tejido("Lengua", 0.62f, 0.9f, 1.8f, new Color(1f, 0.28f, 0.22f), 0.7f);
        var esmalte = Tejido("Diente", 0.90f, 0.05f, 1.2f, new Color(1f, 0.78f, 0.52f), 0.42f, 0, 0.8f);
        var piel = Tejido("Piel", 0.48f, 0.55f, 1.7f, new Color(1f, 0.35f, 0.22f), 0.6f, 0, 0);
        var tela = Tejido("Campo esteril", 0.18f, 0.5f, 3.2f, new Color(0.5f, 0.8f, 0.8f), 0.15f, 0, 0);
        var metal = Liso("Acero", new Color(0.80f, 0.81f, 0.83f), 1, 0.86f);
        var plastico = Liso("Plastico", new Color(0.86f, 0.90f, 0.92f), 0, 0.8f);

        // Encía inferior compartida: lado derecho y frente
        Func<Vector3, float> inf = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, null, 0, p, 8);
        Func<Vector3, float> infConDientes = p => Mathf.Min(inf(p), Anatomia.Proximo(Anatomia.Abajo, p));
        Func<Vector3, Vector3, Color> color = (p, n) => ColorEncia(p, 0, p.y);
        const float c = CeldaEncia;
        Objeto("Encía inferior derecha", boca, Guardar(Malla("Encia inferior derecha", inf, new Vector3(-43 * c * 2, -26, -12), new Vector3(0, 24, 95), c, color, infConDientes)), encia);
        Objeto("Encía inferior frente", boca, Guardar(Malla("Encia inferior frente", inf, new Vector3(-c, -26, -12), new Vector3(43 * c * 2, 24, 49 * c), c, color, infConDientes)), encia);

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
        Func<Vector3, Vector3, Color> cm = (p, n) =>
        {
            var k = Mezcla(new Color(0.76f, 0.36f, 0.34f), new Color(0.60f, 0.20f, 0.20f), Anatomia.Paso(35, 85, p.z));
            return Mezcla(k, new Color(0.84f, 0.55f, 0.52f), Anatomia.Paso(38, 50, p.y) * 0.6f) * (1 + 0.12f * Anatomia.Fbm(p * 0.15f));
        };
        const float cb = 0.9f;
        Objeto("Mejillas y piso", boca, Guardar(Malla("Mejillas y piso", p => Mathf.Max(Anatomia.Mucosa(p), -(Anatomia.Reborde(Anatomia.Inferior, p, 8) + 1.5f)), new Vector3(-60, -30, -14), new Vector3(60, 41 * cb, 112), cb, cm)), mucosa);
        Objeto("Paladar", superior, Guardar(Malla("Paladar", Anatomia.Mucosa, new Vector3(-60, 40 * cb, -14), new Vector3(60, 66, 112), cb, cm)), mucosa);

        Objeto("Lengua", boca, Guardar(Malla("Lengua", Anatomia.Lengua, new Vector3(-28, -22, 4), new Vector3(16, 18, 90), 0.5f, (p, n) =>
        {
            var k = Mezcla(new Color(0.74f, 0.36f, 0.36f), new Color(0.85f, 0.56f, 0.53f), Anatomia.Paso(0.1f, 0.9f, n.y) * (0.6f + 0.4f * Anatomia.Fbm(p * 0.5f)));
            return k * (1 + 0.18f * Mathf.Pow(Mathf.Clamp01(Anatomia.Ruido(p * 1.5f)), 2));
        })), lengua);

        Objeto("Labios y piel", boca, Guardar(Malla("Labios y piel", Anatomia.Labios, new Vector3(-70, -36, -24), new Vector3(70, 74, 30), 0.85f, (p, n) =>
            Mezcla(new Color(0.70f, 0.48f, 0.385f), new Color(0.68f, 0.36f, 0.345f), Anatomia.Bermellon(p) * 0.85f) * (1 + 0.07f * Anatomia.Fbm(p * 0.3f)))), piel);

        Objeto("Campo estéril", boca, Guardar(Tela("Campo esteril", new Vector3(0, 19, -9), 57, 43, 230)), tela);

        // Tela que rodea la boca cuando la cámara se acerca y el paladar se oculta
        juego.campoCercano = Objeto("Campo cercano", boca, Guardar(Tela("Campo cercano", Vector3.zero, 40, 58, 170)), tela);
        juego.campoCercano.transform.SetPositionAndRotation(new Vector3(0, 2.3f, 3.4f), Quaternion.Euler(90, 0, 0));
        juego.campoCercano.SetActive(false);

        // Separador de mejilla (solo en la vista general, de cerca taparía el campo) y aspiración
        Objeto("Separador de mejilla", superior, Guardar(new Pieza().Unir(28, false, Suave(9,
            S(41.5f, -5, 46, 0.25f, 3), S(42, -2, 46, 0.7f, 4.6f), S(42.5f, 6, 44, 0.8f, 5), S(43, 16, 36, 0.8f, 5), S(43.5f, 22, 18, 0.8f, 5),
            S(47, 22, -10, 0.8f, 6), S(60, 20, -34, 0.8f, 6), S(84, 12, -60, 0.8f, 6), S(130, -10, -100, 0.8f, 6), S(210, -60, -150, 0.8f, 6))).Malla("Separador")), metal);
        Objeto("Aspiración", boca, Guardar(new Pieza().Unir(20, false, Suave(8,
            S(-23, -8, 40, 1.6f, 1.6f), S(-25, -3, 36, 1.9f, 1.9f), S(-28, 6, 24, 1.9f, 1.9f), S(-32, 13, 6, 1.9f, 1.9f), S(-38, 14, -14, 1.9f, 1.9f), S(-46, 6, -30, 1.9f, 1.9f),
            S(-58, -14, -40, 2.4f, 2.4f), S(-76, -46, -48, 2.4f, 2.4f), S(-110, -110, -60, 2.4f, 2.4f))).Malla("Aspiracion")), plastico);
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
                pista = "Observa la posición de la muela, cuánto hueso la cubre y a qué distancia pasa el nervio dentario inferior.",
                explicacion = "La muela estaba erupcionada, así que bastó una exodoncia simple. En estos casos suele bastar con morder una gasa: el coágulo se forma solo, con la propia sangre del alvéolo, y es la base para que se rellene de tejido y luego de hueso."
            },
            new CasoClinico
            {
                paciente = "Diego", edad = 27, compleja = true,
                motivo = "Dolor y encía inflamada detrás de la última muela.",
                pista = "Observa la posición de la muela, cuánto hueso la cubre y a qué distancia pasa el nervio dentario inferior.",
                explicacion = "Era un tercer molar semi-incluido e inclinado hacia adelante. Se resolvió con colgajo, osteotomía, odontosección y sutura. La esponja es un apoyo que se usa solo en algunos casos: ayuda a formar el coágulo y se reabsorbe sola. Falta un control para revisar la herida y los puntos."
            },
            new CasoClinico
            {
                paciente = "Rosa", edad = 31, derivar = true, compleja = true,
                motivo = "Molestia ocasional. En la boca no se ve la muela.",
                pista = "Observa la posición de la muela, cuánto hueso la cubre y a qué distancia pasa el nervio dentario inferior.",
                explicacion = "La muela está acostada, incluida en el hueso, y sus raíces se superponen al conducto del nervio dentario inferior. Operarla en el CESFAM arriesga una pérdida de sensibilidad, por eso corresponde Cirugía Maxilofacial en el hospital."
            }
        };

        // --- Camila: erupcionada
        Func<Vector3, float> e1 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, t1, -1, p, 8);
        Func<Vector3, float> e1a = p => Anatomia.Max(e1(p), -t1.Dist(p), 0.2f);
        var c1 = juego.casos[0];
        c1.raiz = Grupo("Camila (erupcionada)", grupo).gameObject;
        c1.enciaAbierta = Encia("Encía", c1.raiz.transform, "Encia Camila", e1a, e1, t1, encia);
        c1.enciaIntacta = null;
        c1.diente = Tercero("Tercer molar", c1.raiz.transform, t1, 0, esmalte);
        c1.anestesia = Anestesia(e1);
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
        Func<Vector3, float> e2 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, t2, 0.9f, p, 8);
        Func<Vector3, float> zona = Anatomia.ZonaColgajo;
        float G = Anatomia.GrosorColgajo;
        Func<Vector3, float> e2i = e2;
        Func<Vector3, float> e2a = p => { float e = e2(p); return Mathf.Max(Mathf.Max(e, -Mathf.Max(zona(p), -(e + 8))), -(t2.Dist(p) - Mathf.Lerp(0.1f, 0.7f, Anatomia.Paso(-4, -1, p.y)))); };
        Func<Vector3, float> e2c = p => { float e = e2(p); return Mathf.Max(Anatomia.Max(e, -(e + G), 0.4f), Mathf.Max(zona(p) + 0.05f, -(t2.Dist(p) - 0.15f))); };
        var c2 = juego.casos[1];
        c2.raiz = Grupo("Diego (semi-incluida)", grupo).gameObject;
        c2.enciaIntacta = Encia("Encía intacta", c2.raiz.transform, "Encia Diego", e2i, e2, t2, encia);
        c2.enciaAbierta = Encia("Encía abierta", c2.raiz.transform, "Encia Diego abierta", e2a, e2, t2, encia);
        c2.enciaAbierta.SetActive(false);
        var colgajo = Objeto("Colgajo", c2.raiz.transform, Guardar(Malla("Colgajo", e2c, new Vector3(16, -11, 34), new Vector3(46, 14, 72), 0.3f,
            (p, n) => ColorEncia(p, -e2(p), p.y), e2c)), encia);
        c2.colgajo = colgajo.AddComponent<Colgajo>();
        c2.colgajo.bisagraA = SobreEncia(e2, 54, 9.5f, -8.2f);
        c2.colgajo.bisagraB = SobreEncia(e2, 72, 9.5f, -8.2f);
        colgajo.SetActive(false);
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

        // --- Rosa: incluida
        Func<Vector3, float> e3 = p => Anatomia.Encia(Anatomia.Inferior, Anatomia.Abajo, null, 0, p, 8);
        var c3 = juego.casos[2];
        c3.raiz = Grupo("Rosa (incluida)", grupo).gameObject;
        c3.enciaIntacta = Encia("Encía", c3.raiz.transform, "Encia Rosa", e3, e3, null, encia);
        c3.alveolo = Anatomia.Inferior.Punto(60, 0, 0) * Escala;

        c1.radiografia = Radiografia("Radiografia Camila", t1, s => -21.5f + 20 * Anatomia.Paso(70, 94, s));
        c2.radiografia = Radiografia("Radiografia Diego", t2, s => -22f + 20 * Anatomia.Paso(72, 94, s));
        c3.radiografia = Radiografia("Radiografia Rosa", t3, s => -20f + 23 * Anatomia.Paso(62, 92, s));

        // Gasa colocada al final
        juego.gasaColocada = Objeto("Gasa colocada", raiz, null, null).transform;
        juego.gasaColocada.position = Anatomia.Inferior.Punto(61, 0.5f, 4.2f) * Escala;
        juego.gasaColocada.rotation = Quaternion.Euler(0, 8, 0);
    }

    static GameObject Encia(string nombre, Transform padre, string malla, Func<Vector3, float> f, Func<Vector3, float> entera, Anatomia.Diente tercero, Material m)
    {
        const float c = CeldaEncia;
        return Objeto(nombre, padre, Guardar(Malla(malla, f, new Vector3(-c, -26, 48 * c), new Vector3(43 * c * 2, 24, 95), c,
            (p, n) => ColorEncia(p, -entera(p), p.y - 8 * Anatomia.Paso(66, 92, Anatomia.Inferior.SU(p).x)),
            p => Mathf.Min(f(p), Anatomia.Proximo(Anatomia.Abajo, p)))), m);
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
                bool tapa = q.y > -0.6f && t.Forma(q) < 2.6f && Anatomia.ZonaColgajo(p) < -0.4f && vecina.Dist(p) > 1.3f;
                bool encima = p.y > t.pos.y - 1.5f;
                if (tapa && encima) v.objetivo[i] = 1;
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

    static Vector3[] Anestesia(Func<Vector3, float> f) => new[] { DesdeArriba(f, 77, -4.2f), SobreEncia(f, 56, 0, -4) };

    // ---------- Radiografía ----------
    static Texture2D Radiografia(string nombre, Anatomia.Diente tercero, Func<float, float> nervio)
    {
        const int W = 880, H = 692;
        if (Tosco > 1)
        {
            var lista = AssetDatabase.LoadAssetAtPath<Texture2D>(Generado + nombre + ".png");
            if (lista != null) return lista;
        }
        const float s0 = 29, mm = 0.066f, y0 = -30;
        var dientes = Anatomia.Abajo.Where(d => d.s > 18).Append(tercero).ToArray();
        var luz = new float[W * H];
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                float s = s0 + i * mm, y = y0 + j * mm, suma = 0;
                float can = nervio(s);
                float salto = Mathf.Repeat(i * 0.754877f + j * 0.569840f, 1) * 0.5f;
                for (float u = -13 + salto; u <= 13; u += 0.5f)
                {
                    var p = Anatomia.Inferior.Punto(s, u, y);
                    float dens = -1;
                    foreach (var d in dientes) if ((d.pos - p).sqrMagnitude < 420) dens = Mathf.Max(dens, d.Densidad(p));
                    float rn = new Vector2(u, (y - can) * 0.95f).magnitude;
                    if (dens > 0) { suma += rn < 3.2f ? dens * 0.45f : dens; continue; }
                    float cresta = -1.6f + 17 * Anatomia.Paso(64, 90, s) + 0.5f * Anatomia.Ruido(new Vector3(s * 0.35f, u * 0.3f, 2));
                    float medio = 6 + 0.12f * Mathf.Max(0, -y);
                    float e = Anatomia.Max(Mathf.Abs(u) - medio, y - cresta, 5);
                    if (e > 1.6f) continue;
                    if (e > 0) { suma += 0.10f; continue; }
                    float ligamento = 9;
                    foreach (var d in dientes) if ((d.pos - p).sqrMagnitude < 420) ligamento = Mathf.Min(ligamento, d.Dist(p));
                    if (ligamento < 0.35f) { suma += 0.05f; continue; }
                    if (rn < 1.7f) continue;
                    float hueso = e > -1.1f ? 0.85f : 0.34f + 0.24f * Anatomia.Fbm(new Vector3(s * 0.8f + y * 0.35f + u * 0.3f, y * 0.8f - s * 0.4f + u * 0.45f, u * 0.6f + s * 0.2f - y * 0.3f));
                    if (rn < 2.2f) hueso = 1.5f;
                    if (ligamento < 0.8f) hueso = 1.0f;
                    suma += hueso;
                }
                luz[i + W * j] = 1 - Mathf.Exp(-suma * 0.5f * 0.115f);
            }
        });
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        var px = new Color[W * H];
        var azar = new System.Random(5);
        for (int j = 0; j < H; j++)
        for (int i = 0; i < W; i++)
        {
            float v = 0, n = 0;
            for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++)
            {
                int x = Mathf.Clamp(i + a, 0, W - 1), y = Mathf.Clamp(j + b, 0, H - 1);
                v += luz[x + W * y]; n++;
            }
            v = v / n;
            v = Mathf.Pow(Mathf.Clamp01((v - 0.02f) * 1.12f), 1.15f) + ((float)azar.NextDouble() - 0.5f) * 0.035f;
            float dx = (i - W / 2f) / W, dy = (j - H / 2f) / H;
            v *= 1 - 0.7f * (dx * dx + dy * dy);
            px[i + W * j] = new Color(v * 0.94f, v * 0.98f, v);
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
        juego.gasaColocada.GetComponent<MeshFilter>().sharedMesh = mallaGasa;
        juego.gasaColocada.GetComponent<MeshRenderer>().sharedMaterial = tela;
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
        l.shadowStrength = 0.85f; l.shadowNearPlane = 2;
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
        var eventos = Grupo("EventSystem", raiz).gameObject;
        eventos.AddComponent<EventSystem>();
        eventos.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
        juego.sonidos = Grupo("Sonidos", raiz).gameObject.AddComponent<SonidosCirugia>();
    }
}
