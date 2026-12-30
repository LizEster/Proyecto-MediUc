using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Línea de monitor cardíaco que avanza sola, para el menú.</summary>
[UxmlElement]
public partial class LineaPulso : VisualElement
{
    const float Latido = 250;      // ancho de un latido, en píxeles
    const float Velocidad = 300;   // píxeles por segundo
    static readonly Color Menta = new Color32(120, 222, 206, 255);

    public LineaPulso()
    {
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Dibujar;
        schedule.Execute(MarkDirtyRepaint).Every(16);
    }

    void Dibujar(MeshGenerationContext contexto)
    {
        float ancho = contentRect.width, alto = contentRect.height;
        if (!(ancho > 1)) return;
        var g = contexto.painter2D;
        g.lineCap = LineCap.Butt;
        g.lineJoin = LineJoin.Round;
        g.lineWidth = 5;

        float cabeza = Time.realtimeSinceStartup * Velocidad % ancho;
        const float tramo = 10;
        for (float x = 0; x < ancho; x += tramo)
        {
            // lo recién dibujado brilla y lo antiguo se apaga
            float edad = Mathf.Repeat(cabeza - x, ancho) / ancho;
            float fin = Mathf.Min(x + tramo, ancho);
            if (x < cabeza && fin > cabeza) { fin = cabeza; edad = 0; }
            var color = Menta;
            color.a = Mathf.Lerp(1, 0.06f, Mathf.Pow(edad, 0.7f));
            g.strokeColor = color;
            g.BeginPath();
            g.MoveTo(new Vector2(x, Altura(x, alto)));
            for (float p = x + 2; p < fin; p += 2) g.LineTo(new Vector2(p, Altura(p, alto)));
            g.LineTo(new Vector2(fin, Altura(fin, alto)));
            g.Stroke();
        }
        g.fillColor = Color.white;
        g.BeginPath();
        g.Arc(new Vector2(cabeza, Altura(cabeza, alto)), 6, 0, 360);
        g.Fill();
    }

    static float Altura(float x, float alto)
    {
        float f = Mathf.Repeat(x, Latido) / Latido;
        float onda = 0.13f * Onda(f, 0.24f, 0.035f)   // P
                   - 0.12f * Onda(f, 0.385f, 0.010f)  // Q
                   + 0.95f * Onda(f, 0.42f, 0.014f)   // R
                   - 0.30f * Onda(f, 0.46f, 0.012f)   // S
                   + 0.22f * Onda(f, 0.66f, 0.050f);  // T
        return alto * (0.70f - 0.64f * onda);
    }

    static float Onda(float f, float centro, float ancho) => Mathf.Exp(-(f - centro) * (f - centro) / (2 * ancho * ancho));
}
