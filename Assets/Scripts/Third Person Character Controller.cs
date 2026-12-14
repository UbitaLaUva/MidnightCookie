using UnityEngine;

public class ThirdPersonCharacterController : MonoBehaviour
{
    private InputActionsPersonaje movimientos;
    private CharacterController characterController;

    [SerializeField] private float velocidad = 1;
    [SerializeField] private float multiplicadorVelocidad = 10;
    public float gravedad = -9.81f;
    public float velocidadSalto = 5;
    public float velocidadRotacion = 200f;
   // public float velocidadTransicionAnim = 5f;

    private Vector3 velocidadVertical;
    //public float salud = 50;
    //public Animator modelAnimator;

    private void Awake()
    {
        movimientos = new InputActionsPersonaje();
        characterController = GetComponent<CharacterController>();
    }

    void OnEnable()
    {
        movimientos.Enable();
    }

    private void OnDisable()
    {
        movimientos.Disable();
    }

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
    }

    // Update is called once per frame
    void Update()
    {
        bool estaEnSuelo = characterController.isGrounded;

        Vector2 input = movimientos.Personaje.Caminar.ReadValue<Vector2>();

        //mover solo hacia delante y atras
        Vector3 movimiento = transform.forward * input.y;

        //mover solo hacia todos los lados
        //Vector3 movimiento = transform.right * input.x + transform.forward * input.y;

        characterController.Move(movimiento * (velocidad * multiplicadorVelocidad) * Time.deltaTime);

        //rotacion Personaje con A y D
        transform.Rotate(Vector3.up * input.x * velocidadRotacion * Time.deltaTime);

        //Gravedad y salto
        if (estaEnSuelo && velocidadVertical.y < 0)
        {
            velocidadVertical.y = -2f;
        }

        velocidadVertical.y += gravedad * Time.deltaTime;

        if(estaEnSuelo && movimientos.Personaje.Jump.WasPressedThisFrame())
        {
            velocidadVertical.y = velocidadSalto;
        }

        characterController.Move(velocidadVertical * Time.deltaTime);
    }
}
