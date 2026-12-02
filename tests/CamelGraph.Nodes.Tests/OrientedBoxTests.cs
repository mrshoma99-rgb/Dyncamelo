using System;
using System.Collections.Generic;
using CamelGraph.Nodes;
using CamelGraph.Nodes.Spatial;
using Xunit;

namespace CamelGraph.Nodes.Tests;

public class OrientedBoxTests
{
    // The eight corners (plus a few interior points) of a box of the given size, turned about Z, tilted about X, moved.
    private static List<double> BoxCloud(double sx, double sy, double sz, double degZ, double degX, double cx, double cy, double cz)
    {
        var points = new List<double>();
        var rz = degZ * Math.PI / 180d;
        var rx = degX * Math.PI / 180d;
        for (var i = 0; i < 8; i++)
        {
            double x = ((i & 1) == 0 ? -1 : 1) * sx / 2d;
            double y = ((i & 2) == 0 ? -1 : 1) * sy / 2d;
            double z = ((i & 4) == 0 ? -1 : 1) * sz / 2d;
            var y1 = y * Math.Cos(rx) - z * Math.Sin(rx);
            var z1 = y * Math.Sin(rx) + z * Math.Cos(rx);
            var x2 = x * Math.Cos(rz) - y1 * Math.Sin(rz);
            var y2 = x * Math.Sin(rz) + y1 * Math.Cos(rz);
            points.Add(x2 + cx);
            points.Add(y2 + cy);
            points.Add(z1 + cz);
        }

        return points;
    }

    [Fact]
    public void AnUprightBoxTurnedAboutZIsFoundWithItsRealSize()
    {
        var box = OrientedBoxFit.Fit(BoxCloud(10, 4, 3, 30, 0, 5, 7, 1));

        Assert.Equal(10d, box.SizeU, 6);
        Assert.Equal(4d, box.SizeV, 6);
        Assert.Equal(3d, box.SizeW, 6);
        Assert.Equal(120d, box.Volume, 6);
        Assert.Equal(5d, box.Center.X, 6);
        Assert.Equal(7d, box.Center.Y, 6);
        Assert.Equal(1d, box.Center.Z, 6);
        Assert.Equal(1d, Math.Abs(box.AxisW.Z), 9);
    }

    [Fact]
    public void ItIsMuchTighterThanTheWorldAlignedBoxForATurnedElement()
    {
        var cloud = BoxCloud(10, 2, 3, 45, 0, 0, 0, 0);
        var points = new List<CamelGraphPoint>();
        for (var i = 0; i < cloud.Count; i += 3)
        {
            points.Add(new CamelGraphPoint(cloud[i], cloud[i + 1], cloud[i + 2]));
        }

        var obb = OrientedBoxNodes.FromPoints(points);
        var aabb = OrientedBoxNodes.FromPoints(points).ToBoundingBox();

        Assert.Equal(60d, obb.Volume, 6);
        Assert.True(BoundingBoxExtraNodes.Volume(aabb) > 2.5 * obb.Volume);
    }

    [Fact]
    public void FullModeFindsATiltedBox()
    {
        var cloud = BoxCloud(10, 4, 3, 20, 35, 2, 3, 4);

        var upright = OrientedBoxFit.Fit(cloud, "upright");
        var full = OrientedBoxFit.Fit(cloud, "full");

        Assert.Equal(120d, full.Volume, 4);
        Assert.True(full.Volume <= upright.Volume + 1e-9);
        Assert.True(upright.Volume > 125d);
    }

    [Fact]
    public void EveryPointIsInsideItsOwnBox()
    {
        var cloud = BoxCloud(7, 3, 2, 17, 11, -4, 9, 2);
        foreach (var mode in new[] { "upright", "full" })
        {
            var box = OrientedBoxFit.Fit(cloud, mode);
            for (var i = 0; i < cloud.Count; i += 3)
            {
                Assert.True(box.Contains(new CamelGraphPoint(cloud[i], cloud[i + 1], cloud[i + 2]), 1e-6), mode);
            }
        }
    }

    [Fact]
    public void AnEmptyCornerOfTheWorldBoxIsNotInsideTheTurnedBox()
    {
        var box = OrientedBoxFit.Fit(BoxCloud(10, 2, 2, 45, 0, 0, 0, 0));
        var aabb = box.ToBoundingBox();

        Assert.True(box.Contains(new CamelGraphPoint(0, 0, 0)));
        Assert.True(box.Contains(new CamelGraphPoint(3, 3, 0)));
        // The top-left corner of the world-aligned box is empty space for a box lying along the diagonal.
        var corner = new CamelGraphPoint(aabb.Min.X + 0.1, aabb.Max.Y - 0.1, 0);
        Assert.True(BoundingBoxExtraNodesContains(aabb, corner));
        Assert.False(box.Contains(corner));
    }

    private static bool BoundingBoxExtraNodesContains(CamelGraphBoundingBox box, CamelGraphPoint p) =>
        p.X >= box.Min.X && p.X <= box.Max.X && p.Y >= box.Min.Y && p.Y <= box.Max.Y && p.Z >= box.Min.Z && p.Z <= box.Max.Z;

    [Fact]
    public void ToleranceGrowsTheBox()
    {
        var box = OrientedBoxFit.Fit(BoxCloud(4, 4, 4, 0, 0, 0, 0, 0));

        Assert.False(box.Contains(new CamelGraphPoint(2.5, 0, 0)));
        Assert.True(box.Contains(new CamelGraphPoint(2.5, 0, 0), 0.5));
    }

    [Fact]
    public void ABoxInsideAnotherIsContained()
    {
        var outer = OrientedBoxFit.Fit(BoxCloud(10, 10, 10, 25, 0, 0, 0, 0));
        var inner = OrientedBoxFit.Fit(BoxCloud(2, 2, 2, 25, 0, 1, 1, 0));
        var sticking = OrientedBoxFit.Fit(BoxCloud(2, 2, 2, 25, 0, 4.5, 0, 0));

        Assert.True(outer.ContainsBox(inner));
        Assert.False(outer.ContainsBox(sticking));
    }

    [Fact]
    public void IntersectionIsExactForTurnedBoxes()
    {
        // Two long thin boxes crossing at 90 degrees, one above the other: their world-aligned boxes overlap in plan.
        var a = OrientedBoxFit.Fit(BoxCloud(20, 1, 1, 45, 0, 0, 0, 0));
        var b = OrientedBoxFit.Fit(BoxCloud(20, 1, 1, -45, 0, 0, 0, 5));
        var c = OrientedBoxFit.Fit(BoxCloud(20, 1, 1, -45, 0, 0, 0, 0.5));
        // Parallel to a but moved sideways so that the world-aligned boxes overlap while the real boxes are apart.
        var d = OrientedBoxFit.Fit(BoxCloud(20, 1, 1, 45, 0, 6, -6, 0));
        var e = OrientedBoxFit.Fit(BoxCloud(20, 1, 1, 45, 0, 0, 0, 0));

        Assert.False(a.Intersects(b));
        Assert.True(a.Intersects(c));
        Assert.False(a.Intersects(d));
        Assert.True(a.Intersects(e));
    }

    [Fact]
    public void FewPointsAreHandled()
    {
        var one = OrientedBoxFit.Fit(new List<double> { 1, 2, 3 });
        Assert.Equal(0d, one.Volume, 9);
        Assert.Equal(1d, one.Center.X, 9);

        var line = OrientedBoxFit.Fit(new List<double> { 0, 0, 0, 4, 4, 0 });
        Assert.Equal(0d, line.Volume, 9);
        Assert.True(line.Contains(new CamelGraphPoint(2, 2, 0), 1e-6));

        Assert.Throws<ArgumentException>(() => OrientedBoxFit.Fit(new List<double>()));
        Assert.Throws<ArgumentException>(() => OrientedBoxFit.Fit(new List<double> { 0, 0, 0 }, "sideways"));
    }

    [Fact]
    public void TheNodesGiveCentreSizeAndCorners()
    {
        var box = OrientedBoxFit.Fit(BoxCloud(10, 4, 3, 30, 0, 5, 7, 1));

        Assert.Equal(5d, OrientedBoxNodes.Center(box).X, 6);
        var size = OrientedBoxNodes.Size(box);
        Assert.Equal(10d, (double)size["length"], 6);
        Assert.Equal(4d, (double)size["width"], 6);
        Assert.Equal(3d, (double)size["height"], 6);
        Assert.Equal(8, OrientedBoxNodes.Corners(box).Count);
        Assert.Equal(120d, OrientedBoxNodes.Volume(box), 6);
        Assert.True(OrientedBoxNodes.Contains(box, new CamelGraphPoint(5, 7, 1)));
        Assert.False(OrientedBoxNodes.Contains(box, new CamelGraphPoint(50, 7, 1)));
    }

    [Fact]
    public void AWorldAlignedBoxConvertsBothWays()
    {
        var aabb = new CamelGraphBoundingBox(new CamelGraphPoint(0, 0, 0), new CamelGraphPoint(4, 2, 1));
        var obb = OrientedBoxNodes.FromBoundingBox(aabb);

        Assert.Equal(8d, obb.Volume, 9);
        Assert.Equal(aabb, obb.ToBoundingBox());
    }
}
