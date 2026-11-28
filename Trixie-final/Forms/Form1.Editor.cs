using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using ScintillaNET;

namespace Trixie_final
{
    // Everything about how the Scintilla editor (textBox1) looks and behaves:
    // line numbers, code folding, syntax colors, bracket matching, same-word highlighting,
    // auto-complete, auto-closing tags, smart indent.
    //
    // To use it:
    //   1. Delete SetupEditorStyle() and ApplyLexer() from Form1.cs (this file has the new versions).
    //   2. In the Form1 constructor, call SetupEditor(); right before SetupPageTabs();
    public partial class Form1
    {
        // ---------- Colors (a dark, VS Code style theme) ----------

        private static class EditorTheme
        {
            public static readonly Color Back = Color.FromArgb(30, 30, 30);
            public static readonly Color Text = Color.FromArgb(212, 212, 212);
            public static readonly Color Gutter = Color.FromArgb(133, 133, 133);
            public static readonly Color CaretLine = Color.FromArgb(45, 45, 48);
            public static readonly Color Selection = Color.FromArgb(38, 79, 120);
            public static readonly Color Tag = Color.FromArgb(86, 156, 214);
            public static readonly Color Punct = Color.FromArgb(128, 128, 128);
            public static readonly Color Attr = Color.FromArgb(156, 220, 254);
            public static readonly Color Str = Color.FromArgb(206, 145, 120);
            public static readonly Color Num = Color.FromArgb(181, 206, 168);
            public static readonly Color Comment = Color.FromArgb(106, 153, 85);
            public static readonly Color Entity = Color.FromArgb(220, 220, 170);
            public static readonly Color Keyword = Color.FromArgb(197, 134, 192);
            public static readonly Color ClassName = Color.FromArgb(215, 186, 125);
            public static readonly Color Important = Color.FromArgb(244, 71, 71);
            public static readonly Color RegexLiteral = Color.FromArgb(209, 105, 105);
        }

        // Scintilla style numbers that ScintillaNET has no friendly names for
        private const int HtmlOther = 8;          // = < > inside a tag
        private const int HtmlScriptTag = 14;     // <script> and </script>

        private const int JsStart = 40, JsDefault = 41, JsComment = 42, JsCommentLine = 43, JsCommentDoc = 44,
                          JsNumber = 45, JsWord = 46, JsKeyword = 47, JsDoubleString = 48, JsSingleString = 49,
                          JsSymbols = 50, JsStringEol = 51, JsRegex = 52;

        private const int CssOperator = 5, CssUnknownPseudoClass = 4, CssIdentifier2 = 15, CssAttribute = 16,
                          CssIdentifier3 = 17, CssPseudoElement = 18, CssExtendedIdentifier = 19, CssVariable = 23;

        private const string JsKeywords =
            "async await break case catch class const continue debugger default delete do else export extends false finally for function if import in instanceof let new null of return static super switch this throw true try typeof undefined var void while with yield";

        // Values suggested after "property:" in the CSS tab (each list is alphabetical)
        private static readonly Dictionary<string, string> CssValues = new(StringComparer.OrdinalIgnoreCase)
        {
            ["align-items"] = "baseline center flex-end flex-start stretch",
            ["background-repeat"] = "no-repeat repeat repeat-x repeat-y",
            ["background-size"] = "auto contain cover",
            ["box-sizing"] = "border-box content-box",
            ["cursor"] = "default grab not-allowed pointer text",
            ["display"] = "block flex grid inline inline-block inline-flex none",
            ["flex-direction"] = "column column-reverse row row-reverse",
            ["flex-wrap"] = "nowrap wrap wrap-reverse",
            ["float"] = "left none right",
            ["font-style"] = "italic normal oblique",
            ["font-weight"] = "bold bolder lighter normal",
            ["justify-content"] = "center flex-end flex-start space-around space-between space-evenly",
            ["object-fit"] = "contain cover fill none scale-down",
            ["overflow"] = "auto hidden scroll visible",
            ["position"] = "absolute fixed relative static sticky",
            ["text-align"] = "center justify left right",
            ["text-decoration"] = "line-through none underline",
            ["text-transform"] = "capitalize lowercase none uppercase",
            ["visibility"] = "hidden visible",
            ["white-space"] = "normal nowrap pre pre-wrap",
        };

        private const int WordHighlightIndicator = 8;   // indicator 0 is left alone for error underlines

        private int lineNumberDigits;
        private int lastCaretPos = -1;

        // ---------- Setup ----------

        private void SetupEditor()
        {
            var t = textBox1;

            // Base look. StyleClearAll copies the Default style onto every other style,
            // so it has to come before any of the specific colors below.
            t.StyleResetDefault();
            t.Styles[Style.Default].Font = "Consolas";
            t.Styles[Style.Default].Size = 11;
            t.Styles[Style.Default].BackColor = EditorTheme.Back;
            t.Styles[Style.Default].ForeColor = EditorTheme.Text;
            t.StyleClearAll();

            // Caret, current line, selection
            t.CaretForeColor = Color.White;
            t.CaretWidth = 2;
            t.CaretLineVisible = true;
            t.CaretLineBackColor = EditorTheme.CaretLine;
            t.SetSelectionBackColor(true, EditorTheme.Selection);

            // Indentation: two spaces, matching the HTML the insert buttons produce
            t.UseTabs = false;
            t.TabWidth = 2;
            t.IndentWidth = 2;
            t.TabIndents = true;
            t.BackspaceUnindents = true;
            t.IndentationGuides = IndentView.LookBoth;
            t.Styles[Style.IndentGuide].ForeColor = Color.FromArgb(64, 64, 64);
            t.WrapMode = WrapMode.None;

            SetupMargins();

            // Bracket matching
            t.Styles[Style.BraceLight].ForeColor = Color.FromArgb(255, 215, 0);
            t.Styles[Style.BraceLight].BackColor = Color.FromArgb(80, 80, 80);
            t.Styles[Style.BraceBad].ForeColor = Color.White;
            t.Styles[Style.BraceBad].BackColor = Color.FromArgb(160, 30, 30);

            // Soft box around every other copy of the word under the caret
            var word = t.Indicators[WordHighlightIndicator];
            word.Style = IndicatorStyle.StraightBox;
            word.ForeColor = Color.FromArgb(150, 150, 150);
            word.Alpha = 50;
            word.OutlineAlpha = 110;
            word.Under = true;

            DisableEditorShortcuts();

            // Auto-complete
            t.AutoCIgnoreCase = true;
            t.AutoCMaxHeight = 10;
            t.WordChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-";

            t.CharAdded += TextBox1_CharAdded;
            t.AutoCCompleted += TextBox1_AutoCCompleted;
            t.UpdateUI += TextBox1_UpdateUI;
            t.TextChanged += (s, e) => { ApplyLexer(); UpdateLineNumberMargin(); };
            t.KeyDown += TextBox1_KeyDown;

            ApplyLexer();
        }

        // Scintilla has its own built-in shortcuts (Ctrl+A, Ctrl+X, Ctrl+Y, Ctrl+L, Ctrl+D, Ctrl+arrows,
        // Alt combinations...) that grab keys before the form sees them. This removes every Ctrl, Alt
        // and Ctrl+Shift combination from the editor except Ctrl+Z (undo), Ctrl+C (copy) and Ctrl+V (paste),
        // so the shortcuts in ProcessCmdKey are never blocked. Plain keys (typing, arrows, Enter, Tab,
        // Backspace, Delete, Home/End, Shift+arrows) are left alone, or the editor could not be used.
        private void DisableEditorShortcuts()
        {
            Keys[] modifiers =
            {
                Keys.Control,
                Keys.Control | Keys.Shift,
                Keys.Alt,
                Keys.Alt | Keys.Shift,
                Keys.Control | Keys.Alt,
                Keys.Control | Keys.Alt | Keys.Shift
            };

            var keep = new HashSet<Keys>
            {
                Keys.Control | Keys.Z,
                Keys.Control | Keys.C,
                Keys.Control | Keys.V
            };

            foreach (var modifier in modifiers)
            {
                for (int code = 1; code <= 255; code++)
                {
                    var combo = modifier | (Keys)code;
                    if (!keep.Contains(combo))
                        textBox1.ClearCmdKey(combo);
                }
            }
        }

        private void SetupMargins()
        {
            var t = textBox1;

            t.Margins.Left = 6;

            // Margin 0: line numbers
            t.Styles[Style.LineNumber].BackColor = EditorTheme.Back;
            t.Styles[Style.LineNumber].ForeColor = EditorTheme.Gutter;
            t.Margins[0].Type = MarginType.Number;
            t.Margins[0].Sensitive = false;
            lineNumberDigits = 0;
            UpdateLineNumberMargin();

            // Margin 1: not used
            t.Margins[1].Width = 0;

            // Margin 2: code folding (click the +/- to collapse a tag or a CSS block)
            t.SetProperty("fold", "1");
            t.SetProperty("fold.html", "1");
            t.SetProperty("fold.compact", "0");

            t.Margins[2].Type = MarginType.Symbol;
            t.Margins[2].Mask = Marker.MaskFolders;
            t.Margins[2].Sensitive = true;
            t.Margins[2].Width = 16;

            t.SetFoldMarginColor(true, EditorTheme.Back);
            t.SetFoldMarginHighlightColor(true, EditorTheme.Back);

            for (int i = 25; i <= 31; i++)
            {
                t.Markers[i].SetForeColor(EditorTheme.Back);
                t.Markers[i].SetBackColor(Color.FromArgb(150, 150, 150));
            }

            t.Markers[Marker.Folder].Symbol = MarkerSymbol.BoxPlus;
            t.Markers[Marker.FolderOpen].Symbol = MarkerSymbol.BoxMinus;
            t.Markers[Marker.FolderEnd].Symbol = MarkerSymbol.BoxPlusConnected;
            t.Markers[Marker.FolderMidTail].Symbol = MarkerSymbol.TCorner;
            t.Markers[Marker.FolderOpenMid].Symbol = MarkerSymbol.BoxMinusConnected;
            t.Markers[Marker.FolderSub].Symbol = MarkerSymbol.VLine;
            t.Markers[Marker.FolderTail].Symbol = MarkerSymbol.LCorner;

            t.AutomaticFold = AutomaticFold.Show | AutomaticFold.Click | AutomaticFold.Change;
        }

        private void ColorStyle(int style, Color fore, bool bold = false, bool italic = false)
        {
            var s = textBox1.Styles[style];
            s.ForeColor = fore;
            s.Bold = bold;
            s.Italic = italic;
        }

        // Scintilla has one shared set of style slots, and the HTML and CSS lexers reuse the same
        // numbers (for example 3 is an HTML attribute but a CSS pseudo-class). So each lexer's colors
        // are applied when that lexer becomes active, in ApplyLexer(), instead of all at once.
        private void SetupHtmlColors()
        {
            // HTML
            ColorStyle(Style.Html.Tag, EditorTheme.Tag);
            ColorStyle(Style.Html.TagUnknown, EditorTheme.Tag);
            ColorStyle(Style.Html.TagEnd, EditorTheme.Tag);
            ColorStyle(HtmlScriptTag, EditorTheme.Tag);
            ColorStyle(HtmlOther, EditorTheme.Punct);
            ColorStyle(Style.Html.Attribute, EditorTheme.Attr);
            ColorStyle(Style.Html.AttributeUnknown, EditorTheme.Attr);
            ColorStyle(Style.Html.DoubleString, EditorTheme.Str);
            ColorStyle(Style.Html.SingleString, EditorTheme.Str);
            ColorStyle(Style.Html.Value, EditorTheme.Str);
            ColorStyle(Style.Html.Number, EditorTheme.Num);
            ColorStyle(Style.Html.Comment, EditorTheme.Comment, italic: true);
            ColorStyle(Style.Html.Entity, EditorTheme.Entity);

            // JavaScript inside <script> blocks
            ColorStyle(JsStart, EditorTheme.Tag);
            ColorStyle(JsDefault, EditorTheme.Text);
            ColorStyle(JsComment, EditorTheme.Comment, italic: true);
            ColorStyle(JsCommentLine, EditorTheme.Comment, italic: true);
            ColorStyle(JsCommentDoc, EditorTheme.Comment, italic: true);
            ColorStyle(JsNumber, EditorTheme.Num);
            ColorStyle(JsWord, EditorTheme.Attr);
            ColorStyle(JsKeyword, EditorTheme.Keyword);
            ColorStyle(JsDoubleString, EditorTheme.Str);
            ColorStyle(JsSingleString, EditorTheme.Str);
            ColorStyle(JsSymbols, EditorTheme.Text);
            ColorStyle(JsStringEol, EditorTheme.Important);
            ColorStyle(JsRegex, EditorTheme.RegexLiteral);

        }

        private void SetupCssColors()
        {
            // CSS
            ColorStyle(Style.Css.Tag, EditorTheme.Tag);
            ColorStyle(Style.Css.Class, EditorTheme.ClassName);
            ColorStyle(Style.Css.Id, EditorTheme.ClassName);
            ColorStyle(Style.Css.PseudoClass, EditorTheme.ClassName);
            ColorStyle(CssUnknownPseudoClass, EditorTheme.ClassName);
            ColorStyle(CssPseudoElement, EditorTheme.ClassName);
            ColorStyle(Style.Css.Identifier, EditorTheme.Attr);
            ColorStyle(Style.Css.UnknownIdentifier, EditorTheme.Attr);
            ColorStyle(CssIdentifier2, EditorTheme.Attr);
            ColorStyle(CssIdentifier3, EditorTheme.Attr);
            ColorStyle(CssExtendedIdentifier, EditorTheme.Attr);
            ColorStyle(CssVariable, EditorTheme.Attr);
            ColorStyle(CssAttribute, EditorTheme.Attr);
            ColorStyle(CssOperator, EditorTheme.Punct);
            ColorStyle(Style.Css.Value, EditorTheme.Str);
            ColorStyle(Style.Css.DoubleString, EditorTheme.Str);
            ColorStyle(Style.Css.SingleString, EditorTheme.Str);
            ColorStyle(Style.Css.Important, EditorTheme.Important, bold: true);
            ColorStyle(Style.Css.Directive, EditorTheme.Keyword);
            ColorStyle(Style.Css.Media, EditorTheme.Keyword);
            ColorStyle(Style.Css.Comment, EditorTheme.Comment, italic: true);
        }

        // The HTML lexer for pages, the CSS lexer for the stylesheet
        private void ApplyLexer()
        {
            var wanted = currentTab == "CSS" ? Lexer.Css : Lexer.Html;
            if (textBox1.Lexer == wanted) return;

            textBox1.Lexer = wanted;

            // Colors and keyword lists belong to the lexer, so they are set again every time it changes
            if (wanted == Lexer.Html)
            {
                SetupHtmlColors();
                textBox1.SetKeywords(1, JsKeywords);     // colors function, var, return... inside <script>
            }
            else
            {
                SetupCssColors();
            }

            textBox1.Colorize(0, -1);                    // re-color the text that is already there
        }

        // Keeps the number column just wide enough (3 digits minimum, more for long files)
        private void UpdateLineNumberMargin()
        {
            int digits = Math.Max(3, textBox1.Lines.Count.ToString().Length);
            if (digits == lineNumberDigits) return;

            lineNumberDigits = digits;
            textBox1.Margins[0].Width = textBox1.TextWidth(Style.LineNumber, new string('9', digits)) + 10;
        }

        // ---------- Bracket matching and same-word highlighting ----------

        private static bool IsBrace(int c)
        {
            return c == '(' || c == ')' || c == '[' || c == ']' || c == '{' || c == '}';
        }

        private void TextBox1_UpdateUI(object? sender, UpdateUIEventArgs e)
        {
            ApplyLexer();     // cheap: does nothing unless the tab changed between HTML and CSS

            if ((e.Change & UpdateChange.Selection) == 0) return;

            MatchBraces();
            HighlightWordUnderCaret();
        }

        private void MatchBraces()
        {
            var t = textBox1;
            int caret = t.CurrentPosition;
            if (caret == lastCaretPos) return;
            lastCaretPos = caret;

            int brace = -1;
            if (caret > 0 && IsBrace(t.GetCharAt(caret - 1)))
                brace = caret - 1;
            else if (IsBrace(t.GetCharAt(caret)))
                brace = caret;

            if (brace < 0)
            {
                t.BraceHighlight(Scintilla.InvalidPosition, Scintilla.InvalidPosition);
                t.HighlightGuide = 0;
                return;
            }

            int match = t.BraceMatch(brace);
            if (match == Scintilla.InvalidPosition)
            {
                t.BraceBadLight(brace);
                t.HighlightGuide = 0;
            }
            else
            {
                t.BraceHighlight(brace, match);
                t.HighlightGuide = t.GetColumn(brace);
            }
        }

        private void HighlightWordUnderCaret()
        {
            var t = textBox1;

            t.IndicatorCurrent = WordHighlightIndicator;
            t.IndicatorClearRange(0, t.TextLength);

            if (t.TextLength == 0 || t.TextLength > 300000 || t.AutoCActive) return;

            int pos = t.CurrentPosition;
            int start = t.WordStartPosition(pos, true);
            int end = t.WordEndPosition(pos, true);
            if (end - start < 2) return;

            string word = t.GetTextRange(start, end - start);
            if (!Regex.IsMatch(word, @"^[A-Za-z_][A-Za-z0-9_-]*$")) return;

            var hits = new List<(int pos, int len)>();
            t.TargetStart = 0;
            t.TargetEnd = t.TextLength;
            t.SearchFlags = SearchFlags.MatchCase | SearchFlags.WholeWord;

            while (t.SearchInTarget(word) != -1 && hits.Count < 2000)
            {
                hits.Add((t.TargetStart, t.TargetEnd - t.TargetStart));
                t.TargetStart = t.TargetEnd;
                t.TargetEnd = t.TextLength;
            }

            if (hits.Count < 2) return;       // nothing else to point at

            foreach (var hit in hits)
                t.IndicatorFillRange(hit.pos, hit.len);
        }

        // ---------- Typing: auto-complete, auto-close, smart indent ----------

        private string TextBeforeCaret()
        {
            int start = textBox1.Lines[textBox1.CurrentLine].Position;
            return textBox1.GetTextRange(start, textBox1.CurrentPosition - start);
        }

        private string NewLineText()
        {
            return textBox1.EolMode switch
            {
                Eol.CrLf => "\r\n",
                Eol.Cr => "\r",
                _ => "\n"
            };
        }

        private void TextBox1_KeyDown(object? sender, KeyEventArgs e)
        {
            // Ctrl+Space opens the suggestions on demand
            if (e.Control && e.KeyCode == Keys.Space)
            {
                ShowAutoComplete(true);
                e.SuppressKeyPress = true;
                e.Handled = true;
            }
        }

        private void TextBox1_CharAdded(object? sender, CharAddedEventArgs e)
        {
            char c = (char)e.Char;

            // Enter: keep the indentation of the line above
            if (c == '\n' || (c == '\r' && textBox1.EolMode == Eol.Cr))
            {
                AutoIndent();
                return;
            }

            if (currentTab == "HTML")
            {
                if (c == '>') { AutoCloseTag(); return; }
                if (c == '/') { CloseTagAfterSlash(); return; }
                if (c == '"') { HandleQuote(); return; }
                if (char.IsLetter(c) || c == '-' || c == '<') ShowAutoComplete(false);
                return;
            }

            // CSS tab
            if (c == '{')
            {
                textBox1.InsertText(textBox1.CurrentPosition, "}");     // closing brace, caret stays between
                return;
            }

            if (c == '}' && textBox1.CurrentPosition < textBox1.TextLength &&
                textBox1.GetCharAt(textBox1.CurrentPosition) == '}')
            {
                textBox1.DeleteRange(textBox1.CurrentPosition, 1);      // typed over the auto-added brace
                return;
            }

            if (c == ':' || c == ' ' || char.IsLetter(c) || c == '-')
                ShowAutoComplete(false);
        }

        // Is the caret inside a CSS rule (where properties go) and not in a selector area?
        private bool InCssDeclarations()
        {
            string text = textBox1.GetTextRange(0, textBox1.CurrentPosition);
            var headers = new Stack<string>();
            int last = 0;

            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '{') { headers.Push(text.Substring(last, i - last).Trim()); last = i + 1; }
                else if (ch == '}') { if (headers.Count > 0) headers.Pop(); last = i + 1; }
                else if (ch == ';') last = i + 1;
            }

            if (headers.Count == 0) return false;

            string h = headers.Peek();
            return !(h.StartsWith("@media", StringComparison.OrdinalIgnoreCase) ||
                     h.StartsWith("@supports", StringComparison.OrdinalIgnoreCase));
        }

        private void ShowAutoComplete(bool force)
        {
            string before = TextBeforeCaret();
            int pos = textBox1.CurrentPosition;
            int lenEntered = pos - textBox1.WordStartPosition(pos, true);

            if (currentTab == "CSS")
            {
                if (!InCssDeclarations()) return;           // selectors get no suggestions

                int colon = before.LastIndexOf(':');
                int end = Math.Max(before.LastIndexOf(';'), Math.Max(before.LastIndexOf('{'), before.LastIndexOf('}')));

                if (colon > end)                            // typing a value
                {
                    var v = Regex.Match(before, @"([A-Za-z-]+)\s*:\s*[A-Za-z0-9-]*$");
                    if (v.Success && CssValues.TryGetValue(v.Groups[1].Value, out var values))
                    {
                        autoCKind = "cssvalue";
                        textBox1.AutoCShow(lenEntered, values);
                    }
                    return;
                }

                if (lenEntered < 2 && !force) return;
                autoCKind = "css";
                textBox1.AutoCShow(lenEntered, CssProperties);
                return;
            }

            int lt = before.LastIndexOf('<');
            if (lt < 0 || lt < before.LastIndexOf('>')) return;      // not inside a tag

            string afterLt = before.Substring(lt + 1);
            if (afterLt.StartsWith("/")) return;                      // closing tag

            // Inside an attribute value: only class="..." gets suggestions (the classes from your CSS)
            var q = Regex.Match(afterLt, "([A-Za-z-]+)\\s*=\\s*\"[^\"]*$");
            if (q.Success)
            {
                if (q.Groups[1].Value.Equals("class", StringComparison.OrdinalIgnoreCase))
                    ShowClassList(lenEntered);
                return;
            }

            bool typingTagName = !afterLt.Contains(' ');
            autoCKind = typingTagName ? "tag" : "attr";
            textBox1.AutoCShow(lenEntered, typingTagName ? HtmlTags : HtmlAttributes);
        }

        // Class names defined in the shared CSS, e.g. ".dark-nav" gives "dark-nav"
        private string[] CssClassNames()
        {
            string css = Regex.Replace(cssContent, @"/\*.*?\*/", " ", RegexOptions.Singleline);
            css = Regex.Replace(css, @"url\([^)]*\)", " ", RegexOptions.IgnoreCase);

            // Strip every { ... } block so only the selectors are left
            string prev;
            do
            {
                prev = css;
                css = Regex.Replace(css, @"\{[^{}]*\}", " ");
            } while (css != prev);

            var names = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(css, @"\.(-?[A-Za-z_][A-Za-z0-9_-]*)"))
                names.Add(m.Groups[1].Value);

            return names.ToArray();
        }

        private void ShowClassList(int lenEntered)
        {
            var names = CssClassNames();
            if (names.Length == 0) return;

            autoCKind = "class";
            textBox1.AutoCShow(lenEntered, string.Join(" ", names));
        }

        private void ShowCssValuesFor(string property)
        {
            if (!CssValues.TryGetValue(property, out var values)) return;

            autoCKind = "cssvalue";
            textBox1.AutoCShow(0, values);
        }

        // Typing <div> adds </div> right after the caret
        private void AutoCloseTag()
        {
            string before = TextBeforeCaret();          // ends with the '>' just typed
            int lt = before.LastIndexOf('<');
            if (lt < 0) return;

            string inside = before.Substring(lt + 1, before.Length - lt - 2);
            if (inside.StartsWith("/") || inside.StartsWith("!") || inside.EndsWith("/")) return;

            var m = Regex.Match(inside, @"^[A-Za-z][A-Za-z0-9-]*");
            if (!m.Success || VoidTags.Contains(m.Value)) return;

            // InsertText leaves the caret where it is, between the two tags
            textBox1.InsertText(textBox1.CurrentPosition, "</" + m.Value + ">");
        }

        // Typing "</" fills in the name of the nearest tag that is still open
        private void CloseTagAfterSlash()
        {
            int pos = textBox1.CurrentPosition;
            if (pos < 2 || textBox1.GetCharAt(pos - 2) != '<') return;

            string? open = FindUnclosedTag();
            if (open != null) textBox1.AddText(open + ">");
        }

        private string? FindUnclosedTag()
        {
            string text = textBox1.GetTextRange(0, textBox1.CurrentPosition);
            text = Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline);

            var stack = new List<string>();
            foreach (Match m in Regex.Matches(text, @"<(/?)([A-Za-z][A-Za-z0-9-]*)\b[^<>]*?(/?)>"))
            {
                string name = m.Groups[2].Value.ToLower();
                if (m.Groups[3].Value == "/" || VoidTags.Contains(name)) continue;

                if (m.Groups[1].Value == "/")
                {
                    int at = stack.LastIndexOf(name);
                    if (at >= 0) stack.RemoveRange(at, stack.Count - at);   // ignore a stray closing tag
                }
                else
                {
                    stack.Add(name);
                }
            }

            return stack.Count > 0 ? stack[stack.Count - 1] : null;
        }

        // Enter keeps the indent of the line above, adds a level after "{" or an opening tag,
        // and puts a closing "}" or "</tag>" on its own line when Enter is pressed between the pair
        private void AutoIndent()
        {
            int line = textBox1.CurrentLine;
            if (line < 1) return;

            string prev = textBox1.Lines[line - 1].Text.TrimEnd('\r', '\n');

            int n = 0;
            while (n < prev.Length && (prev[n] == ' ' || prev[n] == '\t')) n++;
            string indent = prev.Substring(0, n);
            string unit = new string(' ', textBox1.IndentWidth > 0 ? textBox1.IndentWidth : 2);

            string trimmed = prev.TrimEnd();
            bool deeper;

            if (currentTab == "CSS")
            {
                deeper = trimmed.EndsWith("{");
            }
            else
            {
                var m = Regex.Match(trimmed, @"<([A-Za-z][A-Za-z0-9-]*)(\s[^<>]*)?>$");
                deeper = m.Success
                         && !trimmed.EndsWith("/>")
                         && !VoidTags.Contains(m.Groups[1].Value)
                         && trimmed.IndexOf("</" + m.Groups[1].Value, StringComparison.OrdinalIgnoreCase) < 0;
            }

            bool between = false;
            if (deeper)
            {
                int pos = textBox1.CurrentPosition;
                int len = Math.Min(2, textBox1.TextLength - pos);
                if (len > 0)
                {
                    string next = textBox1.GetTextRange(pos, len);
                    between = next == "</" || (currentTab == "CSS" && next[0] == '}');
                }
            }

            textBox1.AddText(indent + (deeper ? unit : ""));

            if (between)
                textBox1.InsertText(textBox1.CurrentPosition, NewLineText() + indent);
        }

        // src=" and href=" open a file picker; class=" lists the classes from your CSS
        private void HandleQuote()
        {
            var m = Regex.Match(TextBeforeCaret(), "\\b(src|href|class)\\s*=\\s*\"$", RegexOptions.IgnoreCase);
            if (!m.Success) return;

            textBox1.InsertText(textBox1.CurrentPosition, "\"");     // closing quote, caret stays between
            string attr = m.Groups[1].Value.ToLower();

            if (attr == "class")
            {
                ShowClassList(0);
                return;
            }

            BeginInvoke(new Action(() => PromptForFile(attr)));       // run after the keystroke finishes
        }

        private void PromptForFile(string attr)
        {
            using var ofd = new OpenFileDialog();
            ofd.Filter = attr == "src"
                ? "Images|*.png;*.jpg;*.jpeg;*.gif;*.svg;*.webp;*.avif;*.ico;*.bmp|All Files|*.*"
                : "All Files|*.*";

            // Start in the website's folder
            if (projectFolder != null && Directory.Exists(projectFolder))
                ofd.InitialDirectory = projectFolder;

            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                string name = Path.GetFileName(ofd.FileName);
                string? dir = Path.GetDirectoryName(ofd.FileName);

                // A file from outside the website folder still shows in the preview
                if (projectFolder == null)
                    SetProjectFolder(dir);
                else if (!string.Equals(dir, projectFolder, StringComparison.OrdinalIgnoreCase))
                    lock (assetLock) { knownAssets["/" + name.ToLower()] = ofd.FileName; }

                textBox1.AddText(name);     // caret ends before the closing quote
            }
        }

        // What happens after you pick something from the suggestion list
        private void TextBox1_AutoCCompleted(object? sender, AutoCSelectionEventArgs e)
        {
            switch (autoCKind)
            {
                case "css":
                    textBox1.AddText(": ");
                    string property = e.Text;
                    BeginInvoke(new Action(() => ShowCssValuesFor(property)));   // straight on to the values
                    break;

                case "cssvalue":
                    textBox1.AddText(";");
                    break;

                case "attr":
                    // Writes name="" and puts the caret between the quotes
                    textBox1.AddText("=\"\"");
                    textBox1.GotoPosition(textBox1.CurrentPosition - 1);

                    if (e.Text == "src" || e.Text == "href")
                    {
                        string attr = e.Text;
                        BeginInvoke(new Action(() => PromptForFile(attr)));
                    }
                    else if (e.Text == "class")
                    {
                        BeginInvoke(new Action(() => ShowClassList(0)));
                    }
                    break;
            }
        }
    }
}