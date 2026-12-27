using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using DustHunters.Core.FiducialTracking;

const float pageWidth = 210f;
const float pageHeight = 297f;
const float tag = 80f;
const float margin = 10f;

var output = args.Length > 0 ? args[0] : ".";
var id = args.Length > 1 ? int.Parse(args[1], CultureInfo.InvariantCulture) : 0;
var module = tag / Tag36h11.BorderModules;
var left = (pageWidth - tag) / 2f;
var top = 62f;

var black = new List<(float X, float Y, float W, float H)>();
for (var y = 0; y < Tag36h11.BorderModules; y++)
    for (var x = 0; x < Tag36h11.BorderModules; x++)
        if (!Tag36h11.IsWhite(id, x, y))
            black.Add((left + x * module, top + y * module, module, module));

var lines = new List<(float X1, float Y1, float X2, float Y2, float Width)>();
var cut = margin;
lines.Add((left - cut, top - cut, left + tag + cut, top - cut, 0.15f));
lines.Add((left - cut, top + tag + cut, left + tag + cut, top + tag + cut, 0.15f));
lines.Add((left - cut, top - cut, left - cut, top + tag + cut, 0.15f));
lines.Add((left + tag + cut, top - cut, left + tag + cut, top + tag + cut, 0.15f));
const float rulerLeft = 55f;
const float rulerTop = 180f;
for (var i = 0; i <= 100; i++)
    lines.Add((rulerLeft + i, rulerTop, rulerLeft + i, rulerTop + (i % 10 == 0 ? 6f : i % 5 == 0 ? 4f : 2.5f), 0.15f));
lines.Add((rulerLeft, rulerTop, rulerLeft + 100f, rulerTop, 0.25f));

var texts = new List<(float X, float Y, float Size, string Text)>
{
    (20f, 24f, 18f, "Dust Hunters"),
    (20f, 32f, 10f, "Marqueur pour la tête d'aspirateur  /  Vacuum head marker"),
    (20f, 42f, 9f, "Imprimez à 100 %, sans « ajuster à la page ».  /  Print at 100%, without \"fit to page\"."),
    (rulerLeft, rulerTop + 11f, 8f, "0"),
    (rulerLeft + 96f, rulerTop + 11f, 8f, "100 mm"),
    (20f, 202f, 9f, "1. Mesurez la règle : elle doit faire exactement 100 mm. Le carré noir doit faire 80 mm."),
    (20f, 208f, 9f, "2. Découpez le long du cadre fin et gardez la marge blanche."),
    (20f, 214f, 9f, "3. Collez le marqueur bien à plat sur un carton rigide, puis sur la tête, visible d'en haut,"),
    (20f, 219f, 9f, "    à côté du tube pour qu'il ne soit jamais caché. Préférez un papier mat."),
    (20f, 225f, 9f, "4. Ne couvrez pas l'entrée d'air, les brosses ni les roulettes."),
    (20f, 238f, 9f, "1. Measure the ruler: it must be exactly 100 mm long. The black square must be 80 mm wide."),
    (20f, 244f, 9f, "2. Cut along the thin frame and keep the white margin."),
    (20f, 250f, 9f, "3. Glue the marker flat on stiff cardboard, then on the head, visible from above,"),
    (20f, 255f, 9f, "    next to the tube so that it is never hidden. Matte paper works best."),
    (20f, 261f, 9f, "4. Do not cover the air inlet, the brushes or the wheels."),
    (20f, 278f, 7f, $"AprilTag tag36h11, ID {id}, 80 mm")
};

string N(float value) => value.ToString("0.###", CultureInfo.InvariantCulture);

var svg = new StringBuilder();
svg.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{N(pageWidth)}mm\" height=\"{N(pageHeight)}mm\" viewBox=\"0 0 {N(pageWidth)} {N(pageHeight)}\">\n");
svg.Append("<rect width=\"100%\" height=\"100%\" fill=\"#fff\"/>\n<g fill=\"#000\" shape-rendering=\"crispEdges\">\n");
foreach (var r in black) svg.Append($"<rect x=\"{N(r.X)}\" y=\"{N(r.Y)}\" width=\"{N(r.W)}\" height=\"{N(r.H)}\"/>\n");
svg.Append("</g>\n<g stroke=\"#000\">\n");
foreach (var l in lines) svg.Append($"<line x1=\"{N(l.X1)}\" y1=\"{N(l.Y1)}\" x2=\"{N(l.X2)}\" y2=\"{N(l.Y2)}\" stroke-width=\"{N(l.Width)}\"/>\n");
svg.Append("</g>\n<g font-family=\"Helvetica, Arial, sans-serif\" xml:space=\"preserve\">\n");
foreach (var t in texts) svg.Append($"<text x=\"{N(t.X)}\" y=\"{N(t.Y)}\" font-size=\"{N(t.Size * 25.4f / 72f)}\">{System.Security.SecurityElement.Escape(t.Text)}</text>\n");
svg.Append("</g>\n</svg>\n");
File.WriteAllText(Path.Combine(output, "marker-80mm.svg"), svg.ToString());

const float point = 72f / 25.4f;
string P(float value) => N(value * point);
var content = new StringBuilder("0 g 0 G\n");
foreach (var r in black) content.Append($"{P(r.X)} {P(pageHeight - r.Y - r.H)} {P(r.W)} {P(r.H)} re\n");
content.Append("f\n");
foreach (var l in lines) content.Append($"{P(l.Width)} w {P(l.X1)} {P(pageHeight - l.Y1)} m {P(l.X2)} {P(pageHeight - l.Y2)} l S\n");
foreach (var t in texts)
    content.Append($"BT /F1 {N(t.Size)} Tf {P(t.X)} {P(pageHeight - t.Y)} Td ({t.Text.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)")}) Tj ET\n");

var latin = Encoding.Latin1;
var stream = new MemoryStream();
var offsets = new List<long>();
void Write(string text) => stream.Write(latin.GetBytes(text));
void Object(string body)
{
    offsets.Add(stream.Position);
    Write($"{offsets.Count} 0 obj\n{body}\nendobj\n");
}

Write("%PDF-1.4\n");
Object("<< /Type /Catalog /Pages 2 0 R /ViewerPreferences << /PrintScaling /None >> >>");
Object("<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
Object($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {P(pageWidth)} {P(pageHeight)}] /Contents 4 0 R /Resources << /Font << /F1 5 0 R >> >> >>");
Object($"<< /Length {latin.GetByteCount(content.ToString())} >>\nstream\n{content}endstream");
Object("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
var table = stream.Position;
Write($"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
foreach (var offset in offsets) Write($"{offset:0000000000} 00000 n \n");
Write($"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{table}\n%%EOF\n");
File.WriteAllBytes(Path.Combine(output, "marker-80mm.pdf"), stream.ToArray());
