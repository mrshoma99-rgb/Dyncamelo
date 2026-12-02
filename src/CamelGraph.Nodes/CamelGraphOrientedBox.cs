using System;
using System.Collections.Generic;
using System.Globalization;

namespace CamelGraph.Nodes;

/// <summary>
/// An immutable oriented (rotated) box: a centre, three perpendicular unit axes and a half-size along each.
/// Unlike <see cref="CamelGraphBoundingBox"/> it is not tied to the world axes, so a pipe or a tank lying at an angle
/// is enclosed far more tightly. Coordinates are in model units.
/// </summary>
public sealed class CamelGraphOrientedBox : IEquatable<CamelGraphOrientedBox>
{
    private const double Epsilon = 1e-9;
    private readonly double[] _c;
    private readonly double[][] _axis;
    private readonly double[] _half;

    /// <summary>Creates an oriented box. The axes are normalised; they must be perpendicular (they are not re-orthogonalised).</summary>
    /// <param name="center">Centre of the box.</param>
    /// <param name="axisU">First axis (any length, not zero).</param>
    /// <param name="axisV">Second axis, perpendicular to the first.</param>
    /// <param name="axisW">Third axis, perpendicular to both.</param>
    /// <param name="halfU">Half the size along the first axis.</param>
    /// <param name="halfV">Half the size along the second axis.</param>
    /// <param name="halfW">Half the size along the third axis.</param>
    public CamelGraphOrientedBox(
        CamelGraphPoint center,
        CamelGraphVector axisU,
        CamelGraphVector axisV,
        CamelGraphVector axisW,
        double halfU,
        double halfV,
        double halfW)
    {
        if (center == null)
        {
            throw new ArgumentNullException(nameof(center));
        }

        _c = new[] { center.X, center.Y, center.Z };
        _axis = new[] { Unit(axisU), Unit(axisV), Unit(axisW) };
        _half = new[] { Math.Abs(halfU), Math.Abs(halfV), Math.Abs(halfW) };
    }

    /// <summary>The centre of the box.</summary>
    public CamelGraphPoint Center => new CamelGraphPoint(_c[0], _c[1], _c[2]);

    /// <summary>The first axis (unit length).</summary>
    public CamelGraphVector AxisU => ToVector(_axis[0]);

    /// <summary>The second axis (unit length).</summary>
    public CamelGraphVector AxisV => ToVector(_axis[1]);

    /// <summary>The third axis (unit length).</summary>
    public CamelGraphVector AxisW => ToVector(_axis[2]);

    /// <summary>Half the size along each axis (U, V, W).</summary>
    public IReadOnlyList<double> HalfSizes => _half;

    /// <summary>The full size along the first axis.</summary>
    public double SizeU => 2d * _half[0];

    /// <summary>The full size along the second axis.</summary>
    public double SizeV => 2d * _half[1];

    /// <summary>The full size along the third axis.</summary>
    public double SizeW => 2d * _half[2];

    /// <summary>The volume of the box.</summary>
    public double Volume => 8d * _half[0] * _half[1] * _half[2];

    /// <summary>
    /// The eight corners. Index bit 0 selects the + side of the first axis, bit 1 of the second, bit 2 of the third
    /// (0 = all minus, 7 = all plus).
    /// </summary>
    public IReadOnlyList<CamelGraphPoint> Corners()
    {
        var list = new List<CamelGraphPoint>(8);
        for (var i = 0; i < 8; i++)
        {
            var s0 = (i & 1) == 0 ? -1d : 1d;
            var s1 = (i & 2) == 0 ? -1d : 1d;
            var s2 = (i & 4) == 0 ? -1d : 1d;
            list.Add(new CamelGraphPoint(
                _c[0] + s0 * _half[0] * _axis[0][0] + s1 * _half[1] * _axis[1][0] + s2 * _half[2] * _axis[2][0],
                _c[1] + s0 * _half[0] * _axis[0][1] + s1 * _half[1] * _axis[1][1] + s2 * _half[2] * _axis[2][1],
                _c[2] + s0 * _half[0] * _axis[0][2] + s1 * _half[1] * _axis[1][2] + s2 * _half[2] * _axis[2][2]));
        }

        return list;
    }

    /// <summary>The smallest world-aligned box that holds this one.</summary>
    public CamelGraphBoundingBox ToBoundingBox()
    {
        var corners = Corners();
        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        foreach (var p in corners)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            minZ = Math.Min(minZ, p.Z);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
            maxZ = Math.Max(maxZ, p.Z);
        }

        return new CamelGraphBoundingBox(new CamelGraphPoint(minX, minY, minZ), new CamelGraphPoint(maxX, maxY, maxZ));
    }

    /// <summary>True when the point lies inside the box (the surface counts as inside).</summary>
    /// <param name="point">The point.</param>
    /// <param name="tolerance">Extra room around the box, in model units (0 = exact).</param>
    public bool Contains(CamelGraphPoint point, double tolerance = 0d)
    {
        if (point == null)
        {
            throw new ArgumentNullException(nameof(point));
        }

        var d = new[] { point.X - _c[0], point.Y - _c[1], point.Z - _c[2] };
        for (var i = 0; i < 3; i++)
        {
            if (Math.Abs(Dot(d, _axis[i])) > _half[i] + tolerance + Epsilon)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when every corner of <paramref name="inner"/> lies inside this box.</summary>
    /// <param name="inner">The box that should fit.</param>
    /// <param name="tolerance">Extra room around this box, in model units (0 = exact).</param>
    public bool ContainsBox(CamelGraphOrientedBox inner, double tolerance = 0d)
    {
        if (inner == null)
        {
            throw new ArgumentNullException(nameof(inner));
        }

        foreach (var corner in inner.Corners())
        {
            if (!Contains(corner, tolerance))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>True when the two boxes share any space (touching counts). Exact: the separating-axis test over all 15 axes.</summary>
    /// <param name="other">The other box.</param>
    public bool Intersects(CamelGraphOrientedBox other)
    {
        if (other == null)
        {
            throw new ArgumentNullException(nameof(other));
        }

        var t = new[] { other._c[0] - _c[0], other._c[1] - _c[1], other._c[2] - _c[2] };
        var axes = new List<double[]>(15);
        for (var i = 0; i < 3; i++)
        {
            axes.Add(_axis[i]);
            axes.Add(other._axis[i]);
        }

        for (var i = 0; i < 3; i++)
        {
            for (var j = 0; j < 3; j++)
            {
                var cross = Cross(_axis[i], other._axis[j]);
                if (Dot(cross, cross) > 1e-12)
                {
                    axes.Add(cross);
                }
            }
        }

        foreach (var axis in axes)
        {
            var length = Math.Sqrt(Dot(axis, axis));
            if (length < Epsilon)
            {
                continue;
            }

            var a = new[] { axis[0] / length, axis[1] / length, axis[2] / length };
            var ra = 0d;
            var rb = 0d;
            for (var i = 0; i < 3; i++)
            {
                ra += _half[i] * Math.Abs(Dot(_axis[i], a));
                rb += other._half[i] * Math.Abs(Dot(other._axis[i], a));
            }

            if (Math.Abs(Dot(t, a)) > ra + rb + 1e-7)
            {
                return false;
            }
        }

        return true;
    }

    /// <inheritdoc />
    public bool Equals(CamelGraphOrientedBox? other)
    {
        if (other == null)
        {
            return false;
        }

        for (var i = 0; i < 3; i++)
        {
            if (!_c[i].Equals(other._c[i]) || !_half[i].Equals(other._half[i]))
            {
                return false;
            }

            for (var j = 0; j < 3; j++)
            {
                if (!_axis[i][j].Equals(other._axis[i][j]))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as CamelGraphOrientedBox);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = _c[0].GetHashCode();
            hash = (hash * 397) ^ _c[1].GetHashCode();
            hash = (hash * 397) ^ _c[2].GetHashCode();
            hash = (hash * 397) ^ _half[0].GetHashCode();
            hash = (hash * 397) ^ _half[1].GetHashCode();
            return (hash * 397) ^ _half[2].GetHashCode();
        }
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return string.Format(
            CultureInfo.InvariantCulture,
            "OrientedBox(centre {0}, {1}, {2}; size {3} x {4} x {5})",
            _c[0], _c[1], _c[2], SizeU, SizeV, SizeW);
    }

    private static double[] Unit(CamelGraphVector v)
    {
        if (v == null)
        {
            throw new ArgumentNullException(nameof(v));
        }

        var length = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        if (length < Epsilon)
        {
            throw new ArgumentException("An axis of an oriented box cannot be the zero vector.");
        }

        return new[] { v.X / length, v.Y / length, v.Z / length };
    }

    private static CamelGraphVector ToVector(double[] a) => new CamelGraphVector(a[0], a[1], a[2]);

    private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];

    private static double[] Cross(double[] a, double[] b) =>
        new[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
}
