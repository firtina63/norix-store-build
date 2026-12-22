using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Norix.Engine.UI
{
    /// <summary>
    /// %100 karanlık, C# sözdizimi renklendirmeli, satır numaralı ve seçilebilir WPF kod görüntüleyici.
    /// </summary>
    public sealed class NorixCodeViewer : Border
    {
        private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
        {
            "using", "namespace", "public", "private", "protected", "internal", "sealed", "static", "readonly",
            "class", "struct", "enum", "void", "return", "if", "else", "for", "foreach", "while", "switch",
            "case", "break", "new", "var", "async", "await", "try", "catch", "lock", "true", "false", "null",
            "string", "int", "float", "double", "bool", "long", "byte", "object", "out", "ref", "get", "set", "init", "partial"
        };

        private readonly RichTextBox _rtb;

        public NorixCodeViewer()
        {
            Background = NorixThemeManager.FreezeBrush(Color.FromRgb(6, 9, 16));
            BorderBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.GetFrameBorderColor());
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(10);
            Padding = new Thickness(6);

            _rtb = new RichTextBox
            {
                IsReadOnly = true,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12,
                Foreground = NorixThemeManager.FreezeBrush(Color.FromRgb(210, 222, 240)),
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                IsDocumentEnabled = false
            };

            Child = _rtb;
        }

        public void SetCode(string code)
        {
            var pal = NorixThemeManager.Current;
            var doc = new FlowDocument
            {
                PageWidth = 2200,
                LineHeight = 18,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };

            var numBrush = NorixThemeManager.FreezeBrush(NorixThemeManager.WithAlpha(pal.TextMuted, 130));
            var defBrush = NorixThemeManager.FreezeBrush(Color.FromRgb(210, 222, 240));
            var kwBrush = NorixThemeManager.FreezeBrush(pal.Accent);
            var strBrush = NorixThemeManager.FreezeBrush(pal.Gold);
            var cmtBrush = NorixThemeManager.FreezeBrush(Color.FromRgb(102, 178, 138));

            string[] lines = (code ?? string.Empty).Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');
            var para = new Paragraph { Margin = new Thickness(4) };

            for (int i = 0; i < lines.Length; i++)
            {
                para.Inlines.Add(new Run($"{(i + 1),4} │ ") { Foreground = numBrush });
                string line = lines[i];
                string trimmed = line.TrimStart();

                if (trimmed.StartsWith("//") || trimmed.StartsWith("/*") || trimmed.StartsWith("*"))
                {
                    para.Inlines.Add(new Run(line) { Foreground = cmtBrush });
                }
                else
                {
                    AppendHighlightedLine(para, line, defBrush, kwBrush, strBrush, cmtBrush);
                }
                if (i < lines.Length - 1) para.Inlines.Add(new LineBreak());
            }

            doc.Blocks.Add(para);
            _rtb.Document = doc;
            _rtb.ScrollToHome();
        }

        private static void AppendHighlightedLine(Paragraph para, string line, Brush defBrush, Brush kwBrush, Brush strBrush, Brush cmtBrush)
        {
            int i = 0;
            while (i < line.Length)
            {
                if (i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/')
                {
                    para.Inlines.Add(new Run(line[i..]) { Foreground = cmtBrush });
                    return;
                }
                if (line[i] == '"')
                {
                    int end = i + 1;
                    while (end < line.Length)
                    {
                        if (line[end] == '\\') { end += 2; continue; }
                        if (line[end] == '"') { end++; break; }
                        end++;
                    }
                    para.Inlines.Add(new Run(line[i..Math.Min(end, line.Length)]) { Foreground = strBrush });
                    i = end;
                    continue;
                }
                if (char.IsLetter(line[i]) || line[i] == '_')
                {
                    int start = i;
                    while (i < line.Length && (char.IsLetterOrDigit(line[i]) || line[i] == '_')) i++;
                    string word = line[start..i];
                    para.Inlines.Add(new Run(word) { Foreground = Keywords.Contains(word) ? kwBrush : defBrush });
                    continue;
                }
                int s = i;
                while (i < line.Length && !char.IsLetter(line[i]) && line[i] != '_' && line[i] != '"' && !(i + 1 < line.Length && line[i] == '/' && line[i + 1] == '/')) i++;
                para.Inlines.Add(new Run(line[s..i]) { Foreground = defBrush });
            }
        }
    }
}
