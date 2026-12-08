using UnityEngine;
[CreateAssetMenu(menuName="Narrative/Readable Document")]
public sealed class NarrativeDocument : ScriptableObject
{
    public string documentId,title;
    [TextArea(10,40)]public string body;
    [Header("Physical Inspection")]
    [Tooltip("Optional child path within the prop. Use it to leave hangers and mounts in the world.")]
    public string previewPart;
    public Vector3 previewEuler;
    [Range(.7f, 1.2f)] public float previewFraming = 1;
    [Range(.1f, 1f)] public float previewLightScale = 1;
    [Tooltip("Give an existing one-sided paper quad a reverse face in the inspection preview.")]
    public bool previewSheetBack;
    public Material previewBackMaterial;
}
