using UnityEngine;

namespace FarmSide.Finale
{
    /// <summary>
    /// A place where a dormant robot may stand at the start of a round (inside a Niche prop, facing out = +Z).
    /// ChaserDirector puts about FinaleConfig.anchorSpawnFraction of the round's robots on free anchors first.
    /// The spot is usually off the NavMesh: the robot steps out onto it when it wakes.
    /// </summary>
    public class SpawnAnchor : MonoBehaviour
    {
        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.9f, 0.5f, 0.2f);
            Gizmos.DrawWireCube(transform.position + Vector3.up * 0.85f, new Vector3(0.5f, 1.7f, 0.3f));
            Gizmos.DrawRay(transform.position + Vector3.up * 0.1f, transform.forward * 0.6f);
        }
    }
}
