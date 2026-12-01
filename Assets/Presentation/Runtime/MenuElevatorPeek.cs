using UnityEngine;

public sealed class MenuElevatorPeek : MonoBehaviour
{
    public Animator animator;
    public AnimationClip bend;
    public Transform spine, neck, head, doorGap;
    public Renderer eyes;
    public Light faceLight;
    [Range(0,1)] public float bendPose=.86f;
    public float extraSpineBend=25, distanceBehindGap=.55f, visibleEyeOffset=-.030f;
    Vector3 initialPosition, facingInHead, rightInHead;

    void Awake()
    {
        initialPosition=transform.position;
        facingInHead=head.InverseTransformDirection(transform.forward);
        rightInHead=head.InverseTransformDirection(transform.right);
        var block=new MaterialPropertyBlock();
        foreach(var renderer in GetComponentsInChildren<Renderer>(true))
        {
            var material=renderer.sharedMaterial;
            if(material==null||!material.HasProperty("_BaseColor"))continue;
            float lift=material.name switch
            {
                "Skin"=>.28f,
                "Old ivory cotton - scanned weave"=>.045f,
                "Woven pale straw cloth"=>.43f,
                _=>1
            };
            if(lift==1)continue;
            renderer.GetPropertyBlock(block);
            var color=material.GetColor("_BaseColor");
            block.SetVector("_BaseColor",new Vector4(color.r*lift,color.g*lift,color.b*lift,color.a));
            renderer.SetPropertyBlock(block);
        }
    }

    public void PlaceAtGap(Vector3 viewer,ElevatorGlimpse glimpse)
    {
        transform.position=initialPosition;
        animator.enabled=false;
        // Sample the authored pose once. The animator stays disabled during the reveal.
        bend.SampleAnimation(animator.gameObject,bend.length*bendPose);
        var inward=-transform.forward;
        spine.rotation=Quaternion.AngleAxis(extraSpineBend,Vector3.Cross(Vector3.up,transform.forward))*spine.rotation;
        var desired=(viewer-head.position).normalized;
        var turn=Quaternion.FromToRotation(head.TransformDirection(facingInHead),desired);
        neck.rotation=Quaternion.Slerp(Quaternion.identity,turn,.47f)*neck.rotation;
        desired=(viewer-head.position).normalized;
        turn=Quaternion.FromToRotation(head.TransformDirection(facingInHead),desired);
        head.rotation=Quaternion.AngleAxis(7,desired)*turn*head.rotation;

        var sightline=doorGap.position-viewer;
        float gapDepth=Vector3.Dot(sightline,inward);
        var eyeTarget=viewer+sightline*((gapDepth+distanceBehindGap)/gapDepth);
        var eye=eyes.bounds.center+head.TransformDirection(rightInHead)*visibleEyeOffset;
        transform.position=initialPosition+Vector3.ProjectOnPlane(eyeTarget-eye,Vector3.up);
        if(faceLight!=null)
        {
            faceLight.transform.position=eyes.bounds.center+transform.forward*.24f+Vector3.up*.14f-transform.right*.11f;
            faceLight.range=.41f;
            faceLight.intensity=glimpse switch { ElevatorGlimpse.Fabric=>.20f, ElevatorGlimpse.PartialFace=>.22f,
                ElevatorGlimpse.Face=>.24f, _=>.27f };
        }
    }
}
