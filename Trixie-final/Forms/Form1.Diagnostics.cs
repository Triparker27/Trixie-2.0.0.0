using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Python.Runtime;
using ScintillaNET;

namespace Trixie_final
{
    // Diagnostics: a Python checker (embedded below) that looks for problems in the HTML page or the CSS
    // file that is showing in the editor, plus the buttons and result list that go with it.
    //
    //   HTML: unclosed / extra / badly nested tags, duplicate ids and attributes, missing alt text,
    //         links and images that point to files that do not exist, links to #ids that do not exist,
    //         classes used in the page but missing from your CSS, obsolete or unknown tags,
    //         missing doctype / lang / charset / viewport / title, unescaped & and bad entities...
    //   CSS:  unbalanced { } and ( ), missing semicolons or colons, unknown or misspelled properties,
    //         bad hex colors, numbers missing a unit, malformed !important, unknown pseudo-classes,
    //         bad selectors, repeated properties and selectors, empty rules, unclosed comments...
    //
    // The check runs automatically a moment after you stop typing. Red squiggles mark errors and orange
    // squiggles mark warnings, and every problem is listed in the box at the bottom. Double-click a
    // "Line 12: ..." entry to jump to that line.
    public partial class Form1
    {
        private sealed record Diag(int Line, string Severity, string Message);

        private const string ValidatorScript = """""
            import os
            import re
            import difflib
            from html.parser import HTMLParser
            from html import entities as _entities
            from urllib.parse import unquote

            ERROR, WARNING, INFO = "error", "warning", "info"
            MAX_RESULTS = 400

            # ----------------------------------------------------------------------------------------------
            # HTML knowledge
            # ----------------------------------------------------------------------------------------------

            VOID = {"area", "base", "br", "col", "embed", "hr", "img", "input", "link", "meta", "source", "track", "wbr"}

            KNOWN_TAGS = set('''
            a abbr address area article aside audio b base bdi bdo blockquote body br button canvas caption cite code col
            colgroup data datalist dd del details dfn dialog div dl dt em embed fieldset figcaption figure footer form
            h1 h2 h3 h4 h5 h6 head header hgroup hr html i iframe img input ins kbd label legend li link main map mark menu
            meta meter nav noscript object ol optgroup option output p param picture pre progress q rp rt ruby s samp
            script search section select slot small source span strong style sub summary sup svg math table tbody td
            template textarea tfoot th thead time title tr track u ul var video wbr
            '''.split())

            DEPRECATED = {
                "acronym": "use <abbr>", "applet": "use <object>", "basefont": "use CSS", "big": "use CSS font-size",
                "blink": "remove it", "center": "use CSS text-align", "dir": "use <ul>", "font": "use CSS",
                "frame": "use <iframe>", "frameset": "use <iframe>", "marquee": "use CSS animation",
                "nobr": "use CSS white-space", "strike": "use <s> or <del>", "tt": "use <code>", "noframes": "remove it",
            }

            # elements that cannot sit inside an open <p> (the browser closes the paragraph for you)
            CLOSES_P = {"address", "article", "aside", "blockquote", "details", "div", "dl", "fieldset", "figcaption",
                        "figure", "footer", "form", "h1", "h2", "h3", "h4", "h5", "h6", "header", "hr", "main", "menu",
                        "nav", "ol", "p", "pre", "section", "table", "ul"}

            # end tag may be left out for these
            OPTIONAL_END = {"p", "li", "dt", "dd", "tr", "td", "th", "thead", "tbody", "tfoot", "option", "optgroup",
                            "colgroup", "caption"}

            # which tag may follow an open one that gets closed automatically
            AUTO_CLOSE = {
                "li": {"li"}, "dt": {"dt", "dd"}, "dd": {"dt", "dd"}, "tr": {"tr", "tbody", "tfoot"},
                "td": {"td", "th", "tr"}, "th": {"td", "th", "tr"}, "option": {"option", "optgroup"},
                "thead": {"tbody", "tfoot"}, "tbody": {"tbody", "tfoot"},
            }

            REQUIRED_PARENT = {
                "li": {"ul", "ol", "menu"},
                "tr": {"table", "thead", "tbody", "tfoot"},
                "td": {"tr"}, "th": {"tr"},
                "thead": {"table"}, "tbody": {"table"}, "tfoot": {"table"},
                "caption": {"table"}, "colgroup": {"table"},
                "option": {"select", "optgroup", "datalist"}, "optgroup": {"select"},
                "dt": {"dl", "div"}, "dd": {"dl", "div"},
                "summary": {"details"}, "legend": {"fieldset"}, "figcaption": {"figure"},
            }

            SRC_ATTRS = {("img", "src"), ("script", "src"), ("source", "src"), ("audio", "src"), ("video", "src"),
                         ("track", "src"), ("embed", "src"), ("iframe", "src"), ("video", "poster"), ("link", "href"),
                         ("input", "src")}


            def _is_local(value):
                v = value.strip()
                if not v or v.startswith("#") or v.startswith("//"):
                    return False
                return not re.match(r"^[a-zA-Z][a-zA-Z0-9+.-]*:", v)      # http:, https:, mailto:, data:, javascript: ...


            class _Checker(HTMLParser):
                def __init__(self, raw):
                    super().__init__(convert_charrefs=False)
                    self.raw = raw
                    self.issues = []                 # (line, severity, message)
                    self.stack = []                  # [tag, line]
                    self.seen = {}                   # tag -> [lines]
                    self.ids = {}                    # id -> first line
                    self.id_refs = []                # (line, attr, id)
                    self.classes = {}                # class name -> first line
                    self.files = []                  # (line, tag, attr, value)
                    self.doctype = None
                    self.headings = []               # (level, line)
                    self.text = []                   # text collected inside the current heading / title
                    self.cdata = None
                    self.has_charset = False
                    self.has_viewport = False
                    self.has_stylesheet = False
                    self.svg_depth = 0

                def add(self, line, severity, message):
                    self.issues.append((line, severity, message))

                # ---- helpers
                def line(self):
                    return self.getpos()[0]

                def open_tags(self):
                    return [t for t, _ in self.stack]

                def pop_auto(self, tag):
                    # an open <li> is closed by the next <li>, a <p> by a block element, and so on
                    while self.stack:
                        top = self.stack[-1][0]
                        if tag in AUTO_CLOSE.get(top, ()) or (top == "p" and tag in CLOSES_P):
                            self.stack.pop()
                        else:
                            break

                # ---- parser callbacks
                def handle_decl(self, decl):
                    d = decl.strip().lower()
                    if d.startswith("doctype"):
                        self.doctype = (self.line(), d)

                def handle_comment(self, data):
                    pass

                def handle_entityref(self, name):
                    if self.cdata:
                        return
                    if name not in _entities.html5 and (name + ";") not in _entities.html5:
                        self.add(self.line(), WARNING, "Unknown character entity &" + name + ";")

                def handle_charref(self, name):
                    if self.cdata:
                        return
                    try:
                        n = int(name[1:], 16) if name[:1] in "xX" else int(name)
                        if n == 0 or n > 0x10FFFF:
                            raise ValueError
                    except ValueError:
                        self.add(self.line(), ERROR, "Invalid character reference &#" + name + ";")

                def handle_data(self, data):
                    if self.cdata:
                        return
                    self.text.append(data)
                    if "&" in data:
                        # a bare & (valid ones arrive through handle_entityref)
                        line = self.line() + data[:data.index("&")].count("\n")
                        self.add(line, WARNING, "Unescaped '&' in text; write &amp; instead")

                def unknown_decl(self, data):
                    pass

                def handle_startendtag(self, tag, attrs):
                    self._start(tag, attrs, self_closing=True)

                def handle_starttag(self, tag, attrs):
                    self._start(tag, attrs, self_closing=False)

                def _start(self, tag, attrs, self_closing):
                    line = self.line()
                    raw_tag = self.get_starttag_text() or ""
                    self.seen.setdefault(tag, []).append(line)

                    if tag in ("script", "style"):
                        self.cdata = tag if not self_closing else None

                    in_svg = self.svg_depth > 0
                    if tag in ("svg", "math") and not self_closing:
                        self.svg_depth += 1

                    # unknown / deprecated elements
                    if not in_svg and tag not in KNOWN_TAGS and "-" not in tag and tag not in DEPRECATED:
                        close = difflib.get_close_matches(tag, KNOWN_TAGS, n=1, cutoff=0.85)
                        hint = " (did you mean <" + close[0] + ">?)" if close else ""
                        self.add(line, WARNING, "Unknown element <" + tag + ">" + hint)
                    if tag in DEPRECATED:
                        self.add(line, WARNING, "<" + tag + "> is obsolete: " + DEPRECATED[tag])

                    # singletons
                    if tag in ("html", "head", "body", "title") and len(self.seen[tag]) > 1:
                        self.add(line, ERROR, "Duplicate <" + tag + "> (first one is on line " + str(self.seen[tag][0]) + ")")

                    # context checks come first, because opening some tags closes the previous one automatically
                    before = self.open_tags()
                    if tag in CLOSES_P and before[-1:] == ["p"]:
                        self.add(line, WARNING, "<" + tag + "> cannot be inside <p>; the paragraph is closed automatically")
                    if before[-1:] and before[-1] in ("ul", "ol", "menu") and tag not in ("li", "script", "template") and not in_svg:
                        self.add(line, ERROR, "<" + tag + "> is not allowed directly inside <" + before[-1] + ">; only <li> is")

                    self.pop_auto(tag)
                    open_now = self.open_tags()

                    need = REQUIRED_PARENT.get(tag)
                    if need and not in_svg:
                        parent = open_now[-1] if open_now else None
                        if parent not in need:
                            names = " or ".join("<" + n + ">" for n in sorted(need))
                            self.add(line, ERROR, "<" + tag + "> must be inside " + names)

                    if "body" in open_now and tag in ("title", "base"):
                        self.add(line, ERROR, "<" + tag + "> belongs in <head>, not <body>")
                    if "body" in open_now and tag == "meta" and not any(k == "itemprop" for k, _ in attrs):
                        self.add(line, WARNING, "<meta> belongs in <head>, not <body>")
                    if tag == "a" and "a" in open_now:
                        self.add(line, ERROR, "<a> cannot be inside another <a> (opened on line " +
                                 str(self.stack[open_now.index("a")][1]) + ")")
                    if tag == "button" and "button" in open_now:
                        self.add(line, ERROR, "<button> cannot be inside another <button>")
                    if tag == "form" and "form" in open_now:
                        self.add(line, ERROR, "<form> cannot be inside another <form>")

                    # attributes
                    names = {}
                    for name, value in attrs:
                        names[name] = names.get(name, 0) + 1
                    for name, count in names.items():
                        if count > 1:
                            self.add(line, ERROR, "Attribute '" + name + "' is used " + str(count) + " times on <" + tag + ">")

                    body = re.sub(r"^<\s*[^\s/>]+", "", raw_tag)
                    for m in re.finditer(r"""([^\s"'<>/=]+)(?:\s*=\s*("[^"]*"|'[^']*'|[^\s"'=<>`]+))?""", body):
                        val = m.group(2)
                        if val is not None and val[0] not in "\"'":
                            self.add(line, WARNING, "Attribute '" + m.group(1) + "' value is not in quotes")

                    low = {k: (v if v is not None else "") for k, v in attrs}

                    if "id" in low:
                        idv = low["id"]
                        if idv == "":
                            self.add(line, ERROR, "Empty id attribute")
                        elif re.search(r"\s", idv):
                            self.add(line, ERROR, "id '" + idv + "' contains spaces")
                        elif idv in self.ids:
                            self.add(line, ERROR, "Duplicate id '" + idv + "' (first used on line " + str(self.ids[idv]) + ")")
                        else:
                            self.ids[idv] = line
                    if "class" in low:
                        if low["class"].strip() == "":
                            self.add(line, INFO, "Empty class attribute")
                        for c in low["class"].split():
                            self.classes.setdefault(c, line)

                    for attr in ("for", "aria-labelledby", "aria-describedby", "aria-controls", "list"):
                        if attr in low and low[attr].strip():
                            for ref in low[attr].split():
                                self.id_refs.append((line, attr, ref))

                    for (t, a) in SRC_ATTRS:
                        if t == tag and a in low:
                            if tag == "link" and "stylesheet" not in low.get("rel", "").lower():
                                continue
                            if tag == "link":
                                self.has_stylesheet = True
                            if low[a].strip() == "":
                                self.add(line, ERROR, "<" + tag + "> has an empty " + a + " attribute")
                            else:
                                self.files.append((line, tag, a, low[a]))
                    if tag == "a" and "href" in low:
                        v = low["href"].strip()
                        if v == "":
                            self.add(line, WARNING, "<a> has an empty href")
                        elif v.startswith("#") and len(v) > 1:
                            self.id_refs.append((line, "href", v[1:]))
                        elif _is_local(v):
                            self.files.append((line, "a", "href", v))
                    elif tag == "a" and "name" not in low and "id" not in low and not any(k.startswith("on") for k in low):
                        self.add(line, INFO, "<a> has no href, so it is not a link")

                    # element specific rules
                    if tag == "img":
                        if "src" not in low:
                            self.add(line, ERROR, "<img> has no src attribute")
                        if "alt" not in low:
                            self.add(line, WARNING, "<img> has no alt text (needed for accessibility and SEO)")
                    elif tag == "html":
                        if "lang" not in low:
                            self.add(line, WARNING, "<html> has no lang attribute (for example lang=\"en\")")
                    elif tag == "meta":
                        if "charset" in low:
                            self.has_charset = True
                            if low["charset"].lower().replace("-", "") != "utf8":
                                self.add(line, INFO, "Charset is '" + low["charset"] + "'; UTF-8 is recommended")
                        if low.get("name", "").lower() == "viewport":
                            self.has_viewport = True
                        if low.get("http-equiv", "").lower() == "content-type":
                            self.has_charset = True
                    elif tag == "iframe" and "title" not in low:
                        self.add(line, INFO, "<iframe> has no title attribute")
                    elif tag == "button" and "type" not in low and "form" in self.open_tags():
                        self.add(line, INFO, "<button> inside a form has no type (it defaults to submit)")
                    elif tag == "a" and low.get("target", "") == "_blank" and "noopener" not in low.get("rel", ""):
                        self.add(line, INFO, "target=\"_blank\" links should have rel=\"noopener\"")
                    elif tag == "script" and "src" not in low and "type" in low and low["type"].strip() == "":
                        self.add(line, INFO, "<script> has an empty type attribute")

                    if re.fullmatch(r"h[1-6]", tag):
                        level = int(tag[1])
                        if self.headings and level > self.headings[-1][0] + 1:
                            self.add(line, INFO, "Heading level skips from <h" + str(self.headings[-1][0]) + "> to <" + tag + ">")
                        self.headings.append((level, line))
                    if tag in ("title",) or re.fullmatch(r"h[1-6]", tag):
                        self.text = []

                    # non-void tag written as <div/>
                    if self_closing and tag not in VOID and not in_svg:
                        self.add(line, WARNING, "<" + tag + "/> is not valid; browsers treat it as an opening tag")
                        if tag not in VOID:
                            self.stack.append([tag, line])
                        return

                    if tag not in VOID and not self_closing:
                        self.stack.append([tag, line])

                def handle_endtag(self, tag):
                    line = self.line()
                    if self.cdata and tag != self.cdata:
                        return
                    if tag == self.cdata:
                        self.cdata = None

                    if tag in ("svg", "math") and self.svg_depth > 0:
                        self.svg_depth -= 1

                    if tag in VOID:
                        self.add(line, ERROR, "</" + tag + "> is not needed; <" + tag + "> has no closing tag")
                        return

                    if tag == "title" or re.fullmatch(r"h[1-6]", tag):
                        content = "".join(self.text).strip()
                        self.text = []
                        if content == "":
                            if tag == "title":
                                self.add(line, WARNING, "<title> is empty")
                            else:
                                self.add(line, WARNING, "<" + tag + "> is empty")

                    for i in range(len(self.stack) - 1, -1, -1):
                        if self.stack[i][0] == tag:
                            for t, l in self.stack[i + 1:]:
                                if t not in OPTIONAL_END:
                                    self.add(l, ERROR, "<" + t + "> opened here is never closed (</" + tag + "> on line " +
                                             str(line) + " arrived first)")
                            del self.stack[i:]
                            return

                    self.add(line, ERROR, "Extra </" + tag + "> with no matching <" + tag + ">")


            def _css_class_names(css):
                css = re.sub(r"/\*.*?\*/", " ", css, flags=re.S)
                css = re.sub(r"url\([^)]*\)", " ", css, flags=re.I)
                prev = None
                while prev != css:
                    prev = css
                    css = re.sub(r"\{[^{}]*\}", " ", css)
                return set(re.findall(r"\.(-?[A-Za-z_][A-Za-z0-9_-]*)", css))


            def validate_html(html, base_dir=None, css=None):
                html = html or ""
                c = _Checker(html)
                c.feed(html)
                c.close()
                issues = c.issues

                # tags still open at the end
                for t, l in c.stack:
                    if t not in OPTIONAL_END:
                        issues.append((l, ERROR, "<" + t + "> opened here is never closed"))

                # unclosed comment
                start = html.rfind("<!--")
                if start != -1 and html.find("-->", start) == -1:
                    issues.append((html.count("\n", 0, start) + 1, ERROR, "Comment is never closed (missing -->)"))

                # document structure
                if not html.strip():
                    return ["1\t" + INFO + "\tThe page is empty"]

                if c.doctype is None:
                    issues.append((1, WARNING, "Missing <!DOCTYPE html> (browsers fall back to quirks mode)"))
                elif c.doctype[1].replace(" ", "") != "doctypehtml":
                    issues.append((c.doctype[0], INFO, "Old-style doctype; <!DOCTYPE html> is recommended"))

                for needed in ("html", "head", "body", "title"):
                    if needed not in c.seen:
                        issues.append((1, WARNING, "Missing <" + needed + "> tag"))
                if "head" in c.seen:
                    if not c.has_charset:
                        issues.append((c.seen["head"][0], WARNING, "No <meta charset=\"utf-8\"> in <head>"))
                    if not c.has_viewport:
                        issues.append((c.seen["head"][0], INFO, "No viewport <meta>; the page may not look right on phones"))

                h1 = c.seen.get("h1", [])
                if len(h1) > 1:
                    issues.append((h1[1], INFO, "More than one <h1> (first one is on line " + str(h1[0]) + ")"))
                for tag in ("main",):
                    if len(c.seen.get(tag, [])) > 1:
                        issues.append((c.seen[tag][1], WARNING, "More than one <" + tag + ">"))

                # references to ids that do not exist
                for line, attr, ref in c.id_refs:
                    if ref in c.ids or ref.lower() == "top":
                        continue
                    if attr == "href":
                        issues.append((line, WARNING, "Link target #" + ref + " does not exist on this page"))
                    else:
                        issues.append((line, WARNING, attr + "=\"" + ref + "\" does not match any id"))

                # files that do not exist
                if base_dir and os.path.isdir(base_dir):
                    for line, tag, attr, value in c.files:
                        rel = unquote(re.split(r"[?#]", value.strip())[0])
                        if not rel:
                            continue
                        path = os.path.join(base_dir, rel.lstrip("/\\"))
                        if not os.path.exists(path):
                            sev = ERROR if tag != "a" else WARNING
                            issues.append((line, sev, "File not found: " + rel))

                # classes used in the page but not defined in the CSS
                if css is not None and css.strip():
                    defined = _css_class_names(css)
                    for name, line in c.classes.items():
                        if name not in defined:
                            issues.append((line, WARNING, "Class '" + name + "' is used here but not defined in your CSS"))
                    if not c.has_stylesheet and "style" not in c.seen:
                        issues.append((1, INFO, "The page does not link a stylesheet (<link rel=\"stylesheet\" href=\"...\">)"))

                return _finish(issues)


            # ----------------------------------------------------------------------------------------------
            # CSS
            # ----------------------------------------------------------------------------------------------

            CSS_PROPERTIES = set('''
            accent-color align-content align-items align-self alignment-baseline all animation animation-delay
            animation-direction animation-duration animation-fill-mode animation-iteration-count animation-name
            animation-play-state animation-timing-function appearance aspect-ratio backdrop-filter backface-visibility
            background background-attachment background-blend-mode background-clip background-color background-image
            background-origin background-position background-position-x background-position-y background-repeat
            background-size baseline-shift block-size border border-block border-block-color border-block-end
            border-block-start border-block-style border-block-width border-bottom border-bottom-color
            border-bottom-left-radius border-bottom-right-radius border-bottom-style border-bottom-width
            border-collapse border-color border-end-end-radius border-end-start-radius border-image
            border-image-outset border-image-repeat border-image-slice border-image-source border-image-width
            border-inline border-inline-color border-inline-end border-inline-start border-inline-style
            border-inline-width border-left border-left-color border-left-style border-left-width border-radius
            border-right border-right-color border-right-style border-right-width border-spacing
            border-start-end-radius border-start-start-radius border-style border-top border-top-color
            border-top-left-radius border-top-right-radius border-top-style border-top-width border-width bottom
            box-decoration-break box-shadow box-sizing break-after break-before break-inside caption-side caret-color
            clear clip clip-path clip-rule color color-interpolation color-scheme column-count column-fill column-gap
            column-rule column-rule-color column-rule-style column-rule-width column-span column-width columns
            contain contain-intrinsic-size container container-name container-type content content-visibility
            counter-increment counter-reset counter-set cursor direction display dominant-baseline empty-cells fill
            fill-opacity fill-rule filter flex flex-basis flex-direction flex-flow flex-grow flex-shrink flex-wrap
            float flood-color flood-opacity font font-display font-family font-feature-settings font-kerning
            font-language-override font-optical-sizing font-size font-size-adjust font-stretch font-style
            font-synthesis font-variant font-variant-caps font-variant-east-asian font-variant-ligatures
            font-variant-numeric font-variant-position font-variation-settings font-weight gap grid grid-area
            grid-auto-columns grid-auto-flow grid-auto-rows grid-column grid-column-end grid-column-gap
            grid-column-start grid-gap grid-row grid-row-end grid-row-gap grid-row-start grid-template
            grid-template-areas grid-template-columns grid-template-rows hanging-punctuation height hyphens
            image-rendering inline-size inset inset-block inset-block-end inset-block-start inset-inline
            inset-inline-end inset-inline-start isolation justify-content justify-items justify-self left
            letter-spacing lighting-color line-break line-clamp line-height list-style list-style-image
            list-style-position list-style-type margin margin-block margin-block-end margin-block-start margin-bottom
            margin-inline margin-inline-end margin-inline-start margin-left margin-right margin-top marker
            marker-end marker-mid marker-start mask mask-clip mask-composite mask-image mask-mode mask-origin
            mask-position mask-repeat mask-size mask-type max-block-size max-height max-inline-size max-width
            min-block-size min-height min-inline-size min-width mix-blend-mode object-fit object-position offset
            offset-anchor offset-distance offset-path offset-rotate opacity order orphans outline outline-color
            outline-offset outline-style outline-width overflow overflow-anchor overflow-block overflow-inline
            overflow-wrap overflow-x overflow-y overscroll-behavior overscroll-behavior-block
            overscroll-behavior-inline overscroll-behavior-x overscroll-behavior-y padding padding-block
            padding-block-end padding-block-start padding-bottom padding-inline padding-inline-end
            padding-inline-start padding-left padding-right padding-top page page-break-after page-break-before
            page-break-inside paint-order perspective perspective-origin place-content place-items place-self
            pointer-events position print-color-adjust quotes resize right rotate row-gap ruby-align ruby-position
            scale scroll-behavior scroll-margin scroll-margin-block scroll-margin-bottom scroll-margin-inline
            scroll-margin-left scroll-margin-right scroll-margin-top scroll-padding scroll-padding-block
            scroll-padding-bottom scroll-padding-inline scroll-padding-left scroll-padding-right scroll-padding-top
            scroll-snap-align scroll-snap-stop scroll-snap-type scrollbar-color scrollbar-gutter scrollbar-width
            shape-image-threshold shape-margin shape-outside shape-rendering stop-color stop-opacity stroke
            stroke-dasharray stroke-dashoffset stroke-linecap stroke-linejoin stroke-miterlimit stroke-opacity
            stroke-width tab-size table-layout text-align text-align-last text-anchor text-combine-upright
            text-decoration text-decoration-color text-decoration-line text-decoration-skip-ink
            text-decoration-style text-decoration-thickness text-emphasis text-emphasis-color text-emphasis-position
            text-emphasis-style text-indent text-justify text-orientation text-overflow text-rendering text-shadow
            text-transform text-underline-offset text-underline-position text-wrap top touch-action transform
            transform-box transform-origin transform-style transition transition-behavior transition-delay
            transition-duration transition-property transition-timing-function translate unicode-bidi user-select
            vertical-align view-transition-name visibility white-space widows width will-change word-break
            word-spacing word-wrap writing-mode z-index zoom
            src unicode-range font-display ascent-override descent-override line-gap-override size-adjust
            syntax inherits initial-value
            '''.split())

            # properties whose bare numbers need a unit (0 is always fine)
            LENGTH_PROPERTIES = set('''
            margin margin-top margin-right margin-bottom margin-left padding padding-top padding-right padding-bottom
            padding-left width height min-width min-height max-width max-height top right bottom left gap row-gap
            column-gap font-size border-width border-top-width border-right-width border-bottom-width
            border-left-width border-radius letter-spacing outline-width text-indent
            '''.split())

            PSEUDO_CLASSES = set('''
            active any-link autofill checked default defined dir disabled empty enabled first first-child first-of-type
            focus focus-visible focus-within fullscreen has host host-context hover in-range indeterminate invalid is
            lang last-child last-of-type left link modal not nth-child nth-last-child nth-last-of-type nth-of-type
            only-child only-of-type optional out-of-range paused placeholder-shown playing popover-open read-only
            read-write required right root scope target user-invalid user-valid valid visited where
            before after first-line first-letter
            '''.split())

            PSEUDO_ELEMENTS = set('''
            after backdrop before cue file-selector-button first-letter first-line grammar-error marker part
            placeholder selection slotted spelling-error target-text view-transition
            '''.split())

            GROUP_AT_RULES = ("@media", "@supports", "@layer", "@container", "@scope", "@starting-style",
                              "@keyframes", "@-webkit-keyframes", "@document")


            def _blank_comments(css):
                """Replace comments with spaces (newlines kept) so line numbers stay right."""
                issues = []
                out = []
                i, n, line = 0, len(css), 1
                while i < n:
                    ch = css[i]
                    if ch == "/" and css[i:i + 2] == "/*":
                        end = css.find("*/", i + 2)
                        if end == -1:
                            issues.append((line, ERROR, "Comment is never closed (missing */)"))
                            end = n - 2
                        chunk = css[i:end + 2]
                        out.append(re.sub(r"[^\n]", " ", chunk))
                        line += chunk.count("\n")
                        i = end + 2
                    elif ch in "\"'":
                        j = i + 1
                        while j < n and css[j] != ch and css[j] != "\n":
                            if css[j] == "\\":
                                j += 1
                            j += 1
                        if j >= n or css[j] == "\n":
                            issues.append((line, ERROR, "String is never closed"))
                            out.append(css[i:j])
                            i = j
                        else:
                            out.append(css[i:j + 1])
                            i = j + 1
                    else:
                        out.append(ch)
                        if ch == "\n":
                            line += 1
                        i += 1
                return "".join(out), issues


            def _check_selector(sel, line, issues, seen_selectors, scope=""):
                s = sel.strip()
                if not s:
                    issues.append((line, ERROR, "Rule has no selector"))
                    return
                plain = re.sub(r"\"[^\"]*\"|'[^']*'", '""', s)
                if plain.count("[") != plain.count("]"):
                    issues.append((line, ERROR, "Unbalanced [ ] in selector '" + s + "'"))
                if plain.count("(") != plain.count(")"):
                    issues.append((line, ERROR, "Unbalanced ( ) in selector '" + s + "'"))
                if re.search(r",\s*$", plain) or re.match(r"^\s*,", plain) or re.search(r",\s*,", plain):
                    issues.append((line, ERROR, "Stray comma in selector '" + s + "'"))
                if re.search(r"(^|[\s,>+~(])\.(?![A-Za-z_\\-])|\.\.", plain):
                    issues.append((line, ERROR, "Invalid class selector in '" + s + "' (a class name must follow the dot)"))
                if re.search(r"(^|[\s,>+~(])#(?![A-Za-z_\\-])|##", plain):
                    issues.append((line, ERROR, "Invalid id selector in '" + s + "'"))
                if re.search(r"(^|,)\s*[>+~]|[>+~]\s*(,|$)", plain):
                    issues.append((line, ERROR, "Selector '" + s + "' cannot start or end with a combinator"))
                for m in re.finditer(r"(::?)([A-Za-z-]+)", re.sub(r"\[[^\]]*\]", "", plain)):
                    colons, name = m.group(1), m.group(2)
                    if name.startswith("-"):
                        continue
                    known = PSEUDO_ELEMENTS if colons == "::" else PSEUDO_CLASSES | PSEUDO_ELEMENTS
                    if name not in known and not (colons == ":" and name in PSEUDO_CLASSES):
                        close = difflib.get_close_matches(name, sorted(known), n=1, cutoff=0.7)
                        hint = " (did you mean " + colons + close[0] + "?)" if close else ""
                        issues.append((line, WARNING, "Unknown pseudo " + ("element" if colons == "::" else "class") +
                                       " '" + colons + name + "'" + hint))
                key = scope + "#" + re.sub(r"\s+", " ", s)
                if key in seen_selectors:
                    issues.append((line, INFO, "Selector '" + re.sub(r"\s+", " ", s) + "' is already defined on line " +
                                   str(seen_selectors[key])))
                else:
                    seen_selectors[key] = line


            def _check_declaration(text, line, props, issues, selector_hint=""):
                d = text.strip()
                if not d:
                    return
                if ":" not in d:
                    issues.append((line, ERROR, "Expected ':' in declaration '" + re.sub(r"\s+", " ", d)[:60] + "'"))
                    return
                name, value = d.split(":", 1)
                name = name.strip()
                vclean = value.strip()
                lname = name.lower()

                if not re.fullmatch(r"-{0,2}[A-Za-z_][-A-Za-z0-9_]*", name):
                    issues.append((line, ERROR, "Invalid property name '" + name + "'"))
                    return

                custom = name.startswith("--")
                vendor = re.match(r"^-(webkit|moz|ms|o|khtml)-", lname) is not None
                if not custom and not vendor and lname not in CSS_PROPERTIES:
                    close = difflib.get_close_matches(lname, sorted(CSS_PROPERTIES), n=1, cutoff=0.78)
                    hint = " (did you mean '" + close[0] + "'?)" if close else ""
                    issues.append((line, WARNING, "Unknown property '" + name + "'" + hint))

                if vclean == "" and not custom:
                    issues.append((line, ERROR, "Property '" + name + "' has no value"))
                    return

                no_strings = re.sub(r"\"[^\"]*\"|'[^']*'", '""', vclean)
                if no_strings.count("(") != no_strings.count(")"):
                    issues.append((line, ERROR, "Unbalanced parentheses in the value of '" + name + "'"))

                # a missing ';' shows up as a second declaration swallowed into this value
                flat = re.sub(r"\([^)]*\)", "()", no_strings)
                m = re.search(r"\n\s*([A-Za-z-]+)\s*:\s*\S", flat)
                if m and not custom:
                    extra = flat[:m.start()].count("\n") + 1
                    issues.append((line + extra, ERROR, "Missing ';' before '" + m.group(1) + "'"))

                imp = re.search(r"!\s*([A-Za-z]*)\s*$", no_strings)
                if imp and imp.group(1).lower() != "important":
                    issues.append((line, ERROR, "'!" + imp.group(1) + "' is not valid; use !important"))
                elif "!" in no_strings and not imp:
                    issues.append((line, ERROR, "Misplaced '!' in the value of '" + name + "'"))

                for hx in re.finditer(r"#([0-9A-Za-z]+)\b", flat):
                    digits = hx.group(1)
                    if not re.fullmatch(r"[0-9A-Fa-f]+", digits) or len(digits) not in (3, 4, 6, 8):
                        if lname in ("content",) or custom:
                            continue
                        issues.append((line, ERROR, "Invalid color '#" + digits + "' (use 3, 4, 6 or 8 hex digits)"))

                if lname in LENGTH_PROPERTIES:
                    outside = re.sub(r"[A-Za-z-]+\([^)]*\)", " ", no_strings)
                    for tok in re.split(r"[\s,/]+", outside):
                        if re.fullmatch(r"[+-]?(\d+\.?\d*|\.\d+)", tok) and float(tok) != 0:
                            issues.append((line, WARNING, "'" + tok + "' in '" + name + "' needs a unit (px, em, rem, %...)"))
                            break

                key = lname
                if key in props:
                    prev_line, prev_value = props[key]
                    if prev_value == re.sub(r"\s+", " ", vclean):
                        issues.append((line, WARNING, "'" + name + "' is repeated with the same value (first on line " +
                                       str(prev_line) + ")"))
                    else:
                        issues.append((line, INFO, "'" + name + "' overrides the value set on line " + str(prev_line)))
                props[key] = (line, re.sub(r"\s+", " ", vclean))


            def validate_css(css):
                css = css or ""
                if not css.strip():
                    return ["1\t" + INFO + "\tThe stylesheet is empty"]

                clean, issues = _blank_comments(css)
                seen_selectors = {}
                blocks = []                    # dicts: kind, line, props, had_content
                text = []                      # characters since the last { } or ;
                text_line = 1
                line = 1
                paren = 0
                i, n = 0, len(clean)

                def flush_text():
                    return "".join(text)

                def start_line_of(t, default):
                    # line number of the first non-space character of t
                    stripped = t.lstrip()
                    return default + t[:len(t) - len(stripped)].count("\n")

                while i < n:
                    ch = clean[i]

                    if ch in "\"'":
                        j = i + 1
                        while j < n and clean[j] != ch and clean[j] != "\n":
                            if clean[j] == "\\":
                                j += 1
                            j += 1
                        text.append(clean[i:j + 1])
                        i = j + 1
                        continue

                    if ch == "(":
                        paren += 1
                    elif ch == ")":
                        paren = max(0, paren - 1)

                    if ch == "{":
                        if paren:
                            issues.append((text_line, ERROR, "Unbalanced ( in '" + re.sub(r"\s+", " ", flush_text().strip())[:50] + "'"))
                            paren = 0
                        header = flush_text()
                        hline = start_line_of(header, text_line)
                        h = header.strip()
                        parent = blocks[-1] if blocks else None

                        if h.startswith("@"):
                            lower = h.lower()
                            is_group = lower.startswith(GROUP_AT_RULES)
                            if lower.startswith("@media") and not re.sub(r"^@media", "", h, flags=re.I).strip():
                                issues.append((hline, ERROR, "@media needs a condition, for example @media (max-width: 700px)"))
                            if lower.startswith("@keyframes") and not re.sub(r"^@[-a-z]*keyframes", "", h, flags=re.I).strip():
                                issues.append((hline, ERROR, "@keyframes needs a name"))
                            blocks.append({"kind": "group" if is_group else "decl", "line": hline, "props": {}, "count": 0,
                                           "header": re.sub(r"\s+", " ", h)})
                        else:
                            keyframe_step = parent is not None and parent.get("keyframes")
                            if not keyframe_step:
                                scope = "|".join(b.get("header", "") for b in blocks)
                                _check_selector(h, hline, issues, seen_selectors, scope)
                            blocks.append({"kind": "decl", "line": hline, "props": {}, "count": 0, "header": ""})
                        if h.lower().startswith(("@keyframes", "@-webkit-keyframes")):
                            blocks[-1]["keyframes"] = True
                        if parent is not None:
                            parent["count"] += 1
                        text.clear()
                        text_line = line
                        i += 1
                        continue

                    if ch == "}":
                        if paren:
                            issues.append((text_line, ERROR, "Unbalanced ( before }"))
                            paren = 0
                        pending = flush_text()
                        if blocks:
                            block = blocks[-1]
                            if block["kind"] == "decl" and pending.strip():
                                _check_declaration(pending, start_line_of(pending, text_line), block["props"], issues)
                                block["count"] += 1
                            elif block["kind"] == "group" and pending.strip():
                                issues.append((start_line_of(pending, text_line), ERROR,
                                               "Unexpected text '" + re.sub(r"\s+", " ", pending.strip())[:40] + "' before }"))
                            if block["count"] == 0:
                                issues.append((block["line"], INFO, "Empty rule"))
                            blocks.pop()
                        else:
                            issues.append((line, ERROR, "Unexpected } with no matching {"))
                        text.clear()
                        text_line = line
                        i += 1
                        continue

                    if ch == ";" and paren == 0:
                        stmt = flush_text()
                        if blocks and blocks[-1]["kind"] == "decl":
                            if stmt.strip():
                                _check_declaration(stmt, start_line_of(stmt, text_line), blocks[-1]["props"], issues)
                                blocks[-1]["count"] += 1
                        elif blocks:
                            if stmt.strip():
                                issues.append((start_line_of(stmt, text_line), ERROR,
                                               "Unexpected text '" + re.sub(r"\s+", " ", stmt.strip())[:40] + "' (a ; is not allowed here)"))
                        else:
                            s = stmt.strip().lower()
                            if s and not s.startswith(("@import", "@charset", "@namespace", "@layer")):
                                issues.append((start_line_of(stmt, text_line), ERROR,
                                               "Declaration '" + re.sub(r"\s+", " ", stmt.strip())[:40] + "' is outside any { } rule"))
                        text.clear()
                        text_line = line
                        i += 1
                        continue

                    if not text and ch == "\n":
                        line += 1
                        text_line = line
                        i += 1
                        continue

                    if not text:
                        text_line = line
                    text.append(ch)
                    if ch == "\n":
                        line += 1
                    i += 1

                leftover = flush_text().strip()
                if blocks:
                    for b in reversed(blocks):
                        issues.append((b["line"], ERROR, "{ opened here is never closed (missing })"))
                elif leftover:
                    issues.append((text_line, ERROR, "Unexpected text '" + re.sub(r"\s+", " ", leftover)[:40] + "' at the end of the file"))

                return _finish(issues)


            # ----------------------------------------------------------------------------------------------

            _ORDER = {ERROR: 0, WARNING: 1, INFO: 2}


            def _finish(issues):
                seen = set()
                unique = []
                for line, sev, msg in sorted(issues, key=lambda x: (x[0], _ORDER[x[1]], x[2])):
                    key = (line, msg)
                    if key in seen:
                        continue
                    seen.add(key)
                    unique.append((line, sev, msg))

                out = ["{}\t{}\t{}".format(max(1, l), s, m) for l, s, m in unique[:MAX_RESULTS]]
                if len(unique) > MAX_RESULTS:
                    out.append("{}\t{}\t{}".format(unique[MAX_RESULTS][0], INFO,
                                                   "... and " + str(len(unique) - MAX_RESULTS) + " more problems not shown"))
                return out
            """"";

        // ---------- Running it ----------

        // Returns null (after telling the user why) when the checker cannot run
        private List<Diag>? RunDiagnostics(bool quiet = false)
        {
            if (pyScope == null)
            {
                if (!quiet)
                    MessageBox.Show(this,
                        "Python could not be started, so diagnostics are unavailable.\n\n" + pythonError,
                        "Diagnostics", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            SaveCurrentTab();
            bool css = currentTab == "CSS";
            string text = textBox1.Text;

            // Where relative links (images, pages) are looked up
            string? baseDir = activePage?.FilePath != null ? Path.GetDirectoryName(activePage.FilePath) : projectFolder;

            var items = new List<Diag>();

            try
            {
                using (Py.GIL())
                {
                    dynamic check = pyScope.Get(css ? "validate_css" : "validate_html");
                    dynamic rows = css ? check(text) : check(text, baseDir, cssContent);

                    foreach (dynamic row in rows)
                    {
                        string entry = row.ToString();
                        string[] part = entry.Split('\t', 3);
                        if (part.Length < 3) continue;

                        int.TryParse(part[0], out int line);
                        items.Add(new Diag(Math.Max(line, 1), part[1], part[2]));
                    }
                }
            }
            catch (Exception ex)
            {
                if (!quiet)
                    MessageBox.Show(this, "Diagnostics failed:\n" + ex.Message, "Diagnostics",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return null;
            }

            return items;
        }

        // Red squiggle (indicator 0) for errors, orange squiggle (indicator 1) for warnings
        private void MarkDiagnostics(List<Diag> items)
        {
            textBox1.IndicatorCurrent = 0;
            textBox1.IndicatorClearRange(0, textBox1.TextLength);
            textBox1.IndicatorCurrent = 1;
            textBox1.IndicatorClearRange(0, textBox1.TextLength);

            foreach (var item in items)
            {
                if (item.Severity == "info") continue;

                int index = Math.Clamp(item.Line - 1, 0, textBox1.Lines.Count - 1);
                var line = textBox1.Lines[index];
                int length = Math.Max(line.EndPosition - line.Position, 1);

                textBox1.IndicatorCurrent = item.Severity == "error" ? 0 : 1;
                textBox1.IndicatorFillRange(line.Position, length);
            }
        }

        private string FormatDiagnostics(List<Diag> items)
        {
            string kind = currentTab == "CSS" ? "CSS" : "HTML";

            if (items.Count == 0)
                return "✔  No problems found in the " + kind + " (" + textBox1.Lines.Count + " lines checked).";

            int errors = items.Count(i => i.Severity == "error");
            int warnings = items.Count(i => i.Severity == "warning");
            int notes = items.Count - errors - warnings;

            var sb = new StringBuilder();
            sb.Append(kind).Append(" diagnostics:  ")
              .Append(errors).Append(errors == 1 ? " error" : " errors").Append("  ·  ")
              .Append(warnings).Append(warnings == 1 ? " warning" : " warnings").Append("  ·  ")
              .Append(notes).Append(notes == 1 ? " note" : " notes").Append("\r\n");

            foreach (var item in items)
            {
                string icon = item.Severity == "error" ? "✖" : item.Severity == "warning" ? "⚠" : "ℹ";
                sb.Append("Line ").Append(item.Line).Append(":  ").Append(icon).Append("  ")
                  .Append(item.Message).Append("\r\n");
            }

            return sb.ToString().TrimEnd();
        }

        // ---------- Automatic diagnostics ----------
        //
        // The check runs by itself a moment after you stop typing (and whenever the text changes because
        // you switched page or tab), then fills the results box and the squiggles.

        private readonly System.Windows.Forms.Timer diagTimer = new() { Interval = 800 };   // ms of quiet before a check
        private string lastDiagText = "";

        private void SetupDiagnosticsUi()
        {
            // Orange squiggle for warnings (red, indicator 0, is set up in the constructor)
            textBox1.Indicators[1].Style = IndicatorStyle.Squiggle;
            textBox1.Indicators[1].ForeColor = Color.Orange;
            textBox1.Indicators[1].Under = true;

            // The bottom panel is the error box, with the same dark look as the editor
            Color dark = Color.FromArgb(30, 30, 30);
            panel1.BackColor = dark;

            textBox2.ReadOnly = true;
            textBox2.BorderStyle = System.Windows.Forms.BorderStyle.None;
            textBox2.BackColor = dark;
            textBox2.ForeColor = Color.FromArgb(212, 212, 212);
            textBox2.Font = new Font("Consolas", 10.5f);
            textBox2.ScrollBars = System.Windows.Forms.ScrollBars.Vertical;
            textBox2.Text = "Diagnostics run automatically while you type.";

            // The two old buttons are not needed any more
            button1.Visible = false;
            button2.Visible = false;

            diagTimer.Tick += (s, e) =>
            {
                diagTimer.Stop();
                RunAutoDiagnostics();
            };

            // Every change restarts the countdown, so the check only runs when you pause
            void Restart(object? s, EventArgs e)
            {
                diagTimer.Stop();
                diagTimer.Start();
            }

            textBox1.TextChanged += Restart;
            textBox1.Insert += (s, e) => Restart(s, EventArgs.Empty);     // text added by the insert buttons
            textBox1.Delete += (s, e) => Restart(s, EventArgs.Empty);
        }

        private void RunAutoDiagnostics()
        {
            if (IsDisposed || textBox1.IsDisposed) return;

            var items = RunDiagnostics(quiet: true);
            string report;

            if (items == null)
            {
                report = "Diagnostics are unavailable because Python could not be started.\r\n" + pythonError;
            }
            else
            {
                MarkDiagnostics(items);
                report = FormatDiagnostics(items);
            }

            // Only touch the box when something changed, so it does not flicker or jump while you type
            if (report == lastDiagText) return;

            lastDiagText = report;
            textBox2.Text = report;
            textBox2.Select(0, 0);
        }

        // The Designer still wires the two (now hidden) old buttons to these handlers, so they have to stay.
        // They simply run a check right away.
        private void button1_Click(object? sender, EventArgs e) => RunAutoDiagnostics();

        private void button2_Click(object? sender, EventArgs e) => RunAutoDiagnostics();

        // Double-click a "Line 12: ..." entry in the error box to jump to that line in the editor
        private void ErrorList_DoubleClick(object? sender, EventArgs e)
        {
            int row = textBox2.GetLineFromCharIndex(textBox2.SelectionStart);
            if (row < 0 || row >= textBox2.Lines.Length) return;

            var m = Regex.Match(textBox2.Lines[row], @"^Line (\d+):");
            if (!m.Success) return;

            ShowEditor();
            int index = Math.Clamp(int.Parse(m.Groups[1].Value) - 1, 0, textBox1.Lines.Count - 1);
            textBox1.GotoPosition(textBox1.Lines[index].Position);
            textBox1.ScrollCaret();
            textBox1.Focus();
        }
    }
}
