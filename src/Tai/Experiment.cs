using System.Globalization;
using System.IO;
using System.Text;
using Tai.Core.Fichas;
using Tai.Core.Ocr;
using Tai.Ocr;

namespace Tai;

internal static class Experiment
{
    public static int Run(string output, string dumpDir, string[] images)
    {
        var sb = new StringBuilder();
        try
        {
            Directory.CreateDirectory(dumpDir);
            var ocr = new WindowsOcr();
            sb.AppendLine("Idioma: " + ocr.LanguageName);
            foreach (var path in images)
            {
                Task.Run(() => RunOne(ocr, path, dumpDir, sb)).GetAwaiter().GetResult();
            }
        }
        catch (Exception e)
        {
            sb.AppendLine("ERROR " + e);
        }

        File.WriteAllText(output, sb.ToString(), Encoding.UTF8);
        return 0;
    }

    private static async Task RunOne(WindowsOcr ocr, string path, string dumpDir, StringBuilder sb)
    {
        var name = Path.GetFileNameWithoutExtension(path);
        var image = File.ReadAllBytes(path);
        sb.AppendLine();
        sb.AppendLine("######## " + name);

        var recorder = new Recorder(ocr, sb, Path.Combine(dumpDir, name));
        var reading = await new CaptureReader(recorder).ReadAsync(image).ConfigureAwait(false);
        sb.AppendLine("RESULTADO: " + reading.Ficha);

        if (recorder.LastComposite is not { } composite)
        {
            return;
        }

        var variants = new (string Name, double Gap, double Scale, bool Invert, bool Threshold, bool ValueOnly)[]
        {
            ("gap1.5", 1.5, 3, true, false, false),
            ("gap3", 3, 3, true, false, false),
            ("escala5", 0.5, 5, true, false, false),
            ("escala2", 0.5, 2, true, false, false),
            ("sininvertir", 0.5, 3, false, false, false),
            ("umbral", 0.5, 3, true, true, false),
            ("gap1.5-umbral", 1.5, 3, true, true, false),
            ("solovalor", 0, 3, true, false, true),
            ("solovalor-escala5", 0, 5, true, false, true),
        };

        foreach (var v in variants)
        {
            OcrImage.CompositeUpscale = v.Scale;
            OcrImage.CompositeInvert = v.Invert;
            OcrImage.CompositeThreshold = v.Threshold;
            var variant = Rebuild(composite, v.Gap, v.ValueOnly);
            WindowsOcr.DumpPath = Path.Combine(dumpDir, $"{name}-{v.Name}.png");
            var page = await ocr.RecognizeCompositeAsync(image, variant, CancellationToken.None).ConfigureAwait(false);
            Recorder.Print(sb, "VARIANTE " + v.Name, page);
        }

        OcrImage.CompositeUpscale = 3;
        OcrImage.CompositeInvert = true;
        OcrImage.CompositeThreshold = false;
    }

    private static Composite Rebuild(Composite composite, double gapFactor, bool valueOnly)
    {
        var pieces = new List<CompositePiece>();
        var margin = composite.Pieces.Max(p => p.Source.Height);
        var y = margin;
        var width = 0.0;
        for (var i = 0; i + 1 < composite.Pieces.Count; i += 2)
        {
            var label = composite.Pieces[i].Source;
            var value = composite.Pieces[i + 1].Source;
            var x = margin;
            if (!valueOnly)
            {
                pieces.Add(new CompositePiece(label, new Box(x, y, label.Width, label.Height)));
                x += label.Width + label.Height * gapFactor;
            }

            var target = new Box(x, y, value.Width, value.Height);
            pieces.Add(new CompositePiece(value, target));
            width = Math.Max(width, target.Right);
            y += Math.Max(label.Height, value.Height) + label.Height;
        }

        return new Composite(pieces, width + margin, y);
    }

    private sealed class Recorder(WindowsOcr inner, StringBuilder sb, string dumpPrefix) : ITextRecognizer
    {
        public Composite? LastComposite { get; private set; }

        public async Task<OcrPage> RecognizeAsync(byte[] image, ImagePreparation preparation, CancellationToken cancellationToken)
        {
            WindowsOcr.DumpPath = $"{dumpPrefix}-{preparation}.png";
            var page = await inner.RecognizeAsync(image, preparation, cancellationToken).ConfigureAwait(false);
            Print(sb, "PASADA " + preparation, page);
            return page;
        }

        public async Task<OcrPage> RecognizeCompositeAsync(byte[] image, Composite composite, CancellationToken cancellationToken)
        {
            LastComposite = composite;
            foreach (var p in composite.Pieces)
            {
                sb.AppendLine($"  pieza {Fmt(p.Source)} -> {Fmt(p.Target)}");
            }

            WindowsOcr.DumpPath = $"{dumpPrefix}-Composite.png";
            var page = await inner.RecognizeCompositeAsync(image, composite, cancellationToken).ConfigureAwait(false);
            Print(sb, "PASADA Composite", page);
            return page;
        }

        public static void Print(StringBuilder sb, string title, OcrPage page)
        {
            sb.AppendLine($"== {title}: {page.Words.Count} palabras");
            foreach (var w in page.Words)
            {
                sb.AppendLine($"  '{w.Text}' {Fmt(w.Bounds)}");
            }
        }

        private static string Fmt(Box b) =>
            string.Format(CultureInfo.InvariantCulture, "[{0:0},{1:0} {2:0}x{3:0}]", b.X, b.Y, b.Width, b.Height);
    }
}
