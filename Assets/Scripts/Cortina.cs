using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

/// <summary>Funde a oscuro al cambiar de escena. Usa el elemento "cortina" de cada pantalla.</summary>
public static class Cortina
{
    public static void Abrir(VisualElement raiz)
    {
        var cortina = raiz.Q("cortina");
        cortina.AddToClassList("cortina-cerrada");
        cortina.schedule.Execute(() => cortina.RemoveFromClassList("cortina-cerrada")).StartingIn(60);
    }

    public static void IrA(VisualElement raiz, string escena)
    {
        var cortina = raiz.Q("cortina");
        if (cortina.pickingMode == PickingMode.Position) return; // ya está cambiando
        cortina.pickingMode = PickingMode.Position;
        cortina.AddToClassList("cortina-cerrada");
        cortina.schedule.Execute(() => SceneManager.LoadScene(escena)).StartingIn(380);
    }
}
