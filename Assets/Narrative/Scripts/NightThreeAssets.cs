using UnityEngine;

public sealed class NightThreeAssets : ScriptableObject
{
    public GameObject figure,passenger;
    public AudioClip infant,breathing,impact,knock,po;
    [SerializeField] internal HorrorScore.Cue alleyAppearance, officeAppearance;
    public AudioClip[] figureFootsteps;
}
