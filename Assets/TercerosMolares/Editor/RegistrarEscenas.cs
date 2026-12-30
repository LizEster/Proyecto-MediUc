using System.Linq;
using UnityEditor;

/// <summary>
/// Mantiene en la lista de escenas del juego (Build Profiles) las que se abren entre sí.
/// Sin esto, Unity no puede pasar del menú a Atenciones, a la cirugía ni volver.
/// </summary>
[InitializeOnLoad]
static class RegistrarEscenas
{
    const string Menu = "Assets/Scenes/Menu.unity"; // va primera: es la que abre el juego exportado

    static readonly string[] Necesarias =
    {
        "Assets/Scenes/Atenciones.unity",
        "Assets/Scenes/Escena Terceros Molares.unity"
    };

    static RegistrarEscenas() => EditorApplication.delayCall += Registrar;

    static void Registrar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var escenas = EditorBuildSettings.scenes.ToList();
        int antes = escenas.Count;
        if (escenas.All(e => e.path != Menu) && AssetDatabase.LoadAssetAtPath<SceneAsset>(Menu) != null)
            escenas.Insert(0, new EditorBuildSettingsScene(Menu, true));
        foreach (var ruta in Necesarias)
            if (escenas.All(e => e.path != ruta) && AssetDatabase.LoadAssetAtPath<SceneAsset>(ruta) != null)
                escenas.Add(new EditorBuildSettingsScene(ruta, true));
        if (escenas.Count != antes) EditorBuildSettings.scenes = escenas.ToArray();
    }
}
