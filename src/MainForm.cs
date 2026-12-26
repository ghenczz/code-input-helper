using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

public sealed partial class MainForm : Form {
    const int Limit=20000;
    const int CountdownSeconds=5;
    const int StopId=0x421;
    const int WM_HOTKEY=0x0312;
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr window, int id);

    readonly Label title=LabelFor("代码输入助手",Ui.Ink,Ui.Canvas);
    readonly Label privacy=LabelFor("仅在本机运行",Ui.Muted,Ui.Canvas);
    readonly Label previewTitle=LabelFor("代码预览",Ui.Ink,Color.White);
    readonly Label countLabel=LabelFor("",Ui.Muted,Color.White);
    readonly Label placeholder=LabelFor("在这里输入代码，或按 Ctrl+V 粘贴",Ui.Muted,Color.White);
    readonly Label speedTitle=LabelFor("输入速度",Ui.Ink,Ui.Canvas);
    readonly Label speedHint=LabelFor("",Ui.Muted,Ui.Canvas);
    readonly Label state=LabelFor("",Ui.Ink,Color.White);
    readonly Label status=LabelFor("",Ui.Muted,Color.White);
    readonly AppButton help=new AppButton("GuideButton","使用说明",AppButton.Kind.Tool,Ui.Symbol.Help);
    readonly AppButton clear=new AppButton("ClearButton","清空",AppButton.Kind.Tool,null);
    readonly AppButton load=new AppButton("LoadButton","读取剪贴板",AppButton.Kind.Load,Ui.Symbol.Clipboard);
    readonly AppButton start=new AppButton("StartButton","5 秒后开始输入",AppButton.Kind.Start,Ui.Symbol.Play);
    readonly AppButton stop=new AppButton("StopButton","停止 F8",AppButton.Kind.Stop,Ui.Symbol.Stop);
    readonly CheckBox empty=new CheckBox {
        Text="我已核对内容和输入位置，知道终端换行会执行命令", Name="EmptyEditorConfirmation",
        Cursor=Cursors.Hand, ForeColor=Ui.Ink, BackColor=Ui.Canvas
    };
    readonly CodeEditor preview=new CodeEditor();
    readonly LineNumbers gutter;
    readonly SpeedPicker speed=new SpeedPicker();
    readonly ToolTip tips=new ToolTip();
    readonly Timer timer=new Timer();
    readonly Stopwatch clock=new Stopwatch();
    readonly List<Font> fonts=new List<Font>();
    List<InputStep> plan;
    string pending, targetTitle;
    bool terminal, identifiedTerminal, ticking;
    long resumeAt;
    int length, stepIndex, shiftWaitTicks, progress;
    bool countdown, hotKey, ready;
    IntPtr target;
    int dpi, toolbarBottom, footerTop;
    Rectangle editorBounds, logo;
    Color stateColor=Ui.Muted;

    static Label LabelFor(string text, Color ink, Color background) {
        return new Label { Text=text, TextAlign=ContentAlignment.MiddleLeft, ForeColor=ink,
            BackColor=background, UseMnemonic=false, AutoSize=false, TabStop=false };
    }

    public MainForm() {
        SuspendLayout();
        Text="代码输入助手 4.3.1 · 便携版";
        AutoScaleMode=AutoScaleMode.None;
        BackColor=Ui.Canvas; DoubleBuffered=true; ResizeRedraw=true;
        StartPosition=FormStartPosition.CenterScreen;
        try { Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch {}
        gutter=new LineNumbers(preview);
        help.BackColor=Ui.Canvas;
        countLabel.Name="CodeCount"; status.Name="Status"; state.Name="RunState";
        stop.Enabled=false;
        placeholder.Cursor=Cursors.IBeam;
        placeholder.Click+=delegate { preview.Focus(); };
        Controls.AddRange(new Control[] {
            title, privacy, help, previewTitle, countLabel, clear, load, placeholder, gutter, preview,
            speedTitle, speed, speedHint, empty, state, status, start, stop
        });
        load.TabIndex=0; preview.TabIndex=1; clear.TabIndex=2; speed.TabIndex=3;
        empty.TabIndex=4; start.TabIndex=5; stop.TabIndex=6; help.TabIndex=7;
        tips.SetToolTip(load,"用剪贴板中的纯文本替换预览，可按 Ctrl+Z 撤销");
        tips.SetToolTip(clear,"清空预览，可按 Ctrl+Z 撤销");
        tips.SetToolTip(start,"5 秒内切回 Chrome，点击空白的命令行或代码编辑区");
        tips.SetToolTip(stop,"按 F8 停止，倒计时期间也可取消");
        tips.SetToolTip(countLabel,"每个换行计 1 个字符，发送时制表符转为 4 个空格");
        tips.SetToolTip(previewTitle,"可编辑，Ctrl+V 粘贴，Ctrl+Z 撤销");
        help.Click+=delegate { OpenGuide(); };
        load.Click+=delegate { ReadClipboard(true); };
        preview.PasteRequested+=delegate { ReadClipboard(false); };
        clear.Click+=delegate { preview.InsertCode("",true); preview.Focus(); };
        preview.TextChanged+=delegate { CodeChanged(); };
        preview.GotFocus+=delegate { UpdatePlaceholder(); };
        preview.LostFocus+=delegate { UpdatePlaceholder(); };
        speed.SelectionChanged+=delegate { UpdateSpeedHint(); };
        empty.CheckedChanged+=delegate { if (plan==null) ShowReady(); };
        start.Click+=delegate { StartInput(); };
        stop.Click+=delegate { CancelInput(); };
        timer.Tick+=delegate { TickInput(); };
        ApplyDpi(DeviceDpi,true);
        ready=true;
        CodeChanged();
        ResumeLayout(true);
    }

    int Px(int logical) { return (int)Math.Round(logical*dpi/96.0); }
    Font MakeFont(int pixels, bool bold=false, string family="Microsoft YaHei UI") {
        var font=new Font(family,Px(pixels),bold ? FontStyle.Bold : FontStyle.Regular,GraphicsUnit.Pixel);
        fonts.Add(font);
        return font;
    }

    // All client coordinates use the same 96-DPI reference. Only the editor grows
    // vertically. The action row moves below the status text on narrow windows.
    void ApplyDpi(int value, bool initial) {
        SuspendLayout();
        dpi=value;
        var previous=fonts.ToArray();
        fonts.Clear();
        Font=MakeFont(14);
        var small=MakeFont(13);
        var strong=MakeFont(14,true);
        title.Font=MakeFont(21,true);
        countLabel.Font=privacy.Font=help.Font=speedHint.Font=status.Font=small;
        previewTitle.Font=speedTitle.Font=state.Font=start.Font=strong;
        preview.Font=MakeFont(16,false,"Consolas");
        gutter.Font=MakeFont(14,false,"Consolas");
        foreach (var f in previous) f.Dispose();
        var work=Screen.FromControl(this).WorkingArea;
        var desired=SizeFromClientSize(new Size(Px(800),Px(624)));
        var minimum=SizeFromClientSize(new Size(Px(520),Px(396)));
        MinimumSize=new Size(Math.Min(work.Width,minimum.Width),Math.Min(work.Height,minimum.Height));
        if (initial) {
            Size=new Size(Math.Min(work.Width-Px(20),desired.Width),Math.Min(work.Height-Px(20),desired.Height));
        }
        ResumeLayout(true);
        Invalidate(true);
    }

    protected override void OnDpiChanged(DpiChangedEventArgs e) {
        MinimumSize=Size.Empty;
        base.OnDpiChanged(e);
        ApplyDpi(e.DeviceDpiNew,false);
    }

    protected override void OnLayout(LayoutEventArgs e) {
        base.OnLayout(e);
        if (!ready || WindowState==FormWindowState.Minimized) return;
        int w=ClientSize.Width, h=ClientSize.Height;
        bool narrow=w<Px(690), compact=h<Px(510);
        int pad=Px(narrow || compact ? 16 : 24), right=w-pad;
        int top=Px(compact ? 51 : 72);
        int logoSize=Px(compact ? 30 : 36);
        logo=new Rectangle(pad,(top-logoSize)/2,logoSize,logoSize);
        title.SetBounds(logo.Right+Px(10),0,Px(170),top);
        help.SetBounds(right-Px(88),(top-Px(34))/2,Px(88),Px(34));
        privacy.SetBounds(help.Left-Px(112),0,Px(96),top);
        privacy.Visible=w>=Px(510);
        footerTop=h-Px(narrow ? (compact ? 104 : 120) : (compact ? 72 : 88));
        int editorEnd=footerTop-Px(compact ? 83 : 112);
        editorBounds=Rectangle.FromLTRB(pad,top,right,editorEnd);
        int toolbar=Px(compact ? 44 : 56);
        toolbarBottom=top+toolbar;
        previewTitle.SetBounds(pad+Px(15),top+1,Px(74),toolbar-1);
        int toolY=top+(toolbar-Px(32))/2;
        load.SetBounds(right-Px(138),toolY,Px(125),Px(32));
        clear.SetBounds(load.Left-Px(60),toolY,Px(52),Px(32));
        countLabel.SetBounds(previewTitle.Right,top+1,clear.Left-previewTitle.Right-Px(2),toolbar-1);
        int inset=Px(compact ? 8 : 13);
        int previewY=toolbarBottom+inset, previewHeight=editorEnd-inset-previewY;
        gutter.SetBounds(pad+Px(3),previewY,Px(43),previewHeight);
        int codeX=gutter.Right+Px(16);
        preview.SetBounds(codeX,previewY,right-Px(10)-codeX,previewHeight);
        placeholder.SetBounds(codeX+Px(2),previewY,preview.Width-Px(8),Px(22));
        int speedY=editorEnd+Px(compact ? 9 : 18);
        int speedHeight=Px(compact ? 33 : 37);
        speedTitle.SetBounds(pad,speedY,Px(77),speedHeight);
        int pickerWidth=Math.Min(Px(352),w-2*pad-Px(192));
        speed.SetBounds(speedTitle.Right,speedY,pickerWidth,speedHeight);
        int hintX=speed.Right+Px(14);
        speedHint.SetBounds(hintX,speedY,right-hintX,speedHeight);
        UpdateSpeedHint();
        empty.SetBounds(pad,speed.Bottom+Px(compact ? 3 : 9),Math.Min(right-pad,Px(410)),Px(32));
        int buttonHeight=Px(compact ? 37 : 42);
        int buttonY=narrow ? h-buttonHeight-Px(compact ? 9 : 14) : (footerTop+h-buttonHeight)/2;
        int stopWidth=narrow ? (right-pad-Px(10))/3 : Px(110);
        stop.SetBounds(right-stopWidth,buttonY,stopWidth,buttonHeight);
        int startX=narrow ? pad : stop.Left-Px(180);
        start.SetBounds(startX,buttonY,stop.Left-Px(10)-startX,buttonHeight);
        LayoutStatus();
        Invalidate();
    }

    void LayoutStatus() {
        bool narrow=ClientSize.Width<Px(690);
        int pad=editorBounds.Left;
        int textWidth=(narrow ? editorBounds.Right : start.Left-Px(14))-pad;
        int bottom=narrow ? start.Top : ClientSize.Height;
        int details=Math.Max(Px(22),status.GetPreferredSize(new Size(textWidth,0)).Height);
        int stateY=footerTop+(bottom-footerTop-Px(23)-details)/2;
        state.SetBounds(pad+Px(16),stateY,textWidth-Px(16),Px(23));
        status.SetBounds(pad,state.Bottom,textWidth,details);
    }

    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        if (!ready) return;
        var g=e.Graphics;
        Ui.Surface(g,logo,Px(9),Ui.Blue,Color.Empty);
        Ui.Icon(g,Ui.Symbol.Terminal,Color.White,logo.X+logo.Width/6,logo.Y+logo.Height/6,logo.Width*2/3);
        if (privacy.Visible) Ui.Icon(g,Ui.Symbol.Shield,Ui.Green,privacy.Left-Px(21),(privacy.Height-Px(16))/2,Px(16));
        Ui.Surface(g,editorBounds,Px(10),Color.White,preview.Focused ? Ui.Blue : Ui.Line);
        using (var line=new Pen(Ui.Line)) {
            g.DrawLine(line,editorBounds.Left+1,toolbarBottom,editorBounds.Right-2,toolbarBottom);
            g.DrawLine(line,gutter.Right+Px(8),toolbarBottom+1,gutter.Right+Px(8),editorBounds.Bottom-Px(4));
            g.FillRectangle(Brushes.White,0,footerTop,ClientSize.Width,ClientSize.Height-footerTop);
            g.DrawLine(line,0,footerTop,ClientSize.Width,footerTop);
        }
        using (var b=new SolidBrush(stateColor)) {
            if (progress>0) g.FillRectangle(b,0,footerTop,ClientSize.Width*progress/1000,Px(3));
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.FillEllipse(b,status.Left,state.Top+(state.Height-Px(8))/2,Px(8),Px(8));
        }
    }

    void UpdateSpeedHint() {
        string[] hints={ "逐字输入，适合响应较慢的网页", "分批输入字母、数字和下划线", "增大输入批次，留意漏字", "实验档，建议先试一小段" };
        string[] shortHints={ "逐字输入", "小批量输入", "大批量输入", "实验档，先试短段" };
        int index=speed.SelectedIndex;
        if (index<0) return;
        speedHint.Text=speedHint.Width<Px(202) ? shortHints[index] : hints[index];
        if (speedHint.Width<Px(123) && index==3) speedHint.Text="实验档";
        tips.SetToolTip(speedHint,hints[index]);
    }

    void UpdatePlaceholder() {
        placeholder.Visible=preview.TextLength==0 && !preview.Focused;
        Invalidate(editorBounds);
    }

    void CodeChanged() {
        int count=preview.TextLength;
        int lines=count==0 ? 0 : preview.GetLineFromCharIndex(count)+1;
        countLabel.Text=lines+" 行    "+count.ToString("N0")+" / 20,000 字符";
        countLabel.ForeColor=count>Limit ? Ui.Red : Ui.Muted;
        UpdatePlaceholder();
        if (plan!=null) return;
        empty.Checked=false;
        empty.Text=TerminalPlan.NeedsFinalGo(preview.Text)
            ? "我已核对命令，同意执行并自动提交最后的 GO"
            : "我已核对内容和输入位置，知道终端换行会执行命令";
        clear.Enabled=count!=0;
        progress=0;
        ShowReady();
    }

    void ShowStatus(string caption, string message, Color color) {
        state.Text=caption;
        if (status.Text!=message) {
            status.Text=message;
            if (ready && start.Width>0 && editorBounds.Width>0) LayoutStatus();
        }
        stateColor=color;
        Invalidate(new Rectangle(0,footerTop,ClientSize.Width,ClientSize.Height-footerTop));
    }

    void ShowReady() {
        if (preview.TextLength>Limit)
            ShowStatus("超过字符上限","单次最多 20,000 个字符，请缩短代码后重试。",Ui.Red);
        else if (preview.TextLength==0)
            ShowStatus("等待添加代码","支持 Chrome 中的头歌、实操和 SQL Server 页面。",Ui.Muted);
        else if (TerminalPlan.StartsWithSqlcmd(preview.Text))
            ShowStatus(empty.Checked ? "准备输入命令" : "已识别 sqlcmd","请确认每行命令，再点击 Chrome 中的空白命令行。",Ui.Blue);
        else if (!empty.Checked)
            ShowStatus("请检查代码","确认内容和目标输入区无误后，勾选上方选项。",Ui.Blue);
        else
            ShowStatus("可以开始了","启动后切回 Chrome，在 5 秒内点击空白输入区。",Ui.Green);
    }

    void ReadClipboard(bool replaceAll) {
        if (plan!=null) return;
        try {
            PasteText(Clipboard.GetText(TextDataFormat.UnicodeText),replaceAll);
        } catch (ExternalException) {
            progress=0;
            empty.Checked=false;
            ShowStatus("剪贴板忙","请稍后重新读取，或直接在预览中粘贴代码。",Ui.Red);
        }
    }

    void PasteText(string text, bool replaceAll) {
        progress=0;
        empty.Checked=false;
        if (String.IsNullOrEmpty(text)) {
            ShowStatus("剪贴板中没有文本","请先复制代码，预览内容已保留。",Ui.Red);
            return;
        }
        // Leave room to edit a slightly over-limit paste, but don't build an
        // unbounded RichEdit undo record for a large file copied by mistake.
        int keep=replaceAll ? 0 : preview.TextLength-preview.SelectionLength;
        if (text.Length>CodeEditor.PreviewLimit-keep) {
            ShowStatus("剪贴板内容过长","请将代码缩短至 20,000 个字符以内，原预览已保留。",Ui.Red);
            return;
        }
        preview.InsertCode(text,replaceAll);
        ShowReady();
        preview.Focus();
    }

    void OpenGuide() {
        string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"先看这里-使用说明.txt");
        try {
            if (File.Exists(path)) Process.Start(new ProcessStartInfo(path){UseShellExecute=true});
            else MessageBox.Show(this,"读取并检查代码，勾选确认后开始。\r\n5 秒内切回 Chrome，点击空白命令行或空白代码编辑区。\r\n终端里的换行会执行命令，按 F8 可停止后续输入。","使用说明");
        } catch (Exception ex) { AppLog.Record(ex); ShowStatus("无法打开说明","请到程序目录打开「先看这里-使用说明.txt」。",Ui.Red); }
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
        if (plan!=null && (keyData==Keys.Escape || keyData==Keys.F8)) { CancelInput(); return true; }
        if (plan==null && keyData==(Keys.Control|Keys.V)) { ReadClipboard(false); return true; }
        if (plan==null && keyData==(Keys.Control|Keys.Z) && preview.CanUndo) {
            preview.Focus(); preview.Undo(); return true;
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    protected override void WndProc(ref Message m) {
        if (m.Msg==WM_HOTKEY && m.WParam.ToInt32()==StopId) {
            if (plan!=null) CancelInput();
            return;
        }
        base.WndProc(ref m);
    }

    void ReleaseStopKey() {
        if (hotKey && IsHandleCreated) UnregisterHotKey(Handle,StopId);
        hotKey=false;
    }

    void StartInput() {
        if (plan!=null) return;
        try {
            if (preview.TextLength>Limit) { ShowReady(); return; }
            string text=InputPlan.Normalize(preview.Text);
            if (String.IsNullOrWhiteSpace(text)) {
                ShowStatus("还没有代码","请先读取剪贴板或在预览中输入代码。",Ui.Red);
                preview.Focus();
                return;
            }
            if (!empty.Checked) {
                ShowStatus("请先勾选确认","请先核对代码和输入位置，再勾选上方选项。",Ui.Red);
                empty.Focus();
                return;
            }
            foreach (char c in text) {
                if ((char.IsControl(c) && c!='\n') || c=='\u2028' || c=='\u2029') {
                    ShowStatus("代码中含有控制字符","请清理异常字符后重试。",Ui.Red);
                    return;
                }
            }
            // The destination is only known after switching back to Chrome.
            pending=TerminalPlan.Prepare(text,empty.Checked);
            resumeAt=0;
            plan=new List<InputStep>();
            terminal=identifiedTerminal=false;
            length=pending.Length;
            progress=stepIndex=shiftWaitTicks=0;
            countdown=true;
            preview.ReadOnly=true;
            stop.Enabled=true;
            start.Enabled=load.Enabled=clear.Enabled=empty.Enabled=speed.Enabled=help.Enabled=false;
            // Catch even a short tap between batches. Keep polling as a fallback
            // for desktops where another application already owns F8.
            hotKey=RegisterHotKey(Handle,StopId,0x4000,(uint)Keys.F8);
            ShowCountdown(CountdownSeconds);
            clock.Restart();
            timer.Interval=40;
            timer.Start();
        } catch (Exception ex) {
            AppLog.Record(ex);
            Finish("无法开始","请检查预览内容并重试。",Ui.Red);
        }
    }

    void ShowCountdown(int seconds) {
        ShowStatus("还有 "+seconds+" 秒开始输入", "切回 Chrome，点击空白输入区。"+(hotKey ? "按" : "按住")+" F8 取消。",Ui.Blue);
    }

    void CancelInput() {
        if (plan==null) return;
        if (stepIndex==0) Finish("已取消","尚未发送任何按键。",Ui.Muted);
        else Finish("已停止",terminal ? "请核对终端，已执行的命令无法撤回。" : "可能留有临时标记 □，请清空编辑区后重试。",Ui.Red);
    }

    void Finish(string caption, string message, Color color) {
        timer.Stop();
        clock.Stop();
        ReleaseStopKey();
        plan=null;
        pending=targetTitle=null;
        countdown=false;
        preview.ReadOnly=false;
        load.Enabled=start.Enabled=empty.Enabled=speed.Enabled=help.Enabled=true;
        clear.Enabled=preview.TextLength>0;
        stop.Enabled=false;
        empty.Checked=false;
        ShowStatus(caption,message,color);
    }

    void TickInput() {
        // A focus query may pump messages. Never send the same batch twice.
        if (plan==null || ticking) return;
        ticking=true;
        try {
            if (CodeKeyboard.Down((int)Keys.F8)) { CancelInput(); return; }
            if (countdown) {
                if (clock.Elapsed.TotalSeconds>CountdownSeconds+2) {
                    Finish("倒计时已过期","尚未发送按键，请检查网页后重新开始。",Ui.Muted);
                    return;
                }
                int seconds=CountdownSeconds-(int)clock.Elapsed.TotalSeconds;
                if (seconds>0) { ShowCountdown(seconds); return; }
                target=CodeKeyboard.GetForegroundWindow();
                countdown=false;
                clock.Restart();
            }
            string caption;
            if (!CodeKeyboard.IsTarget(target,out caption) || CodeKeyboard.GetForegroundWindow()!=target ||
                (terminal && targetTitle!=caption)) {
                if (stepIndex==0)
                    Finish("未识别到目标网页","请在倒计时结束前切到 Chrome 实操、SQL Server 或头歌页面。",Ui.Red);
                else Finish("目标窗口已改变，输入停止","请检查网页中已输入的内容。",Ui.Red);
                return;
            }
            if (pending!=null) {
                TargetFocus.Kind focus=TargetFocus.Read();
                if (plan==null) return;
                if (focus==TargetFocus.Kind.BrowserBar) {
                    Finish("光标位置不对","请点击网页里的命令行或代码编辑区。",Ui.Red);
                    return;
                }
                targetTitle=caption;
                identifiedTerminal=focus==TargetFocus.Kind.Terminal;
                terminal=TerminalPlan.UsePlainText(pending,focus);
                plan=terminal ? TerminalPlan.Build(pending,speed.SelectedIndex) : InputPlan.Build(pending,speed.SelectedIndex);
                pending=null;
                clock.Restart();
            }
            if (resumeAt>clock.ElapsedMilliseconds) return;
            InputStep step=plan[stepIndex];
            if (terminal && (resumeAt!=0 || step.Keys[0].data.key.vk==13)) {
                TargetFocus.Kind focus=TargetFocus.Read();
                if (plan==null) return;
                if (focus==TargetFocus.Kind.BrowserBar || (identifiedTerminal && focus!=TargetFocus.Kind.Terminal)) {
                    Finish("输入位置已改变","已停止，未继续发送。",Ui.Red);
                    return;
                }
                resumeAt=0;
            }
            if (CodeKeyboard.Down((int)Keys.F8)) { CancelInput(); return; }
            if (CodeKeyboard.GetForegroundWindow()!=target) {
                Finish("目标窗口已改变，输入停止","请检查网页中已输入的内容。",Ui.Red);
                return;
            }
            if (speed.SelectedIndex==3 && CodeKeyboard.Down(16)) {
                if (++shiftWaitTicks>20) { Finish("Shift 持续按下，输入停止","请松开按键并检查网页。",Ui.Red); return; }
                timer.Interval=20; return;
            }
            shiftWaitTicks=0;
            if (CodeKeyboard.Down(17) || CodeKeyboard.Down(18) || CodeKeyboard.Down(16) ||
                CodeKeyboard.Down(91) || CodeKeyboard.Down(92) || CodeKeyboard.Down(1) || CodeKeyboard.Down(2)) {
                Finish("检测到键鼠操作，输入停止","请核对已输入的内容。",Ui.Red);
                return;
            }
            CodeKeyboard.SendBatch(step.Keys);
            stepIndex++;
            string time=clock.Elapsed.TotalSeconds.ToString("0.0")+" 秒";
            if (stepIndex==plan.Count) {
                progress=1000;
                string result=step.Keys[0].data.key.vk==13 ? "已发送回车，请等终端出现新提示符并核对结果。" : "最后一行未回车，请核对后自行提交。";
                Finish("发送完成，用时 "+time,terminal ? result : "请核对网页中的换行、缩进和括号，再自行评测。",Ui.Green);
                return;
            }
            progress=Math.Min(999,(int)(1000L*step.Count/length));
            if (terminal && step.Delay>=1000) {
                resumeAt=clock.ElapsedMilliseconds+step.Delay;
                timer.Interval=50;
                ShowStatus("等待数据库响应  "+(progress/10)+"%","稍后自动继续。若终端报错，请按 F8 停止。",Ui.Blue);
                return;
            }
            timer.Interval=step.Delay;
            ShowStatus((terminal ? "命令行输入  " : "正在输入  ")+(progress/10)+"%     "+time,
                "已处理 "+step.Count+" / "+length+" 字符，"+(hotKey ? "按" : "按住")+" F8 停止。",Ui.Blue);
        } catch (Exception ex) {
            AppLog.Record(ex);
            Finish("输入中断","请核对网页，并确认 Chrome 和助手均以普通权限运行。",Ui.Red);
        } finally {
            ticking=false;
        }
    }

    protected override void Dispose(bool disposing) {
        if (disposing) {
            timer.Stop(); timer.Dispose(); ReleaseStopKey();
            tips.Dispose(); plan=null;
        }
        base.Dispose(disposing);
        if (disposing) {
            foreach (var font in fonts) font.Dispose();
            fonts.Clear();
        }
    }

    public void ValidateUi() {
        if (speed.Controls.Count!=4 || speed.SelectedIndex!=3) throw new Exception("速度档位初始化错误");
        if (!start.Enabled || stop.Enabled || empty.Checked || clear.Enabled) throw new Exception("初始输入状态错误");
        if (plan!=null || timer.Enabled || hotKey) throw new Exception("启动时不应自动输入");
        if (start.Text!="5 秒后开始输入" || load.Text!="读取剪贴板" || stop.Text!="停止 F8") throw new Exception("按钮文字初始化错误");
        ValidateLayout();
    }

    internal void ValidateLayout() {
        if (preview.Width<Px(300) || preview.Height<Px(60)) throw new Exception("预览空间不足");
        foreach (Control c in Controls) {
            if (!ClientRectangle.Contains(c.Bounds)) throw new Exception("控件超出窗口 "+c.Name+" "+c.Bounds);
        }
        foreach (Control b in new Control[] { load,clear,help,start,stop,
            speed.Controls[0],speed.Controls[1],speed.Controls[2],speed.Controls[3] }) {
            var size=TextRenderer.MeasureText(b.Text,b.Font,Size.Empty,Ui.TextFlags);
            int extra=b==clear ? Px(12) : Px(24);
            if (!b.Parent.ClientRectangle.Contains(b.Bounds) || size.Height>b.Height || size.Width+extra>b.Width)
                throw new Exception("控件文字空间不足 "+b.Text+" "+b.Bounds);
        }
        if (state.Top<footerTop || status.Bottom>ClientSize.Height || status.Bounds.IntersectsWith(start.Bounds) ||
            preview.Bottom>editorBounds.Bottom || speed.Bottom>empty.Top || empty.Bottom>footerTop)
            throw new Exception("控件布局重叠");
    }
}
