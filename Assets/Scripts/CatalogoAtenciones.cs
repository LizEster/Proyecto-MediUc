/// <summary>Etiqueta que se muestra en cada atención.</summary>
public enum TipoAtencion
{
    Cirugia,
    Procedimiento
}

public class Atencion
{
    public readonly string Nombre;
    public readonly TipoAtencion Tipo;
    public readonly string Descripcion;
    public readonly string Ejemplos;
    public readonly string Nota;
    /// <summary>Escena del juego que se abre al elegirla. Vacío = solo muestra la información.</summary>
    public readonly string Escena;

    public Atencion(string nombre, TipoAtencion tipo, string descripcion, string ejemplos = "", string nota = "", string escena = "")
    {
        Nombre = nombre;
        Tipo = tipo;
        Descripcion = descripcion;
        Ejemplos = ejemplos;
        Nota = nota;
        Escena = escena;
    }

    public string Etiqueta => Tipo == TipoAtencion.Cirugia ? "Cirugía" : "Procedimiento";
}

public class CategoriaAtencion
{
    public readonly string Nombre;
    public readonly Atencion[] Atenciones;

    public CategoriaAtencion(string nombre, params Atencion[] atenciones)
    {
        Nombre = nombre;
        Atenciones = atenciones;
    }
}

/// <summary>
/// Todas las atenciones del juego. Para cambiar una etiqueta, cambia
/// TipoAtencion.Cirugia por TipoAtencion.Procedimiento (o al revés).
///
/// Criterio usado: es "Cirugía" si se corta o extirpa tejido o una pieza dental;
/// en los demás casos es "Procedimiento". El grupo 4 es siempre "Procedimiento".
/// </summary>
public static class CatalogoAtenciones
{
    public static readonly CategoriaAtencion[] Categorias =
    {
        new CategoriaAtencion("Piel y tejidos blandos",
            new Atencion("Escisión / Exéresis de lesiones cutáneas", TipoAtencion.Cirugia,
                "Extirpación con bisturí y posterior sutura de lesiones benignas o sospechosas (para biopsia) en la piel.",
                "Nevos (lunares), quistes epidérmicos o sebáceos, lipomas pequeños superficiales y fibromas blandos o acrocordones."),
            new Atencion("Incisión y drenaje de abscesos", TipoAtencion.Cirugia,
                "Corte pequeño bajo anestesia local para evacuar el pus de una infección localizada, seguido de lavado con suero fisiológico y, en ocasiones, un drenaje o gasa.",
                "Abscesos cutáneos, forúnculos complicados o quiste pilonidal en fase aguda, si es superficial y no complicado."),
            new Atencion("Matricectomía / Onicectomía (uña encarnada)", TipoAtencion.Cirugia,
                "Extirpación parcial o completa de la uña y, si es recurrente, cauterización química o quirúrgica de la matriz para que no vuelva a crecer hacia la piel.",
                "Onicocriptosis (uña encarnada).",
                "Es una de las cirugías menores más frecuentes en los CESFAM."),
            new Atencion("Electrofulguración, electrocauterización o crioterapia", TipoAtencion.Procedimiento,
                "Destrucción de tejido superficial mediante calor eléctrico o frío extremo (nitrógeno líquido).",
                "Verrugas vulgares, queratosis seborreicas, molusco contagioso o condilomas acuminados pequeños.",
                "Solo si el centro cuenta con el insumo."),
            new Atencion("Extracción de cuerpos extraños superficiales", TipoAtencion.Procedimiento,
                "Retiro con pinzas o pequeña incisión de elementos incrustados en la piel o el tejido subcutáneo.",
                "Astillas, vidrios o anzuelos."),
            new Atencion("Sutura de heridas / Reparación de laceraciones", TipoAtencion.Procedimiento,
                "Afrontamiento de los bordes de heridas cortantes agudas que no comprometan estructuras profundas (tendones, nervios o vasos grandes).")),

        new CategoriaAtencion("Dermatología / Comedones",
            new Atencion("Extracción de comedones abiertos (puntos negros)", TipoAtencion.Procedimiento,
                "Retiro físico de comedones abiertos: el poro está abierto y el sebo se oxida, poniéndose negro.",
                "",
                "En APS no se hacen limpiezas faciales estéticas de rutina. El acné se maneja principalmente con fármacos."),
            new Atencion("Extracción de comedones cerrados (puntos blancos)", TipoAtencion.Procedimiento,
                "Retiro físico de comedones cerrados o quistes de milium: pequeñas bolitas blancas de queratina que no tienen salida.",
                "",
                "Un quiste epidermoide inflamado, un forúnculo o un acné noduloquístico severo con abscesos puede requerir drenaje o derivación a Dermatología en nivel secundario.")),

        new CategoriaAtencion("Oral y odontológica",
            new Atencion("Exodoncia simple", TipoAtencion.Cirugia,
                "Extracción de una pieza dental visible y erupcionada en la boca, sin necesidad de cortar hueso ni encía."),
            new Atencion("Exodoncia compleja o a colgajo (terceros molares)", TipoAtencion.Cirugia,
                "Extracción de piezas retenidas, impactadas o con raíces curvas. Requiere levantar la encía (colgajo mucoperióstico), desgaste óseo (osteotomía), división del diente (odontosección) y sutura.",
                "Muelas del juicio erupcionadas o semi-erupcionadas de baja o mediana complejidad.",
                "Si la muela está completamente incluida en el hueso o muy cerca del nervio dentario inferior, se deriva a Cirugía Maxilofacial en el hospital.",
                "Escena Terceros Molares"),
            new Atencion("Frenectomía / Frenillectomía", TipoAtencion.Cirugia,
                "Corte y reposicionamiento de un frenillo labial o lingual corto.",
                "Anquiloglosia en lactantes y niños que dificulta la lactancia o el habla, o frenillo labial superior que separa los dientes."),
            new Atencion("Alveoloplastía / Regularización de reborde alveolar", TipoAtencion.Cirugia,
                "Alisado de espículas o bordes de hueso filosos que quedan después de una extracción dental, generalmente para preparar la boca antes de colocar una prótesis."),
            new Atencion("Biopsia de tejidos blandos orales", TipoAtencion.Cirugia,
                "Toma de una pequeña muestra de una lesión sospechosa en la mucosa oral para descartar patologías malignas o autoinmunes.",
                "Lesiones en encía, lengua o mejilla."),
            new Atencion("Drenaje de absceso odontogénico", TipoAtencion.Cirugia,
                "Incisión intraoral para drenar el pus acumulado por una infección dental grave (flemón).")),

        new CategoriaAtencion("Enfermería / Matronería",
            new Atencion("Inserción y retiro de implante subdérmico", TipoAtencion.Procedimiento,
                "Requiere anestesia local, una pequeña incisión con bisturí (2 mm) y disección roma superficial en el brazo.",
                "Implanon o Jadelle."),
            new Atencion("Inserción y retiro de dispositivo intrauterino (DIU)", TipoAtencion.Procedimiento,
                "Colocación o retiro ambulatorio de un dispositivo intrauterino.",
                "T de cobre."),
            new Atencion("Lavado ótico", TipoAtencion.Procedimiento,
                "Extracción de un tapón de cerumen impactado."),
            new Atencion("Retiro de cuerpos extraños en oído o nariz", TipoAtencion.Procedimiento,
                "Retiro de cuerpos extraños en el conducto auditivo externo o la fosa nasal."))
    };
}
