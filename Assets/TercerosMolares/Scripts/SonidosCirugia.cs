using UnityEngine;

/// <summary>Sonidos hechos por código: turbina, aspiración con suero, monitor cardíaco y avisos.</summary>
public class SonidosCirugia : MonoBehaviour
{
    [Range(0, 1)] public float volumen = 0.6f;

    AudioSource fresa, agua, unico;
    AudioClip pitido, bien, mal, crujido;
    float proximoPitido;

    public bool Fresando { get; set; }
    public bool Tocando { get; set; }
    public bool Irrigando { get; set; }
    public bool Monitor { get; set; }
    public float Pulso { get; set; } = 72;

    const int Hz = 44100;

    void Awake()
    {
        var azar = new System.Random(7);
        float previo = 0;
        fresa = Fuente(Crear("Turbina", 1f, t =>
        {
            float s = 0;
            for (int k = 1; k < 7; k++) s += Mathf.Sin(2 * Mathf.PI * 620 * k * t) / (k * 1.3f);
            return s * 0.22f + ((float)azar.NextDouble() * 2 - 1) * 0.05f;
        }), true);
        agua = Fuente(Crear("Suero", 2f, t =>
        {
            previo = Mathf.Lerp(previo, (float)azar.NextDouble() * 2 - 1, 0.35f);
            return previo * 0.4f;
        }), true);
        unico = Fuente(null, false);
        pitido = Crear("Monitor", 0.09f, t => Mathf.Sin(2 * Mathf.PI * 880 * t) * 0.16f * Mathf.Min(1, (0.09f - t) * 60) * Mathf.Min(1, t * 300));
        bien = Crear("Bien", 0.5f, t => (Mathf.Sin(2 * Mathf.PI * 660 * t) + (t > 0.12f ? Mathf.Sin(2 * Mathf.PI * 990 * t) : 0)) * 0.16f * Mathf.Exp(-t * 7));
        mal = Crear("Mal", 0.35f, t => Mathf.Sign(Mathf.Sin(2 * Mathf.PI * 150 * t)) * 0.12f * Mathf.Exp(-t * 9));
        crujido = Crear("Crujido", 0.25f, t => ((float)azar.NextDouble() * 2 - 1) * 0.5f * Mathf.Exp(-t * 28) * (Mathf.Sin(t * 900) > 0 ? 1 : 0.2f));
    }

    AudioSource Fuente(AudioClip clip, bool bucle)
    {
        var f = gameObject.AddComponent<AudioSource>();
        f.clip = clip; f.loop = bucle; f.playOnAwake = false; f.volume = 0; f.spatialBlend = 0;
        if (bucle) f.Play(); else f.volume = 1;
        return f;
    }

    static AudioClip Crear(string nombre, float segundos, System.Func<float, float> onda)
    {
        var datos = new float[(int)(Hz * segundos)];
        for (int i = 0; i < datos.Length; i++) datos[i] = onda((float)i / Hz);
        var clip = AudioClip.Create(nombre, datos.Length, 1, Hz, false);
        clip.SetData(datos, 0);
        return clip;
    }

    void Update()
    {
        float dt = Time.deltaTime * 9;
        fresa.volume = Mathf.Lerp(fresa.volume, Fresando ? 0.32f * volumen : 0, dt);
        fresa.pitch = Mathf.Lerp(fresa.pitch, !Fresando ? 0.5f : Tocando ? 0.82f + 0.04f * Mathf.Sin(Time.time * 40) : 1.15f, dt);
        agua.volume = Mathf.Lerp(agua.volume, Irrigando ? 0.5f * volumen : 0, dt);
        if (!Monitor || Time.time < proximoPitido) return;
        proximoPitido = Time.time + 60 / Mathf.Max(40, Pulso);
        unico.PlayOneShot(pitido, volumen * 0.5f);
    }

    public void Bien() => unico.PlayOneShot(bien, volumen);
    public void Mal() => unico.PlayOneShot(mal, volumen);
    public void Crujido() => unico.PlayOneShot(crujido, volumen);
}
