using UnityEngine;

// Va directamente en la puerta (Puerta1), que tiene las perillas como hijas.
// 1. Presionas "Agarrar" cerca de una perilla y la puerta se entreabre.
// 2. Desde ahi el nino la termina de abrir al caminar junto a ella: por fuera, por dentro o por el borde.
// 3. Para cerrarla es igual: "Agarrar" la mueve un poco y el nino la termina de cerrar al caminar junto a ella.
//    Si esta detras de la puerta abierta, tambien la cierra con solo empujarla, sin presionar nada.
// Siempre abre hacia el mismo lado. La bisagra se calcula sola: es el borde contrario a las perillas.
// El orden 50 hace que corra despues del script de movimiento.
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(Collider))]
public class PuertaConPerilla : MonoBehaviour
{
    [SerializeField] private CharacterController personaje;
    [Tooltip("Si lo dejas vacio, usa los hijos directos de la puerta")]
    [SerializeField] private Transform[] perillas;

    [Header("Apertura")]
    [Tooltip("Marcalo si la puerta abre hacia afuera de la habitacion. La linea verde en Scene muestra hacia donde abre")]
    [SerializeField] private bool abrirHaciaOtroLado = false;
    [SerializeField] private float anguloEntreabierta = 12f;
    [SerializeField] private float velocidadEntreabrir = 30f;
    [SerializeField] private float anguloMaximo = 100f;

    [Header("Perilla")]
    [Tooltip("Distancia horizontal entre el cuerpo y la perilla")]
    [SerializeField] private float alcanceManos = 0.7f;
    [Tooltip("Que tan arriba de la cabeza alcanza. Usa un valor negativo para que alcance menos")]
    [SerializeField] private float alcanceSobreCabeza = 0f;

    [Header("Abrir con el cuerpo")]
    [Tooltip("Espacio entre el cuerpo y la puerta al empujar: el largo de los brazos")]
    [SerializeField] private float largoBrazos = 0.25f;
    [Tooltip("Grados por segundo. Menos velocidad = puerta mas pesada")]
    [SerializeField] private float velocidadEmpuje = 120f;
    [Tooltip("Que tan rapido arranca y frena la puerta")]
    [SerializeField] private float aceleracion = 400f;
    [Tooltip("Que tan rapido frena al cerrarse despues del empujon. Menos = sigue de largo hasta cerrar")]
    [SerializeField] private float frenoAlCerrar = 60f;
    [Tooltip("Metros por segundo con que el nino se hace a un lado si camina contra la puerta por dentro")]
    [SerializeField] private float velocidadRodear = 1.5f;

    private const float Holgura = 0.08f;
    private const float AnguloParaEmpujarPorDetras = 60f;

    private InputActionsPersonaje acciones;
    private AgarrarObjetos manos;
    private Collider colliderPuerta;
    private Rigidbody bisagra;

    // Medidas tomadas con la puerta cerrada
    private Vector3 puntoBisagra;
    private Vector3 direccionCerrada; // de la bisagra hacia el borde libre
    private float anchoPuerta;

    private bool sinSeguro;
    private bool entreabriendo;
    private bool cerrando;           // true = al caminar la cierra, false = al caminar la abre
    private float objetivoCierre;
    private bool teniaObjeto;
    private float angulo;            // 0 = cerrada, siempre crece hacia el mismo lado
    private float velocidadAngular;
    private Vector3 direccionCaminar;
    private bool rodeando;
    private float avanceRodeo;

    private float Sentido => abrirHaciaOtroLado ? -1f : 1f;
    private Vector3 DireccionPuerta => Quaternion.AngleAxis(angulo * Sentido, Vector3.up) * direccionCerrada;
    private Vector3 HaciaDondeAbre => Vector3.Cross(Vector3.up, DireccionPuerta) * Sentido;

    private void Awake()
    {
        acciones = new InputActionsPersonaje();
        colliderPuerta = GetComponent<Collider>();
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
        perillas = ObtenerPerillas();

        if (personaje == null || !MedirPuerta(perillas))
        {
            Debug.LogError("La puerta necesita el Personaje asignado, un Renderer y al menos una perilla hija.", this);
            enabled = false;
            return;
        }

        manos = personaje.GetComponent<AgarrarObjetos>();
        CrearBisagra();
    }

    private void Update()
    {
        LeerCaminar();

        // Si la misma tecla acaba de soltar una caja, no debe mover tambien la puerta
        bool manosLibres = personaje.enabled && !ManosOcupadas() && !teniaObjeto;
        teniaObjeto = ManosOcupadas();

        if (manosLibres && AlAlcance())
        {
            if (acciones.Personaje.Agarrar.WasPressedThisFrame()) UsarPuerta();
            else if (MostrarIndicador()) IndicadorInteraccion.Pedir(PerillaMasCercana());
        }

        if (!sinSeguro || cerrando) return;

        if (EmpujaPorDetras()) EmpezarCierre(angulo);
        else RodearPuerta();
    }

    private void UsarPuerta()
    {
        if (!sinSeguro)
        {
            sinSeguro = true;
            entreabriendo = true;
        }
        else if (cerrando)
        {
            cerrando = false;
            entreabriendo = true;
            velocidadAngular = 0f;
        }
        else
        {
            EmpezarCierre(angulo - anguloEntreabierta);
        }
    }

    // Cerrada se usa desde la perilla. Abierta, desde cualquier parte de la puerta
    private bool AlAlcance()
    {
        if (!sinSeguro) return AlcanzaPerilla();
        return MismoPiso() && DistanciaALaHoja() <= personaje.bounds.extents.x + alcanceManos;
    }

    // No aparece mientras se mueve ni recien entreabierta, para que no la cierren por error
    private bool MostrarIndicador()
    {
        return !sinSeguro || (!cerrando && angulo > anguloEntreabierta + 15f);
    }

    private Vector3 PerillaMasCercana()
    {
        Vector3 cuerpo = personaje.bounds.center;
        Vector3 mejor = CentroPerilla(perillas[0]);
        foreach (Transform p in perillas)
        {
            Vector3 centro = CentroPerilla(p);
            if ((centro - cuerpo).sqrMagnitude < (mejor - cuerpo).sqrMagnitude) mejor = centro;
        }
        return mejor;
    }

    private void EmpezarCierre(float objetivo)
    {
        cerrando = true;
        entreabriendo = false;
        rodeando = false;
        objetivoCierre = objetivo;
        velocidadAngular = 0f;
    }

    private void FixedUpdate()
    {
        if (!sinSeguro) return;

        if (cerrando) Cerrar();
        else Abrir();

        bisagra.MoveRotation(Quaternion.AngleAxis(angulo * Sentido, Vector3.up));
    }

    private void Abrir()
    {
        float falta = GradosPorAbrir();
        float deseada = 0f;

        if (falta > 0f)
        {
            deseada = Mathf.Min(falta / Time.fixedDeltaTime, velocidadEmpuje);
        }
        else if (entreabriendo)
        {
            deseada = Mathf.Min((anguloEntreabierta - angulo) / Time.fixedDeltaTime, velocidadEntreabrir);
        }

        if (angulo >= anguloEntreabierta - 0.1f) entreabriendo = false;

        velocidadAngular = Mathf.MoveTowards(
            velocidadAngular, Mathf.Max(0f, deseada), aceleracion * Time.fixedDeltaTime);

        // Si el nino esta en el camino, la puerta espera a que se aparte
        float tope = Mathf.Max(angulo, Mathf.Min(anguloMaximo, AnguloHastaElCuerpo()));
        float nuevo = angulo + velocidadAngular * Time.fixedDeltaTime;
        if (nuevo >= tope)
        {
            nuevo = tope;
            velocidadAngular = 0f;
        }

        angulo = nuevo;
    }

    private void Cerrar()
    {
        // Los ultimos grados los termina sola, como cuando el pestillo entra en el marco
        float objetivo = angulo <= anguloEntreabierta + 2f ? 0f : objetivoCierre;
        float falta = GradosPorCerrar();
        float deseada = falta > 0f
            ? -Mathf.Min(falta / Time.fixedDeltaTime, velocidadEmpuje)
            : -Mathf.Clamp((angulo - objetivo) / Time.fixedDeltaTime, 0f, velocidadEntreabrir);

        // Despues del empujon la puerta conserva parte del impulso
        float cambio = deseada > velocidadAngular ? frenoAlCerrar : aceleracion;
        velocidadAngular = Mathf.MoveTowards(velocidadAngular, deseada, cambio * Time.fixedDeltaTime);

        // Si el nino esta en el paso, la puerta espera a que se quite y luego sigue
        float limite = Mathf.Min(angulo, Mathf.Max(0f, AnguloMinimoPorElCuerpo()));
        float nuevo = angulo + velocidadAngular * Time.fixedDeltaTime;
        if (nuevo <= limite)
        {
            nuevo = limite;
            velocidadAngular = 0f;
        }

        angulo = nuevo;

        if (angulo <= 0.01f)
        {
            // Queda cerrada: para volver a abrirla hay que usar la perilla
            angulo = 0f;
            cerrando = false;
            sinSeguro = false;
        }
    }

    // ---------- Preparacion ----------

    private Transform[] ObtenerPerillas()
    {
        if (perillas != null && perillas.Length > 0) return perillas;

        Transform[] hijos = new Transform[transform.childCount];
        for (int i = 0; i < hijos.Length; i++) hijos[i] = transform.GetChild(i);
        return hijos;
    }

    private bool MedirPuerta(Transform[] lista)
    {
        Renderer hoja = GetComponent<Renderer>();
        if (hoja == null || lista.Length == 0) return false;

        Vector3 centro = transform.TransformPoint(hoja.localBounds.center);
        Vector3 haciaPerillas = Vector3.zero;
        foreach (Transform p in lista) haciaPerillas += Horizontal(CentroPerilla(p) - centro);

        // El eje de la puerta que mejor apunta hacia las perillas es el del ancho
        Vector3[] ejes = { transform.right, transform.up, transform.forward };
        int ancho = 0;
        for (int i = 1; i < 3; i++)
        {
            if (Mathf.Abs(Vector3.Dot(ejes[i], haciaPerillas)) > Mathf.Abs(Vector3.Dot(ejes[ancho], haciaPerillas)))
                ancho = i;
        }

        float mitad = Mathf.Abs(hoja.localBounds.extents[ancho] * transform.lossyScale[ancho]);
        direccionCerrada = Horizontal(ejes[ancho] * Mathf.Sign(Vector3.Dot(ejes[ancho], haciaPerillas))).normalized;
        anchoPuerta = mitad * 2f;
        puntoBisagra = centro - direccionCerrada * mitad;
        return true;
    }

    // Crea la bisagra sin escala, para que ni la puerta ni las perillas se deformen al girar
    private void CrearBisagra()
    {
        if (TryGetComponent(out Rigidbody sobrante))
        {
            sobrante.isKinematic = true;
            Destroy(sobrante);
        }

        GameObject objeto = new GameObject("Bisagra de " + name);
        objeto.transform.position = puntoBisagra;

        foreach (Transform p in perillas) p.SetParent(objeto.transform, true);
        transform.SetParent(objeto.transform, true);

        bisagra = objeto.AddComponent<Rigidbody>();
        bisagra.isKinematic = true;
        bisagra.interpolation = RigidbodyInterpolation.Interpolate;
    }

    // ---------- Perilla ----------

    private bool AlcanzaPerilla()
    {
        if (!personaje.isGrounded || ManosOcupadas()) return false; // saltando no vale

        Bounds cuerpo = personaje.bounds;
        foreach (Transform p in perillas)
        {
            Vector3 centro = CentroPerilla(p);
            Vector3 haciaPerilla = Horizontal(centro - cuerpo.center);

            if (centro.y <= cuerpo.max.y + alcanceSobreCabeza
                && centro.y >= cuerpo.min.y
                && haciaPerilla.magnitude <= cuerpo.extents.x + alcanceManos
                && Vector3.Dot(personaje.transform.forward, haciaPerilla) > 0f)
            {
                return true;
            }
        }
        return false;
    }

    private bool ManosOcupadas()
    {
        return manos != null && manos.TieneObjeto;
    }

    private static Vector3 CentroPerilla(Transform perilla)
    {
        Renderer[] partes = perilla.GetComponentsInChildren<Renderer>();
        if (partes.Length == 0) return perilla.position;

        Bounds limites = partes[0].bounds;
        foreach (Renderer r in partes) limites.Encapsulate(r.bounds);
        return limites.center;
    }

    // ---------- Abrir con el cuerpo ----------

    // Misma direccion que usa el script de movimiento: relativa a la camara.
    // Se usa la intencion y no la velocidad, porque al chocar con la puerta la velocidad es 0.
    private void LeerCaminar()
    {
        Vector2 input = acciones.Personaje.Caminar.ReadValue<Vector2>();
        Camera camara = Camera.main;
        float giro = camara != null ? camara.transform.eulerAngles.y : 0f;
        direccionCaminar = Quaternion.Euler(0f, giro, 0f) * new Vector3(input.x, 0f, input.y);
    }

    // Grados que el nino quiere abrir la puerta en este momento
    private float GradosPorAbrir()
    {
        if (!MismoPiso() || direccionCaminar.magnitude < 0.1f) return 0f;

        float relativo = AnguloPersonaje();
        float radio = personaje.bounds.extents.x;

        // Por dentro o por el borde: la jala con la mano mientras camina cerca
        float aLoLargo = Vector3.Dot(personaje.bounds.center - puntoBisagra, DireccionPuerta);
        bool enElBorde = aLoLargo > anchoPuerta * 0.9f;
        if (relativo >= 0f || enElBorde)
        {
            return DistanciaALaHoja() <= radio + alcanceManos ? anguloMaximo - angulo : 0f;
        }

        // Por fuera: la empuja caminando contra ella
        if (Vector3.Dot(direccionCaminar, HaciaDondeAbre) < 0.1f) return 0f;
        return Mathf.Max(0f, AnguloDeContacto(radio + largoBrazos) + relativo);
    }

    // Grados que el nino quiere cerrar la puerta en este momento
    private float GradosPorCerrar()
    {
        if (!MismoPiso() || direccionCaminar.magnitude < 0.1f) return 0f;

        float relativo = AnguloPersonaje();
        float radio = personaje.bounds.extents.x;

        // Por el borde o por el lado de afuera: la jala con la mano mientras camina cerca
        float aLoLargo = Vector3.Dot(personaje.bounds.center - puntoBisagra, DireccionPuerta);
        if (relativo <= 0f || aLoLargo > anchoPuerta * 0.9f)
        {
            return DistanciaALaHoja() <= radio + alcanceManos ? angulo : 0f;
        }

        // Por detras: la empuja caminando contra ella
        if (Vector3.Dot(direccionCaminar, HaciaDondeAbre) > -0.1f) return 0f;
        return Mathf.Max(0f, AnguloDeContacto(radio + largoBrazos) - relativo);
    }

    // El nino esta entre la puerta abierta y la pared, y camina contra ella
    private bool EmpujaPorDetras()
    {
        float espacio = personaje.bounds.extents.x + Holgura;
        return angulo >= AnguloParaEmpujarPorDetras
            && MismoPiso()
            && AnguloPersonaje() > 0f
            && AnguloDeContacto(espacio) > 0f
            && DistanciaALaHoja() < espacio + 0.1f
            && Vector3.Dot(direccionCaminar, HaciaDondeAbre) < -0.1f;
    }

    // Hasta donde puede abrir sin meterse en el cuerpo del nino
    private float AnguloHastaElCuerpo()
    {
        float relativo = AnguloPersonaje();
        if (relativo < 0f || !MismoPiso()) return anguloMaximo;

        float contacto = AnguloDeContacto(personaje.bounds.extents.x + Holgura);
        return contacto > 0f ? angulo + relativo - contacto : anguloMaximo;
    }

    // Hasta donde puede cerrar sin meterse en el cuerpo del nino
    private float AnguloMinimoPorElCuerpo()
    {
        float relativo = AnguloPersonaje();
        if (relativo > 0f || !MismoPiso()) return 0f;

        float contacto = AnguloDeContacto(personaje.bounds.extents.x + Holgura);
        return contacto > 0f ? angulo + relativo + contacto : 0f;
    }

    // Si camina contra la puerta por dentro, su cuerpo la bloquea.
    // Entonces se hace a un lado, hacia el borde libre, y la puerta puede abrirse.
    private void RodearPuerta()
    {
        float espacio = personaje.bounds.extents.x + Holgura;
        float relativo = AnguloPersonaje();

        bool bloquea = MismoPiso()
            && relativo > 0f
            && angulo < anguloMaximo - 1f
            && AnguloDeContacto(espacio) > 0f
            && DistanciaALaHoja() < espacio + 0.1f
            && Vector3.Dot(direccionCaminar, HaciaDondeAbre) < -0.1f;

        if (!bloquea)
        {
            rodeando = false;
            return;
        }

        Vector3 direccion = DireccionPuerta;
        float actual = Vector3.Dot(personaje.bounds.center - puntoBisagra, direccion);
        if (!rodeando) avanceRodeo = actual;
        rodeando = true;

        // El limite evita que acumule distancia si un mueble no lo deja pasar
        avanceRodeo = Mathf.Min(avanceRodeo, actual + 0.3f) + velocidadRodear * Time.deltaTime;

        if (avanceRodeo > actual)
        {
            // El pequeno empuje hacia abajo conserva isGrounded para el salto
            Vector3 paso = direccion * (avanceRodeo - actual);
            if (personaje.isGrounded) paso += Vector3.down * 0.05f;
            personaje.Move(paso);
        }
    }

    private bool MismoPiso()
    {
        Bounds cuerpo = personaje.bounds;
        Bounds hoja = colliderPuerta.bounds;
        return cuerpo.min.y < hoja.max.y && cuerpo.max.y > hoja.min.y;
    }

    // Distancia horizontal entre el centro del nino y el punto mas cercano de la puerta
    private float DistanciaALaHoja()
    {
        Vector3 haciaNino = Horizontal(personaje.bounds.center - puntoBisagra);
        Vector3 direccion = DireccionPuerta;
        float aLoLargo = Mathf.Clamp(Vector3.Dot(haciaNino, direccion), 0f, anchoPuerta);
        return (haciaNino - direccion * aLoLargo).magnitude;
    }

    // Angulo entre la puerta y el nino cuando quedan separados por "espacio", contando la cara y el borde.
    // Devuelve 0 si la puerta puede pasar completa sin tocarlo.
    private float AnguloDeContacto(float espacio)
    {
        float distancia = Horizontal(personaje.bounds.center - puntoBisagra).magnitude;
        if (distancia >= anchoPuerta + espacio) return 0f;
        if (distancia <= espacio) return 90f;

        float aLoLargo = Mathf.Sqrt(distancia * distancia - espacio * espacio);
        if (aLoLargo <= anchoPuerta) return Mathf.Asin(espacio / distancia) * Mathf.Rad2Deg; // cara

        float coseno = (distancia * distancia + anchoPuerta * anchoPuerta - espacio * espacio)
            / (2f * distancia * anchoPuerta);
        return Mathf.Acos(Mathf.Clamp(coseno, -1f, 1f)) * Mathf.Rad2Deg; // borde
    }

    // Angulo del nino respecto a la puerta, visto desde la bisagra.
    // Negativo = por fuera (empujar). Positivo = por dentro, hacia donde abre.
    private float AnguloPersonaje()
    {
        Vector3 haciaNino = Horizontal(personaje.bounds.center - puntoBisagra);
        float actual = Vector3.SignedAngle(direccionCerrada, haciaNino, Vector3.up) * Sentido;
        return Mathf.DeltaAngle(angulo, actual);
    }

    private static Vector3 Horizontal(Vector3 v)
    {
        return new Vector3(v.x, 0f, v.z);
    }

    // Al seleccionar la puerta: esfera roja = bisagra, linea verde = hacia donde abre
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying || !MedirPuerta(ObtenerPerillas())) return;

        Gizmos.color = Color.red;
        Gizmos.DrawSphere(puntoBisagra, 0.05f);
        Gizmos.color = Color.green;
        Vector3 abierta = Quaternion.AngleAxis(90f * Sentido, Vector3.up) * direccionCerrada;
        Gizmos.DrawLine(puntoBisagra, puntoBisagra + abierta * anchoPuerta);
    }
}