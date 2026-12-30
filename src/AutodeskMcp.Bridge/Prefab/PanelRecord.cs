using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace AutodeskMcp.Bridge.Prefab;

/// <summary>One panel in the drawing: what its block attributes say.</summary>
public sealed record PanelRecord
{
    public const string DesignedStatus = "Designed";

    /// <summary>The attribute tags of a panel block, in order.</summary>
    public static readonly IReadOnlyList<string> Tags = new[]
    {
        "MP_MARK", "MP_UNITID", "MP_WALL", "MP_SEQUENCE", "MP_POSITION", "MP_SYSTEM", "MP_WIDTH", "MP_HEIGHT", "MP_THICKNESS", "MP_OPENING",
        "MP_EXTFINISH", "MP_INTFINISH", "MP_INSULATION", "MP_FIRETYPE", "MP_WEIGHT", "MP_STATUS", "MP_REVISION",
    };

    public string Handle { get; init; } = "";
    public string Mark { get; init; } = "";
    public string UnitId { get; init; } = "";
    public string Wall { get; init; } = "";
    public int Sequence { get; init; }
    /// <summary>How many panels the wall was set out with; null for panels registered by 1.1.0, which did not store it.</summary>
    public int? WallPanels { get; init; }
    public double Position { get; init; }
    public string System { get; init; } = "";
    public double Width { get; init; }
    public double Height { get; init; }
    public double Thickness { get; init; }
    public IReadOnlyList<PanelOpening> Openings { get; init; } = Array.Empty<PanelOpening>();
    public string ExtFinish { get; init; } = "";
    public string IntFinish { get; init; } = "";
    public string Insulation { get; init; } = "";
    public string FireType { get; init; } = "";
    public double? Weight { get; init; }
    public string Status { get; init; } = DesignedStatus;
    public string Revision { get; init; } = "";
    /// <summary>Attributes that could not be read.</summary>
    public IReadOnlyList<string> Problems { get; init; } = Array.Empty<string>();

    /// <summary>The factory may already be working from the mark. A status nobody knows counts as issued, to be safe.</summary>
    public bool IsIssued => Status.Trim().Length > 0 && !Status.Trim().Equals(DesignedStatus, StringComparison.OrdinalIgnoreCase);

    public static PanelRecord From(PlannedPanel panel, PanelSystem system, string unitId) => new()
    {
        UnitId = unitId,
        Wall = panel.Wall,
        Sequence = panel.Sequence,
        WallPanels = panel.WallPanels,
        Position = panel.Position,
        System = system.Name,
        Width = panel.Width,
        Height = system.PanelHeight,
        Thickness = system.Thickness,
        Openings = panel.Openings,
        ExtFinish = system.ExtFinish,
        IntFinish = system.IntFinish,
        Insulation = system.Insulation,
        FireType = system.FireType,
        // Gross: opening heights are not in the plan, so nothing is deducted.
        Weight = system.WeightPerM2 is double w ? Math.Round(panel.Width * system.PanelHeight / 1e6 * w, 1) : null,
    };

    /// <summary>Two panels with the same signature are made the same way and may share a mark.</summary>
    public string Signature => string.Join("|", new[]
    {
        System, Whole(Width), Whole(Height), Whole(Thickness),
        string.Join(";", Openings.Select(o => $"{o.Kind} {Whole(o.From)}-{Whole(o.To)}")),
        ExtFinish, IntFinish, Insulation, FireType,
    }.Select(part => part.Trim().ToUpperInvariant()));

    public Dictionary<string, string> ToAttributes() => new(StringComparer.OrdinalIgnoreCase)
    {
        ["MP_MARK"] = Mark,
        ["MP_UNITID"] = UnitId,
        ["MP_WALL"] = Wall,
        // "3/6": a new attribute would make the panel blocks already in drawings unusable.
        ["MP_SEQUENCE"] = Sequence.ToString(CultureInfo.InvariantCulture) + (WallPanels is int n ? "/" + n.ToString(CultureInfo.InvariantCulture) : ""),
        ["MP_POSITION"] = Number(Position),
        ["MP_SYSTEM"] = System,
        ["MP_WIDTH"] = Number(Width),
        ["MP_HEIGHT"] = Number(Height),
        ["MP_THICKNESS"] = Number(Thickness),
        ["MP_OPENING"] = string.Join("; ", Openings.Select(o => $"{o.Kind.ToString().ToUpperInvariant()} {Number(o.From)}-{Number(o.To)} {o.Id}")),
        ["MP_EXTFINISH"] = ExtFinish,
        ["MP_INTFINISH"] = IntFinish,
        ["MP_INSULATION"] = Insulation,
        ["MP_FIRETYPE"] = FireType,
        ["MP_WEIGHT"] = Weight is double w ? Number(w) : "",
        ["MP_STATUS"] = Status,
        ["MP_REVISION"] = Revision,
    };

    public static PanelRecord Parse(string handle, IReadOnlyDictionary<string, string> attributes)
    {
        var problems = new List<string>();
        string Text(string tag) => attributes.TryGetValue(tag, out string? value) ? value.Trim() : "";
        double Size(string tag, bool zeroAllowed = false)
        {
            if (TryNumber(Text(tag), out double value) && (value > 0 || (zeroAllowed && value == 0))) return value;
            problems.Add($"{tag} is '{Text(tag)}', not a size in mm");
            return 0;
        }

        var openings = new List<PanelOpening>();
        foreach (string part in Text("MP_OPENING").Split(';').Select(p => p.Trim()).Where(p => p.Length > 0))
        {
            var match = Regex.Match(part, @"^(WINDOW|DOOR) ([\d.]+)-([\d.]+) (\S+)$", RegexOptions.IgnoreCase);
            if (match.Success && TryNumber(match.Groups[2].Value, out double from) && TryNumber(match.Groups[3].Value, out double to) && to > from)
                openings.Add(new PanelOpening(match.Groups[4].Value,
                    match.Groups[1].Value.Equals("DOOR", StringComparison.OrdinalIgnoreCase) ? OpeningKind.Door : OpeningKind.Window, from, to));
            else problems.Add($"MP_OPENING has '{part}', which cannot be read");
        }

        var place = Regex.Match(Text("MP_SEQUENCE"), @"^([1-9]\d{0,5})(?:/([1-9]\d{0,5}))?$");
        if (!place.Success) problems.Add($"MP_SEQUENCE is '{Text("MP_SEQUENCE")}', not a place on the wall such as 3/6");

        double? weight = null;
        if (Text("MP_WEIGHT").Length > 0) weight = Size("MP_WEIGHT");
        return new PanelRecord
        {
            Handle = handle,
            Mark = Text("MP_MARK"),
            UnitId = Text("MP_UNITID"),
            Wall = Text("MP_WALL"),
            Sequence = place.Success ? int.Parse(place.Groups[1].Value, CultureInfo.InvariantCulture) : 0,
            WallPanels = place.Groups[2].Success ? int.Parse(place.Groups[2].Value, CultureInfo.InvariantCulture) : null,
            Position = Size("MP_POSITION", zeroAllowed: true),
            System = Text("MP_SYSTEM"),
            Width = Size("MP_WIDTH"),
            Height = Size("MP_HEIGHT"),
            Thickness = Size("MP_THICKNESS"),
            Openings = openings,
            ExtFinish = Text("MP_EXTFINISH"),
            IntFinish = Text("MP_INTFINISH"),
            Insulation = Text("MP_INSULATION"),
            FireType = Text("MP_FIRETYPE"),
            Weight = weight,
            Status = Text("MP_STATUS"),
            Revision = Text("MP_REVISION"),
            Problems = problems,
        };
    }

    /// <summary>By unit, wall and place on the wall, whatever order the drawing holds them in.</summary>
    public static IOrderedEnumerable<PanelRecord> InOrder(IEnumerable<PanelRecord> panels) => panels
        .OrderBy(p => p.UnitId, StringComparer.OrdinalIgnoreCase).ThenBy(p => p.Wall.Length).ThenBy(p => p.Wall, StringComparer.OrdinalIgnoreCase)
        .ThenBy(p => p.Sequence).ThenBy(p => p.Handle, StringComparer.Ordinal);

    private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    private static string Whole(double value) => Math.Round(value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture);
    private static bool TryNumber(string text, out double value) =>
        double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out value);
}
