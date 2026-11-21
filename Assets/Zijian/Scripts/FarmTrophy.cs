using UnityEngine;

public sealed class FarmTrophy : MonoBehaviour
{
    [System.Serializable]
    struct Finish
    {
        public MeshRenderer surface;
        public Material earnedMaterial;
    }

    [SerializeField] Finish[] finishes;

    public void Illuminate()
    {
        foreach (var finish in finishes)
            finish.surface.sharedMaterial = finish.earnedMaterial;
    }
}
