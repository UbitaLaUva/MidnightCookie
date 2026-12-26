using UnityEngine;
using UnityEngine.UI;

// Va en un objeto vacio de la escena (uno solo). Crea su propio Canvas al iniciar.
// Las cajas, puertas y armarios le piden mostrarse cuando el nino los puede usar.
// El orden 1000 hace que se ubique despues de que la camara ya se movio.
[DefaultExecutionOrder(1000)]
public class IndicadorInteraccion : MonoBehaviour
{
    [Tooltip("Opcional. Si pones una imagen, reemplaza a la letra")]
    [SerializeField] private Sprite imagen;
    [SerializeField] private string letra = "[E]";
    [Tooltip("Tamano en pantalla, pensado para 1920 x 1080")]
    [SerializeField] private float tamano = 70f;
    [SerializeField] private Color colorLetra = Color.white;
    [SerializeField] private Color colorFondo = new Color(0f, 0f, 0f, 0.6f);
    [Tooltip("Metros por encima del punto del objeto")]
    [SerializeField] private float alturaExtra = 0.15f;
    [Tooltip("Segundos que tarda en aparecer o desaparecer")]
    [SerializeField] private float tiempoAparicion = 0.12f;

    private static IndicadorInteraccion instancia;

    private RectTransform caja;
    private CanvasGroup grupo;
    private Vector3 punto;
    private int prioridadActual;
    private bool pedido;

    // Se llama en cada frame mientras el objeto se pueda usar. Si hay varios, gana la prioridad mas alta
    public static void Pedir(Vector3 puntoObjeto, int prioridad = 0)
    {
        if (instancia == null) return;
        if (instancia.pedido && prioridad <= instancia.prioridadActual) return;

        instancia.pedido = true;
        instancia.punto = puntoObjeto;
        instancia.prioridadActual = prioridad;
    }

    private void Awake()
    {
        CrearInterfaz();
    }

    private void OnEnable()
    {
        instancia = this;
    }

    private void OnDisable()
    {
        if (instancia == this) instancia = null;
        if (grupo != null) grupo.alpha = 0f;
    }

    private void LateUpdate()
    {
        bool visible = pedido && Ubicar();
        pedido = false;

        grupo.alpha = Mathf.MoveTowards(
            grupo.alpha, visible ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(tiempoAparicion, 0.01f));
    }

    // Lo coloca sobre el objeto, sin salirse de la pantalla
    private bool Ubicar()
    {
        Camera camara = Camera.main;
        if (camara == null) return false;

        Vector3 pantalla = camara.WorldToScreenPoint(punto + Vector3.up * alturaExtra);
        if (pantalla.z <= 0f) return false; // quedo detras de la camara

        float margen = tamano;
        pantalla.x = Mathf.Clamp(pantalla.x, margen, Screen.width - margen);
        pantalla.y = Mathf.Clamp(pantalla.y, margen, Screen.height - margen);
        pantalla.z = 0f;
        caja.position = pantalla;
        return true;
    }

    private void CrearInterfaz()
    {
        GameObject lienzo = new GameObject("Canvas indicador", typeof(Canvas), typeof(CanvasScaler));
        lienzo.transform.SetParent(transform, false);

        Canvas canvas = lienzo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler escala = lienzo.GetComponent<CanvasScaler>();
        escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escala.referenceResolution = new Vector2(1920f, 1080f);
        escala.matchWidthOrHeight = 0.5f;

        GameObject fondo = new GameObject("Indicador", typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        fondo.transform.SetParent(lienzo.transform, false);
        caja = fondo.GetComponent<RectTransform>();
        caja.sizeDelta = new Vector2(tamano, tamano);
        grupo = fondo.GetComponent<CanvasGroup>();
        grupo.alpha = 0f;

        Image dibujo = fondo.GetComponent<Image>();
        dibujo.raycastTarget = false;

        if (imagen != null)
        {
            dibujo.sprite = imagen;
            dibujo.preserveAspect = true;
            return;
        }

        dibujo.color = colorFondo;

        GameObject objetoTexto = new GameObject("Letra", typeof(RectTransform), typeof(Text));
        objetoTexto.transform.SetParent(caja, false);
        RectTransform zona = objetoTexto.GetComponent<RectTransform>();
        zona.anchorMin = Vector2.zero;
        zona.anchorMax = Vector2.one;
        zona.offsetMin = Vector2.zero;
        zona.offsetMax = Vector2.zero;

        Text texto = objetoTexto.GetComponent<Text>();
        texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        texto.text = letra;
        texto.fontSize = Mathf.RoundToInt(tamano * 0.5f);
        texto.fontStyle = FontStyle.Bold;
        texto.alignment = TextAnchor.MiddleCenter;
        texto.horizontalOverflow = HorizontalWrapMode.Overflow;
        texto.verticalOverflow = VerticalWrapMode.Overflow;
        texto.color = colorLetra;
        texto.raycastTarget = false;
    }
}