using System;
using System.Collections.Generic;
using CamelGraph.Core.Loader;
using CamelGraph.Nodes.Spatial;

namespace CamelGraph.Nodes;

/// <summary>
/// Nodes for oriented (rotated) boxes: a tight box that turns with the element instead of staying on the world axes. Fit one
/// around points (or, in the Navisworks pack, around a model item with ModelItem.OrientedBoundingBox), then ask whether a point is
/// inside it, how big it is and where its corners are. Every node is pure and returns a new value.
/// </summary>
[NodeCategory("Geometry")]
public static class OrientedBoxNodes
{
    /// <summary>Fits a small oriented box around a list of points.</summary>
    /// <param name="points">The points (at least one).</param>
    /// <param name="mode">"upright" keeps the box standing and turns it about the vertical axis only; "full" may also tilt it.</param>
    /// <returns>The oriented box.</returns>
    [NodeName("OrientedBox.FromPoints")]
    [PortAlias("pts", "points")]
    [return: NodeName("box")]
    [NodeDescription("Fits a small oriented (rotated) box around a list of points. upright (default) keeps the box standing on the vertical axis and finds the exact smallest plan rectangle; full may also tilt, for a pipe or tank lying at an angle.")]
    [NodeSearchTags("obb", "oriented", "rotated", "minimum", "box", "fit", "bounds", "tight")]
    public static CamelGraphOrientedBox FromPoints(IList<CamelGraphPoint> points, [NodeChoices("upright", "full")] string mode = "upright")
    {
        if (points == null || points.Count == 0)
        {
            throw new ArgumentException("No points provided.", nameof(points));
        }

        var xyz = new List<double>(points.Count * 3);
        foreach (var p in points)
        {
            if (p == null)
            {
                continue;
            }

            xyz.Add(p.X);
            xyz.Add(p.Y);
            xyz.Add(p.Z);
        }

        return OrientedBoxFit.Fit(xyz, mode);
    }

    /// <summary>A world-aligned bounding box as an oriented box.</summary>
    /// <param name="boundingBox">The bounding box.</param>
    /// <returns>The same box as an oriented box.</returns>
    [NodeName("OrientedBox.FromBoundingBox")]
    [PortAlias("box", "boundingBox")]
    [return: NodeName("box")]
    [NodeDescription("Turns a world-aligned bounding box into an oriented box, so the two kinds can be used together.")]
    [NodeSearchTags("obb", "convert", "aabb", "oriented", "bounding")]
    public static CamelGraphOrientedBox FromBoundingBox(CamelGraphBoundingBox boundingBox)
    {
        var box = Need(boundingBox, nameof(boundingBox));
        return new CamelGraphOrientedBox(
            box.Center,
            new CamelGraphVector(1, 0, 0),
            new CamelGraphVector(0, 1, 0),
            new CamelGraphVector(0, 0, 1),
            (box.Max.X - box.Min.X) / 2d,
            (box.Max.Y - box.Min.Y) / 2d,
            (box.Max.Z - box.Min.Z) / 2d);
    }

    /// <summary>The centre of an oriented box.</summary>
    /// <param name="box">The oriented box.</param>
    /// <returns>The centre point.</returns>
    [NodeName("OrientedBox.Center")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("point")]
    [NodeDescription("The centre point of an oriented box.")]
    [NodeSearchTags("obb", "centre", "center", "middle", "oriented")]
    public static CamelGraphPoint Center(CamelGraphOrientedBox box) => Need(box, nameof(box)).Center;

    /// <summary>The size of an oriented box along each of its own axes, and the axes.</summary>
    /// <param name="box">The oriented box.</param>
    /// <returns>Length, width and height (along the first, second and third axis) and the three axis directions.</returns>
    [NodeName("OrientedBox.Size")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [MultiReturn("length", "width", "height", "axisU", "axisV", "axisW")]
    [PortKinds("number", "number", "number", "geometry", "geometry", "geometry")]
    [NodeDescription("The size of an oriented box along its own axes (length = longest plan side, width, height) and the direction of each axis. In upright mode the third axis is straight up.")]
    [NodeSearchTags("obb", "size", "dimensions", "length", "width", "height", "axes", "oriented")]
    public static Dictionary<string, object> Size(CamelGraphOrientedBox box)
    {
        var b = Need(box, nameof(box));
        return new Dictionary<string, object>
        {
            ["length"] = b.SizeU,
            ["width"] = b.SizeV,
            ["height"] = b.SizeW,
            ["axisU"] = b.AxisU,
            ["axisV"] = b.AxisV,
            ["axisW"] = b.AxisW,
        };
    }

    /// <summary>The volume of an oriented box.</summary>
    /// <param name="box">The oriented box.</param>
    /// <returns>The volume, in cubic model units.</returns>
    [NodeName("OrientedBox.Volume")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("volume")]
    [NodeDescription("The volume of an oriented box (cubic model units). Compare it with BoundingBox.Volume to see how much tighter it is.")]
    [NodeSearchTags("obb", "volume", "cubic", "oriented", "tight")]
    public static double Volume(CamelGraphOrientedBox box) => Need(box, nameof(box)).Volume;

    /// <summary>The eight corners of an oriented box.</summary>
    /// <param name="box">The oriented box.</param>
    /// <returns>The corners; index bit 0 is the + side of the first axis, bit 1 the second, bit 2 the third.</returns>
    [NodeName("OrientedBox.Corners")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("corners")]
    [NodeDescription("The 8 corner points of an oriented box. Index 0 is the all-minus corner and 7 the all-plus corner; bit 0 picks the + side of the first axis, bit 1 of the second, bit 2 of the third.")]
    [NodeSearchTags("obb", "corners", "vertices", "points", "oriented")]
    public static List<CamelGraphPoint> Corners(CamelGraphOrientedBox box) => new List<CamelGraphPoint>(Need(box, nameof(box)).Corners());

    /// <summary>The world-aligned box around an oriented box.</summary>
    /// <param name="box">The oriented box.</param>
    /// <returns>The smallest world-aligned box that holds it.</returns>
    [NodeName("OrientedBox.ToBoundingBox")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("boundingBox")]
    [NodeDescription("The smallest world-aligned bounding box that holds an oriented box.")]
    [NodeSearchTags("obb", "aabb", "convert", "bounding", "oriented")]
    public static CamelGraphBoundingBox ToBoundingBox(CamelGraphOrientedBox box) => Need(box, nameof(box)).ToBoundingBox();

    /// <summary>Tests whether a point lies inside an oriented box.</summary>
    /// <param name="box">The oriented box (e.g. a zone volume).</param>
    /// <param name="point">The point to test (e.g. an element's centre).</param>
    /// <param name="tolerance">Extra room around the box in model units (0 = exact).</param>
    /// <returns>True when the point is inside; the surface counts as inside.</returns>
    [NodeName("OrientedBox.Contains")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("contains")]
    [NodeDescription("True when a point lies inside an oriented box (on the surface counts as inside). Tighter than BoundingBox.Contains when the box is turned: a corner of the world-aligned box that is empty space no longer counts as inside. Wire a list of boxes for one answer per box.")]
    [NodeSearchTags("obb", "inside", "contains", "point", "within", "zone", "oriented")]
    public static bool Contains(CamelGraphOrientedBox box, CamelGraphPoint point, double tolerance = 0d) =>
        Need(box, nameof(box)).Contains(Need(point, nameof(point)), tolerance);

    /// <summary>Tests whether an oriented box fits entirely inside another.</summary>
    /// <param name="outer">The box that should hold the other.</param>
    /// <param name="inner">The box that should fit inside.</param>
    /// <param name="tolerance">Extra room around the outer box in model units (0 = exact).</param>
    /// <returns>True when all eight corners of the inner box are inside the outer one.</returns>
    [NodeName("OrientedBox.ContainsBox")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("contains")]
    [NodeDescription("True when an oriented box fits entirely inside another (all eight corners of the inner box are inside the outer one).")]
    [NodeSearchTags("obb", "inside", "contains", "fits", "within", "oriented")]
    public static bool ContainsBox(CamelGraphOrientedBox outer, CamelGraphOrientedBox inner, double tolerance = 0d) =>
        Need(outer, nameof(outer)).ContainsBox(Need(inner, nameof(inner)), tolerance);

    /// <summary>Tests whether two oriented boxes share any space.</summary>
    /// <param name="a">The first box.</param>
    /// <param name="b">The second box.</param>
    /// <returns>True when they overlap or touch (exact test).</returns>
    [NodeName("OrientedBox.Intersects")]
    [NodeFunction(CamelGraph.Core.Graph.NodeFunction.Info)]
    [return: NodeName("intersects")]
    [NodeDescription("True when two oriented boxes share any space (touching counts). An exact test, so turned boxes that only look close in plan do not count.")]
    [NodeSearchTags("obb", "intersects", "overlap", "collide", "touch", "oriented")]
    public static bool Intersects(CamelGraphOrientedBox a, CamelGraphOrientedBox b) =>
        Need(a, nameof(a)).Intersects(Need(b, nameof(b)));

    private static T Need<T>(T? value, string name) where T : class =>
        value ?? throw new ArgumentNullException(name, "No value provided for '" + name + "'.");
}
