using UnityEngine;
using UnityEngine.UIElements;

/// <summary>
/// Pantalla de la escena Atenciones: categorías arriba, atenciones a la izquierda y detalle a la derecha.
/// Los textos salen de CatalogoAtenciones; el diseño está en Assets/Interfaz (Atenciones.uxml y MediUc.uss).
/// </summary>
[RequireComponent(typeof(UIDocument))]
public class PantallaAtenciones : MonoBehaviour
{
    VisualElement raiz, lista;
    ScrollView textos;
    Button[] categorias, filas;

    // se recuerda para volver a la misma pestaña después de una cirugía
    static int categoriaActual;

    void OnEnable()
    {
        raiz = GetComponent<UIDocument>().rootVisualElement;
        lista = raiz.Q("lista");
        textos = raiz.Q<ScrollView>("detalle-textos");
        raiz.Q<Button>("menu").clicked += () => Cortina.IrA(raiz, "Menu");
        CrearCategorias();
        MostrarCategoria(categoriaActual);
        Cortina.Abrir(raiz);
    }

    void CrearCategorias()
    {
        var zona = raiz.Q("categorias");
        zona.Clear();
        categorias = new Button[CatalogoAtenciones.Categorias.Length];
        for (int i = 0; i < categorias.Length; i++)
        {
            int indice = i;
            var categoria = CatalogoAtenciones.Categorias[i];
            var boton = new Button(() => MostrarCategoria(indice)) { name = "categoria-" + (i + 1) };
            boton.AddToClassList("categoria");
            var icono = new IconoCategoria { Indice = i };
            icono.AddToClassList("categoria-icono");
            boton.Add(icono);
            boton.Add(Grupo("categoria-textos", Texto(categoria.Nombre, "categoria-nombre")));
            zona.Add(boton);
            categorias[i] = boton;
        }
    }

    void MostrarCategoria(int indice)
    {
        categoriaActual = indice;
        for (int i = 0; i < categorias.Length; i++)
            categorias[i].EnableInClassList("categoria-activa", i == indice);
        raiz.Q<IconoCategoria>("detalle-icono").Indice = indice;

        lista.Clear();
        var atenciones = CatalogoAtenciones.Categorias[indice].Atenciones;
        filas = new Button[atenciones.Length];
        for (int i = 0; i < atenciones.Length; i++)
        {
            int numero = i;
            var atencion = atenciones[i];
            var fila = new Button(() => Elegir(atencion, numero)) { name = "atencion-" + (i + 1) };
            fila.AddToClassList("atencion");
            fila.AddToClassList("atencion-entra");
            var nombres = Grupo("atencion-textos", Texto(atencion.Nombre, "atencion-nombre"));
            if (TieneJuego(atencion))
            {
                fila.AddToClassList("atencion-jugable");
                nombres.Add(Texto("Jugar en 3D", "jugable"));
                // el clic abre la cirugía, así que el detalle se ve al pasar el mouse
                fila.RegisterCallback<PointerEnterEvent>(_ => MostrarAtencion(atencion, numero));
            }
            fila.Add(nombres);
            fila.Add(Etiqueta(new Label(), atencion));
            lista.Add(fila);
            filas[i] = fila;
            fila.schedule.Execute(() => fila.RemoveFromClassList("atencion-entra")).StartingIn(40 + i * 45);
        }
        MostrarAtencion(atenciones[0], 0);
    }

    static bool TieneJuego(Atencion atencion) => !string.IsNullOrEmpty(atencion.Escena);

    void Elegir(Atencion atencion, int fila)
    {
        if (TieneJuego(atencion)) Cortina.IrA(raiz, atencion.Escena);
        else MostrarAtencion(atencion, fila);
    }

    void MostrarAtencion(Atencion atencion, int fila)
    {
        for (int i = 0; i < filas.Length; i++)
            filas[i].EnableInClassList("atencion-activa", i == fila);

        Etiqueta(raiz.Q<Label>("detalle-etiqueta"), atencion);
        raiz.Q<Label>("detalle-nombre").text = atencion.Nombre;
        textos.Clear();
        textos.scrollOffset = Vector2.zero;
        Seccion("En qué consiste", atencion.Descripcion);
        Seccion("Ejemplos", atencion.Ejemplos);
        Seccion("Nota", atencion.Nota);
    }

    void Seccion(string titulo, string contenido)
    {
        if (string.IsNullOrEmpty(contenido)) return;
        textos.Add(Texto(titulo, "seccion"));
        textos.Add(Texto(contenido, "parrafo"));
    }

    static Label Etiqueta(Label etiqueta, Atencion atencion)
    {
        etiqueta.text = atencion.Etiqueta;
        etiqueta.pickingMode = PickingMode.Ignore;
        etiqueta.AddToClassList("etiqueta");
        etiqueta.EnableInClassList("cirugia", atencion.Tipo == TipoAtencion.Cirugia);
        etiqueta.EnableInClassList("procedimiento", atencion.Tipo == TipoAtencion.Procedimiento);
        return etiqueta;
    }

    static VisualElement Grupo(string clase, VisualElement hijo)
    {
        var grupo = new VisualElement { pickingMode = PickingMode.Ignore };
        grupo.AddToClassList(clase);
        grupo.Add(hijo);
        return grupo;
    }

    static Label Texto(string contenido, string clase)
    {
        var texto = new Label(contenido) { pickingMode = PickingMode.Ignore };
        texto.AddToClassList(clase);
        return texto;
    }
}
