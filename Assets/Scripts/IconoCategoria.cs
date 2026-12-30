using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Dibuja el ícono de cada categoría: piel, poros, muela y cruz de enfermería.</summary>
[UxmlElement]
public partial class IconoCategoria : VisualElement
{
    int indice;

    [UxmlAttribute]
    public int Indice
    {
        get => indice;
        set { indice = value; MarkDirtyRepaint(); }
    }

    public IconoCategoria()
    {
        pickingMode = PickingMode.Ignore;
        generateVisualContent += Dibujar;
    }

    void Dibujar(MeshGenerationContext contexto)
    {
        var g = contexto.painter2D;
        float e = Mathf.Min(contentRect.width, contentRect.height) / 64f; // se dibuja en una cuadrícula de 64
        if (!(e > 0)) return;
        Vector2 P(float x, float y) => new Vector2(x, y) * e;
        void Circulo(float x, float y, float r, bool lleno)
        {
            g.BeginPath(); g.Arc(P(x, y), r * e, 0, 360); g.ClosePath();
            if (lleno) g.Fill(); else g.Stroke();
        }

        g.strokeColor = g.fillColor = new Color32(120, 222, 206, 255);
        g.lineWidth = 3.6f * e;
        g.lineCap = LineCap.Round;
        g.lineJoin = LineJoin.Round;
        switch (indice)
        {
            case 0: // capas de la piel con un pelo
                foreach (float y in new[] { 24f, 38f, 52f })
                {
                    g.BeginPath();
                    g.MoveTo(P(6, y));
                    g.BezierCurveTo(P(15, y - 8), P(23, y - 8), P(32, y));
                    g.BezierCurveTo(P(41, y + 8), P(49, y + 8), P(58, y));
                    g.Stroke();
                }
                g.BeginPath(); g.MoveTo(P(40, 42)); g.BezierCurveTo(P(38, 28), P(41, 16), P(50, 7)); g.Stroke();
                break;
            case 1: // lupa sobre los poros
                Circulo(27, 27, 20, false);
                g.BeginPath(); g.MoveTo(P(42, 42)); g.LineTo(P(57, 57)); g.Stroke();
                Circulo(21, 22, 3.4f, true); Circulo(33, 24, 2.6f, true); Circulo(25, 34, 3, true);
                break;
            case 2: // muela
                g.BeginPath();
                g.MoveTo(P(32, 14));
                g.BezierCurveTo(P(23, 6), P(9, 9), P(10, 25));
                g.BezierCurveTo(P(11, 35), P(16, 39), P(18, 51));
                g.BezierCurveTo(P(19, 60), P(25, 60), P(26, 51));
                g.BezierCurveTo(P(27, 43), P(28, 39), P(32, 39));
                g.BezierCurveTo(P(36, 39), P(37, 43), P(38, 51));
                g.BezierCurveTo(P(39, 60), P(45, 60), P(46, 51));
                g.BezierCurveTo(P(48, 39), P(53, 35), P(54, 25));
                g.BezierCurveTo(P(55, 9), P(41, 6), P(32, 14));
                g.ClosePath();
                g.Stroke();
                break;
            default: // cruz
                g.BeginPath();
                var cruz = new[] { P(23, 7), P(41, 7), P(41, 23), P(57, 23), P(57, 41), P(41, 41), P(41, 57), P(23, 57), P(23, 41), P(7, 41), P(7, 23), P(23, 23) };
                g.MoveTo(cruz[0]);
                for (int i = 1; i < cruz.Length; i++) g.LineTo(cruz[i]);
                g.ClosePath();
                g.Stroke();
                break;
        }
    }
}
