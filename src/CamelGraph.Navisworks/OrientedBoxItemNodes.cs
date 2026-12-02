using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Navisworks.Api;
using CamelGraph.Core.Execution;
using CamelGraph.Core.Loader;
using CamelGraph.Navisworks.Internal;
using CamelGraph.Nodes;
using CamelGraph.Nodes.Spatial;

namespace CamelGraph.Navisworks;

/// <summary>The oriented (rotated) bounding box of a model item, fitted around its real geometry.</summary>
[NodeCategory("Navisworks.ModelItem")]
public static class OrientedBoxItemNodes
{
    /// <summary>The smallest oriented box around the geometry of a model item and everything below it.</summary>
    /// <param name="item">The model item (a zone volume, an equipment, ...).</param>
    /// <param name="mode">"upright" keeps the box standing and turns it about the vertical axis only; "full" may also tilt it.</param>
    /// <param name="ignoreHidden">True to leave hidden geometry out.</param>
    /// <returns>The oriented box, in document units.</returns>
    [NodeName("ModelItem.OrientedBoundingBox")]
    [NodeDescription("A tight oriented (rotated) box around the real geometry of a model item and everything below it — what Navisworks cannot give you, as its own bounding box always stays on the world axes. upright (default) keeps the box standing and finds the exact smallest plan rectangle, right for equipment, rooms and zone volumes; full may also tilt, for a pipe lying at an angle. Wire a LIST in and lacing gives one box per item. Falls back to the normal bounding box, with a warning, when the geometry cannot be read.")]
    [NodeSearchTags("obb", "oriented", "rotated", "minimum", "boundingbox", "tight", "bounds", "zone", "volume")]
    [return: NodeName("box")]
    public static CamelGraphOrientedBox OrientedBoundingBox(ModelItem item, [NodeChoices("upright", "full")] string mode = "upright", bool ignoreHidden = false)
    {
        var modelItem = NavisValues.RequireItem(item);
        var leaves = modelItem.DescendantsAndSelf.Where(i => i.HasGeometry && !(ignoreHidden && i.IsHidden)).ToList();
        var points = GeometryReader.ReadVertices(leaves);
        if (points.Count >= 3)
        {
            return OrientedBoxFit.Fit(points, mode);
        }

        var box = modelItem.BoundingBox(ignoreHidden);
        if (box == null || box.IsEmpty)
        {
            throw new InvalidOperationException("'" + Name(modelItem) + "' has no geometry, so it has no oriented box.");
        }

        NodeWarnings.Add("The geometry of '" + Name(modelItem) + "' could not be read, so its normal (world-aligned) bounding box is used instead.");
        return OrientedBoxNodes.FromBoundingBox(new CamelGraphBoundingBox(
            new CamelGraphPoint(box.Min.X, box.Min.Y, box.Min.Z),
            new CamelGraphPoint(box.Max.X, box.Max.Y, box.Max.Z)));
    }

    private static string Name(ModelItem item) => string.IsNullOrEmpty(item.DisplayName) ? item.ClassDisplayName : item.DisplayName;
}
