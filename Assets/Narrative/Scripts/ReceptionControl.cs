using UnityEngine;

public sealed class ReceptionControl : MonoBehaviour,IInteractionTarget
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly Color IndicatorIdle = new Color(.095f, .035f, .009f);
    static readonly Color IndicatorLit = new Color(2.4f, 1.1f, .21f);

    public OfficeDeskDuty duty;
    public bool visitorSide;
    public string InteractionPrompt => visitorSide?"Ring reception bell":
        duty?.Waiting?.RequiresSignIn==true?"Speak to visitor":"Speak to resident";
    public float InteractionRange => visitorSide?1.5f:2.45f;

    Material indicatorMaterial;
    float callStartedAt = -1f;
    bool indicatorLit;

    void Awake()
    {
        if (visitorSide) return;
        var shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) return;

        var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        lens.name = "Reception call indicator";
        lens.transform.SetParent(transform, false);
        lens.transform.localPosition = new Vector3(.035f, .051f, .026f);
        lens.transform.localScale = new Vector3(.016f, .007f, .013f);
        var lensCollider = lens.GetComponent<Collider>();
        lensCollider.enabled = false;
        Destroy(lensCollider);

        var renderer = lens.GetComponent<Renderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        indicatorMaterial = new Material(shader);
        indicatorMaterial.SetColor(BaseColor, IndicatorIdle);
        renderer.sharedMaterial = indicatorMaterial;
    }

    void Update()
    {
        if (indicatorMaterial == null) return;
        if (duty != null && duty.CanAnswer)
        {
            if (callStartedAt < 0f) callStartedAt = Time.time;
            SetIndicator(GameOptions.Current.reducedFlashing ||
                Mathf.Repeat(Time.time - callStartedAt, 1.1f) < .56f);
        }
        else
        {
            callStartedAt = -1f;
            SetIndicator(false);
        }
    }

    void OnDestroy()
    {
        if (indicatorMaterial != null) Destroy(indicatorMaterial);
    }

    void SetIndicator(bool lit)
    {
        if (indicatorLit == lit) return;
        indicatorLit = lit;
        indicatorMaterial.SetColor(BaseColor, lit ? IndicatorLit : IndicatorIdle);
    }

    public bool CanInteract(InteractionScanner scanner) =>
        duty!=null&&(visitorSide||duty.CanAnswer);

    public void Interact(InteractionScanner scanner)
    {
        if(visitorSide)duty.Ring();
        else duty.Answer();
    }
}
