using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using FileMeow.Core;
using ScintillaNET;

namespace FileMeow.Native
{
    /// <summary>
    /// Reproducible screenshot + DOM/native geometry check against the Electron
    /// 1.1.2 captures in artifacts/orig-md-*.png. Run with
    /// FileMeow.exe --align-test &lt;outDir&gt; &lt;repoRoot&gt; and an isolated FILEMEOW_HOME.
    /// </summary>
    internal static class MarkdownAlignmentRunner
    {
        private static MainForm form;
        private static string outDir, logPath;
        private static StringBuilder log;
        private static int passed, failed;
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
        private static readonly List<Dictionary<string, object>> Results = new List<Dictionary<string, object>>();

        private static void L(string s)
        {
            log.AppendLine(s);
            try { File.WriteAllText(logPath, log.ToString(), new UTF8Encoding(false)); } catch { }
        }
        private static void Check(bool ok, string name, string detail)
        {
            if (ok) { passed++; L("PASS " + name + (string.IsNullOrEmpty(detail) ? "" : " :: " + detail)); }
            else { failed++; L("FAIL " + name + " :: " + detail); }
        }
        private static void Pump(int ms)
        {
            DateTime until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until) { Application.DoEvents(); Thread.Sleep(30); }
        }
        private static bool WaitFor(Func<bool> cond, int ms)
        {
            DateTime until = DateTime.Now.AddMilliseconds(ms);
            while (DateTime.Now < until) { Application.DoEvents(); if (cond()) return true; Thread.Sleep(35); }
            return cond();
        }
        private static bool ActivePreviewReady()
        {
            TextDocumentView tv = form.TestActiveText;
            return tv != null && tv.Preview != null && tv.Preview.IsRenderReady;
        }
        private static int RenderedCount()
        {
            TextDocumentView tv = form.TestActiveText;
            return tv == null || tv.Preview == null ? 0 : tv.Preview.RenderedCount;
        }

        private static Rectangle LogicalRectangle(Rectangle physical)
        {
            return new Rectangle(UiDpi.Lp(physical.X), UiDpi.Lp(physical.Y), UiDpi.Lp(physical.Width), UiDpi.Lp(physical.Height));
        }

        private static void Shot(string name)
        {
            try
            {
                Application.DoEvents(); Thread.Sleep(180); Application.DoEvents();
                // The native WS_THICKFRAME rim belongs to the top-level window and
                // sits outside the client. Capture the client itself so these
                // reference shots keep comparing the original 1466x859 content.
                Point clientScreen = form.PointToScreen(Point.Empty);
                Rectangle physical = new Rectangle(clientScreen.X, clientScreen.Y, form.ClientSize.Width, form.ClientSize.Height);
                int pw = Math.Max(1, physical.Width), ph = Math.Max(1, physical.Height);
                using (Bitmap full = new Bitmap(pw, ph))
                {
                    using (Graphics g = Graphics.FromImage(full))
                        g.CopyFromScreen(physical.X, physical.Y, 0, 0, new Size(pw, ph), CopyPixelOperation.SourceCopy);
                    full.Save(Path.Combine(outDir, name + "-full.png"), ImageFormat.Png);
                    using (Bitmap small = new Bitmap(UiDpi.Lp(pw), UiDpi.Lp(ph)))
                    {
                        using (Graphics g = Graphics.FromImage(small))
                        {
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            g.DrawImage(full, new Rectangle(0, 0, small.Width, small.Height));
                        }
                        small.Save(Path.Combine(outDir, name + ".png"), ImageFormat.Png);
                    }
                }
                L("SHOT " + name + " bounds=" + physical + " scale=" + UiDpi.Scale);
            }
            catch (Exception ex) { failed++; L("SHOT FAILED " + name + " " + ex.Message); }
        }

        private static void Record(string name, Dictionary<string, object> value)
        {
            Dictionary<string, object> row = new Dictionary<string, object>();
            row["name"] = name;
            row["value"] = value;
            row["shot"] = Path.Combine(outDir, name + "-full.png");
            Results.Add(row);
        }

        private static Dictionary<string, object> Eval(string body)
        {
            TextDocumentView tv = form.TestActiveText;
            if (tv == null || tv.Preview == null) return null;
            string script = "JSON.stringify((function(){" + body + "})())";
            string raw = tv.Preview.TestExecute(script, 8000);
            if (raw == null) return null;
            try
            {
                string payload = Json.Deserialize<string>(raw);
                return payload == null ? null : Json.Deserialize<Dictionary<string, object>>(payload);
            }
            catch { return null; }
        }

        private static string S(Dictionary<string, object> d, string key)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return "";
            return Convert.ToString(d[key]);
        }
        private static double D(Dictionary<string, object> d, string key, double fallback)
        {
            if (d == null || !d.ContainsKey(key) || d[key] == null) return fallback;
            try { return Convert.ToDouble(d[key], System.Globalization.CultureInfo.InvariantCulture); } catch { return fallback; }
        }

        private static void SaveResults()
        {
            try
            {
                Dictionary<string, object> root = new Dictionary<string, object>();
                root["results"] = Results;
                root["passed"] = passed; root["failed"] = failed;
                File.WriteAllText(Path.Combine(outDir, "alignment-results.json"), Json.Serialize(root), new UTF8Encoding(false));
            }
            catch (Exception ex) { L("RESULTS WRITE FAILED " + ex.Message); }
        }

        public static int Run(string directory, string repoRoot)
        {
            outDir = directory; Directory.CreateDirectory(outDir);
            logPath = Path.Combine(outDir, "align-test.log"); log = new StringBuilder();
            Results.Clear(); passed = 0; failed = 0;
            L("FileMeow Markdown alignment capture; home=" + Environment.GetEnvironmentVariable("FILEMEOW_HOME") + "; root=" + repoRoot);
            try
            {
                Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
                form = new MainForm(new string[0]);
                // Match the 1466x859 logical (2932x1718 at 200% DPI) Electron
                // content area used for artifacts/orig-md-*.png. The native
                // resize rim adds an outer frame; it must not shrink that content.
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(0, 0);
                form.Size = UiDpi.P(new Size(1466, 859));
                form.Show(); Pump(250);
                // Non-client metrics are native to the created HWND. Apply the
                // content target after Show so the outer frame adds to it.
                form.ClientSize = UiDpi.P(new Size(1466, 859)); Pump(450);
                form.TopMost = true; form.Activate(); Pump(250);
                L("window physical=" + form.Bounds + "; clientLogical=" + LogicalRectangle(form.ClientRectangle) + "; scale=" + UiDpi.Scale);

                string samples = Path.Combine(repoRoot, "samples");
                form.TestOpenFiles(new string[]
                {
                    Path.Combine(samples, "欢迎使用.md"),
                    Path.Combine(samples, "渲染对齐检查.md")
                });
                bool ready = WaitFor(ActivePreviewReady, 25000);
                Pump(500);
                Check(ready, "native Markdown preview renders the custom QA document", "ready=" + ready + "; lastError=" + (form.TestActiveText == null || form.TestActiveText.Preview == null ? "no preview" : form.TestActiveText.Preview.LastError));

                Dictionary<string, object> top = Eval(
                    "const sc=document.querySelector('#pane-preview .viewer-body');" +
                    "const a=document.querySelector('#pane-preview .md-body');" +
                    "if(!a||!sc)return {error:'missing-preview'};" +
                    "return {width:a.getBoundingClientRect().width,h1:(a.querySelector('h1')||{}).textContent||'',tables:a.querySelectorAll('table').length,pre:a.querySelectorAll('pre').length," +
                    "rows:[...a.querySelectorAll('table')].map(t=>t.rows.length),scrollTop:sc.scrollTop,scrollHeight:sc.scrollHeight,clientHeight:sc.clientHeight,bodyWidth:sc.clientWidth," +
                    "tabs:[...document.querySelectorAll('#tabs .tab')].length};");
                Shot("native-md-01-top");
                Record("native-md-01-top", top);
                Check(top != null && Math.Abs(D(top, "width", 0) - 1020) <= 1.5, "preview uses original 1020px Markdown column", top == null ? "no DOM result" : "width=" + S(top, "width"));
                Check(S(top, "h1") == "FileMeow 渲染对齐检查" && (int)D(top, "tables", 0) == 2 && (int)D(top, "pre", 0) == 1,
                    "preview DOM contains the expected H1, two tables and highlighted code block", top == null ? "no DOM" : S(top, "h1") + " / " + S(top, "tables") + " tables / " + S(top, "pre") + " pre");
                Check(D(top, "scrollTop", -1) >= 0 && D(top, "scrollTop", 1) < 1, "fresh preview opens at the first line", top == null ? "no DOM" : "scrollTop=" + S(top, "scrollTop"));

                Eval("const sc=document.querySelector('#pane-preview .viewer-body');const table=document.querySelectorAll('#pane-preview table')[0];const r=table.getBoundingClientRect();sc.scrollTop+=r.top+sc.scrollTop-sc.getBoundingClientRect().top-18;return {scrollTop:sc.scrollTop};");
                Pump(400);
                Dictionary<string, object> table = Eval(
                    "const sc=document.querySelector('#pane-preview .viewer-body');const table=document.querySelectorAll('#pane-preview table')[0];const r=table.getBoundingClientRect();" +
                    "return {scrollTop:sc.scrollTop,tableRect:{x:r.x,y:r.y,w:r.width,h:r.height},rows:[...table.rows].map(tr=>({h:tr.getBoundingClientRect().height,w:tr.getBoundingClientRect().width," +
                    "texts:[...tr.cells].map(c=>({w:c.getBoundingClientRect().width,h:c.getBoundingClientRect().height,scrollW:c.scrollWidth,scrollH:c.scrollHeight,text:c.innerText.slice(0,42)}))}))};");
                Shot("native-md-02-table");
                Record("native-md-02-table", table);
                bool tableShape = table != null && table.ContainsKey("tableRect") && S(table, "scrollTop") != "";
                if (tableShape)
                {
                    Dictionary<string, object> tr = table["tableRect"] as Dictionary<string, object>;
                    Check(Math.Abs(D(tr, "w", 0) - 950) <= 1.5 && (int)D(table, "scrollTop", 0) > 1000, "table aligns to original 950px inner width and scroll position", "width=" + S(tr, "w") + "; scrollTop=" + S(table, "scrollTop"));
                    IList rows = table["rows"] as IList;
                    bool intact = rows != null && rows.Count == 7;
                    string bad = "";
                    if (rows != null) foreach (object ro in rows)
                    {
                        Dictionary<string, object> rr = ro as Dictionary<string, object>;
                        IList cells = rr == null ? null : rr["texts"] as IList;
                        if (cells == null) { intact = false; continue; }
                        foreach (object co in cells)
                        {
                            Dictionary<string, object> cc = co as Dictionary<string, object>;
                            if (cc == null) { intact = false; continue; }
                            double cw = D(cc, "w", 0), sw = D(cc, "scrollW", 0), ch = D(cc, "h", 0), sh = D(cc, "scrollH", 0);
                            if (cw <= 0 || ch <= 0 || sw > cw + 2.5 || sh > ch + 2.5)
                            {
                                intact = false;
                                bad += "[" + S(cc, "text") + " w=" + cw + " sw=" + sw + " h=" + ch + " sh=" + sh + "] ";
                            }
                        }
                    }
                    Check(intact, "all table cells contain their text without horizontal or vertical clipping", bad.Length > 0 ? bad : (rows == null ? "no rows" : rows.Count + " rows checked"));
                }
                else Check(false, "table geometry was returned by WebView2", "missing DOM result");

                Eval("const sc=document.querySelector('#pane-preview .viewer-body');const table=document.querySelectorAll('#pane-preview table')[1];const r=table.getBoundingClientRect();sc.scrollTop+=r.top+sc.scrollTop-sc.getBoundingClientRect().top-18;return {scrollTop:sc.scrollTop};");
                Pump(400);
                Dictionary<string, object> wide = Eval(
                    "const sc=document.querySelector('#pane-preview .viewer-body');const table=document.querySelectorAll('#pane-preview table')[1];const r=table.getBoundingClientRect();const wrap=table.closest('.md-table-wrap');" +
                    "return {scrollTop:sc.scrollTop,rect:{x:r.x,y:r.y,w:r.width,h:r.height},wrap:{clientW:wrap.clientWidth,scrollW:wrap.scrollWidth,scrollLeft:wrap.scrollLeft}};");
                Shot("native-md-03-wide-table");
                Record("native-md-03-wide-table", wide);
                if (wide != null)
                {
                    Dictionary<string, object> rr = wide["rect"] as Dictionary<string, object>;
                    Dictionary<string, object> ww = wide["wrap"] as Dictionary<string, object>;
                    Check(Math.Abs(D(rr, "w", 0) - 950) <= 1.5 && ww != null && Math.Abs(D(ww, "clientW", 0) - D(ww, "scrollW", 0)) <= 1.5, "wide table fits its rounded scroll container like the original", "rectW=" + S(rr, "w") + "; clientW=" + S(ww, "clientW") + "; scrollW=" + S(ww, "scrollW"));
                }
                else Check(false, "wide table geometry was returned by WebView2", "missing DOM result");

                TextDocumentView tv = form.TestActiveText;
                bool previewChord = tv.Preview.TestPreviewShortcut(Keys.H, false);
                Pump(380);
                Check(previewChord && tv.ActiveMode == "source" && tv.FindWindow.IsFindOpen && tv.FindWindow.IsReplaceMode,
                    "Ctrl+H forwarded from WebView2 preview switches to source and opens replace",
                    "handled=" + previewChord + "; mode=" + tv.ActiveMode + "; findOpen=" + tv.FindWindow.IsFindOpen + "; replace=" + tv.FindWindow.IsReplaceMode);
                tv.FindWindow.Close(); Pump(180);
                Shot("native-md-04-source");
                Dictionary<string, object> source = new Dictionary<string, object>();
                source["mode"] = form.TestActiveMode;
                source["editorBounds"] = LogicalRectangle(tv.Editor.Bounds);
                source["findVisible"] = tv.FindWindow.Visible;
                int gutterNumbers = tv.Editor.Margins[0].Width;
                int gutterFill = tv.Editor.Margins[1].Width;
                int gutterBorder = tv.Editor.Margins[2].Width;
                source["gutter"] = new Dictionary<string, object>
                {
                    { "numbers", gutterNumbers }, { "fill", gutterFill }, { "border", gutterBorder },
                    { "total", gutterNumbers + gutterFill + gutterBorder },
                    { "numberSize", tv.Editor.Styles[Style.LineNumber].Size },
                    { "textSize", tv.Editor.Styles[Style.Default].Size },
                    { "extraAscent", tv.Editor.ExtraAscent }, { "extraDescent", tv.Editor.ExtraDescent }
                };
                Record("native-md-04-source", source);
                Check(tv.ActiveMode == "source" && tv.Editor.Visible && !tv.FindWindow.Visible, "source mode shows only the native Scintilla editor", "mode=" + tv.ActiveMode + "; editor=" + tv.Editor.Bounds + "; find=" + tv.FindWindow.Visible);
                Check(gutterNumbers == UiDpi.Px(32) && gutterFill == UiDpi.Px(7) && gutterBorder == UiDpi.Px(1)
                    && tv.Editor.Styles[Style.LineNumber].Size == tv.Editor.Styles[Style.Default].Size
                    && tv.Editor.ExtraAscent == UiDpi.Px(5) && tv.Editor.ExtraDescent == -UiDpi.Px(1),
                    "source gutter matches original CodeMirror metrics (40px column, same font size, 43px line pitch)",
                    "gutter=" + gutterNumbers + "+" + gutterFill + "+" + gutterBorder + "; numberSize=" + tv.Editor.Styles[Style.LineNumber].Size + "/" + tv.Editor.Styles[Style.Default].Size + "; leading=" + tv.Editor.ExtraAscent + "/" + tv.Editor.ExtraDescent);

                form.TestShortcut(Keys.H, false); Pump(220);
                FindWidget fw = tv.FindWindow;
                Check(fw.IsFindOpen && fw.IsReplaceMode && fw.Visible, "Ctrl+H opens the in-editor find + replace widget", "open=" + fw.IsFindOpen + "; replace=" + fw.IsReplaceMode + "; visible=" + fw.Visible);
                fw.TestSetQuery("表格"); Pump(240);
                Shot("native-md-05-find-replace");
                Dictionary<string, object> find = new Dictionary<string, object>();
                find["bounds"] = fw.Bounds;
                find["matchCount"] = fw.MatchCount; find["currentMatch"] = fw.CurrentMatch; find["selectedText"] = fw.TestSelectedText;
                find["replaceVisible"] = fw.IsReplaceVisible; find["query"] = fw.Query;
                Record("native-md-05-find-replace", find);
                Check(fw.MatchCount == 10 && fw.CurrentMatch == 1 && fw.TestSelectedText == "表格", "find lists every match and selects the first one", "count=" + fw.MatchCount + "; index=" + fw.CurrentMatch + "; selected=" + fw.TestSelectedText);
                Rectangle logicalFind = fw.Bounds;
                Point contentOrigin = tv.PointToScreen(Point.Empty);
                Point clientOrigin = form.PointToScreen(Point.Empty);
                int findScreenX = UiDpi.Lp(contentOrigin.X - clientOrigin.X) + logicalFind.X;
                int findScreenY = UiDpi.Lp(contentOrigin.Y - clientOrigin.Y) + logicalFind.Y;
                Check(logicalFind.Width == 402 && logicalFind.Height == 70 && Math.Abs(findScreenX - 1046) <= 1 && findScreenY == 85,
                    "find widget occupies the original 402x70 box at the source pane's top-right", "logical=" + logicalFind + "; screenOrigin=" + findScreenX + "," + findScreenY);

                fw.Close(); Pump(140);
                Check(!fw.Visible && !fw.IsFindOpen, "closing find clears the overlay", "visible=" + fw.Visible);

                int beforeLight = RenderedCount();
                form.TestApplySetting("theme", "light"); Pump(200);
                form.TestSetMode("preview");
                WaitFor(delegate { return RenderedCount() > beforeLight; }, 8000);
                Eval("const sc=document.querySelector('#pane-preview .viewer-body');if(sc)sc.scrollTop=0;return {};");
                Pump(600);
                Shot("native-md-06-light");
                Dictionary<string, object> light = Eval("const sc=document.querySelector('#pane-preview .viewer-body');const a=document.querySelector('#pane-preview .md-body');return {theme:document.documentElement.dataset.theme,mode:document.querySelector('#viewport').dataset.mode,bodyColor:a?getComputedStyle(a).color:'',bodyBg:a?getComputedStyle(a).backgroundColor:'',scrollTop:sc?sc.scrollTop:-1};");
                Record("native-md-06-light", light);
                Check(S(light, "theme") == "light" && S(light, "bodyColor") == "rgb(77, 91, 107)" && Math.Abs(D(light, "scrollTop", 99)) < 1,
                    "theme switch reaches the original renderer with matching light colors and top scroll", "theme=" + S(light, "theme") + "; color=" + S(light, "bodyColor") + "; scroll=" + S(light, "scrollTop"));

                form.TestApplySetting("theme", "dark"); Pump(300);
                int beforeSplit = RenderedCount();
                form.TestSetMode("split");
                WaitFor(delegate { return RenderedCount() > beforeSplit; }, 8000);
                Pump(450);
                Shot("native-md-07-split");
                Dictionary<string, object> split = new Dictionary<string, object>();
                split["mode"] = tv.ActiveMode; split["sourceBounds"] = LogicalRectangle(tv.Editor.Bounds); split["previewBounds"] = tv.Preview.Bounds;
                split["previewClient"] = tv.Preview.ClientSize;
                Record("native-md-07-split", split);
                Rectangle sb = LogicalRectangle(tv.Editor.Bounds), pb = tv.Preview.Bounds;
                Check(pb.X == 0 && Math.Abs(pb.Width - 767) <= 1 && sb.X == pb.Right && Math.Abs(sb.Width - 653) <= 1 && pb.Height == 757,
                    "split mode keeps preview left (54%) and source right (46%), matching the original", "preview=" + pb + "; source=" + sb);

                form.TestSetMode("source"); Pump(220);
                form.TestShortcut(Keys.H, false); Pump(160);
                fw.TestSetQuery("表格");
                fw.TestStep(1);
                Check(fw.CurrentMatch == 2 && fw.TestSelectedText == "表格", "Enter/next navigation advances the current match", "index=" + fw.CurrentMatch + "; selected=" + fw.TestSelectedText);
                fw.TestSetReplacement("单元格*");
                fw.TestReplaceOne(); Pump(180);
                Check(fw.MatchCount == 9 && tv.PlainText.Contains("单元格*"), "replace-one updates the editor and refreshes match count", "count=" + fw.MatchCount + "; changed=" + tv.PlainText.Contains("单元格*"));
                fw.TestSetReplacement("表");
                fw.TestReplaceAll(); Pump(180);
                Check(fw.MatchCount == 0 && !tv.PlainText.Contains("表格"), "replace-all updates every remaining match", "count=" + fw.MatchCount + "; stillContains=" + tv.PlainText.Contains("表格"));
                fw.Close(); Pump(100);
            }
            catch (Exception ex)
            {
                failed++; L("EXCEPTION " + ex.GetType().FullName + ": " + ex.Message); L(ex.StackTrace ?? "");
                try { if (form != null && !form.IsDisposed) Shot("native-99-failure"); } catch { }
            }
            L("RESULT passed=" + passed + " failed=" + failed);
            try { File.WriteAllText(Path.Combine(outDir, "result.txt"), (failed == 0 ? "PASS" : "FAIL") + " passed=" + passed + " failed=" + failed + "\r\n", new UTF8Encoding(false)); } catch { }
            SaveResults();
            try { if (form != null && !form.IsDisposed) { form.TestForceClose(); Pump(200); } } catch { }
            return failed == 0 ? 0 : 1;
        }
    }
}
