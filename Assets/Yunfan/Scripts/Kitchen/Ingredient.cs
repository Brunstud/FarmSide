using UnityEngine;

namespace Yunfan
{
    /// <summary>Food that can go into a cooking pot. Whole vegetables have to be chopped first.</summary>
    public class Ingredient : MonoBehaviour
    {
        public string ingredientId;
        public bool chopped;
    }
}
