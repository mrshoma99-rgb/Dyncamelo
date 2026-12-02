using System;
using System.Collections.Generic;
using CamelGraph.Core.Loader;

namespace CamelGraph.Nodes.Spatial;

/// <summary>
/// Fits a small oriented box around a cloud of points. Two modes:
/// <c>upright</c> keeps the box standing on the world Z axis and turns it only about Z — the exact minimum-area rectangle of
/// the plan outline (rotating calipers over the convex hull) times the height; <c>full</c> may also tilt, trying the
/// principal axes of the cloud as the "up" direction as well and keeping the smallest volume. Neither is a guaranteed global
/// minimum in the tilted case, but both are tight and stable on real equipment.
/// </summary>
[IsVisibleInLibrary(false)]
public static class OrientedBoxFit
{
    /// <summary>Mode name: the box stays upright (rotated about Z only).</summary>
    public const string Upright = "upright";

    /// <summary>Mode name: the box may tilt as well.</summary>
    public const string Full = "full";

    /// <summary>Fits a box around points given as x, y, z triples.</summary>
    /// <param name="xyz">The coordinates, three numbers per point.</param>
    /// <param name="mode"><see cref="Upright"/> (default) or <see cref="Full"/>.</param>
    public static CamelGraphOrientedBox Fit(IReadOnlyList<double> xyz, string? mode = null)
    {
        if (xyz == null || xyz.Count < 3)
        {
            throw new ArgumentException("No points to fit a box around.", nameof(xyz));
        }

        var m = (mode ?? Upright).Trim().ToLowerInvariant();
        if (m != Upright && m != Full)
        {
            throw new ArgumentException("Mode must be 'upright' or 'full' (was '" + mode + "').", nameof(mode));
        }

        var count = xyz.Count / 3;
        var up = new[] { 0d, 0d, 1d };
        var best = InPlane(xyz, count, up, new[] { 1d, 0d, 0d }, new[] { 0d, 1d, 0d });
        if (m == Full)
        {
            foreach (var frame in PrincipalFrames(xyz, count))
            {
                for (var k = 0; k < 3; k++)
                {
                    var candidate = InPlane(xyz, count, frame[k], frame[(k + 1) % 3], frame[(k + 2) % 3]);
                    if (candidate.Volume < best.Volume - 1e-12)
                    {
                        best = candidate;
                    }
                }
            }
        }

        return best;
    }

    // Best rectangle in the plane spanned by b1 and b2, extruded along `up`.
    private static CamelGraphOrientedBox InPlane(IReadOnlyList<double> p, int count, double[] up, double[] b1, double[] b2)
    {
        var xs = new double[count];
        var ys = new double[count];
        double zMin = double.MaxValue, zMax = double.MinValue;
        for (var i = 0; i < count; i++)
        {
            var x = p[3 * i];
            var y = p[3 * i + 1];
            var z = p[3 * i + 2];
            xs[i] = x * b1[0] + y * b1[1] + z * b1[2];
            ys[i] = x * b2[0] + y * b2[1] + z * b2[2];
            var h = x * up[0] + y * up[1] + z * up[2];
            if (h < zMin) zMin = h;
            if (h > zMax) zMax = h;
        }

        var hull = ConvexHull(xs, ys);
        double bestArea = double.MaxValue, bestAngle = 0d;
        double bestMinA = 0, bestMaxA = 0, bestMinB = 0, bestMaxB = 0;
        if (hull.Count >= 3)
        {
            for (var i = 0; i < hull.Count; i++)
            {
                var a = hull[i];
                var b = hull[(i + 1) % hull.Count];
                var dx = b.X - a.X;
                var dy = b.Y - a.Y;
                var len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-12)
                {
                    continue;
                }

                dx /= len;
                dy /= len;
                Extent(hull, dx, dy, out var minA, out var maxA, out var minB, out var maxB);
                var area = (maxA - minA) * (maxB - minB);
                if (area < bestArea - 1e-12)
                {
                    bestArea = area;
                    bestAngle = Math.Atan2(dy, dx);
                    bestMinA = minA; bestMaxA = maxA; bestMinB = minB; bestMaxB = maxB;
                }
            }
        }

        if (bestArea == double.MaxValue)
        {
            // A point or a line: nothing to rotate, use the frame as it is.
            Extent(hull.Count > 0 ? hull : new List<Pt> { new Pt(xs[0], ys[0]) }, 1, 0, out bestMinA, out bestMaxA, out bestMinB, out bestMaxB);
            bestAngle = 0d;
        }

        var cos = Math.Cos(bestAngle);
        var sin = Math.Sin(bestAngle);
        // Rectangle axes in the plane (e1 along the chosen edge, e2 perpendicular), then back into 3D.
        var u = new[] { cos * b1[0] + sin * b2[0], cos * b1[1] + sin * b2[1], cos * b1[2] + sin * b2[2] };
        var v = new[] { -sin * b1[0] + cos * b2[0], -sin * b1[1] + cos * b2[1], -sin * b1[2] + cos * b2[2] };
        var halfU = (bestMaxA - bestMinA) / 2d;
        var halfV = (bestMaxB - bestMinB) / 2d;
        var halfW = (zMax - zMin) / 2d;
        var cu = (bestMaxA + bestMinA) / 2d;
        var cv = (bestMaxB + bestMinB) / 2d;
        var cw = (zMax + zMin) / 2d;

        // Longest side first, so "length" and "width" mean something.
        if (halfV > halfU)
        {
            (u, v) = (v, new[] { -u[0], -u[1], -u[2] });
            (halfU, halfV) = (halfV, halfU);
            (cu, cv) = (cv, -cu);
        }

        var centre = new CamelGraphPoint(
            cu * u[0] + cv * v[0] + cw * up[0],
            cu * u[1] + cv * v[1] + cw * up[1],
            cu * u[2] + cv * v[2] + cw * up[2]);
        return new CamelGraphOrientedBox(
            centre,
            new CamelGraphVector(u[0], u[1], u[2]),
            new CamelGraphVector(v[0], v[1], v[2]),
            new CamelGraphVector(up[0], up[1], up[2]),
            halfU,
            halfV,
            halfW);
    }

    private static void Extent(List<Pt> hull, double dx, double dy, out double minA, out double maxA, out double minB, out double maxB)
    {
        minA = minB = double.MaxValue;
        maxA = maxB = double.MinValue;
        foreach (var q in hull)
        {
            var a = q.X * dx + q.Y * dy;
            var b = -q.X * dy + q.Y * dx;
            if (a < minA) minA = a;
            if (a > maxA) maxA = a;
            if (b < minB) minB = b;
            if (b > maxB) maxB = b;
        }
    }

    private readonly struct Pt
    {
        internal Pt(double x, double y)
        {
            X = x;
            Y = y;
        }

        internal double X { get; }

        internal double Y { get; }
    }

    // Andrew's monotone chain, counter-clockwise, without the repeated first point.
    private static List<Pt> ConvexHull(double[] xs, double[] ys)
    {
        var n = xs.Length;
        var idx = new int[n];
        for (var i = 0; i < n; i++)
        {
            idx[i] = i;
        }

        Array.Sort(idx, (a, b) =>
        {
            var c = xs[a].CompareTo(xs[b]);
            return c != 0 ? c : ys[a].CompareTo(ys[b]);
        });

        var pts = new List<Pt>(n);
        for (var i = 0; i < n; i++)
        {
            var q = new Pt(xs[idx[i]], ys[idx[i]]);
            if (pts.Count == 0 || pts[pts.Count - 1].X != q.X || pts[pts.Count - 1].Y != q.Y)
            {
                pts.Add(q);
            }
        }

        if (pts.Count <= 2)
        {
            return pts;
        }

        var hull = new List<Pt>(2 * pts.Count);
        for (var i = 0; i < pts.Count; i++)
        {
            while (hull.Count >= 2 && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0)
            {
                hull.RemoveAt(hull.Count - 1);
            }

            hull.Add(pts[i]);
        }

        var lower = hull.Count + 1;
        for (var i = pts.Count - 2; i >= 0; i--)
        {
            while (hull.Count >= lower && Cross(hull[hull.Count - 2], hull[hull.Count - 1], pts[i]) <= 0)
            {
                hull.RemoveAt(hull.Count - 1);
            }

            hull.Add(pts[i]);
        }

        hull.RemoveAt(hull.Count - 1);
        return hull;
    }

    private static double Cross(Pt o, Pt a, Pt b) => (a.X - o.X) * (b.Y - o.Y) - (a.Y - o.Y) * (b.X - o.X);

    // The principal axes of the cloud (Jacobi on the covariance matrix), as one orthonormal frame.
    private static List<double[][]> PrincipalFrames(IReadOnlyList<double> p, int count)
    {
        double mx = 0, my = 0, mz = 0;
        for (var i = 0; i < count; i++)
        {
            mx += p[3 * i]; my += p[3 * i + 1]; mz += p[3 * i + 2];
        }

        mx /= count; my /= count; mz /= count;
        var c = new double[3, 3];
        for (var i = 0; i < count; i++)
        {
            var d = new[] { p[3 * i] - mx, p[3 * i + 1] - my, p[3 * i + 2] - mz };
            for (var r = 0; r < 3; r++)
            {
                for (var k = 0; k < 3; k++)
                {
                    c[r, k] += d[r] * d[k];
                }
            }
        }

        var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (var sweep = 0; sweep < 60; sweep++)
        {
            double off = Math.Abs(c[0, 1]) + Math.Abs(c[0, 2]) + Math.Abs(c[1, 2]);
            if (off < 1e-14 * (Math.Abs(c[0, 0]) + Math.Abs(c[1, 1]) + Math.Abs(c[2, 2]) + 1e-300))
            {
                break;
            }

            for (var pI = 0; pI < 2; pI++)
            {
                for (var q = pI + 1; q < 3; q++)
                {
                    if (Math.Abs(c[pI, q]) < 1e-300)
                    {
                        continue;
                    }

                    var theta = (c[q, q] - c[pI, pI]) / (2d * c[pI, q]);
                    var t = Math.Sign(theta == 0 ? 1 : theta) / (Math.Abs(theta) + Math.Sqrt(theta * theta + 1d));
                    var cs = 1d / Math.Sqrt(t * t + 1d);
                    var sn = t * cs;
                    for (var k = 0; k < 3; k++)
                    {
                        var akp = c[k, pI];
                        var akq = c[k, q];
                        c[k, pI] = cs * akp - sn * akq;
                        c[k, q] = sn * akp + cs * akq;
                    }

                    for (var k = 0; k < 3; k++)
                    {
                        var apk = c[pI, k];
                        var aqk = c[q, k];
                        c[pI, k] = cs * apk - sn * aqk;
                        c[q, k] = sn * apk + cs * aqk;
                    }

                    for (var k = 0; k < 3; k++)
                    {
                        var vkp = v[k, pI];
                        var vkq = v[k, q];
                        v[k, pI] = cs * vkp - sn * vkq;
                        v[k, q] = sn * vkp + cs * vkq;
                    }
                }
            }
        }

        var e0 = new[] { v[0, 0], v[1, 0], v[2, 0] };
        var e1 = new[] { v[0, 1], v[1, 1], v[2, 1] };
        var e2 = new[] { v[0, 2], v[1, 2], v[2, 2] };
        return new List<double[][]> { new[] { e0, e1, e2 } };
    }
}
