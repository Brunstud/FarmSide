using UnityEngine;

namespace FarmSide.Menu
{
    // The hilltop meadow around the menu, in Menu_root space (x, z). Shared by the editor builder
    // (ground and road meshes) and MenuGrassField (instance placement) so both always agree.
    public static class MenuMeadowShape
    {
        [System.Serializable]
        public struct Shape
        {
            public Vector2 courtCentre, courtHalf;
            public float dip, descent, rolling, farHills;
        }

        /// <summary>Signed distance to the walkable courtyard rectangle: negative inside, positive outside.</summary>
        public static float BoundaryDistance(Vector2 point, Shape shape)
        {
            var d = new Vector2(Mathf.Abs(point.x - shape.courtCentre.x), Mathf.Abs(point.y - shape.courtCentre.y)) - shape.courtHalf;
            return d.x > 0f && d.y > 0f ? d.magnitude : Mathf.Max(d.x, d.y);
        }

        /// <summary>Ground height. Exactly 0 inside the courtyard, matching its floor collider.</summary>
        public static float Height(Vector2 point, Shape shape)
        {
            float edge = BoundaryDistance(point, shape);
            if (edge <= 0f) return 0f;
            float r = point.magnitude;
            float angle = Mathf.Atan2(point.x, point.y);
            // A shallow dip right past the boundary reads as the natural end of the walkable area.
            float dip = -shape.dip * Smooth(0f, 1.2f, edge);
            // The hilltop falls away gently towards the valley.
            float fall = -shape.descent * Smooth(4f, 110f, r);
            float roll = (Mathf.Sin(angle * 3f + r * 0.045f) * 0.6f + Mathf.Sin(angle * 5f - r * 0.08f) * 0.4f)
                * shape.rolling * Smooth(6f, 60f, r);
            float hills = shape.farHills * Smooth(150f, 360f, r) * (0.75f + 0.25f * Mathf.Sin(angle * 4f + 1.3f));
            return dip + fall + roll + hills;
        }

        public static float Height(Vector3 point, Shape shape) => Height(new Vector2(point.x, point.z), shape);

        static float Smooth(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
