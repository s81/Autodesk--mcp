using System;
using System.Collections.Generic;
using System.Linq;

namespace AutodeskMcp.Bridge.Prefab;

// Everything in this namespace works in millimetres and knows nothing about AutoCAD, so it can be tested without it.

public readonly record struct Pt(double X, double Y)
{
    public static Pt operator +(Pt a, Pt b) => new(a.X + b.X, a.Y + b.Y);
    public static Pt operator -(Pt a, Pt b) => new(a.X - b.X, a.Y - b.Y);
    public static Pt operator *(Pt a, double k) => new(a.X * k, a.Y * k);
    public double Dot(Pt b) => X * b.X + Y * b.Y;
    public double Cross(Pt b) => X * b.Y - Y * b.X;
    public double Length => Math.Sqrt(X * X + Y * Y);
}

public sealed record Segment(Pt A, Pt B);

public sealed record Box(double MinX, double MinY, double MaxX, double MaxY)
{
    public Pt Centre => new((MinX + MaxX) / 2, (MinY + MaxY) / 2);
}

public enum OpeningKind { Window, Door }

/// <summary>A gap in a wall. From and To are measured along the wall from its left (or bottom) end.</summary>
public sealed record Opening(string Id, OpeningKind Kind, double From, double To);

public sealed class Wall
{
    public string Name { get; init; } = "";
    /// <summary>The outer corner at the left end (bottom end for an upright wall).</summary>
    public Pt Start { get; init; }
    public Pt End { get; init; }
    public double Length { get; init; }
    /// <summary>Unit vector from Start to End.</summary>
    public Pt Along { get; init; }
    /// <summary>Unit vector into the building.</summary>
    public Pt Inward { get; init; }
    /// <summary>True when someone outside facing the wall has Start on the left.</summary>
    public bool StartIsLeftFromOutside { get; init; }
    /// <summary>False at an inside corner of an L-shaped building, where no corner piece shortens this wall.</summary>
    public bool OutsideCornerAtStart { get; init; }
    public bool OutsideCornerAtEnd { get; init; }
    public IReadOnlyList<Opening> Openings { get; internal set; } = Array.Empty<Opening>();
}

/// <summary>The outside walls of a building and their openings, read from its outline and its interrupted wall lines.</summary>
public sealed class WallLayout
{
    private const double Tolerance = 1;
    /// <summary>A shorter gap is a drafting slip, not a window or a door.</summary>
    private const double SmallestOpening = 100;

    public IReadOnlyList<Wall> Walls { get; private init; } = Array.Empty<Wall>();
    public IReadOnlyList<string> Warnings { get; private init; } = Array.Empty<string>();
    public double Thickness { get; private init; }
    public (double Length, double Width) Size { get; private init; }
    public int WindowCount => Walls.Sum(w => w.Openings.Count(o => o.Kind == OpeningKind.Window));
    public int DoorCount => Walls.Sum(w => w.Openings.Count(o => o.Kind == OpeningKind.Door));

    /// <param name="outline">Corners of the outer wall face, in order.</param>
    /// <param name="wallLines">Lines inside the wall thickness that stop at every window and door.</param>
    /// <param name="doors">Extents of the door symbols; a gap one of them stands in is a door.</param>
    public static WallLayout Create(IReadOnlyList<Pt> outline, IReadOnlyList<Segment> wallLines, IReadOnlyList<Box> doors, double thickness)
    {
        if (thickness <= 0) throw new BridgeException("The wall thickness must be positive.");
        var warnings = new List<string>();
        var walls = Edges(Corners(outline));
        foreach (var wall in walls) wall.Openings = Openings(wall, wallLines, doors, thickness, warnings);

        return new WallLayout { Walls = walls, Warnings = warnings, Thickness = thickness, Size = SizeOf(walls) };
    }

    private static (double, double) SizeOf(IReadOnlyList<Wall> walls)
    {
        double Span(Pt axis)
        {
            var along = walls.Select(w => w.Start.Dot(axis)).Concat(walls.Select(w => w.End.Dot(axis))).ToList();
            return Round(along.Max() - along.Min());
        }
        return (Span(walls[0].Along), Span(walls[0].Inward));
    }

    /// <summary>Counter-clockwise corners without repeats, starting at the lowest, then leftmost.</summary>
    private static List<Pt> Corners(IReadOnlyList<Pt> outline)
    {
        var points = new List<Pt>();
        foreach (var p in outline)
            if (points.Count == 0 || (p - points[points.Count - 1]).Length > Tolerance) points.Add(p);
        while (points.Count > 1 && (points[0] - points[points.Count - 1]).Length <= Tolerance) points.RemoveAt(points.Count - 1);
        // A vertex in the middle of a straight wall is not a corner.
        points = points.Where((p, i) =>
        {
            Pt before = p - points[(i + points.Count - 1) % points.Count], after = points[(i + 1) % points.Count] - p;
            return Math.Abs(before.Cross(after)) > 0.001 * before.Length * after.Length;
        }).ToList();
        if (points.Count < 4) throw new BridgeException("The outline needs at least four corners. Pass the closed outer face of the walls.");

        for (int i = 0; i < points.Count; i++)
        {
            Pt a = points[(i + 1) % points.Count] - points[i], b = points[(i + 2) % points.Count] - points[(i + 1) % points.Count];
            if (Math.Abs(a.Dot(b)) > 0.002 * a.Length * b.Length)
                throw new BridgeException("Only outlines with right-angled corners are supported.");
        }

        double area = 0;
        for (int i = 0; i < points.Count; i++) area += (points[i] - points[0]).Cross(points[(i + 1) % points.Count] - points[0]);
        if (area < 0) points.Reverse();

        double lowest = points.Min(p => p.Y);
        int first = points.IndexOf(points.Where(p => p.Y <= lowest + Tolerance).OrderBy(p => p.X).First());
        return points.Skip(first).Concat(points.Take(first)).ToList();
    }

    private static List<Wall> Edges(List<Pt> corners)
    {
        int n = corners.Count;
        bool Outside(int i) => (corners[i] - corners[(i + n - 1) % n]).Cross(corners[(i + 1) % n] - corners[i]) > 0;

        var walls = new List<Wall>();
        for (int i = 0; i < n; i++)
        {
            Pt from = corners[i], to = corners[(i + 1) % n];
            double length = (to - from).Length;
            Pt forward = (to - from) * (1 / length);
            // Going counter-clockwise, someone outside sees the wall from left to right.
            bool keep = Math.Abs(forward.X) >= Math.Abs(forward.Y) ? forward.X > 0 : forward.Y > 0;
            walls.Add(new Wall
            {
                Name = NameOf(i),
                Start = keep ? from : to,
                End = keep ? to : from,
                Length = Round(length),
                Along = keep ? forward : forward * -1,
                Inward = new Pt(-forward.Y, forward.X),
                StartIsLeftFromOutside = keep,
                OutsideCornerAtStart = Outside(keep ? i : (i + 1) % n),
                OutsideCornerAtEnd = Outside(keep ? (i + 1) % n : i),
            });
        }
        return walls;
    }

    /// <summary>A..Z, then AA, AB, ...</summary>
    private static string NameOf(int index) =>
        (index >= 26 ? NameOf(index / 26 - 1) : "") + (char)('A' + index % 26);

    private static List<Opening> Openings(Wall wall, IReadOnlyList<Segment> lines, IReadOnlyList<Box> doors, double thickness,
        List<string> warnings)
    {
        var covered = new List<(double From, double To)>();
        foreach (var line in lines)
        {
            Pt a = line.A - wall.Start, b = line.B - wall.Start;
            double length = (b - a).Length;
            if (length < Tolerance || Math.Abs((b - a).Dot(wall.Inward)) > 0.01 * length) continue;
            double depth = a.Dot(wall.Inward);
            if (depth < -Tolerance || depth > thickness + Tolerance) continue;
            double from = a.Dot(wall.Along), to = b.Dot(wall.Along);
            double low = Math.Max(0, Math.Min(from, to)), high = Math.Min(wall.Length, Math.Max(from, to));
            if (high - low > Tolerance) covered.Add((low, high));
        }
        if (covered.Count == 0)
            throw new BridgeException($"No wall lines were found along wall {wall.Name} ({wall.Length:0} mm). Check the wall layer and the outline.");

        var result = new List<Opening>();
        double start = wall.OutsideCornerAtStart ? thickness : 0;
        double end = wall.Length - (wall.OutsideCornerAtEnd ? thickness : 0);
        double reached = start;
        foreach (var (from, to) in covered.OrderBy(c => c.From).Append((From: end, To: end)))
        {
            double gapEnd = Math.Min(from, end);
            if (gapEnd - reached >= SmallestOpening)
                result.Add(new Opening(wall.Name + (result.Count + 1), KindOf(wall, reached, gapEnd, doors, thickness), Round(reached), Round(gapEnd)));
            else if (gapEnd - reached > Tolerance)
                warnings.Add($"The {gapEnd - reached:0} mm gap in the lines of wall {wall.Name} at {reached:0} mm was treated as solid wall.");
            reached = Math.Max(reached, to);
        }
        return result;
    }

    private static OpeningKind KindOf(Wall wall, double from, double to, IReadOnlyList<Box> doors, double thickness)
    {
        foreach (var door in doors)
        {
            var corners = new[] { new Pt(door.MinX, door.MinY), new Pt(door.MaxX, door.MinY), new Pt(door.MaxX, door.MaxY), new Pt(door.MinX, door.MaxY) }
                .Select(c => c - wall.Start).ToList();
            double low = corners.Min(c => c.Dot(wall.Along)), high = corners.Max(c => c.Dot(wall.Along));
            double shallow = corners.Min(c => c.Dot(wall.Inward)), deep = corners.Max(c => c.Dot(wall.Inward));
            bool touches = shallow <= thickness * 2 && deep >= -thickness;
            if (touches && Math.Min(high, to) - Math.Max(low, from) >= Math.Min(SmallestOpening, (to - from) / 2)) return OpeningKind.Door;
        }
        return OpeningKind.Window;
    }

    internal static double Round(double mm) => Math.Round(mm, 1);
}
