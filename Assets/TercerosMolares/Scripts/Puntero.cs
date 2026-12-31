using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Junta mouse y dedos en un solo cursor y separa lo que es usar el instrumento de lo que es mover la cámara.
/// Mouse: clic izquierdo usa; clic derecho, rueda, flechas o arrastrar una zona libre mueven la cámara.
/// Dedos: uno usa el instrumento (o mueve la cámara en una zona libre); dos giran y acercan.
/// </summary>
public class Puntero
{
    enum Papel { Uso, Camara, Boton, Agua }

    /// <summary>Se está jugando con los dedos.</summary>
    public bool Tactil { get; private set; } = Application.isMobilePlatform;
    /// <summary>Posición en píxeles de pantalla.</summary>
    public Vector2 Posicion { get; private set; }
    /// <summary>Movimiento del cuadro, medido como si la pantalla tuviera 1080 de alto.</summary>
    public Vector2 Movimiento { get; private set; }
    public bool Presiona { get; private set; }
    public bool Clic { get; private set; }
    /// <summary>Soltó en este cuadro algo que estaba usando.</summary>
    public bool Suelta { get; private set; }
    /// <summary>Segundos que lleva (o llevaba) presionado.</summary>
    public float Duracion { get; private set; }
    /// <summary>Hay algún botón o dedo abajo, sirva para lo que sirva.</summary>
    public bool Ocupado { get; private set; }
    public bool Agua { get; private set; }
    /// <summary>Grados que hay que girar la cámara en este cuadro.</summary>
    public Vector2 Giro { get; private set; }
    /// <summary>Cuánto se aleja (más de 1) o se acerca (menos de 1) la cámara en este cuadro.</summary>
    public float Zoom { get; private set; } = 1;
    public bool Centrar { get; private set; }

    /// <summary>Con los dedos, la punta queda esta distancia más arriba para que el dedo no la tape.</summary>
    public float Levante;

    public Func<Vector2, bool> SobreBoton, SobreAgua, ZonaLibre;

    const float GradosPorPixel = 0.2f;
    readonly Dictionary<int, Papel> dedos = new Dictionary<int, Papel>();
    readonly List<TouchControl> activos = new List<TouchControl>();
    readonly List<int> idos = new List<int>();
    Papel papelMouse;
    Vector2 dedoAntes, centroAntes;
    float separacionAntes, ultimoToque = -10;
    int dedosAntes;
    bool gestoDeDos, izquierdoAntes;

    static float Escala => Mathf.Max(1, Screen.height) / 1080f;

    public void Actualizar()
    {
        bool antes = Presiona;
        Giro = Movimiento = Vector2.zero;
        Zoom = 1;
        Clic = Suelta = Presiona = Ocupado = Agua = Centrar = false;

        if (!Dedos(antes)) Mouse_(antes);
        Teclado();
        if (Presiona) Duracion = Clic ? 0 : Duracion + Time.deltaTime;
    }

    bool Dedos(bool antes)
    {
        var pantalla = Touchscreen.current;
        if (pantalla == null) return false;
        activos.Clear();
        foreach (var t in pantalla.touches) if (t.press.isPressed) activos.Add(t);

        // dedos que ya se levantaron
        idos.Clear();
        foreach (var id in dedos.Keys)
        {
            bool sigue = false;
            foreach (var t in activos) if (t.touchId.ReadValue() == id) sigue = true;
            if (!sigue) idos.Add(id);
        }
        foreach (int id in idos) dedos.Remove(id);

        if (activos.Count == 0)
        {
            bool toque = Time.unscaledTime - ultimoToque < 0.4f;
            // se levantó recién, aunque el cuadro anterior haya tardado mucho
            bool recien = dedosAntes > 0;
            if (recien) ultimoToque = Time.unscaledTime;
            if ((toque || recien) && antes && !gestoDeDos) Suelta = true;
            gestoDeDos = false;
            dedosAntes = 0;
            return toque || recien; // algunos teléfonos repiten el toque como si fuera un mouse
        }

        Tactil = Ocupado = true;
        ultimoToque = Time.unscaledTime;
        TouchControl uno = null, dos = null;
        bool nuevo = false;
        foreach (var t in activos)
        {
            int id = t.touchId.ReadValue();
            var p = t.position.ReadValue();
            bool primero = false;
            if (!dedos.TryGetValue(id, out var papel))
            {
                primero = true;
                papel = SobreAgua(p) ? Papel.Agua : SobreBoton(p) ? Papel.Boton : ZonaLibre(p) ? Papel.Camara : Papel.Uso;
                dedos[id] = papel;
            }
            if (papel == Papel.Agua) Agua = true;
            else if (papel != Papel.Boton)
            {
                if (uno == null) { uno = t; nuevo = primero; }
                else if (dos == null) dos = t;
            }
        }

        int cuantos = dos != null ? 2 : uno != null ? 1 : 0;
        if (cuantos == 2)
        {
            gestoDeDos = true;
            Vector2 a = uno.position.ReadValue(), b = dos.position.ReadValue();
            var centro = (a + b) / 2;
            float separacion = Mathf.Max(20, (a - b).magnitude);
            if (dedosAntes == 2)
            {
                Giro = (centro - centroAntes) / Escala * GradosPorPixel;
                Zoom = separacionAntes / separacion;
            }
            centroAntes = centro;
            separacionAntes = separacion;
        }
        else if (cuantos == 1)
        {
            var p = uno.position.ReadValue();
            var mueve = nuevo || dedosAntes != 1 ? Vector2.zero : (p - dedoAntes) / Escala;
            dedoAntes = p;
            if (dedos[uno.touchId.ReadValue()] == Papel.Camara) { if (!gestoDeDos) Giro = mueve * GradosPorPixel; }
            else if (!gestoDeDos)
            {
                Posicion = p + Vector2.up * Levante * Escala;
                Movimiento = mueve;
                Presiona = true;
                Clic = nuevo;
            }
        }
        else if (antes && !gestoDeDos) Suelta = true; // queda solo el dedo del agua
        dedosAntes = cuantos;
        return true;
    }

    void Mouse_(bool antes)
    {
        var m = Mouse.current;
        if (m == null) return;
        var delta = m.delta.ReadValue();
        bool izquierdo = m.leftButton.isPressed, otro = m.rightButton.isPressed || m.middleButton.isPressed;
        if (delta != Vector2.zero || izquierdo || otro) Tactil = false;
        bool izquierdoPrevio = izquierdoAntes;
        izquierdoAntes = izquierdo;
        if (Tactil) return;
        Posicion = m.position.ReadValue();
        Movimiento = delta / Escala;
        Ocupado = izquierdo || otro;

        // se compara con el cuadro anterior para no perder un clic si el juego se pega un momento
        if (izquierdo && !izquierdoPrevio)
            papelMouse = SobreBoton(Posicion) ? Papel.Boton : ZonaLibre(Posicion) ? Papel.Camara : Papel.Uso;
        Presiona = izquierdo && papelMouse == Papel.Uso;
        Clic = Presiona && !antes;
        Suelta = antes && !Presiona;
        if (otro || izquierdo && papelMouse == Papel.Camara) Giro = Movimiento * GradosPorPixel;

        float rueda = m.scroll.ReadValue().y;
        if (Mathf.Abs(rueda) > 20) rueda /= 120; // según el sistema, un paso de rueda llega como 1 o como 120
        Zoom = Mathf.Exp(-Mathf.Clamp(rueda, -3, 3) * 0.07f);
    }

    void Teclado()
    {
        var k = Keyboard.current;
        if (k == null) return;
        if (k.spaceKey.isPressed) Agua = true;
        float x = (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0);
        float y = (k.upArrowKey.isPressed || k.wKey.isPressed ? 1 : 0) - (k.downArrowKey.isPressed || k.sKey.isPressed ? 1 : 0);
        Giro -= new Vector2(x, y) * 55 * Time.deltaTime;
        float z = (k.qKey.isPressed ? 1 : 0) - (k.eKey.isPressed ? 1 : 0);
        Zoom *= Mathf.Exp(z * 0.9f * Time.deltaTime);
        Centrar = k.rKey.wasPressedThisFrame;
    }
}
