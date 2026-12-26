using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class ObjetoRuidoso : MonoBehaviour
{
    [SerializeField] private AudioClip[] sonidos;
    [Range(0f, 1f)]
    [SerializeField] private float volumen = 1f;
    [Range(0f, 0.3f)]
    [SerializeField] private float variacionTono = 0.08f;
    [SerializeField] private float espera = 1f;

    private AudioSource fuente;
    private float siguienteSonido;

    private void Awake()
    {
        fuente = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter(Collider otro)
    {
        // Solo reacciona al niño, no a cajas ni pelotas
        if (!otro.TryGetComponent(out CharacterController _)) return;
        if (sonidos == null || sonidos.Length == 0 || Time.time < siguienteSonido) return;

        siguienteSonido = Time.time + espera;
        fuente.pitch = 1f + Random.Range(-variacionTono, variacionTono);
        fuente.PlayOneShot(sonidos[Random.Range(0, sonidos.Length)], volumen);
    }
}