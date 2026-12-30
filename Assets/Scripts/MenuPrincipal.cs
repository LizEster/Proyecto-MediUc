using UnityEngine;
using UnityEngine.UIElements;

/// <summary>Menú de inicio (escena Menu). El nombre y la frase se cambian aquí, en el Inspector.</summary>
[RequireComponent(typeof(UIDocument))]
public class MenuPrincipal : MonoBehaviour
{
    [SerializeField] string nombreDelJuego = "MediUc";
    [SerializeField, TextArea] string frase = "Aprende cirugía menor y procedimientos con tus propias manos.";

    void OnEnable()
    {
        var raiz = GetComponent<UIDocument>().rootVisualElement;
        var ayuda = raiz.Q("ayuda");
        var jugar = raiz.Q<Button>("jugar");
        var como = raiz.Q<Button>("como");
        raiz.Q<Label>("nombre").text = nombreDelJuego;
        raiz.Q<Label>("frase").text = frase;

        jugar.clicked += () => Cortina.IrA(raiz, "Atenciones");
        raiz.Q<Button>("molares").clicked += () => Cortina.IrA(raiz, "Escena Terceros Molares");
        como.clicked += () => { ayuda.RemoveFromClassList("oculto"); raiz.Q<Button>("cerrar").Focus(); };
        raiz.Q<Button>("cerrar").clicked += () => { ayuda.AddToClassList("oculto"); como.Focus(); };
        raiz.Q<Button>("salir").clicked += Salir;

        Cortina.Abrir(raiz);
        jugar.schedule.Execute(() => jugar.Focus()).StartingIn(100);
    }

    static void Salir()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
