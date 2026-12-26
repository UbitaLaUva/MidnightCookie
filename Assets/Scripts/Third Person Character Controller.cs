using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class ThirdPersonCharacterController : MonoBehaviour
{
    private InputActionsPersonaje movimientos;
    private CharacterController characterController;

    [Header("Movimiento")]
    [SerializeField] private float velocidad = 1;
    [SerializeField] private float multiplicadorVelocidad = 10;
    [Tooltip("Velocidad al caminar lento (1 = normal)")]
    [Range(0.1f, 1f)]
    [SerializeField] private float velocidadLenta = 0.4f;
    public float gravedad = -9.81f;
    public float velocidadSalto = 5;

    [Header("Giro del personaje")]
    [Tooltip("Activado: al moverse mira hacia donde apunta la camara (tipo Fortnite).\nDesactivado: mira hacia donde camina (tipo Zelda / Mario).")]
    [SerializeField] private bool mirarHaciaCamara = true;
    [Tooltip("Grados por segundo")]
    [SerializeField] private float velocidadGiro = 720f;

    [Header("Camara")]
    [Tooltip("Objeto vacio hijo del personaje. Debe ser tambien el Tracking Target de la CinemachineCamera.")]
    [SerializeField] private Transform objetivoCamara;
    [Tooltip("Grados que gira la camara por cada pixel que se mueve el mouse")]
    [SerializeField] private float sensibilidadMouse = 0.1f;
    [SerializeField] private bool invertirY = false;
    [Tooltip("Cuanto puede mirar hacia arriba (negativo)")]
    [SerializeField] private float anguloMinimo = -30f;
    [Tooltip("Cuanto puede mirar hacia abajo (positivo)")]
    [SerializeField] private float anguloMaximo = 60f;

    private Vector3 velocidadVertical;
    private float camaraHorizontal;
    private float camaraVertical;

    // Otros scripts (como el armario) lo ponen en false para tomar el control del personaje.
    // La camara se sigue moviendo con el mouse.
    public bool PuedeMoverse { get; set; } = true;
    public Transform ObjetivoCamara => objetivoCamara;

    // Los cambia PosturaPersonaje al agacharse o acostarse
    public float MultiplicadorPostura { get; set; } = 1f;
    public bool PuedeSaltar { get; set; } = true;

    // Caminando lento, agachado o acostado no hace ruido al pisar
    public bool CaminandoLento { get; private set; }
    public bool HaceRuido => !CaminandoLento && MultiplicadorPostura >= 1f;

    private void Awake()
    {
        movimientos = new InputActionsPersonaje();
        characterController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        movimientos.Enable();
    }

    private void OnDisable()
    {
        movimientos.Disable();
    }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;

        // La camara empieza mirando hacia donde mira el personaje
        camaraHorizontal = transform.eulerAngles.y;

        if (objetivoCamara == null)
        {
            Debug.LogError("Falta asignar 'Objetivo Camara' en el Inspector.", this);
            enabled = false;
        }
    }

    private void Update()
    {
        LeerMouse();

        if (PuedeMoverse) MoverPersonaje();
        else velocidadVertical = Vector3.zero;

        // Va al final: el objetivo es hijo del personaje, asi que se fija su rotacion
        // en el mundo para que el giro del personaje no arrastre la camara.
        objetivoCamara.rotation = Quaternion.Euler(camaraVertical, camaraHorizontal, 0f);
    }

    private void LeerMouse()
    {
        if (Mouse.current == null) return;

        // El delta del mouse ya es "por frame", por eso NO se multiplica por Time.deltaTime
        Vector2 mouse = Mouse.current.delta.ReadValue() * sensibilidadMouse;

        camaraHorizontal += mouse.x;
        camaraVertical += invertirY ? mouse.y : -mouse.y;
        camaraVertical = Mathf.Clamp(camaraVertical, anguloMinimo, anguloMaximo);
    }

    private void MoverPersonaje()
    {
        bool estaEnSuelo = characterController.isGrounded;
        Vector2 input = movimientos.Personaje.Caminar.ReadValue<Vector2>();

        // Direccion relativa a la camara, usando solo su giro horizontal
        Quaternion giroCamara = Quaternion.Euler(0f, camaraHorizontal, 0f);
        Vector3 direccion = giroCamara * new Vector3(input.x, 0f, input.y);
        direccion = Vector3.ClampMagnitude(direccion, 1f); // que en diagonal no vaya mas rapido

        // El personaje solo gira cuando se mueve; quieto, puedes mirar alrededor libremente
        if (direccion.sqrMagnitude > 0.01f)
        {
            Quaternion rotacionDeseada = mirarHaciaCamara
                ? giroCamara
                : Quaternion.LookRotation(direccion);

            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, rotacionDeseada, velocidadGiro * Time.deltaTime);
        }

        // Gravedad y salto
        if (estaEnSuelo && velocidadVertical.y < 0)
        {
            velocidadVertical.y = -2f;
        }

        velocidadVertical.y += gravedad * Time.deltaTime;

        if (estaEnSuelo && PuedeSaltar && movimientos.Personaje.Jump.WasPressedThisFrame())
        {
            velocidadVertical.y = velocidadSalto;
        }

        // Caminar lento: mientras se mantiene presionada la accion
        CaminandoLento = movimientos.Personaje.CaminarLento.IsPressed();
        float reduccion = Mathf.Min(MultiplicadorPostura, CaminandoLento ? velocidadLenta : 1f);

        Vector3 movimiento = direccion * (velocidad * multiplicadorVelocidad * reduccion) + velocidadVertical;
        characterController.Move(movimiento * Time.deltaTime);
    }
}