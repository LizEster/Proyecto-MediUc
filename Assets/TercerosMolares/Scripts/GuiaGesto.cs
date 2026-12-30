using System;
using UnityEngine;
using UnityEngine.UIElements;

public enum Gesto { Ninguno, Pulsar, Mantener, Recorrer, Vaiven, ArrastrarYSoltar }

/// <summary>
/// Muestra animado el movimiento que toca hacer: una mano si se juega con los dedos, o un mouse en el computador.
/// Las posiciones van en unidades del panel de la interfaz.
/// </summary>
public class GuiaGesto : VisualElement
{
    static readonly Color Acento = new Color(0.47f, 0.87f, 0.81f), Oscuro = new Color(0.03f, 0.10f, 0.13f, 0.95f);

    Gesto gesto;
    Vector2[] ruta = Array.Empty<Vector2>();
    bool dedos;
    float t, alfa, levante;

    public GuiaGesto()
    {
        pickingMode = PickingMode.Ignore;
        style.position = Position.Absolute;
        style.left = style.right = style.top = style.bottom = 0;
        generateVisualContent += c => Dibujar(c.painter2D);
    }

    /// <summary>Llamar en cada cuadro. Con "ver" en falso se desvanece.</summary>
    public void Animar(bool ver, Gesto cual, Vector2[] puntos, bool conDedos, float distanciaDedo)
    {
        if (ver && (cual != gesto || conDedos != dedos || alfa <= 0)) t = 0;
        if (ver) { gesto = cual; ruta = puntos; dedos = conDedos; levante = distanciaDedo; }
        alfa = Mathf.MoveTowards(alfa, ver ? 1 : 0, Time.deltaTime * 5);
        style.opacity = alfa;
        if (alfa <= 0) { if (visible) visible = false; return; }
        visible = true;
        t += Time.deltaTime;
        MarkDirtyRepaint();
    }

    static float Tramo(float x, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, x));

    void Dibujar(Painter2D g)
    {
        if (ruta.Length == 0 || gesto == Gesto.Ninguno) return;
        Vector2 inicio = ruta[0], fin = ruta[ruta.Length - 1], p = inicio;
        float dura = gesto == Gesto.Pulsar ? 1.7f : gesto == Gesto.Mantener ? 2.8f : gesto == Gesto.Vaiven ? 3.6f : 2.9f;
        float x = t % dura / dura, abajo, onda = -1, anillo = 0;
        switch (gesto)
        {
            case Gesto.Pulsar:
                abajo = Tramo(x, 0.28f, 0.38f) * (1 - Tramo(x, 0.55f, 0.68f));
                onda = Mathf.InverseLerp(0.36f, 0.85f, x);
                break;
            case Gesto.Mantener:
                abajo = Tramo(x, 0.10f, 0.17f) * (1 - Tramo(x, 0.84f, 0.92f));
                anillo = Mathf.InverseLerp(0.17f, 0.82f, x);
                break;
            case Gesto.Vaiven:
                abajo = Tramo(x, 0.05f, 0.11f) * (1 - Tramo(x, 0.90f, 0.97f));
                p = Vector2.Lerp(inicio, fin, 0.5f - 0.5f * Mathf.Cos(Mathf.InverseLerp(0.12f, 0.88f, x) * Mathf.PI * 4));
                Linea(g, inicio, fin);
                Punta(g, fin, fin - inicio);
                Punta(g, inicio, inicio - fin);
                break;
            default:
                bool suelta = gesto == Gesto.ArrastrarYSoltar;
                abajo = Tramo(x, 0.08f, 0.15f) * (1 - Tramo(x, 0.80f, 0.86f));
                p = EnRuta(Tramo(x, 0.17f, 0.74f));
                if (suelta) onda = Mathf.InverseLerp(0.82f, 1f, x);
                for (int i = 1; i < ruta.Length; i++) Linea(g, ruta[i - 1], ruta[i]);
                if (!suelta && ruta.Length > 1) Punta(g, fin, fin - ruta[Mathf.Max(0, ruta.Length - 3)]);
                break;
        }
        if (onda > 0 && onda < 1) Circulo(g, p, 20 + 50 * onda, new Color(Acento.r, Acento.g, Acento.b, 1 - onda), 7);
        if (abajo > 0.3f && anillo > 0) Arco(g, p, 46, anillo);

        if (dedos) Mano(g, p + Vector2.up * levante, abajo);
        else Raton(g, p, abajo, p.y > contentRect.height - 160 ? -62 : 76);
    }

    Vector2 EnRuta(float k)
    {
        float largo = 0;
        for (int i = 1; i < ruta.Length; i++) largo += (ruta[i] - ruta[i - 1]).magnitude;
        k *= largo;
        for (int i = 1; i < ruta.Length; i++)
        {
            float d = (ruta[i] - ruta[i - 1]).magnitude;
            if (k <= d && d > 0) return Vector2.Lerp(ruta[i - 1], ruta[i], k / d);
            k -= d;
        }
        return ruta[ruta.Length - 1];
    }

    // ---------- Trazos ----------
    static void Raya(Painter2D g, Vector2 a, Vector2 b, float ancho, Color c)
    {
        g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
        g.lineWidth = ancho; g.strokeColor = c;
        g.BeginPath(); g.MoveTo(a); g.LineTo(b); g.Stroke();
    }
    static void Linea(Painter2D g, Vector2 a, Vector2 b) => Raya(g, a, b, 7, new Color(1, 1, 1, 0.55f));
    static void Punta(Painter2D g, Vector2 p, Vector2 dir)
    {
        dir = dir.normalized;
        var lado = new Vector2(-dir.y, dir.x);
        Raya(g, p, p - dir * 22 + lado * 16, 7, Color.white);
        Raya(g, p, p - dir * 22 - lado * 16, 7, Color.white);
    }
    static void Circulo(Painter2D g, Vector2 p, float r, Color c, float ancho)
    {
        g.lineWidth = ancho; g.strokeColor = c;
        g.BeginPath(); g.Arc(p, r, 0, 360); g.Stroke();
    }
    static void Arco(Painter2D g, Vector2 p, float r, float k)
    {
        Circulo(g, p, r, new Color(0, 0, 0, 0.45f), 11);
        g.lineCap = LineCap.Round; g.lineWidth = 9; g.strokeColor = Acento;
        g.BeginPath(); g.Arc(p, r, -90, -90 + 359 * Mathf.Clamp01(k)); g.Stroke();
    }

    // índice, corazón, anular, meñique, pulgar y palma: x1, y1, x2, y2, radio, con la yema del índice en (0, 0)
    static readonly float[,] Dedos =
    {
        { 0, 13, 0, 100, 13 }, { 26, 68, 26, 110, 13 }, { 51, 73, 51, 114, 12.5f }, { 74, 82, 74, 116, 11.5f },
        { -36, 98, -6, 134, 12 }, { 18, 122, 56, 122, 32 }, { 26, 140, 46, 140, 32 }
    };

    /// <summary>Mano que apunta: la yema del índice queda en "yema".</summary>
    static void Mano(Painter2D g, Vector2 yema, float abajo)
    {
        float s = 1.12f - 0.12f * abajo, a = -22 * Mathf.Deg2Rad;
        yema += new Vector2(10, 16) * (1 - abajo);
        Vector2 P(float x, float y) => yema + new Vector2(x * Mathf.Cos(a) - y * Mathf.Sin(a), x * Mathf.Sin(a) + y * Mathf.Cos(a)) * s;
        if (abajo > 0.5f) Circulo(g, yema, 24, Acento, 7);
        for (int pasada = 0; pasada < 2; pasada++)
            for (int i = 0; i < Dedos.GetLength(0); i++)
                Raya(g, P(Dedos[i, 0], Dedos[i, 1]), P(Dedos[i, 2], Dedos[i, 3]), (Dedos[i, 4] * 2 + (pasada == 0 ? 9 : 0)) * s, pasada == 0 ? Oscuro : Color.white);
        foreach (float x in new[] { 13f, 38.5f, 63f }) Raya(g, P(x, x < 20 ? 74 : 84), P(x, 112), 4 * s, Oscuro);
    }

    /// <summary>Flecha del cursor y un mouse al lado, con el botón que hay que apretar encendido.</summary>
    static void Raton(Painter2D g, Vector2 p, float izquierdo, float alto)
    {
        g.lineJoin = LineJoin.Round;
        g.BeginPath();
        g.MoveTo(p); g.LineTo(p + new Vector2(0, 40)); g.LineTo(p + new Vector2(10, 31)); g.LineTo(p + new Vector2(17, 46));
        g.LineTo(p + new Vector2(25, 42)); g.LineTo(p + new Vector2(18, 28)); g.LineTo(p + new Vector2(31, 28)); g.ClosePath();
        g.strokeColor = Oscuro; g.lineWidth = 7; g.Stroke();
        g.fillColor = Color.white; g.Fill();
        CuerpoRaton(g, p + new Vector2(-62, alto), 1, izquierdo, 0);
    }

    static void CuerpoRaton(Painter2D g, Vector2 c, float s, float izquierdo, float derecho)
    {
        Raya(g, c - Vector2.up * 18 * s, c + Vector2.up * 18 * s, 73 * s, Oscuro);
        Raya(g, c - Vector2.up * 18 * s, c + Vector2.up * 18 * s, 64 * s, Color.white);
        Boton(g, c, s, -1, izquierdo);
        Boton(g, c, s, 1, derecho);
        Raya(g, c + new Vector2(-30, -8) * s, c + new Vector2(30, -8) * s, 4 * s, Oscuro);
        Raya(g, c + new Vector2(0, -48) * s, c + new Vector2(0, -8) * s, 4 * s, Oscuro);
        Raya(g, c + new Vector2(0, -34) * s, c + new Vector2(0, -24) * s, 9 * s, Oscuro);
    }
    static void Boton(Painter2D g, Vector2 c, float s, int lado, float k)
    {
        if (k < 0.02f) return;
        var centro = c + new Vector2(0, -18) * s;
        g.fillColor = new Color(0.08f, 0.62f, 0.52f, k);
        g.BeginPath();
        g.MoveTo(centro + new Vector2(0, 10) * s);
        g.LineTo(centro + new Vector2(0, -32) * s);
        if (lado < 0) g.Arc(centro, 32 * s, 270, 180, ArcDirection.CounterClockwise);
        else g.Arc(centro, 32 * s, 270, 360);
        g.LineTo(centro + new Vector2(32 * lado, 10) * s);
        g.ClosePath();
        g.Fill();
    }

    /// <summary>Dibujo chico y permanente que recuerda cómo se mueve la cámara.</summary>
    public class Camara : VisualElement
    {
        public bool Dedos;
        public Camara()
        {
            pickingMode = PickingMode.Ignore;
            generateVisualContent += c => Dibujar(c.painter2D);
            schedule.Execute(MarkDirtyRepaint).Every(33);
        }
        void Dibujar(Painter2D g)
        {
            var c = contentRect.center;
            float x = Time.time % 4 / 4, vaiven = Mathf.Sin(Mathf.InverseLerp(0, 0.5f, x) * Mathf.PI * 2) * 20;
            if (!Dedos)
            {
                CuerpoRaton(g, c + new Vector2(vaiven, 0), 0.62f, 0, x < 0.5f ? 1 : 0);
                return;
            }
            // dos yemas: primero giran juntas y después se separan
            float abre = 17 + 13 * Mathf.Sin(Mathf.InverseLerp(0.5f, 1, x) * Mathf.PI);
            foreach (int s in new[] { -1, 1 })
            {
                var p = c + new Vector2(vaiven + s * abre, -s * abre * 0.5f);
                Raya(g, p, p + new Vector2(0.1f, 0), 27, Color.white);
                Circulo(g, p, 18, Acento, 4);
            }
        }
    }
}
