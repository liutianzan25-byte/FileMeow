using System;
using System.IO;
using System.Windows.Forms;
using FileMeow.Core;

namespace FileMeow.Native
{
    public sealed partial class MainForm
    {
        private bool printBusy;

        private static string HtmlEscape(string text)
        {
            return System.Net.WebUtility.HtmlEncode(text ?? "");
        }

        private bool CanPrintActive()
        {
            if (active == null || active.View == null) return false;
            if (active.View is TextDocumentView) return true;
            if (active.View is CsvDocumentView) return true;
            if (active.View is PdfDocumentView) return true;
            if (active.View is OfficeWebDocumentView) return true;
            return false;
        }

        internal bool TestCanPrintActive() { return CanPrintActive(); }
        internal void TestPrintActive() { PrintActive(); }

        /// <summary>
        /// Called when Excel/PowerPoint's original print dialog hands over
        /// its paginated document after the user presses its Print button.
        /// </summary>
        internal void OpenOfficePrintJob(TabItem tab, string html)
        {
            if (IsDisposed || string.IsNullOrEmpty(html)) return;
            try
            {
                string title = tab == null ? "Office 文档" : tab.DisplayTitle;
                PrintPreviewForm preview = new PrintPreviewForm(title, "full", html, false);
                preview.Show(this);
                ShowStatusNote("已打开打印预览");
            }
            catch (Exception ex) { ShowStatusNote("打印失败：" + ex.Message); }
        }

        /// <summary>
        /// The native counterpart of the 1.1.2 printActive() function. Markdown
        /// sends its rendered .md-body, text sends an escaped print-pre, CSV
        /// sends a landscape grid table, PDF renders its pages through print.js,
        /// raw HTML loads /preview/ directly, and the Office trio invokes the
        /// system print dialog from its live in-tab WebView2 editor.
        /// </summary>
        private void PrintActive()
        {
            TabItem tab = active;
            if (tab == null || tab.View == null) return;
            if (!CanPrintActive())
            {
                ShowStatusNote("该文件类型暂不支持打印");
                return;
            }
            if (printBusy) return;
            printBusy = true;
            try
            {
                DocumentView view = tab.View;
                if (view is OfficeWebDocumentView)
                {
                    OfficeWebDocumentView office = (OfficeWebDocumentView)view;
                    printBusy = false;
                    if (!office.IsReady) { ShowStatusNote("Office 文档还在加载，请稍后再打印"); return; }
                    if (office.IsEditableEngine && office.EngineKind != "word")
                    {
                        office.OpenEditorPrintDialog();
                        ShowStatusNote("已打开 " + (office.EngineKind == "slides" ? "PowerPoint" : "Excel") + " 打印预览");
                        return;
                    }
                    office.ShowPrintDialog();
                    ShowStatusNote("已打开打印设置");
                    return;
                }
                PrintPreviewForm preview;
                if (view is TextDocumentView)
                {
                    TextDocumentView tv = (TextDocumentView)view;
                    string ext = FileClassifier.ExtOf(tab.Path ?? "");
                    if ((ext == "html" || ext == "htm") && !string.IsNullOrEmpty(tab.Path) && File.Exists(tab.Path))
                    {
                        preview = new PrintPreviewForm(tab.DisplayTitle, "url", tab.Path, false);
                    }
                    else if (tab.Kind == FileKind.Markdown)
                    {
                        string body = tv.Preview == null ? null : tv.Preview.GetPrintHtml(4500);
                        if (string.IsNullOrEmpty(body))
                            body = "<pre class=\"print-pre\">" + HtmlEscape(tv.PlainText) + "</pre>";
                        preview = new PrintPreviewForm(tab.DisplayTitle, "html", body, false);
                    }
                    else
                    {
                        string body = "<pre class=\"print-pre\">" + HtmlEscape(tv.PlainText) + "</pre>";
                        preview = new PrintPreviewForm(tab.DisplayTitle, "html", body, false);
                    }
                }
                else if (view is CsvDocumentView)
                {
                    CsvDocumentView csv = (CsvDocumentView)view;
                    preview = new PrintPreviewForm(tab.DisplayTitle, "html", csv.BuildPrintHtml(), true);
                }
                else // PDF
                {
                    preview = new PrintPreviewForm(tab.DisplayTitle, "pdf", tab.Path, false);
                }
                preview.FormClosed += delegate { printBusy = false; };
                preview.Show(this);
                ShowStatusNote("已打开打印预览");
            }
            catch (Exception ex)
            {
                printBusy = false;
                ShowStatusNote("打印失败：" + ex.Message);
            }
        }
    }
}
