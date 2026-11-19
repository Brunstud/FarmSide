using UnityEngine;

public sealed class FarmCropFoliage : MonoBehaviour
{
    [SerializeField] Transform[] leaves;
    Quaternion[] upright;
    Vector3[] positions;

    void Awake()
    {
        upright = new Quaternion[leaves.Length];
        positions = new Vector3[leaves.Length];
        for (int i = 0; i < leaves.Length; i++)
        {
            upright[i] = leaves[i].localRotation;
            positions[i] = leaves[i].localPosition;
        }
    }

    public void ShowWilt(bool wilted)
    {
        for (int i = 0; i < leaves.Length; i++)
        {
            leaves[i].localRotation = upright[i] * Quaternion.Euler(wilted ? 48f : 0f, 0, 0);
            leaves[i].localPosition = positions[i] + (wilted ? Vector3.down * .035f : Vector3.zero);
        }
    }
}
