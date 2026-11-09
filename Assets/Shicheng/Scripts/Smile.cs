using UnityEngine;
using UnityEngine.InputSystem;
using UniVRM10;

public class Smile : MonoBehaviour
{
    [Range(0, 1)] public float happy;   // 运行时在 Inspector 里拖
    Vrm10Instance vrm;

    void Start() => vrm = GetComponent<Vrm10Instance>();

    void Update()
    {
        float w = happy;
        var kb = Keyboard.current;
        if (kb != null && kb.hKey.isPressed) w = 1f;   // 备用：按住 H
        vrm.Runtime.Expression.SetWeight(ExpressionKey.Happy, w);
    }
}