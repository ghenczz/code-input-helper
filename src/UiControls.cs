using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Ui {
    public static readonly Color Canvas = Color.FromArgb(244, 247, 251);
    public static readonly Color Ink = Color.FromArgb(25, 40, 64);
    public static readonly Color Muted = Color.FromArgb(83, 101, 126);
    public static readonly Color Line = Color.FromArgb(210, 220, 233);
    public static readonly Color Blue = Color.FromArgb(32, 89, 218);
    public static readonly Color Tint = Color.FromArgb(231, 240, 255);
    public static readonly Color Red = Color.FromArgb(186, 50, 56);
    public static readonly Color Green = Color.FromArgb(12, 123, 89);
    public const TextFormatFlags TextFlags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding |
        TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

    public static void Surface(Graphics g, Rectangle rect, float radius, Color fill, Color border) {
        if (rect.Width < 2 || rect.Height < 2) return;
        var old = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float d = Math.Min(Math.Min(rect.Width-1, rect.Height-1), radius*2);
        using (var path = new GraphicsPath()) {
            path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
            path.AddArc(rect.Right-1-d, rect.Top, d, d, 270, 90);
            path.AddArc(rect.Right-1-d, rect.Bottom-1-d, d, d, 0, 90);
            path.AddArc(rect.Left, rect.Bottom-1-d, d, d, 90, 90);
            path.CloseFigure();
            using (var b = new SolidBrush(fill)) g.FillPath(b, path);
            if (border != Color.Empty) using (var p = new Pen(border)) g.DrawPath(p, path);
        }
        g.SmoothingMode = old;
    }

    public enum Symbol { Terminal, Clipboard, Play, Stop, Help, Check, Shield }

    // Icons are drawn in a common 20-unit coordinate system, including at fractional DPI.
    public static void Icon(Graphics g, Symbol symbol, Color color, int x, int y, int size) {
        var state = g.Save();
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(x, y);
        g.ScaleTransform(size/20f, size/20f);
        using (var pen = new Pen(color, 1.7f) { StartCap=LineCap.Round, EndCap=LineCap.Round, LineJoin=LineJoin.Round })
        using (var brush = new SolidBrush(color)) {
            switch (symbol) {
                case Symbol.Terminal:
                    g.DrawLines(pen, new[] { new Point(3,4), new Point(9,10), new Point(3,16) });
                    g.DrawLine(pen, 10,16,17,16);
                    break;
                case Symbol.Clipboard:
                    g.DrawLines(pen, new[] { new Point(6,4), new Point(3,4), new Point(3,18), new Point(17,18), new Point(17,4), new Point(14,4) });
                    g.DrawRectangle(pen, 7,2,6,4);
                    g.DrawLine(pen, 7,10,13,10);
                    g.DrawLine(pen, 7,14,11,14);
                    break;
                case Symbol.Play:
                    g.FillPolygon(brush, new[] { new Point(4,2), new Point(18,10), new Point(4,18) });
                    break;
                case Symbol.Stop:
                    g.FillRectangle(brush, 3,3,14,14);
                    break;
                case Symbol.Check:
                    pen.Width=2.2f;
                    g.DrawLines(pen, new[] { new Point(3,10), new Point(8,15), new Point(17,5) });
                    break;
                case Symbol.Help:
                    g.DrawEllipse(pen, 1.5f,1.5f,17,17);
                    g.DrawBezier(pen, 7,8,7,4,13,4,13,8);
                    g.DrawBezier(pen, 13,8,13,10,10,10,10,12);
                    g.FillEllipse(brush, 9,14,2,2);
                    break;
                case Symbol.Shield:
                    g.DrawLines(pen, new[] { new Point(2,4), new Point(10,1), new Point(18,4), new Point(18,9) });
                    g.DrawBezier(pen, 18,9,18,14,13,17,10,19);
                    g.DrawBezier(pen, 10,19,7,17,2,14,2,9);
                    g.DrawLine(pen, 2,9,2,4);
                    g.DrawLines(pen, new[] { new Point(6,10), new Point(9,13), new Point(14,7) });
                    break;
            }
        }
        g.Restore(state);
    }

    public static void Caption(Control c, Graphics g, Color color, Symbol? icon, bool focus) {
        int size = (int)Math.Round(c.Font.Size * 1.18);
        int gap = icon.HasValue ? size + size/3 : 0;
        int width = TextRenderer.MeasureText(g, c.Text, c.Font, Size.Empty, TextFlags).Width;
        int x = (c.ClientSize.Width - width - gap)/2;
        if (icon.HasValue) Icon(g, icon.Value, color, x, (c.Height-size)/2, size);
        TextRenderer.DrawText(g, c.Text, c.Font, new Rectangle(x+gap, 0, width+2, c.Height), color, TextFlags);
        if (focus) ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(c.ClientRectangle,-4,-4), color, c.BackColor);
    }
}

internal sealed class AppButton : Button {
    internal enum Kind { Tool, Load, Start, Stop }
    readonly Kind kind;
    readonly Ui.Symbol? symbol;
    bool over, pressed;

    internal AppButton(string name, string text, Kind kind, Ui.Symbol? symbol) {
        Name=name; Text=text; this.kind=kind; this.symbol=symbol;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        Cursor=Cursors.Hand;
        BackColor=Color.White;
    }
    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); over=true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); over=false; Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); pressed=e.Button==MouseButtons.Left; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed=false; Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); pressed=over=false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;
        g.Clear(BackColor);
        bool hover=Enabled && over;
        Color fill=hover ? Ui.Tint : BackColor, ink=hover ? Ui.Blue : Ui.Muted, border=Color.Empty;
        if (kind==Kind.Start) {
            fill=pressed ? Color.FromArgb(17,59,162) : hover ? Color.FromArgb(25,74,192) : Ui.Blue;
            ink=Color.White;
        } else if (kind==Kind.Load) {
            fill=hover ? Ui.Tint : Color.FromArgb(247,250,255);
            ink=Ui.Blue; border=hover ? Ui.Blue : Color.FromArgb(179,202,247);
        } else if (kind==Kind.Stop) {
            fill=hover ? Color.FromArgb(255,236,235) : Color.White;
            ink=Ui.Red; border=Ui.Red;
        }
        if (!Enabled) {
            fill=kind==Kind.Tool ? BackColor : Ui.Canvas;
            ink=Color.FromArgb(134,147,165);
            if (kind!=Kind.Tool) border=Ui.Line;
        }
        if (fill!=BackColor || border!=Color.Empty) Ui.Surface(g, ClientRectangle, Font.Size*.46f, fill, border);
        Ui.Caption(this,g,ink,symbol,Focused && ShowFocusCues);
    }
}

internal sealed class SpeedOption : RadioButton {
    internal SpeedOption(string caption) {
        Text=caption; Appearance=Appearance.Button; FlatStyle=FlatStyle.Flat;
        SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor=Cursors.Hand;
    }
    protected override void OnPaint(PaintEventArgs e) {
        Graphics g=e.Graphics;
        g.Clear(Parent.BackColor);
        bool hover=Enabled && ClientRectangle.Contains(PointToClient(MousePosition));
        Color ink=!Enabled ? Ui.Muted : (Checked || hover) ? Ui.Blue : Ui.Ink;
        Color border=Checked ? (Enabled ? Ui.Blue : Ui.Muted) : hover ? Ui.Blue : Ui.Line;
        Ui.Surface(g,ClientRectangle,Font.Size*.44f,Checked ? Ui.Tint : Color.White,border);
        Ui.Caption(this,g,ink,Checked ? (Ui.Symbol?)Ui.Symbol.Check : null,Focused && ShowFocusCues);
    }
}

internal sealed class SpeedPicker : Panel {
    readonly SpeedOption[] options = { new SpeedOption("稳妥"), new SpeedOption("快速"), new SpeedOption("极速"), new SpeedOption("极限") };
    public event EventHandler SelectionChanged;
    public int SelectedIndex {
        get { return Array.FindIndex(options, delegate(SpeedOption item) { return item.Checked; }); }
        set { options[value].Checked=true; }
    }
    internal SpeedPicker() {
        Name="SpeedSelector"; AccessibleName="输入速度"; TabStop=false;
        for (int i=0;i<options.Length;i++) {
            var option=options[i];
            option.TabIndex=i;
            option.CheckedChanged+=delegate {
                if (option.Checked && SelectionChanged!=null) SelectionChanged(this,EventArgs.Empty);
            };
            Controls.Add(option);
        }
        SelectedIndex=3;
    }
    protected override void OnLayout(LayoutEventArgs e) {
        base.OnLayout(e);
        if (options==null) return;
        int gap=(int)Math.Round(Font.Size*.42);
        for (int i=0;i<options.Length;i++) {
            int x=(Width+gap)*i/options.Length;
            int right=(Width+gap)*(i+1)/options.Length-gap;
            options[i].SetBounds(x,0,right-x,Height);
        }
    }
}

// RichEdit uses one character per newline. Always paste as plain text, even from
// formatted browser pages. EM_REPLACESEL with wParam=1 keeps Clear/Load undoable.
internal sealed class CodeEditor : RichTextBox {
    internal const int PreviewLimit=100000;
    const int WM_PASTE=0x302, EM_REPLACESEL=0xC2;
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr param, string text);
    internal event EventHandler PasteRequested;

    internal CodeEditor() {
        Name="CodePreview"; AccessibleName="代码预览";
        BorderStyle=BorderStyle.None; WordWrap=false; Multiline=true;
        ScrollBars=RichTextBoxScrollBars.Both;
        DetectUrls=false; EnableAutoDragDrop=false; AllowDrop=false;
        BackColor=Color.White; ForeColor=Ui.Ink;
        AcceptsTab=true; MaxLength=PreviewLimit;
        ContextMenuStrip=CreateEditMenu();
    }
    ContextMenuStrip CreateEditMenu() {
        var menu=new ContextMenuStrip { ShowImageMargin=false };
        var undo=new ToolStripMenuItem("撤销",null,delegate { Undo(); }) { ShortcutKeyDisplayString="Ctrl+Z" };
        var redo=new ToolStripMenuItem("重做",null,delegate { Redo(); }) { ShortcutKeyDisplayString="Ctrl+Y" };
        var cut=new ToolStripMenuItem("剪切",null,delegate { Cut(); }) { ShortcutKeyDisplayString="Ctrl+X" };
        var copy=new ToolStripMenuItem("复制",null,delegate { Copy(); }) { ShortcutKeyDisplayString="Ctrl+C" };
        var paste=new ToolStripMenuItem("粘贴",null,delegate { PasteCode(); }) { ShortcutKeyDisplayString="Ctrl+V" };
        var all=new ToolStripMenuItem("全选",null,delegate { SelectAll(); }) { ShortcutKeyDisplayString="Ctrl+A" };
        menu.Items.AddRange(new ToolStripItem[] { undo,redo,new ToolStripSeparator(),cut,copy,paste,new ToolStripSeparator(),all });
        menu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e) {
            if (ReadOnly) { e.Cancel=true; return; }
            undo.Enabled=CanUndo; redo.Enabled=CanRedo;
            cut.Enabled=copy.Enabled=SelectionLength>0;
            all.Enabled=TextLength>0;
        };
        return menu;
    }
    protected override void Dispose(bool disposing) {
        if (disposing && ContextMenuStrip!=null) ContextMenuStrip.Dispose();
        base.Dispose(disposing);
    }
    protected override void OnHandleCreated(EventArgs e) {
        base.OnHandleCreated(e);
        if (TextLength!=0) return;
        using (Graphics g=CreateGraphics()) {
            int width=TextRenderer.MeasureText(g,"    ",Font,Size.Empty,Ui.TextFlags).Width;
            var tabs=new int[32];
            for (int i=0;i<tabs.Length;i++) tabs[i]=(i+1)*width;
            SelectionTabs=tabs;
            ClearUndo();
        }
    }
    internal void InsertCode(string text, bool replaceAll) {
        if (ReadOnly) return;
        if (replaceAll) SelectAll();
        string input=text.Replace("\r\n","\n").Replace('\r','\n');
        SendMessage(Handle,EM_REPLACESEL,new IntPtr(1),input.Replace('\n','\r'));
        if (replaceAll) { Select(0,0); ScrollToCaret(); }
    }
    void PasteCode() {
        if (!ReadOnly && PasteRequested!=null) PasteRequested(this,EventArgs.Empty);
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg==WM_PASTE) { PasteCode(); return; }
        base.WndProc(ref m);
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (keyData==(Keys.Control|Keys.V) || keyData==(Keys.Control|Keys.Shift|Keys.V) ||
            keyData==(Keys.Shift|Keys.Insert)) { PasteCode(); return true; }
        return base.ProcessCmdKey(ref msg,keyData);
    }
}

internal sealed class LineNumbers : Control {
    readonly CodeEditor editor;
    internal LineNumbers(CodeEditor editor) {
        this.editor=editor;
        Name="LineNumbers"; TabStop=false; BackColor=Color.White;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw,true);
        editor.VScroll+=delegate { Invalidate(); };
        editor.SelectionChanged+=delegate { Invalidate(); };
        editor.TextChanged+=delegate { Invalidate(); };
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!editor.IsHandleCreated) return;
        int first=editor.GetLineFromCharIndex(editor.GetCharIndexFromPosition(Point.Empty));
        int last=editor.GetLineFromCharIndex(editor.TextLength);
        int active=editor.GetLineFromCharIndex(editor.SelectionStart);
        for (int n=first;n<=last;n++) {
            int index=editor.GetFirstCharIndexFromLine(n);
            if (index<0) break;
            int y=editor.GetPositionFromCharIndex(index).Y;
            if (y>=Height) break;
            int next=n==last ? -1 : editor.GetFirstCharIndexFromLine(n+1);
            int lineHeight=next<0 ? (int)(editor.Font.Height*editor.ZoomFactor) :
                editor.GetPositionFromCharIndex(next).Y-y;
            var rect=new Rectangle(0,y,Width,lineHeight);
            TextRenderer.DrawText(e.Graphics,(n+1).ToString(),Font,rect,
                n==active ? Ui.Blue : Ui.Muted,Ui.TextFlags | TextFormatFlags.Right);
        }
    }
}
