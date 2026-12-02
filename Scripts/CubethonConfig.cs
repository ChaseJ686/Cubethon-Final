using UnityEngine;

[CreateAssetMenu(menuName = "Cubethon Final/Game Configuration")]
public class CubethonConfig : ScriptableObject
{
    [Tooltip("Your PlayFab Title ID (public identifier, not a secret key).")]
    public string playFabTitleId = "";
    public string scoreStatisticName = "CubethonBestScore";
    public float trackLength = 180f;
    public float matchTimeLimit = 120f;
}
