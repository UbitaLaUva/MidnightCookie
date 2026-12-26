using System.Collections;
using UnityEngine;

// Va en un objeto vacio ubicado DENTRO del armario, sobre el piso, donde se esconde el nino.
// Su flecha azul (Z) debe apuntar hacia afuera, hacia la habitacion.
// "Agarrar" frente al armario: abre las puertas, el nino entra y se cierran.
// "Agarrar" otra vez: se abren, el nino sale y se cierran.
// El orden 50 hace que corra despues de AgarrarObjetos.
[DefaultExecutionOrder(50)]
public class Armario : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private ThirdPersonCharacterController personaje;
    [Tooltip("Las puertas del armario. Cada una debe tener su perilla como hija")]
    [SerializeField] private Transform[] puertas;

    [Header("Ajustes")]
    [Tooltip("Desde que distancia de las puertas se puede usar")]
    [SerializeField] private float alcance = 1f;
    [SerializeField] private float anguloApertura = 100f;
    [Tooltip("Segundos que tardan las puertas en abrir o cerrar")]
    [SerializeField] private float tiempoPuertas = 0.35f;
    [Tooltip("Metros por segundo al entrar y salir")]
    [SerializeField] private float velocidadCaminar = 2.5f;

    private class Hoja
    {
        public Transform bisagra;
        public float sentido;
        public Collider[] colliders;
    }

    private InputActionsPersonaje acciones;
    private CharacterController cuerpo;
    private AgarrarObjetos manos;
    private Transform objetivoCamara;

    private Hoja[] hojas;
    private Vector3 afuera;          // direccion hacia la habitacion
    private Vector3 centroPuertas;
    private float anchoHoja;         // la mas ancha
    private float mitadAncho;        // de todo el frente del armario

    private bool ocupado;
    private bool teniaObjeto;
    private float apertura;          // 0 = cerradas, 1 = abiertas
    private Vector3 puntoSalida;
    private Vector3 camaraLocal;
    private Vector3 focoCamara;
    private float mezclaCamara;      // 0 = camara en el nino, 1 = camara frente al armario

    // Util para que la abuela sepa si puede ver al nino
    public bool Escondido { get; private set; }

    private void Awake()
    {
        acciones = new InputActionsPersonaje();
    }

    private void OnEnable()
    {
        acciones.Enable();
    }

    private void OnDisable()
    {
        acciones.Disable();
    }

    private void Start()
    {
        if (personaje == null || !PrepararPuertas())
        {
            Debug.LogError("El armario necesita el Personaje y sus puertas, cada una con Renderer y perilla hija.", this);
            enabled = false;
            return;
        }

        cuerpo = personaje.GetComponent<CharacterController>();
        manos = personaje.GetComponent<AgarrarObjetos>();
        objetivoCamara = personaje.ObjetivoCamara;
    }

    private void Update()
    {
        // Si la misma tecla acaba de soltar una caja, no debe usar tambien el armario
        bool cargando = manos != null && manos.TieneObjeto;
        bool manosLibres = !cargando && !teniaObjeto;
        teniaObjeto = cargando;

        if (ocupado || !manosLibres) return;
        if (!Escondido && !EstaAlFrente()) return;

        if (!acciones.Personaje.Agarrar.WasPressedThisFrame())
        {
            IndicadorInteraccion.Pedir(Escondido ? focoCamara : centroPuertas);
            return;
        }

        StartCoroutine(Escondido ? Salir() : Entrar());
    }

    // ---------- Entrar y salir ----------

    private IEnumerator Entrar()
    {
        ocupado = true;
        personaje.PuedeMoverse = false;
        if (manos != null) manos.enabled = false;
        ActivarColliders(false);

        Transform nino = personaje.transform;
        Bounds limites = cuerpo.bounds;
        float radio = limites.extents.x;
        float alturaPivote = nino.position.y - limites.min.y;
        float plano = Vector3.Dot(centroPuertas - transform.position, afuera);

        camaraLocal = objetivoCamara.localPosition;
        focoCamara = transform.position + afuera * (plano + radio + 0.1f);
        focoCamara.y = transform.position.y + objetivoCamara.position.y - limites.min.y;

        // Da un paso atras para que las puertas no lo golpeen al abrir
        yield return Retroceder(centroPuertas + afuera * (anchoHoja + radio + 0.05f));
        yield return MoverPuertas(1f);

        // Aqui se mueve sin colisiones, para que no se enganche con el armario
        cuerpo.enabled = false;
        puntoSalida = nino.position;
        Vector3 adentro = transform.position + Vector3.up * alturaPivote;
        yield return Llevar(adentro, -afuera, 1f);
        yield return MoverPuertas(0f);

        FijarRotacion(Quaternion.LookRotation(afuera));
        ActualizarCamara();
        ActivarColliders(true);
        Escondido = true;
        ocupado = false;
    }

    private IEnumerator Salir()
    {
        ocupado = true;
        Escondido = false;
        ActivarColliders(false);

        yield return MoverPuertas(1f);
        yield return Llevar(puntoSalida, afuera, 0f);
        cuerpo.enabled = true;
        yield return MoverPuertas(0f);

        ActivarColliders(true);
        if (manos != null) manos.enabled = true;
        personaje.PuedeMoverse = true;
        ocupado = false;
    }

    // Con colisiones: si hay un mueble detras, el nino se detiene
    private IEnumerator Retroceder(Vector3 destino)
    {
        float limite = 1f;
        while (limite > 0f)
        {
            Vector3 falta = Horizontal(destino - cuerpo.bounds.center);
            if (falta.magnitude < 0.03f) yield break;

            Vector3 paso = Vector3.ClampMagnitude(falta, velocidadCaminar * Time.deltaTime);
            cuerpo.Move(paso + Vector3.down * 0.05f);
            Girar(-afuera);
            ActualizarCamara();

            limite -= Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator Llevar(Vector3 destino, Vector3 mirada, float camaraFinal)
    {
        Transform nino = personaje.transform;
        Vector3 inicio = nino.position;
        float camaraInicial = mezclaCamara;
        float duracion = Mathf.Max(0.1f, Vector3.Distance(inicio, destino) / Mathf.Max(velocidadCaminar, 0.1f));

        for (float t = 0f; t < 1f;)
        {
            t = Mathf.Min(1f, t + Time.deltaTime / duracion);
            nino.position = Vector3.Lerp(inicio, destino, t);
            mezclaCamara = Mathf.Lerp(camaraInicial, camaraFinal, t);
            Girar(mirada);
            ActualizarCamara();
            yield return null;
        }
    }

    private void Girar(Vector3 direccion)
    {
        FijarRotacion(Quaternion.RotateTowards(
            personaje.transform.rotation, Quaternion.LookRotation(direccion), 720f * Time.deltaTime));
    }

    // El objetivo de la camara es hijo del nino: se conserva su rotacion para que la vista no gire con el
    private void FijarRotacion(Quaternion rotacion)
    {
        Quaternion vista = objetivoCamara.rotation;
        personaje.transform.rotation = rotacion;
        objetivoCamara.rotation = vista;
    }

    // Mientras esta escondido, la camara gira alrededor de un punto frente al armario.
    // Si se quedara en el nino, las puertas cerradas la pegarian a el.
    private void ActualizarCamara()
    {
        Vector3 enElNino = personaje.transform.TransformPoint(camaraLocal);
        objetivoCamara.position = Vector3.Lerp(enElNino, focoCamara, mezclaCamara);
        if (mezclaCamara <= 0f) objetivoCamara.localPosition = camaraLocal;
    }

    private bool EstaAlFrente()
    {
        if (!personaje.PuedeMoverse || !cuerpo.isGrounded) return false;

        Bounds limites = cuerpo.bounds;
        if (Mathf.Abs(limites.min.y - transform.position.y) > 1f) return false; // otro piso

        Vector3 desdePuertas = Horizontal(limites.center - centroPuertas);
        float distancia = Vector3.Dot(desdePuertas, afuera);
        float costado = (desdePuertas - afuera * distancia).magnitude;

        return distancia > 0f
            && distancia <= limites.extents.x + alcance
            && costado <= mitadAncho
            && Vector3.Dot(personaje.transform.forward, afuera) < 0f; // mira hacia el armario
    }

    // ---------- Puertas ----------

    private IEnumerator MoverPuertas(float objetivo)
    {
        while (!Mathf.Approximately(apertura, objetivo))
        {
            apertura = Mathf.MoveTowards(apertura, objetivo, Time.deltaTime / Mathf.Max(tiempoPuertas, 0.01f));
            float angulo = Mathf.SmoothStep(0f, anguloApertura, apertura);
            foreach (Hoja h in hojas)
            {
                h.bisagra.rotation = Quaternion.AngleAxis(angulo * h.sentido, Vector3.up);
            }
            yield return null;
        }
    }

    // Se apagan mientras se mueven, para que no empujen al nino ni acerquen la camara
    private void ActivarColliders(bool activos)
    {
        foreach (Hoja h in hojas)
        {
            foreach (Collider c in h.colliders) c.enabled = activos;
        }
    }

    private bool PrepararPuertas()
    {
        afuera = Horizontal(transform.forward).normalized;
        if (puertas == null || puertas.Length == 0) return false;

        // Primero se miden todas y luego se crean las bisagras
        Vector3[] puntos = new Vector3[puertas.Length];
        Vector3[] direcciones = new Vector3[puertas.Length];
        float[] anchos = new float[puertas.Length];
        centroPuertas = Vector3.zero;

        for (int i = 0; i < puertas.Length; i++)
        {
            if (!MedirPuerta(puertas[i], out puntos[i], out direcciones[i], out anchos[i])) return false;
            centroPuertas += (puntos[i] + direcciones[i] * (anchos[i] * 0.5f)) / puertas.Length;
            anchoHoja = Mathf.Max(anchoHoja, anchos[i]);
            mitadAncho += anchos[i] * 0.5f;
        }

        hojas = new Hoja[puertas.Length];
        for (int i = 0; i < puertas.Length; i++)
        {
            // Bisagra sin escala, para que la puerta no se deforme al girar
            Transform bisagra = new GameObject("Bisagra de " + puertas[i].name).transform;
            bisagra.position = puntos[i];
            puertas[i].SetParent(bisagra, true);

            hojas[i] = new Hoja
            {
                bisagra = bisagra,
                sentido = Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, direcciones[i]), afuera)),
                colliders = puertas[i].GetComponentsInChildren<Collider>()
            };
        }
        return true;
    }

    // La bisagra es el borde contrario a la perilla
    private static bool MedirPuerta(Transform puerta, out Vector3 punto, out Vector3 direccion, out float ancho)
    {
        punto = direccion = Vector3.zero;
        ancho = 0f;
        if (puerta == null) return false;

        Renderer hoja = puerta.GetComponent<Renderer>();
        if (hoja == null || puerta.childCount == 0) return false;

        Vector3 centro = puerta.TransformPoint(hoja.localBounds.center);
        Vector3 haciaPerilla = Vector3.zero;
        for (int i = 0; i < puerta.childCount; i++)
        {
            haciaPerilla += Horizontal(puerta.GetChild(i).position - centro);
        }

        // El eje mas parecido a la vertical es el alto. De los otros dos, el mas largo es el ancho
        Vector3[] ejes = { puerta.right, puerta.up, puerta.forward };
        int alto = 0;
        for (int i = 1; i < 3; i++)
        {
            if (Mathf.Abs(ejes[i].y) > Mathf.Abs(ejes[alto].y)) alto = i;
        }

        int lado = -1;
        float mitad = 0f;
        for (int i = 0; i < 3; i++)
        {
            float medida = Mathf.Abs(hoja.localBounds.extents[i] * puerta.lossyScale[i]);
            if (i != alto && medida > mitad)
            {
                mitad = medida;
                lado = i;
            }
        }
        if (lado < 0) return false;

        direccion = Horizontal(ejes[lado] * Mathf.Sign(Vector3.Dot(ejes[lado], haciaPerilla))).normalized;
        ancho = mitad * 2f;
        punto = centro - direccion * mitad;
        return true;
    }

    private static Vector3 Horizontal(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    // Al seleccionarlo: caja amarilla = nino escondido, flecha azul = afuera, esferas rojas = bisagras
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying) return;

        if (personaje != null && personaje.TryGetComponent(out CharacterController cc))
        {
            Vector3 medida = cc.bounds.size;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(transform.position + Vector3.up * (medida.y * 0.5f), medida);
        }

        Gizmos.color = Color.blue;
        Gizmos.DrawLine(transform.position, transform.position + Horizontal(transform.forward).normalized);

        if (puertas == null) return;
        Gizmos.color = Color.red;
        foreach (Transform p in puertas)
        {
            if (MedirPuerta(p, out Vector3 punto, out _, out _)) Gizmos.DrawSphere(punto, 0.05f);
        }
    }
}