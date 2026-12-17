using System.Collections.Generic;
using UnityEngine;

namespace ArrowEscape
{
    /// <summary>
    /// Curve helpers for drawing arrows that bend between cells.
    ///
    /// An arrow's centreline is a polyline through its cell centres. To animate it sliding out we
    /// <see cref="Slice"/> a window of that (extended) polyline by arc length, then <see cref="RoundCorners"/>
    /// turns every turn (45 or 90 degrees) into a quadratic Bezier arc. Doing the rounding after slicing keeps the body
    /// exactly Length-1 cells long while it travels, and corners stay smooth as they move along the arrow.
    /// <see cref="CatmullRom"/> is an alternative "fully curvy" style.
    ///
    /// The overloads taking <c>segmentLengths</c> measure the path in custom units instead of world distance.
    /// Arrows use "grid steps" (Chebyshev length), so a diagonal step (√2 long on screen) counts the same as an
    /// orthogonal one and the body doesn't stretch or shrink while it slides around a 45-degree bend.
    /// </summary>
    public static class ArrowSpline
    {
        /// <summary>Total length of a polyline.</summary>
        public static float Length(IReadOnlyList<Vector2> pts)
        {
            float l = 0;
            for (int i = 1; i < pts.Count; i++) l += Vector2.Distance(pts[i - 1], pts[i]);
            return l;
        }

        /// <summary>Point at arc length <paramref name="s"/> (clamped to the polyline).</summary>
        public static Vector2 PointAt(IReadOnlyList<Vector2> pts, float s)
        {
            if (pts.Count == 1 || s <= 0) return pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector2.Distance(pts[i - 1], pts[i]);
                if (s <= seg) return Vector2.Lerp(pts[i - 1], pts[i], seg > 0 ? s / seg : 0);
                s -= seg;
            }
            return pts[pts.Count - 1];
        }

        /// <summary>Length of each segment measured in grid steps: max(|dx|, |dy|) — diagonals count as 1 step per cell.</summary>
        public static void StepLengths(IReadOnlyList<Vector2> pts, List<float> result)
        {
            result.Clear();
            for (int i = 1; i < pts.Count; i++)
            {
                var d = pts[i] - pts[i - 1];
                result.Add(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)));
            }
        }

        /// <summary>Point at parameter <paramref name="s"/>, where segment i spans <paramref name="segmentLengths"/>[i] units.</summary>
        public static Vector2 PointAt(IReadOnlyList<Vector2> pts, IReadOnlyList<float> segmentLengths, float s)
        {
            if (pts.Count == 1 || s <= 0) return pts[0];
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = segmentLengths[i - 1];
                if (s <= seg) return Vector2.Lerp(pts[i - 1], pts[i], seg > 0 ? s / seg : 0);
                s -= seg;
            }
            return pts[pts.Count - 1];
        }

        /// <summary>The part of the polyline between parameters <paramref name="from"/> and <paramref name="to"/>, in custom segment units.</summary>
        public static void Slice(IReadOnlyList<Vector2> pts, IReadOnlyList<float> segmentLengths, float from, float to, List<Vector2> result)
        {
            result.Clear();
            if (pts.Count == 0) return;
            result.Add(PointAt(pts, segmentLengths, from));
            float acc = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                acc += segmentLengths[i - 1];
                if (acc > from && acc < to) result.Add(pts[i]);
                if (acc >= to) break;
            }
            result.Add(PointAt(pts, segmentLengths, to));
        }

        /// <summary>The part of the polyline between arc lengths <paramref name="from"/> and <paramref name="to"/>.</summary>
        public static void Slice(IReadOnlyList<Vector2> pts, float from, float to, List<Vector2> result)
        {
            result.Clear();
            if (pts.Count == 0) return;
            result.Add(PointAt(pts, from));
            float acc = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                acc += Vector2.Distance(pts[i - 1], pts[i]);
                if (acc > from && acc < to) result.Add(pts[i]);
                if (acc >= to) break;
            }
            result.Add(PointAt(pts, to));
        }

        /// <summary>
        /// Replaces each corner with a quadratic Bezier arc of the given radius (shrunk when the
        /// neighbouring segments are too short). Straight runs keep only their end points.
        /// </summary>
        public static void RoundCorners(IReadOnlyList<Vector2> pts, float radius, int segmentsPerCorner, List<Vector2> result)
        {
            result.Clear();
            if (pts.Count < 3 || radius <= 0) { for (int i = 0; i < pts.Count; i++) result.Add(pts[i]); return; }

            result.Add(pts[0]);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                Vector2 a = pts[i - 1], p = pts[i], b = pts[i + 1];
                Vector2 da = a - p, db = b - p;
                float la = da.magnitude, lb = db.magnitude;
                if (la < 1e-5f || lb < 1e-5f) continue;
                da /= la; db /= lb;
                if (Mathf.Abs(Vector2.Dot(da, db)) > 0.999f) { result.Add(p); continue; } // straight

                // works for any angle (the rules allow 45 and 90)
                // interior segments are shared by two corners -> each may use half of it
                float maxA = i - 1 == 0 ? la : la * 0.5f;
                float maxB = i + 1 == pts.Count - 1 ? lb : lb * 0.5f;
                float r = Mathf.Min(radius, maxA, maxB);
                Vector2 q0 = p + da * r, q1 = p + db * r;
                for (int s = 0; s <= segmentsPerCorner; s++)
                {
                    float t = s / (float)segmentsPerCorner;
                    float u = 1 - t;
                    result.Add(u * u * q0 + 2 * u * t * p + t * t * q1);
                }
            }
            result.Add(pts[pts.Count - 1]);
        }

        /// <summary>Uniform Catmull-Rom spline through every point (alternative, curvier look).</summary>
        public static void CatmullRom(IReadOnlyList<Vector2> pts, int samplesPerSegment, List<Vector2> result)
        {
            result.Clear();
            if (pts.Count < 3) { for (int i = 0; i < pts.Count; i++) result.Add(pts[i]); return; }
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector2 p0 = pts[Mathf.Max(i - 1, 0)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(i + 2, pts.Count - 1)];
                for (int s = 0; s < samplesPerSegment; s++)
                {
                    float t = s / (float)samplesPerSegment, t2 = t * t, t3 = t2 * t;
                    result.Add(0.5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3));
                }
            }
            result.Add(pts[pts.Count - 1]);
        }

        /// <summary>Direction at the end of a polyline.</summary>
        public static Vector2 EndTangent(IReadOnlyList<Vector2> pts)
        {
            for (int i = pts.Count - 1; i > 0; i--)
            {
                var d = pts[i] - pts[i - 1];
                if (d.sqrMagnitude > 1e-8f) return d.normalized;
            }
            return Vector2.up;
        }
    }
}
