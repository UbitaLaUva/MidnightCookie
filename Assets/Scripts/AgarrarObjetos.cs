using System.Collections;
using UnityEngine;

// Va en el personaje, junto al CharacterController.
// Los objetos que se pueden agarrar necesitan: Collider + Rigidbody + la capa "Agarrable".
[RequireComponent(typeof(CharacterController))]
public class AgarrarObjetos : MonoBehaviour
{
    [Header("Deteccion")]
    [SerializeField] private LayerMask capaAgarrable;
    [Tooltip("Hasta que distancia del cuerpo alcanza un objeto")]
    [SerializeField] private float alcance = 0.8f;
    [Tooltip("Ancho de la zona de deteccion frente al personaje")]
    [SerializeField] private float ancho = 0.8f;

    [Header("Sujecion")]
    [Tooltip("Espacio entre el cuerpo y el objeto")]
    [SerializeField] private float separacion = 0.1f;
    [Tooltip("Sube o baja el objeto respecto al centro del cuerpo")]
    [SerializeField] private float alturaExtra = 0f;
    [SerializeField] private float fuerzaSeguimiento = 15f;
    [SerializeField] private float velocidadMaxima = 15f;
    [Tooltip("Si el objeto se atora y queda mas lejos que esto, se suelta solo")]
    [SerializeField] private float distanciaParaSoltar = 1f;

    private const float TiempoAtorado = 0.5f;

    private InputActionsPersonaje acciones;
    private CharacterController characterController;
    private Collider[] collidersPersonaje;
    private readonly Collider[] detectados = new Collider[16];

    // Objeto que se tiene en las manos
    private Rigidbody objeto;
    private Collider[] collidersObjeto;
    private Quaternion rotacionRelativa;
    private Vector3 mitadObjeto;
    private bool teniaGravedad;
    private float tiempoLejos;

    // Objeto recien soltado que todavia toca al personaje
    private Collider[] collidersEnEspera;
    private Coroutine rutinaEspera;

    public bool TieneObjeto => objeto != null;

    private void Awake()
    {
        acciones = new InputActionsPersonaje();
        characterController = GetComponent<CharacterController>();
        collidersPersonaje = GetComponentsInChildren<Collider>();
    }

    private void OnEnable()
    {
        acciones.Enable();
    }

    private void OnDisable()
    {
        acciones.Disable();
        Soltar();
        TerminarEspera();
    }

    private void Update()
    {
        bool presiono = acciones.Personaje.Agarrar.WasPressedThisFrame();

        if (TieneObjeto)
        {
            if (presiono) Soltar();
            return;
        }

        Rigidbody cercano = BuscarCercano();
        if (cercano == null) return;

        if (presiono) Agarrar(cercano);
        else IndicadorInteraccion.Pedir(PuntoIndicador(cercano), 1); // la caja tiene prioridad sobre la puerta
    }

    private void FixedUpdate()
    {
        if (!TieneObjeto) return;

        // Se mueve con velocidad (no con transform) para que choque con las paredes
        // en vez de atravesarlas.
        Vector3 diferencia = PuntoSujecion() - objeto.worldCenterOfMass;
        Vector3 velocidad = characterController.velocity + diferencia * fuerzaSeguimiento;
        objeto.linearVelocity = Vector3.ClampMagnitude(velocidad, velocidadMaxima);

        Quaternion giro = transform.rotation * rotacionRelativa * Quaternion.Inverse(objeto.rotation);
        giro.ToAngleAxis(out float angulo, out Vector3 eje);
        if (angulo > 180f) angulo -= 360f;
        objeto.angularVelocity = Mathf.Abs(angulo) > 0.1f
            ? eje * (angulo * Mathf.Deg2Rad * fuerzaSeguimiento)
            : Vector3.zero;

        // Si se quedo atorado detras de algo, se suelta
        tiempoLejos = diferencia.magnitude > distanciaParaSoltar ? tiempoLejos + Time.fixedDeltaTime : 0f;
        if (tiempoLejos > TiempoAtorado) Soltar();
    }

    private Rigidbody BuscarCercano()
    {
        ZonaDeteccion(out Vector3 centro, out Vector3 mitad);
        int cantidad = Physics.OverlapBoxNonAlloc(
            centro, mitad, detectados, transform.rotation, capaAgarrable, QueryTriggerInteraction.Ignore);

        Rigidbody masCercano = null;
        float menorDistancia = float.MaxValue;
        Vector3 cuerpo = characterController.bounds.center;

        for (int i = 0; i < cantidad; i++)
        {
            Rigidbody rb = detectados[i].attachedRigidbody;
            if (rb == null || rb.isKinematic) continue;

            float distancia = (detectados[i].bounds.ClosestPoint(cuerpo) - cuerpo).sqrMagnitude;
            if (distancia < menorDistancia)
            {
                menorDistancia = distancia;
                masCercano = rb;
            }
        }

        return masCercano;
    }

    // Encima del objeto
    private static Vector3 PuntoIndicador(Rigidbody rb)
    {
        Collider c = rb.GetComponentInChildren<Collider>();
        return new Vector3(c.bounds.center.x, c.bounds.max.y, c.bounds.center.z);
    }

    private void Agarrar(Rigidbody rb)
    {
        TerminarEspera();

        objeto = rb;
        collidersObjeto = rb.GetComponentsInChildren<Collider>();
        rotacionRelativa = Quaternion.Inverse(transform.rotation) * rb.rotation;
        tiempoLejos = 0f;

        Bounds limites = collidersObjeto[0].bounds;
        foreach (Collider c in collidersObjeto) limites.Encapsulate(c.bounds);
        mitadObjeto = limites.extents;

        teniaGravedad = rb.useGravity;
        rb.useGravity = false;
        rb.maxAngularVelocity = 20f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        // Mientras lo carga, el objeto no empuja ni bloquea al personaje
        IgnorarPersonaje(collidersObjeto, true);
    }

    public void Soltar()
    {
        if (!TieneObjeto) return;

        objeto.useGravity = teniaGravedad;
        objeto.linearVelocity = Vector3.zero;
        objeto.angularVelocity = Vector3.zero;
        objeto = null;

        collidersEnEspera = collidersObjeto;
        collidersObjeto = null;

        if (isActiveAndEnabled) rutinaEspera = StartCoroutine(EsperarSeparacion());
    }

    // El objeto vuelve a ser solido para el personaje cuando ya no se tocan,
    // asi no lo empuja ni lo deja atrapado adentro.
    private IEnumerator EsperarSeparacion()
    {
        var espera = new WaitForFixedUpdate();
        do yield return espera;
        while (TocaAlPersonaje(collidersEnEspera));

        rutinaEspera = null;
        TerminarEspera();
    }

    private void TerminarEspera()
    {
        if (rutinaEspera != null) StopCoroutine(rutinaEspera);
        rutinaEspera = null;

        if (collidersEnEspera != null) IgnorarPersonaje(collidersEnEspera, false);
        collidersEnEspera = null;
    }

    private bool TocaAlPersonaje(Collider[] colliders)
    {
        Bounds cuerpo = characterController.bounds;
        float radio = cuerpo.extents.x;
        Vector3 medio = Vector3.up * Mathf.Max(0f, cuerpo.extents.y - radio);

        int cantidad = Physics.OverlapCapsuleNonAlloc(
            cuerpo.center - medio, cuerpo.center + medio, radio, detectados, capaAgarrable);

        for (int i = 0; i < cantidad; i++)
        {
            if (System.Array.IndexOf(colliders, detectados[i]) >= 0) return true;
        }
        return false;
    }

    private void IgnorarPersonaje(Collider[] colliders, bool ignorar)
    {
        foreach (Collider a in colliders)
        {
            foreach (Collider b in collidersPersonaje)
            {
                if (a != null && b != null) Physics.IgnoreCollision(a, b, ignorar);
            }
        }
    }

    // Frente al cuerpo, segun el tamano del objeto y sin que arrastre por el piso
    private Vector3 PuntoSujecion()
    {
        Bounds cuerpo = characterController.bounds;
        float distancia = cuerpo.extents.x + separacion + Mathf.Max(mitadObjeto.x, mitadObjeto.z);

        Vector3 punto = cuerpo.center + transform.forward * distancia;
        punto.y = Mathf.Max(cuerpo.center.y + alturaExtra, cuerpo.min.y + mitadObjeto.y + 0.1f);
        return punto;
    }

    // Caja frente al personaje, de pies a cabeza. Empieza un poco por encima de los pies
    // para no agarrar la caja sobre la que esta parado.
    private void ZonaDeteccion(out Vector3 centro, out Vector3 mitad)
    {
        Bounds cuerpo = characterController.bounds;
        centro = cuerpo.center + transform.forward * (cuerpo.extents.x + alcance * 0.5f);
        mitad = new Vector3(ancho * 0.5f, cuerpo.extents.y - 0.05f, alcance * 0.5f);
    }

    // Dibuja la zona de deteccion en la ventana Scene al seleccionar el personaje
    private void OnDrawGizmosSelected()
    {
        if (characterController == null) characterController = GetComponent<CharacterController>();
        ZonaDeteccion(out Vector3 centro, out Vector3 mitad);
        Gizmos.color = Color.yellow;
        Gizmos.matrix = Matrix4x4.TRS(centro, transform.rotation, Vector3.one);
        Gizmos.DrawWireCube(Vector3.zero, mitad * 2f);
    }
}