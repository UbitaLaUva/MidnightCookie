using UnityEngine;

// Va en un objeto vacio sobre la parte del piso que cruje. Su Box Collider (Is Trigger) marca la zona.
// Cruje si el nino camina normal. No suena si camina lento, va agachado o acostado, o esta quieto.
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(AudioSource))]
public class SueloCrujiente : MonoBehaviour
{
    [Tooltip("Si pones varios, elige uno al azar cada vez")]
    [SerializeField] private AudioClip[] crujidos;
    [Tooltip("Metros que camina el nino entre un crujido y el siguiente")]
    [SerializeField] private float distanciaEntreCrujidos = 1.2f;
    [Range(0f, 1f)]
    [SerializeField] private float volumen = 1f;
    [Tooltip("Cambia un poco el tono cada vez, para que no suene repetido")]
    [Range(0f, 0.3f)]
    [SerializeField] private float variacionTono = 0.1f;

    private AudioSource fuente;
    private ThirdPersonCharacterController personaje;
    private CharacterController cuerpo;
    private Vector3 posicionAnterior;
    private float recorrido;

    // Se ejecuta en el editor al agregar el script: deja todo configurado
    private void Reset()
    {
        BoxCollider zona = GetComponent<BoxCollider>();
        zona.isTrigger = true;
        zona.size = new Vector3(1.5f, 0.5f, 1.5f);
        zona.center = new Vector3(0f, 0.25f, 0f);

        AudioSource audio = GetComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.loop = false;
        audio.spatialBlend = 1f;
        audio.minDistance = 2f;
        audio.maxDistance = 15f;
    }

    private void Awake()
    {
        fuente = GetComponent<AudioSource>();
    }

    private void OnTriggerEnter(Collider otro)
    {
        if (!otro.TryGetComponent(out ThirdPersonCharacterController nino)) return;

        personaje = nino;
        cuerpo = nino.GetComponent<CharacterController>();
        posicionAnterior = nino.transform.position;
        recorrido = distanciaEntreCrujidos; // el primer paso cruje de inmediato
    }

    private void OnTriggerExit(Collider otro)
    {
        if (personaje != null && otro.gameObject == personaje.gameObject) personaje = null;
    }

    private void Update()
    {
        if (personaje == null) return;

        Vector3 paso = personaje.transform.position - posicionAnterior;
        posicionAnterior = personaje.transform.position;
        paso.y = 0f;

        // Quieto, en el aire, sin ruido o con el movimiento pausado: no cuenta
        if (paso.magnitude < 0.0001f || !personaje.HaceRuido || !personaje.PuedeMoverse || !cuerpo.isGrounded) return;

        recorrido += paso.magnitude;
        if (recorrido < distanciaEntreCrujidos) return;

        recorrido = 0f;
        Crujir();
    }

    private void Crujir()
    {
        if (crujidos == null || crujidos.Length == 0) return;

        fuente.pitch = 1f + Random.Range(-variacionTono, variacionTono);
        fuente.PlayOneShot(crujidos[Random.Range(0, crujidos.Length)], volumen);
    }

    // Muestra la zona siempre en la ventana Scene, porque el objeto es invisible
    private void OnDrawGizmos()
    {
        BoxCollider zona = GetComponent<BoxCollider>();
        if (zona == null) return;

        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.6f, 0f, 0.25f);
        Gizmos.DrawCube(zona.center, zona.size);
    }
}