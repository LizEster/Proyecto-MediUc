using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static Anatomia;

/// <summary>
/// Modela los órganos que se alternan con la muela en el menú y los pone en la escena Menu.
/// Son formas simplificadas, de unos 60 mm de alto. x = derecha de quien mira, y = arriba, -z = hacia quien mira.
/// </summary>
public static class ConstructorOrganos
{
    const string Escena = "Assets/Scenes/Menu.unity", Archivo = "Assets/Interfaz/Organos menu.asset";
    const float Celda = 0.55f;

    [MenuItem("MediUc/Reconstruir órganos del menú")]
    static void Menu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) Construir();
    }

    public static void Construir()
    {
        var escena = EditorSceneManager.OpenScene(Escena);
        var vitrina = UnityEngine.Object.FindAnyObjectByType<Vitrina3D>();
        var muela = vitrina.transform.Find("Muela");
        var viejo = vitrina.transform.Find("Órganos");
        if (viejo) UnityEngine.Object.DestroyImmediate(viejo.gameObject);
        var grupo = new GameObject("Órganos").transform;
        grupo.SetParent(vitrina.transform, false);

        AssetDatabase.DeleteAsset(Archivo);
        var lista = new List<(Transform t, bool late)> { (muela, false) };
        void Poner(string nombre, Mesh malla, float brillo, float relieve, float escala, Color interior, float translucido, float venas, bool late = false)
        {
            var m = new Material(Shader.Find("MediUc/Tejido")) { name = nombre };
            m.SetFloat("_Suavidad", brillo); m.SetFloat("_Relieve", relieve); m.SetFloat("_Escala", escala);
            m.SetColor("_Interior", interior); m.SetFloat("_Translucidez", translucido); m.SetFloat("_Venas", venas); m.SetFloat("_RecibeSangre", 0);
            if (lista.Count == 1) AssetDatabase.CreateAsset(malla, Archivo); else AssetDatabase.AddObjectToAsset(malla, Archivo);
            AssetDatabase.AddObjectToAsset(m, Archivo);
            var eje = new GameObject(nombre).transform;
            eje.SetParent(grupo, false);
            var g = new GameObject("Modelo", typeof(MeshFilter), typeof(MeshRenderer));
            g.transform.SetParent(eje, false);
            g.transform.localPosition = -malla.bounds.center;
            g.GetComponent<MeshFilter>().sharedMesh = malla;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            eje.gameObject.SetActive(false);
            lista.Add((eje, late));
        }

        var rojizo = new Color(1, 0.3f, 0.22f);
        Poner("Corazón", Corazon(), 0.62f, 0.16f, 0.9f, rojizo, 0.5f, 0, true);
        Poner("Apéndice", Apendice(), 0.62f, 0.14f, 1.1f, rojizo, 0.6f, 0.45f);
        Poner("Riñón", Rinon(), 0.6f, 0.1f, 1.2f, rojizo, 0.45f, 0);
        Poner("Estómago", Estomago(), 0.6f, 0.16f, 0.9f, rojizo, 0.6f, 0.4f);
        Poner("Piel", Piel(), 0.5f, 0.3f, 1.6f, new Color(1, 0.45f, 0.3f), 0.5f, 0);

        var so = new SerializedObject(vitrina);
        var p = so.FindProperty("organos");
        p.arraySize = lista.Count;
        for (int i = 0; i < lista.Count; i++)
        {
            p.GetArrayElementAtIndex(i).FindPropertyRelative("modelo").objectReferenceValue = lista[i].t;
            p.GetArrayElementAtIndex(i).FindPropertyRelative("late").boolValue = lista[i].late;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);
    }

    // ---------- Utilidades ----------
    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
    static Color C(float r, float g, float b) => new Color(r, g, b);
    static readonly Color Arteria = C(0.74f, 0.15f, 0.12f), Vena = C(0.22f, 0.30f, 0.60f), Grasa = C(0.90f, 0.70f, 0.36f);

    /// <summary>Tubo curvo que pasa por los puntos; w es el radio en cada uno.</summary>
    class Tubo
    {
        readonly Vector4[] p;
        readonly Vector3 centro; readonly float radio;
        public Tubo(int n, params Vector4[] s)
        {
            var r = new List<Vector4>();
            for (int i = 0; i < s.Length - 1; i++)
            {
                Vector4 a = s[Mathf.Max(i - 1, 0)], b = s[i], c = s[i + 1], d = s[Mathf.Min(i + 2, s.Length - 1)];
                for (int k = 0; k < n; k++)
                {
                    float t = (float)k / n;
                    r.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t));
                }
            }
            r.Add(s[s.Length - 1]);
            p = r.ToArray();
            foreach (var q in p) centro += (Vector3)q / p.Length;
            foreach (var q in p) radio = Mathf.Max(radio, ((Vector3)q - centro).magnitude + q.w);
        }
        public float D(Vector3 q)
        {
            float lejos = (q - centro).magnitude - radio;
            if (lejos > 12) return lejos;
            float d = 1e9f;
            for (int i = 0; i < p.Length - 1; i++) d = Mathf.Min(d, Capsula(q, p[i], p[i + 1], p[i].w, p[i + 1].w));
            return d;
        }
        /// <summary>Corta el extremo en plano y lo deja hueco, como un vaso seccionado.</summary>
        public float Abierto(Vector3 q, float pared, bool final = true)
        {
            float d = D(q);
            if (d > 3) return d;
            Vector3 a = final ? p[p.Length - 1] : p[0], b = final ? p[p.Length - 3] : p[2];
            float r = final ? p[p.Length - 1].w : p[0].w;
            var dir = (a - b).normalized;
            float largo = Vector3.Dot(q - a, dir);
            if ((q - a).magnitude < r * 3) d = Max(d, largo, 0.6f);
            return Max(d, -Capsula(q, a - dir * r * 0.8f, a + dir * r * 3, r - pared, r - pared), 0.5f);
        }
    }
    static Vector4 T(float x, float y, float z, float r) => new Vector4(x, y, z, r);

    /// <summary>Vaso fino apoyado sobre una superficie.</summary>
    static Tubo Sobre(Func<Vector3, float> f, float hundido, params Vector4[] s)
    {
        var r = new List<Vector4>();
        for (int i = 0; i < s.Length - 1; i++)
            for (int k = 0; k < 6; k++) r.Add(Apoyar(Vector4.Lerp(s[i], s[i + 1], k / 6f)));
        r.Add(Apoyar(s[s.Length - 1]));
        return new Tubo(2, r.ToArray());
        Vector4 Apoyar(Vector4 q)
        {
            Vector3 v = q;
            for (int k = 0; k < 14; k++)
            {
                var g = Modelador.Gradiente(f, v, 0.3f);
                v -= g.normalized * Mathf.Clamp(f(v), -2, 2) * 0.8f;
            }
            v -= Modelador.Gradiente(f, v, 0.3f).normalized * q.w * hundido;
            return new Vector4(v.x, v.y, v.z, q.w);
        }
    }
    static float Menor(Tubo[] t, Vector3 q) { float d = 1e9f; foreach (var x in t) d = Mathf.Min(d, x.D(q)); return d; }
    /// <summary>1 dentro de la pieza y 0 a "borde" mm de ella.</summary>
    static float Cerca(float d, float borde) => 1 - Paso(0, borde, d);

    // ---------- Corazón ----------
    static Mesh Corazon()
    {
        var aorta = new Tubo(8, T(-2, 6, 1, 5), T(-4, 16, -1, 5.2f), T(-2, 24, 1, 5), T(5, 27, 6, 4.6f), T(10, 22, 11, 4.2f), T(11, 12, 13, 4));
        var ramas = new[] { new Tubo(4, T(-3, 25, 1, 2), T(-6, 30, 0, 2), T(-7, 34, 0, 2)), new Tubo(4, T(1, 27, 3, 1.7f), T(1, 31, 3, 1.7f), T(2, 35, 3, 1.7f)), new Tubo(4, T(5, 28, 6, 1.8f), T(7, 32, 6, 1.8f), T(9, 35, 6, 1.8f)) };
        var pulmonar = new Tubo(8, T(1, 4, -9, 5.4f), T(4, 13, -8, 5), T(8, 18, -3, 4.8f), T(15, 20, 3, 3.9f), T(20, 20, 5, 3.6f));
        var pulmonarD = new Tubo(6, T(8, 18, -1, 4), T(0, 17, 8, 3.6f), T(-12, 17, 8, 3.4f), T(-20, 17, 7, 3.2f));
        var cavaS = new Tubo(6, T(-14, 8, 3, 4), T(-13, 18, 3, 3.8f), T(-13, 29, 3, 3.8f));
        var cavaI = new Tubo(6, T(-13, 4, 7, 4), T(-12, -5, 9, 4), T(-11, -13, 9, 4));

        float Izq(Vector3 p) => Min(Capsula(p, V(3, 2, 3), V(12, -20, -3), 15, 5.5f), Elipsoide(p - V(6, -4, 1), V(15, 17, 14)), 6);
        float Der(Vector3 p) => Min(Capsula(p, V(-7, 1, -6), V(7, -17, -6), 11, 5), Capsula(p, V(-5, 0, -7), V(1, 7, -9), 9, 6), 6);
        float AurD(Vector3 p) => Min(Elipsoide(p - V(-14, 8, 2), V(9, 11, 10)), Capsula(p, V(-13, 13, -4), V(-7, 14, -7), 4.5f, 3), 4);
        float AurI(Vector3 p) => Min(Elipsoide(p - V(5, 11, 11), V(13, 8, 8)), Capsula(p, V(13, 12, 5), V(13, 9, -5), 5, 3), 4);
        float Ventr(Vector3 p) => Min(Izq(p), Der(p), 2.4f);
        float Musculo(Vector3 p) => Min(Ventr(p), Mathf.Min(AurD(p), AurI(p)), 1.6f) + 0.25f * Fbm(p * 0.22f);
        float Aur(Vector3 p) => Mathf.Min(AurD(p), AurI(p));

        var coronarias = new[]
        {
            Sobre(Musculo, 0.2f, T(8, 9, -9, 1.2f), T(6, 2, -14, 1.1f), T(8, -8, -14, 0.95f), T(12, -17, -9, 0.75f), T(13, -23, -5, 0.5f)),
            Sobre(Musculo, 0.2f, T(6, 2, -14, 0.9f), T(13, -3, -12, 0.75f), T(18, -10, -7, 0.5f)),
            Sobre(Musculo, 0.2f, T(8, -7, -14, 0.75f), T(13, -12, -11, 0.6f), T(16, -17, -5, 0.4f)),
            Sobre(Musculo, 0.2f, T(-5, 9, -13, 1.1f), T(-12, 2, -12, 1.05f), T(-15, -5, -6, 0.95f), T(-11, -10, 2, 0.8f), T(-2, -13, 10, 0.7f)),
            Sobre(Musculo, 0.2f, T(-14, -3, -8, 0.8f), T(-6, -10, -12, 0.65f), T(1, -16, -12, 0.4f)),
            Sobre(Musculo, 0.2f, T(14, 6, -5, 1), T(19, 3, 4, 0.95f), T(14, 2, 14, 0.8f), T(8, -8, 15, 0.6f), T(10, -18, 8, 0.4f)),
        };
        var venas = new[]
        {
            Sobre(Musculo, 0.3f, T(10, 5, -12, 0.9f), T(9.5f, -3, -14, 0.9f), T(10.5f, -11, -12, 0.7f), T(14, -20, -6, 0.45f)),
            Sobre(Musculo, 0.3f, T(17, 4, 10, 1.3f), T(8, 3, 17, 1.6f), T(-4, 1, 13, 1.7f), T(-10, 0, 11, 1.5f)),
            Sobre(Musculo, 0.3f, T(-3, 0, 13, 1.1f), T(3, -10, 13, 0.8f), T(9, -19, 6, 0.45f)),
        };
        float Rojos(Vector3 p)
        {
            float d = aorta.Abierto(p, 1.2f);
            foreach (var r in ramas) d = Min(d, r.Abierto(p, 0.6f), 1.2f);
            return d;
        }
        float Pulm(Vector3 p) => Min(pulmonar.Abierto(p, 1), pulmonarD.Abierto(p, 1), 1.5f);
        float Cavas(Vector3 p) => Mathf.Min(cavaS.Abierto(p, 0.9f), cavaI.Abierto(p, 0.9f));
        float F(Vector3 p)
        {
            float d = Min(Musculo(p), Mathf.Min(Rojos(p), Pulm(p)), 1.4f);
            d = Min(d, Cavas(p), 1.6f);
            return Min(d, Mathf.Min(Menor(coronarias, p), Menor(venas, p)), 0.5f);
        }
        Color Pinta(Vector3 p, Vector3 n)
        {
            float m = Musculo(p), fb = Fbm(p * 0.35f);
            var c = Color.Lerp(C(0.56f, 0.12f, 0.10f), C(0.70f, 0.22f, 0.17f), 0.5f + 0.7f * fb);
            c = Color.Lerp(c, C(0.66f, 0.24f, 0.21f), Cerca(Aur(p) - Ventr(p), 2));
            // grasa en los surcos, por donde corren las coronarias
            float surco = Mathf.Max(Cerca(Mathf.Abs(Aur(p) - Ventr(p)), 4.5f), 0.9f * Cerca(Mathf.Abs(Izq(p) - Der(p)), 3.2f) * Paso(-24, -8, p.y));
            surco = Mathf.Max(surco, Cerca(Mathf.Min(Menor(coronarias, p), Menor(venas, p)), 2.6f) * 0.75f);
            c = Color.Lerp(c, Grasa, Mathf.Clamp01(surco * (0.75f + 0.9f * Fbm(p * 0.5f + V(5, 1, 2)))) * 0.85f);
            float ro = Rojos(p), pu = Pulm(p), ca = Cavas(p);
            c = Color.Lerp(c, C(0.80f, 0.24f, 0.19f), Cerca(ro - m, 1.2f));
            c = Color.Lerp(c, C(0.33f, 0.40f, 0.68f), Cerca(pu - Mathf.Min(m, ro), 1.2f));
            c = Color.Lerp(c, C(0.27f, 0.34f, 0.62f), Cerca(ca - Mathf.Min(m, Mathf.Min(pu, ro)), 1.2f));
            c = Color.Lerp(c, Vena, Cerca(Menor(venas, p), 0.35f));
            return Color.Lerp(c, Arteria, Cerca(Menor(coronarias, p), 0.35f));
        }
        return Modelador.Malla("Corazón", F, V(-26, -30, -24), V(26, 38, 24), Celda, Pinta, null, V(0, 2, 0));
    }

    // ---------- Apéndice, con el ciego y el final del íleon ----------
    static Mesh Apendice()
    {
        var eje = new Tubo(6, T(-8, 30, 0, 13), T(-7, 18, 0, 13.5f), T(-6, 8, 0, 13), T(-5, 1, 0, 11));
        var ileon = new Tubo(8, T(0, 8, -3, 5), T(9, 9, -5, 5.2f), T(17, 5, -4, 5.4f), T(23, 8, 0, 5.4f), T(28, 13, 1, 5.4f));
        var apen = new Tubo(10, T(-3, -8, 0, 3.6f), T(1, -15, -3, 3), T(8, -20, -4, 3.1f), T(12, -26, -2, 3.3f), T(7, -31, 0, 3.6f), T(-1, -31, 0, 3.9f));
        float Cintas(Vector3 p)
        {
            // tres tenias a lo largo del colon
            float a = Mathf.Atan2(p.z, p.x + 7) - 0.5f * Mathf.PI + Mathf.PI, t = 2 * Mathf.PI / 3;
            return Mathf.Abs(Mathf.Repeat(a + t / 2, t) - t / 2) * 13;
        }
        float Ciego(Vector3 p)
        {
            float entre = Paso(1, 7, Cintas(p)), y = Mathf.Repeat(p.y + 1.5f * Mathf.Sin(p.x * 0.2f), 9.5f) / 9.5f;
            float bulto = 1 - Mathf.Pow(Mathf.Abs(2 * y - 1), 3.5f);
            float d = eje.D(p) + 1.7f - 2.4f * entre * bulto;
            d = Max(d, p.y - 27, 0.8f);
            return Max(d, -Mathf.Max(eje.D(p) + 3.6f, 14 - p.y), 0.8f) * 0.85f;
        }
        float Ileon(Vector3 p) => ileon.Abierto(p, 1.6f) + 0.3f * Mathf.Sin(p.x * 1.3f + p.y * 0.6f);
        // mesoapéndice: el pliegue de grasa que lo sostiene
        float Meso(Vector3 p)
        {
            var a = new Vector2(0, -7); var b = new Vector2(14, 2); var c = new Vector2(11, -23); var q = new Vector2(p.x, p.y);
            float L(Vector2 u, Vector2 v) { var d = (v - u).normalized; return (q.x - u.x) * -d.y + (q.y - u.y) * d.x; }
            float borde = Mathf.Max(L(a, b), Mathf.Max(L(b, c), L(c, a)));
            return Max(borde, Mathf.Abs(p.z + 3.4f + 0.9f * Mathf.Sin(p.x * 0.5f + p.y * 0.3f)) - 1.1f, 1.2f) * 0.85f;
        }
        float Apen(Vector3 p) => apen.D(p) + 0.25f * Fbm(p * 0.4f);
        float Base(Vector3 p) => Min(Min(Ciego(p), Ileon(p), 3), Meso(p), 1.5f);
        float Tejido(Vector3 p) => Min(Base(p), Apen(p), 2);
        var vasos = new[]
        {
            Sobre(Tejido, 0.3f, T(12, 0, -8, 0.7f), T(9, -8, -8, 0.65f), T(9, -15, -8, 0.5f)),
            Sobre(Tejido, 0.3f, T(10, -6, -8, 0.5f), T(5, -9, -8, 0.45f), T(2, -11, -8, 0.35f)),
            Sobre(Tejido, 0.3f, T(9, -10, -8, 0.5f), T(5, -14, -8, 0.4f), T(3, -16, -8, 0.3f)),
        };
        float F(Vector3 p) => Min(Tejido(p), Menor(vasos, p), 0.5f);
        Color Pinta(Vector3 p, Vector3 n)
        {
            float ci = Ciego(p), il = Ileon(p), ap = Apen(p), me = Meso(p), fb = Fbm(p * 0.3f);
            var c = Color.Lerp(C(0.80f, 0.47f, 0.40f), C(0.88f, 0.60f, 0.52f), 0.5f + 0.8f * fb);
            c = Color.Lerp(c, C(0.93f, 0.76f, 0.66f), 0.8f * Cerca(Cintas(p) - 1.2f, 1.5f) * Cerca(ci - Mathf.Min(il, ap), 1));
            if (p.y > 14 && eje.D(p) < -2.6f) c = C(0.72f, 0.28f, 0.25f);
            c = Color.Lerp(c, C(0.86f, 0.50f, 0.45f), Cerca(il - Mathf.Min(ci, ap), 1.5f));
            c = Color.Lerp(c, Color.Lerp(Grasa, C(0.95f, 0.80f, 0.50f), 0.5f + fb), Cerca(me - Mathf.Min(ci, Mathf.Min(il, ap)), 0.8f));
            // el apéndice va inflamado, más rojo hacia la punta
            float punta = Paso(-10, -30, p.y);
            var rojo = Color.Lerp(C(0.84f, 0.40f, 0.34f), C(0.72f, 0.13f, 0.11f), punta * (0.85f + 0.5f * fb));
            c = Color.Lerp(c, rojo, Cerca(ap - Mathf.Min(ci, Mathf.Min(il, me)), 1.5f));
            return Color.Lerp(c, Arteria, Cerca(Menor(vasos, p), 0.35f));
        }
        return Modelador.Malla("Apéndice", F, V(-26, -38, -18), V(32, 30, 18), Celda, Pinta);
    }

    // ---------- Riñón, abierto por delante para ver su interior ----------
    static Mesh Rinon()
    {
        var arco = new List<Vector4>();
        for (int i = 0; i <= 10; i++)
        {
            float a = Mathf.Lerp(82, 278, i / 10f) * Mathf.Deg2Rad;
            arco.Add(T(5 + 13 * Mathf.Cos(a), 15.5f * Mathf.Sin(a), 0, 13.2f));
        }
        var eje = new Tubo(2, arco.ToArray());
        const float Corte = -1.5f;
        var hilio = V(7, 0, 0);
        float Entero(Vector3 p) => eje.D(V(p.x, p.y, p.z * 1.12f)) * 0.92f + 0.2f * Fbm(p * 0.2f);
        var ureter = new Tubo(8, T(8, -1, 2, 3.6f), T(12, -3, 1, 3.4f), T(16, -11, 2, 2.1f), T(16, -22, 2, 1.8f), T(15, -32, 2, 1.8f));
        var arteria = new Tubo(6, T(9, 5, 7, 2), T(15, 5, 5, 2.3f), T(27, 6, 3, 2.4f));
        var vena = new Tubo(6, T(10, 0, 8, 2.6f), T(16, 0, 6, 3), T(27, -1, 5, 3.1f));
        // cálices: brazos que salen de la pelvis hacia cada pirámide
        const int N = 7;
        float Ang(int i) => Mathf.Lerp(68, 292, i / (N - 1f)) * Mathf.Deg2Rad;
        Vector3 Dir(int i) => V(Mathf.Cos(Ang(i)) * 0.85f, Mathf.Sin(Ang(i)) * 1.25f, 0);
        float Caliz(Vector3 p)
        {
            float d = Elipsoide(p - V(4, 0, Corte), V(5, 9, 4));
            for (int i = 0; i < N; i++) d = Min(d, Capsula(p, hilio + Dir(i) * 5 + V(0, 0, Corte), hilio + Dir(i) * 10.5f + V(0, 0, Corte), 1.4f, 2.1f), 1.5f);
            return d;
        }
        float Piramide(Vector3 p, out float raya)
        {
            float d = 1e9f; raya = 0;
            for (int i = 0; i < N; i++)
            {
                var u = Dir(i); float l = u.magnitude; u /= l;
                var q = p - hilio; q.z = 0;
                float a = Vector3.Dot(q, u), b = q.x * -u.y + q.y * u.x;
                float ini = 10.5f * l, fin = 18.5f * Mathf.Lerp(l, 1, 0.25f);
                float x = Mathf.Max(Mathf.Abs(b) - Mathf.Lerp(1.4f, 4.6f, (a - ini) / (fin - ini)), Mathf.Max(ini - a, a - fin - 0.9f * Mathf.Cos(b * 0.5f)));
                if (x < d) { d = x; raya = Mathf.Sin(b / Mathf.Max(a, 1) * 95); }
            }
            return d;
        }
        float Vasos(Vector3 p) => Mathf.Min(arteria.Abierto(p, 0.8f), vena.Abierto(p, 0.8f));
        float Cuerpo(Vector3 p)
        {
            float d = Max(Entero(p), Corte - p.z, 0.9f);
            return Max(d, -Caliz(p), 0.7f);
        }
        float F(Vector3 p)
        {
            float d = Cuerpo(p);
            float ur = ureter.D(p);
            ur = Max(ur, Mathf.Min(6 - p.x, p.z) < 0 && p.x < 8 ? Corte + 1 - p.z : -9, 0.6f);
            return Min(Min(d, ur, 1.2f), Vasos(p), 0.8f);
        }
        Color Pinta(Vector3 p, Vector3 n)
        {
            float fb = Fbm(p * 0.35f), ent = Entero(p);
            var c = Color.Lerp(C(0.50f, 0.13f, 0.10f), C(0.62f, 0.21f, 0.15f), 0.5f + 0.7f * fb);
            float cara = Paso(-1.0f, -2.2f, ent) * Paso(Corte + 1.6f, Corte + 0.7f, p.z);
            var dentro = Color.Lerp(C(0.80f, 0.40f, 0.30f), C(0.74f, 0.32f, 0.24f), 0.5f + fb);
            float pi = Piramide(p, out float raya);
            dentro = Color.Lerp(dentro, Color.Lerp(C(0.50f, 0.10f, 0.10f), C(0.66f, 0.20f, 0.17f), 0.5f + 0.4f * raya), Cerca(pi, 0.7f));
            c = Color.Lerp(c, dentro, cara);
            c = Color.Lerp(c, C(0.93f, 0.78f, 0.55f), Cerca(Caliz(p) - 0.5f, 0.9f) * Cerca(p.z - 6, 1));
            float cu = Cuerpo(p);
            c = Color.Lerp(c, C(0.92f, 0.76f, 0.50f), Cerca(ureter.D(p) - cu - 0.2f, 0.8f) * Paso(3, 7, p.x));
            float ar = arteria.D(p), ve = vena.D(p);
            c = Color.Lerp(c, C(0.26f, 0.34f, 0.64f), Cerca(ve - Mathf.Min(cu, ureter.D(p)), 0.6f));
            return Color.Lerp(c, C(0.78f, 0.17f, 0.13f), Cerca(ar - Mathf.Min(cu, ve), 0.6f));
        }
        return Modelador.Malla("Riñón", F, V(-26, -34, -4), V(29, 32, 16), 0.45f, Pinta);
    }

    // ---------- Estómago ----------
    static Mesh Estomago()
    {
        var cuerpo = new Tubo(8, T(10, 16, 1, 10.5f), T(12, 8, 0, 11.5f), T(11, -2, -1, 11), T(6, -12, -2, 9.8f), T(-3, -17, -2, 8.2f), T(-12, -14, -1, 6), T(-17, -8, 0, 3.8f));
        var duodeno = new Tubo(8, T(-17, -8, 0, 3.6f), T(-21, -3, 1, 5), T(-25, -7, 3, 4.8f), T(-26, -17, 5, 4.6f), T(-24, -26, 6, 4.6f));
        var esofago = new Tubo(8, T(5, 12, 1, 4.4f), T(0, 19, 1, 3.7f), T(-2, 26, 1, 3.6f), T(-2, 34, 1, 3.6f));
        float Cuerpo(Vector3 p) => cuerpo.D(V(p.x, p.y, p.z * 1.1f)) * 0.93f + 0.7f * Fbm(p * 0.09f);
        float Duo(Vector3 p) => duodeno.Abierto(p, 1.6f) + 0.3f * Mathf.Sin(p.y * 1.5f);
        float Tejido(Vector3 p) => Min(Min(Cuerpo(p), Duo(p), 2.2f), esofago.Abierto(p, 1), 3.5f);
        var rojos = new List<Tubo>(); var azules = new List<Tubo>();
        foreach (float z in new[] { -1f, 1f })
        {
            // curvatura mayor (afuera) y menor (adentro), con sus ramas
            rojos.Add(Sobre(Tejido, 0.3f, T(24, 9, z * 4, 0.9f), T(24, -3, z * 4, 0.95f), T(16, -17, z * 4, 0.95f), T(3, -27, z * 4, 0.85f), T(-11, -22, z * 3, 0.7f)));
            rojos.Add(Sobre(Tejido, 0.3f, T(0, 15, z * 4, 0.9f), T(-1, 4, z * 5, 0.9f), T(-4, -7, z * 5, 0.75f), T(-12, -7, z * 3, 0.55f)));
            float[,] r = { { 24, 5, 15, 7 }, { 23, -4, 14, -3 }, { 19, -13, 10, -8 }, { 10, -23, 5, -15 }, { -1, -27, -3, -19 }, { -1, 9, 7, 10 }, { -1, 1, 6, 0 }, { -4, -6, 1, -10 } };
            for (int i = 0; i < r.GetLength(0); i++)
                rojos.Add(Sobre(Tejido, 0.35f, T(r[i, 0], r[i, 1], z * 5, 0.6f), T((r[i, 0] + r[i, 2]) / 2, (r[i, 1] + r[i, 3]) / 2 + 1.2f, z * 10, 0.55f), T(r[i, 2], r[i, 3], z * 13, 0.45f)));
            azules.Add(Sobre(Tejido, 0.35f, T(23, 10, z * 7, 0.8f), T(22, -4, z * 7, 0.85f), T(14, -17, z * 7, 0.85f), T(2, -25, z * 6, 0.7f), T(-10, -20, z * 5, 0.5f)));
        }
        var ro = rojos.ToArray(); var az = azules.ToArray();
        float F(Vector3 p) => Min(Tejido(p), Mathf.Min(Menor(ro, p), Menor(az, p)), 0.5f);
        Color Pinta(Vector3 p, Vector3 n)
        {
            float fb = Fbm(p * 0.25f);
            var c = Color.Lerp(C(0.80f, 0.42f, 0.36f), C(0.90f, 0.58f, 0.50f), 0.5f + 0.8f * fb);
            c = Color.Lerp(c, C(0.87f, 0.60f, 0.45f), Cerca(Duo(p) - Cuerpo(p), 2));
            c = Color.Lerp(c, C(0.72f, 0.30f, 0.27f), Cerca(esofago.D(p) - Cuerpo(p), 3));
            c = Color.Lerp(c, Vena, Cerca(Menor(az, p), 0.35f));
            return Color.Lerp(c, Arteria, Cerca(Menor(ro, p), 0.35f));
        }
        return Modelador.Malla("Estómago", F, V(-33, -33, -18), V(28, 34, 18), Celda, Pinta);
    }

    // ---------- Piel: un trozo con sus capas, pelos y vasos ----------
    static Mesh Piel()
    {
        float Sup(float x, float z) => 13 + 0.9f * Ruido(V(x * 0.12f, 1, z * 0.12f));
        float Union(float x, float z) => Sup(x, z) - 3.2f + 0.8f * Mathf.Sin(x * 1.15f) * Mathf.Cos(z * 1.05f); // papilas
        float Fondo(float x, float z) => -4 + 1.6f * Ruido(V(x * 0.16f, 5, z * 0.16f));
        var pelos = new List<Tubo>(); var bulbos = new List<Tubo>();
        float[,] h = { { -17.6f, -10 }, { -6, -17.6f }, { 9, -17.6f }, { 17.6f, 3 }, { -3, 2 }, { 8, 10 }, { -12, 12 } };
        for (int i = 0; i < h.GetLength(0); i++)
        {
            float x = h[i, 0], z = h[i, 1];
            pelos.Add(new Tubo(8, T(x, -1, z, 0.75f), T(x, 10, z, 0.7f), T(x + 1.5f, 19, z, 0.6f), T(x + 5, 26, z + 1, 0.25f)));
            bulbos.Add(new Tubo(6, T(x, -2.5f, z, 2.1f), T(x, 1, z, 1.5f), T(x, 12.5f, z, 1.35f)));
        }
        var pe = pelos.ToArray(); var bu = bulbos.ToArray();
        // vasos que se asoman en las caras cortadas
        var art = new List<Tubo>(); var ven = new List<Tubo>();
        for (int k = 0; k < 4; k++)
        {
            var g = Quaternion.Euler(0, 90 * k, 0);
            Vector4 R(float x, float y, float r) { var q = g * V(x, y, -18); return T(q.x, q.y, q.z, r); }
            art.Add(new Tubo(6, R(-18, -7, 1), R(-8, -8.5f, 1), R(4, -6.5f, 1), R(18, -7, 1)));
            art.Add(new Tubo(6, R(1, -7, 0.8f), R(2.5f, 0, 0.7f), R(1, 5, 0.55f), R(2, 9, 0.4f)));
            ven.Add(new Tubo(6, R(-18, -11, 1.2f), R(-6, -11.5f, 1.2f), R(6, -10, 1.2f), R(18, -11, 1.2f)));
            ven.Add(new Tubo(6, R(-11, -11, 0.9f), R(-12, -3, 0.75f), R(-11, 4, 0.6f), R(-12, 8.5f, 0.4f)));
        }
        var ar = art.ToArray(); var ve = ven.ToArray();
        float Lobulo(Vector3 p, out float tono)
        {
            // células de grasa redondeadas
            var q = p / 4.6f; var i0 = Vector3Int.FloorToInt(q); float a = 9, b = 9; tono = 0;
            for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) for (int z = -1; z <= 1; z++)
            {
                var c = (Vector3)(i0 + new Vector3Int(x, y, z));
                var j = V(Ruido(c * 3.7f + V(.3f, .4f, .5f)), Ruido(c * 5.1f + V(.6f, .2f, .7f)), Ruido(c * 4.3f + V(.1f, .8f, .4f))) * 0.45f;
                float d = (c + Vector3.one * 0.5f + j - q).magnitude;
                if (d < a) { b = a; a = d; tono = j.x; } else if (d < b) b = d;
            }
            return b - a;
        }
        float Bloque(Vector3 p)
        {
            float lado = Caja2(p.x, p.z, 18, 18, 1.6f);
            float d = Max(Max(lado, p.y - Sup(p.x, p.z), 1.2f), -19 - p.y, 1.2f);
            if (d < 2 && p.y < Fondo(p.x, p.z) + 1)
                d += (0.9f - 1.5f * Paso(0, 0.45f, Lobulo(p, out _))) * Paso(1, -1.5f, p.y - Fondo(p.x, p.z)) * 0.6f;
            return d;
        }
        float F(Vector3 p)
        {
            float d = Min(Bloque(p), Mathf.Min(Menor(ar, p), Menor(ve, p)), 0.5f);
            d = Min(d, Menor(bu, p), 0.5f);
            return Mathf.Min(d, Menor(pe, p)) * 0.85f;
        }
        Color Pinta(Vector3 p, Vector3 n)
        {
            float fb = Fbm(p * 0.4f), u = Union(p.x, p.z), s = Sup(p.x, p.z), f = Fondo(p.x, p.z);
            var dermis = Color.Lerp(C(0.86f, 0.48f, 0.42f), C(0.93f, 0.62f, 0.54f), 0.5f + 0.9f * Fbm(V(p.x * 0.3f, p.y * 1.1f, p.z * 0.3f)));
            var epi = Color.Lerp(C(0.62f, 0.34f, 0.24f), C(0.86f, 0.62f, 0.47f), Paso(u, u + 1.5f, p.y));
            epi = Color.Lerp(epi, C(0.88f, 0.66f, 0.51f), Paso(s - 1, s - 0.3f, p.y) * (0.85f + 0.4f * fb));
            float junta = Lobulo(p, out float tono);
            var grasa = Color.Lerp(C(0.80f, 0.50f, 0.24f), Color.Lerp(C(0.95f, 0.74f, 0.36f), C(0.98f, 0.82f, 0.48f), 0.5f + tono), Paso(0, 0.22f, junta));
            var c = Color.Lerp(grasa, dermis, Paso(f - 0.4f, f + 0.4f, p.y));
            c = Color.Lerp(c, epi, Paso(u - 0.3f, u + 0.3f, p.y));
            c = Color.Lerp(c, Vena, Cerca(Menor(ve, p), 0.4f));
            c = Color.Lerp(c, Arteria, Cerca(Menor(ar, p), 0.4f));
            c = Color.Lerp(c, C(0.72f, 0.36f, 0.30f), Cerca(Menor(bu, p), 0.4f) * Paso(s - 0.4f, s - 1.2f, p.y));
            return Color.Lerp(c, C(0.14f, 0.08f, 0.06f), Cerca(Menor(pe, p), 0.3f));
        }
        return Modelador.Malla("Piel", F, V(-23, -22, -23), V(25, 28, 23), 0.45f, Pinta);
    }
}
