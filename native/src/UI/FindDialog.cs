using System;
using System.Drawing;
using System.Windows.Forms;

namespace FileMeow.Native
{
    /// <summary>Small native modal dialog for find / replace in the active Scintilla editor.</summary>
    public sealed class FindDialog : Form
    {
        private readonly TextDocumentView view;
        private readonly bool replaceMode;
        private readonly TextBox findBox = new TextBox();
        private readonly TextBox replaceBox = new TextBox();
        private readonly CheckBox caseBox = new CheckBox();
        private readonly CheckBox wholeBox = new CheckBox();
        private readonly Label status = new Label();
        private readonly Button nextBtn = new Button();
        private readonly Button prevBtn = new Button();
        private readonly Button allBtn = new Button();
        private readonly Button closeBtn = new Button();

        public FindDialog(TextDocumentView v, bool replace)
        {
            view = v; replaceMode = replace;
            Palette p = Palette.Current;
            Text = replace ? "查找和替换" : "查找"; FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            BackColor = p.BgElev; ForeColor = p.Text; Font = UiFonts.Body; KeyPreview = true;
            ClientSize = UiDpi.P(new Size(446, replaceMode ? 188 : 150));
            BuildUi(p);
            try { if (v != null && v.SelectionLength > 0 && v.SelectionLength < 240) findBox.Text = v.SelectedText; } catch { }
            Shown += delegate { findBox.Focus(); findBox.SelectAll(); };
            HelpRequested += delegate { }; 
            Palette.Changed += PaletteChanged;
        }
        private Label MakeLabel(string text, int x, int y, int w)
        {
            Label l = new Label(); l.Text = text; l.AutoSize = false; l.Bounds = UiDpi.P(new Rectangle(x, y, w, 24)); l.BackColor = Color.Transparent; l.ForeColor = Palette.Current.Text; l.TextAlign = ContentAlignment.MiddleLeft; return l;
        }
        private void StyleBox(TextBox b, int x, int y, int w)
        {
            b.Bounds = UiDpi.P(new Rectangle(x, y, w, 25)); b.BackColor = Palette.Current.BgInput; b.ForeColor = Palette.Current.Text; b.BorderStyle = BorderStyle.FixedSingle; b.Font = UiFonts.Body;
        }
        private void StyleButton(Button b, string text, int x, int y, int w)
        {
            b.Text = text; b.Bounds = UiDpi.P(new Rectangle(x, y, w, 28)); b.FlatStyle = FlatStyle.Flat; b.BackColor = Palette.Current.BgHover; b.ForeColor = Palette.Current.Text;
            b.FlatAppearance.BorderColor = Palette.Current.BorderStrong; b.FlatAppearance.BorderSize = 1; b.Font = UiFonts.Body; b.UseVisualStyleBackColor = false; b.TabStop = true;
        }
        private void BuildUi(Palette p)
        {
            Label findL = MakeLabel("查找内容", 14, 12, 70); Controls.Add(findL);
            StyleBox(findBox, 88, 11, 340); Controls.Add(findBox);
            int y = 42;
            if (replaceMode)
            {
                Label rl = MakeLabel("替换为", 14, y + 2, 70); Controls.Add(rl);
                StyleBox(replaceBox, 88, y + 1, 340); Controls.Add(replaceBox);
                y += 34;
            }
            caseBox.Text = "区分大小写"; caseBox.AutoSize = true; caseBox.Location = UiDpi.P(new Point(88, y)); caseBox.BackColor = p.BgElev; caseBox.ForeColor = p.Text; Controls.Add(caseBox);
            wholeBox.Text = "全字匹配"; wholeBox.AutoSize = true; wholeBox.Location = UiDpi.P(new Point(204, y)); wholeBox.BackColor = p.BgElev; wholeBox.ForeColor = p.Text; Controls.Add(wholeBox);
            y += 28;
            status.AutoSize = false; status.Bounds = UiDpi.P(new Rectangle(16, y, 410, 20)); status.ForeColor = p.TextMuted; status.BackColor = Color.Transparent; status.Font = UiFonts.Small; Controls.Add(status);
            y += 22;
            int bx = 14;
            StyleButton(prevBtn, "上一个", bx, y, 78); Controls.Add(prevBtn); bx += 84;
            StyleButton(nextBtn, "下一个", bx, y, 78); Controls.Add(nextBtn); bx += 84;
            if (replaceMode) { StyleButton(allBtn, "全部替换", bx, y, 84); Controls.Add(allBtn); bx += 90; }
            else allBtn.Visible = false;
            StyleButton(closeBtn, "关闭", 446 - 14 - 72, y, 72); Controls.Add(closeBtn);
            AcceptButton = nextBtn; CancelButton = closeBtn;
            prevBtn.Click += delegate { DoFind(true); };
            nextBtn.Click += delegate { DoFind(false); };
            allBtn.Click += delegate { DoReplaceAll(); };
            closeBtn.Click += delegate { Close(); };
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.F3) { DoFind(e.Shift); e.Handled = true; }
            };
        }
        private void DoFind(bool backward)
        {
            string pattern = findBox.Text;
            if (pattern.Length == 0) { status.ForeColor = Palette.Current.Danger; status.Text = "请输入要查找的内容。"; findBox.Focus(); return; }
            bool found = view.FindNext(pattern, caseBox.Checked, wholeBox.Checked, backward);
            status.ForeColor = found ? Palette.Current.Green : Palette.Current.Danger;
            status.Text = found ? (backward ? "已定位到上一个匹配项。" : "已定位到下一个匹配项。") : "未找到匹配项。";
        }
        private void DoReplaceAll()
        {
            string pattern = findBox.Text;
            if (pattern.Length == 0) { status.ForeColor = Palette.Current.Danger; status.Text = "请输入要查找的内容。"; findBox.Focus(); return; }
            int count = view.ReplaceAll(pattern, replaceBox.Text, caseBox.Checked, wholeBox.Checked);
            status.ForeColor = count > 0 ? Palette.Current.Green : Palette.Current.Danger;
            status.Text = count > 0 ? "已替换 " + count + " 处。" : "未找到匹配项。";
        }
        private void PaletteChanged(object sender, EventArgs e)
        {
            Palette p = Palette.Current; BackColor = p.BgElev; ForeColor = p.Text;
            foreach (Control c in Controls)
            {
                TextBox tb = c as TextBox; if (tb != null) { tb.BackColor = p.BgInput; tb.ForeColor = p.Text; continue; }
                CheckBox cb = c as CheckBox; if (cb != null) { cb.BackColor = p.BgElev; cb.ForeColor = p.Text; continue; }
                Button b = c as Button; if (b != null) { b.BackColor = p.BgHover; b.ForeColor = p.Text; b.FlatAppearance.BorderColor = p.BorderStrong; continue; }
                Label l = c as Label; if (l != null) { l.ForeColor = p.Text; }
            }
            status.ForeColor = p.TextMuted;
        }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int dark = Palette.Current.IsDark ? 1 : 0; NativeMethods.DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)); } catch { }
        }
        protected override void OnFormClosed(FormClosedEventArgs e) { Palette.Changed -= PaletteChanged; base.OnFormClosed(e); }
    }
}
