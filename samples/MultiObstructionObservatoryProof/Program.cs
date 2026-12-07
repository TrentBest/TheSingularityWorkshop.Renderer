using System.Globalization;
using System.Text;
using System.Text.Json;
using TheSingularityWorkshop.Renderer;

var outputDirectory = args.Length > 0 ? Path.GetFullPath(args[0]) : Path.GetFullPath("artifacts/multi-obstruction-observatory");
Directory.CreateDirectory(outputDirectory);
var subject = new ProjectedRect(0.4, 0.4, 0.2, 0.2);
var walls = new[]
{
    new ObstructionProjection(new ProjectedRect(0.35, 0.35, 0.17, 0.3), 0.2, PerceptionChannel.Visible, FullCoverageGuaranteed: true),
    new ObstructionProjection(new ProjectedRect(0.48, 0.35, 0.17, 0.3), 0.3, PerceptionChannel.Visible, FullCoverageGuaranteed: true)
};
var visible = ObstructionVisibility.AssessAgainstMany(subject, 0.8, walls, PerceptionChannel.Visible);
var thermal = ObstructionVisibility.AssessAgainstMany(subject, 0.8, walls, PerceptionChannel.Thermal);
var naiveCoverageSum = walls.Sum(wall => wall.Bounds.IntersectionArea(subject) / subject.Area);
Require(visible.Outcome == OcclusionOutcome.FullyOccluded && !visible.RenderSubject, "Opaque wall union must fully cover visible light.");
Require(thermal.Outcome == OcclusionOutcome.Unobstructed && thermal.RenderSubject, "Walls must not suppress a channel they do not block.");
Require(naiveCoverageSum > 1 && Math.Abs(visible.SubjectCoverage - 1) < 1e-10, "Fixture must distinguish union from summed percentages.");

var trace = new
{
    scenario = "Two overlapping walls hide one heat source from visible light",
    coordinateSpace = "Normalized projected rectangle fixture; smaller depth is nearer",
    subject = new { bounds = subject, depth = 0.8 },
    obstructions = walls.Select((wall, index) => new { id = $"wall-{index + 1}", bounds = wall.Bounds, wall.Depth, blockedChannels = wall.BlockedChannels.ToString(), wall.Opacity, wall.FullCoverageGuaranteed }),
    visible = new { visible.Outcome, visible.SubjectCoverage, visible.RenderSubject, visible.ContributingObstructions },
    thermal = new { thermal.Outcome, thermal.SubjectCoverage, thermal.RenderSubject, thermal.ContributingObstructions },
    naiveSummedCoverage = naiveCoverageSum,
    unionCoverage = visible.SubjectCoverage,
    evidenceBoundary = "CPU rectangle-union policy proof; not pixel masks, mesh silhouettes, thermal rendering, GPU output, or production world integration."
};
File.WriteAllText(Path.Combine(outputDirectory, "visibility-trace.json"), JsonSerializer.Serialize(trace, new JsonSerializerOptions { WriteIndented = true }));
File.WriteAllText(Path.Combine(outputDirectory, "multi-obstruction-observatory.svg"), BuildSvg(), new UTF8Encoding(false));
Console.WriteLine("PASS: overlapping obstruction coverage is a geometric union, not a sum.");
Console.WriteLine("PASS: two overlapping walls jointly cover 100% of the subject rectangle.");
Console.WriteLine("PASS: visible light is suppressed while the unblocked thermal channel remains eligible.");
Console.WriteLine($"Naive sum: {naiveCoverageSum.ToString("P1", CultureInfo.InvariantCulture)}; union: {visible.SubjectCoverage.ToString("P1", CultureInfo.InvariantCulture)}");
Console.WriteLine($"Wrote proof artifacts to {outputDirectory}");

string BuildSvg()
{
    var sb = new StringBuilder();
    sb.AppendLine("""<?xml version="1.0" encoding="UTF-8"?>""");
    sb.AppendLine("""<svg xmlns="http://www.w3.org/2000/svg" width="1120" height="660" viewBox="0 0 1120 660" role="img" aria-labelledby="title desc">""");
    sb.AppendLine("""<title id="title">The Observatory — overlapping obstructions and sensor channels</title>""");
    sb.AppendLine("""<desc id="desc">Two overlapping opaque wall rectangles jointly cover one subject rectangle. Renderer computes their geometric union as full coverage for visible light, while the thermal channel remains unobstructed because neither wall blocks it. This is a deterministic CPU rectangle-policy proof, not rendered pixels.</desc>""");
    sb.AppendLine("""<defs><linearGradient id="bg" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#14263a"/><stop offset="1" stop-color="#070d17"/></linearGradient></defs>""");
    sb.AppendLine("""<rect width="1120" height="660" rx="20" fill="url(#bg)"/>""");
    sb.AppendLine("""<text x="40" y="48" fill="#f3f7ff" font-family="Segoe UI,sans-serif" font-size="25" font-weight="700">THE OBSERVATORY · ONE SUBJECT / TWO SENSORS</text>""");
    sb.AppendLine("""<text x="40" y="76" fill="#9eb4c9" font-family="Consolas,monospace" font-size="13">Two overlapping barriers · normalized projection fixture · smaller depth = nearer</text>""");
    sb.AppendLine("""<rect x="40" y="105" width="500" height="420" rx="14" fill="#0d1927" stroke="#34516b"/>""");
    sb.AppendLine("""<text x="64" y="139" fill="#72ddeb" font-family="Segoe UI,sans-serif" font-size="16" font-weight="700">PROJECTED COVERAGE</text>""");
    sb.AppendLine("""<rect x="120" y="205" width="340" height="220" rx="5" fill="#152c40" stroke="#8aa7c1" stroke-dasharray="5 5"/>""");
    sb.AppendLine("""<rect x="205" y="250" width="144" height="132" fill="#d69c4c" fill-opacity=".78" stroke="#ffe0a0" stroke-width="2"/>""");
    sb.AppendLine("""<rect x="315" y="250" width="144" height="132" fill="#5ba8c9" fill-opacity=".78" stroke="#a7ecff" stroke-width="2"/>""");
    sb.AppendLine("""<rect x="248" y="294" width="170" height="88" fill="none" stroke="#fff4c7" stroke-width="3" stroke-dasharray="7 5"/>""");
    sb.AppendLine("""<text x="277" y="239" fill="#ffe0a0" font-family="Consolas,monospace" font-size="12">WALL A</text><text x="386" y="239" fill="#a7ecff" font-family="Consolas,monospace" font-size="12">WALL B</text>""");
    sb.AppendLine("""<text x="333" y="347" text-anchor="middle" fill="#fff4c7" font-family="Consolas,monospace" font-size="12" font-weight="700">SUBJECT</text>""");
    sb.AppendLine("""<text x="64" y="465" fill="#9eb4c9" font-family="Consolas,monospace" font-size="12">Naive sum</text>""");
    sb.AppendLine($"""<text x="500" y="465" text-anchor="end" fill="#ffbd83" font-family="Consolas,monospace" font-size="16" font-weight="700">{naiveCoverageSum.ToString("P1", CultureInfo.InvariantCulture)}</text>""");
    sb.AppendLine($"""<text x="64" y="495" fill="#9eb4c9" font-family="Consolas,monospace" font-size="12">Geometric union</text><text x="500" y="495" text-anchor="end" fill="#83e4b5" font-family="Consolas,monospace" font-size="18" font-weight="700">{visible.SubjectCoverage.ToString("P1", CultureInfo.InvariantCulture)}</text>""");
    sb.AppendLine("""<rect x="570" y="105" width="510" height="200" rx="14" fill="#10271f" stroke="#3e9c72"/>""");
    sb.AppendLine("""<text x="596" y="142" fill="#8de8b9" font-family="Segoe UI,sans-serif" font-size="17" font-weight="700">VISIBLE LIGHT</text>""");
    sb.AppendLine($"""<text x="596" y="185" fill="#f3f7ff" font-family="Consolas,monospace" font-size="21">{visible.Outcome}</text>""");
    sb.AppendLine("""<text x="596" y="220" fill="#b7d5c7" font-family="Segoe UI,sans-serif" font-size="14">Subject culled for this channel</text>""");
    sb.AppendLine("""<text x="596" y="262" fill="#8de8b9" font-family="Consolas,monospace" font-size="17" font-weight="700">100% UNION COVERAGE</text>""");
    sb.AppendLine("""<rect x="570" y="325" width="510" height="200" rx="14" fill="#241d34" stroke="#9e83dc"/>""");
    sb.AppendLine("""<text x="596" y="362" fill="#c7b4ff" font-family="Segoe UI,sans-serif" font-size="17" font-weight="700">THERMAL CHANNEL</text>""");
    sb.AppendLine($"""<text x="596" y="405" fill="#f3f7ff" font-family="Consolas,monospace" font-size="21">{thermal.Outcome}</text>""");
    sb.AppendLine("""<text x="596" y="440" fill="#d4c9ed" font-family="Segoe UI,sans-serif" font-size="14">Same subject remains eligible</text>""");
    sb.AppendLine("""<text x="596" y="482" fill="#c7b4ff" font-family="Consolas,monospace" font-size="17" font-weight="700">HEAT SIGNATURE RETAINED</text>""");
    sb.AppendLine("""<path d="M40 555 H1080" stroke="#34516b"/>""");
    sb.AppendLine("""<text x="40" y="586" fill="#f3f7ff" font-family="Segoe UI,sans-serif" font-size="15" font-weight="700">What this proves</text>""");
    sb.AppendLine("""<text x="40" y="612" fill="#a9bfd3" font-family="Segoe UI,sans-serif" font-size="13">Exact rectangle-union policy · depth ordering · per-channel blocking · conservative culling decision</text>""");
    sb.AppendLine("""<text x="40" y="636" fill="#718da7" font-family="Segoe UI,sans-serif" font-size="12">Not pixel masks, mesh silhouettes, thermal rendering, GPU output, or a production world feed.</text>""");
    sb.AppendLine("</svg>");
    return sb.ToString();
}
static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
