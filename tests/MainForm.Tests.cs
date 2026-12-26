using System;
using System.Drawing;

// Invoked only by --self-test. Exercise the real edit control and layout without
// touching the desktop clipboard, starting the timer or sending input.
public sealed partial class MainForm {
    internal void RunUiChecks() {
        CreateControl();
        PerformLayout();
        ValidateUi();
        PasteText("sqlcmd -S example\nselect 1\ngo",true);
        if (!empty.Text.Contains("自动提交") || empty.Checked) throw new Exception("缺少末行提交确认");
        empty.Checked=true;
        PasteText("sqlcmd -S example\nselect 1\ngo\n",true);
        if (empty.Text.Contains("自动提交") || empty.Checked) throw new Exception("重复提交提示或旧确认未清除");
        string sample="    x\n\ty\n中文\n";
        PasteText("    x\r\n\ty\n中文\r",true);
        if (preview.Text!=sample || !countLabel.Text.StartsWith("4 行"))
            throw new Exception("预览混合换行或行数错误");
        int spaces=preview.GetPositionFromCharIndex(4).X-preview.GetPositionFromCharIndex(0).X;
        int tab=preview.GetPositionFromCharIndex(7).X-preview.GetPositionFromCharIndex(6).X;
        if (spaces==0 || Math.Abs(tab-spaces)>1) throw new Exception("缩进宽度不匹配");
        preview.InsertCode("",true);
        if (preview.TextLength!=0 || !preview.CanUndo) throw new Exception("清空后无法撤销");
        preview.Undo();
        if (preview.Text!=sample) throw new Exception("撤销后预览不一致");
        empty.Checked=true;
        PasteText("",true);
        if (empty.Checked || preview.Text!=sample) throw new Exception("剪贴板为空时没有保留原文或取消确认");
        empty.Checked=true;
        PasteText(new string('x',CodeEditor.PreviewLimit+1),true);
        if (empty.Checked || preview.Text!=sample) throw new Exception("超大粘贴保护失败");
        empty.Checked=true;
        preview.Select(0,1);
        PasteText("a",false);
        if (empty.Checked || preview.Text!="a"+sample.Substring(1)) throw new Exception("局部修改或重置确认失败");
        PasteText(new string('x',Limit+1),true);
        if (state.Text!="超过字符上限" || preview.TextLength!=Limit+1) throw new Exception("超限内容提示错误");
        PasteText(sample,true);
        Console.WriteLine("PASS: plain text, mixed newlines, four-space tab stops, undo, selection, confirmation and paste limits.");

        int layouts=0;
        foreach (int scale in new[] {96,120,144,168,192}) {
            ApplyDpi(scale,true);
            foreach (var logical in new[] { new Size(520,396),new Size(640,510),new Size(690,440),new Size(800,624) }) {
                ClientSize=new Size(Px(logical.Width),Px(logical.Height));
                PerformLayout();
                for (int i=0;i<4;i++) {
                    speed.SelectedIndex=i;
                    ShowReady();
                    ValidateLayout();
                    if (speedHint.GetPreferredSize(new Size(speedHint.Width,0)).Height>speedHint.Height)
                        throw new Exception("速度提示被裁切 "+scale+" DPI "+logical);
                }
                ShowCountdown(5);
                ValidateLayout();
                layouts++;
            }
        }
        if (timer.Enabled || plan!=null || hotKey) throw new Exception("界面自测不能开始输入");
        Console.WriteLine("PASS: "+layouts+" layout scenarios at 100-200% simulated scaling, all speed options and countdown.");
    }
}
