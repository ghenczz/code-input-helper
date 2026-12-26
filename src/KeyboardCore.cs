using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Drawing;
using System.Collections.Generic;

public static class CodeKeyboard {
    [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT {
        public ushort vk, scan;
        public uint flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Sequential)] public struct MOUSEINPUT {
        public int dx, dy;
        public uint data, flags, time;
        public UIntPtr extra;
    }
    [StructLayout(LayoutKind.Explicit)] public struct UNION {
        [FieldOffset(0)] public KEYBDINPUT key;
        [FieldOffset(0)] public MOUSEINPUT mouse;
    }
    [StructLayout(LayoutKind.Sequential)] public struct INPUT {
        public uint type;
        public UNION data;
    }
    [DllImport("user32.dll", SetLastError=true)] static extern uint SendInput(uint count, INPUT[] items, int size);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, System.Text.StringBuilder text, int count);
    public static bool Down(int key) { return (GetAsyncKeyState(key) & 0x8000) != 0; }
    public static bool IsSupportedTitle(string title) {
        return !String.IsNullOrEmpty(title) && System.Text.RegularExpressions.Regex.IsMatch(
            title,@"实操\s*\d+|SQL\s*Server|头歌|EduCoder",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
    }
    public static bool IsTarget(IntPtr hwnd) {
        string caption;
        return IsTarget(hwnd,out caption);
    }
    public static bool IsTarget(IntPtr hwnd,out string caption) {
        caption="";
        if (hwnd==IntPtr.Zero) return false;
        uint pid; GetWindowThreadProcessId(hwnd, out pid);
        try {
            string name;
            using (var process=Process.GetProcessById((int)pid)) name=process.ProcessName;
            var title = new System.Text.StringBuilder(1024);
            GetWindowText(hwnd, title, title.Capacity);
            caption = title.ToString();
            return name.Equals("chrome", StringComparison.OrdinalIgnoreCase)
                && IsSupportedTitle(caption);
        } catch { return false; }
    }
    public static INPUT[] Pair(ushort value, bool unicode) {
        var items = new INPUT[2];
        for(int i=0; i<2; i++) {
            items[i].type = 1;
            items[i].data.key.vk = unicode ? (ushort)0 : value;
            items[i].data.key.scan = unicode ? value : (ushort)0;
            bool extended = !unicode && (value==35 || value==36 || value==37 || value==46);
            items[i].data.key.flags = (unicode ? 4u : (extended ? 1u : 0u)) | (i==1 ? 2u : 0u);
        }
        return items;
    }
    public static void Send(ushort value, bool unicode) {
        INPUT[] items = Pair(value, unicode);
        if(SendInput(2, items, Marshal.SizeOf(typeof(INPUT))) != 2)
            throw new Exception("系统未接受键盘输入。请确认 Chrome 和本工具都以普通权限运行。");
    }
    public static void SendBatch(INPUT[] items) {
        if(SendInput((uint)items.Length, items, Marshal.SizeOf(typeof(INPUT))) != items.Length)
            throw new Exception("系统未接受完整输入，已停止。请核对网页后重新开始。");
    }
    public static void SelfTest() {
        int expected = IntPtr.Size == 8 ? 40 : 28;
        if(Marshal.SizeOf(typeof(INPUT)) != expected) throw new Exception("INPUT 布局错误");
        INPUT[] a = Pair('中', true), b = Pair(13, false);
        if(a[0].data.key.scan != '中' || a[0].data.key.flags != 4 || a[1].data.key.flags != 6
            || b[0].data.key.vk != 13 || b[1].data.key.flags != 2) throw new Exception("输入事件生成错误");
    }
}

public class InputStep {
    public CodeKeyboard.INPUT[] Keys;
    public int Delay;
    public int Count;
    public InputStep(int delay, int count, params CodeKeyboard.INPUT[][] parts) {
        var result=new List<CodeKeyboard.INPUT>();
        foreach(var part in parts) result.AddRange(part);
        Keys=result.ToArray(); Delay=delay; Count=count;
    }
}
public static class InputPlan {
    public const char Marker='\u25a1';
    static CodeKeyboard.INPUT[] K(ushort k) { return CodeKeyboard.Pair(k,false); }
    static CodeKeyboard.INPUT[] T(char c) { return CodeKeyboard.Pair(c,true); }
    static CodeKeyboard.INPUT[] Select(ushort key) {
        var shift=K(16); var move=K(key);
        return new CodeKeyboard.INPUT[] {shift[0],move[0],move[1],shift[1]};
    }
    public static string Normalize(string s) {
        return s.Replace("\r\n","\n").Replace('\r','\n').Replace("\t","    ");
    }
    static bool CanGroup(char c) { return char.IsLetterOrDigit(c) || c=='_'; }
    public const int TurboBatchLimit=192;
    static bool HasKey(InputStep step,ushort key) {
        foreach(var item in step.Keys)
            if((item.data.key.flags&4)==0 && item.data.key.vk==key) return true;
        return false;
    }
    static List<InputStep> BuildTurbo(string text) {
        // Preserve the exact existing event stream, including every Escape and
        // suffix correction; coalesce only waits within a source line.
        var source=Build(text,2);
        var output=new List<InputStep>();
        var buffer=new List<CodeKeyboard.INPUT>();
        int count=0;
        for(int i=0;i<source.Count;i++) {
            InputStep step=source[i];
            bool enter=HasKey(step,13), indent=HasKey(step,36);
            bool beforeEnter=i+1<source.Count && HasKey(source[i+1],13);
            bool boundary=i==0 || i>=source.Count-2 || enter || indent || beforeEnter;
            if(buffer.Count>0 && (boundary || buffer.Count+step.Keys.Length>TurboBatchLimit)) {
                output.Add(new InputStep(15,count,buffer.ToArray())); buffer.Clear();
            }
            if(boundary) {
                int delay=enter?45:(indent || beforeEnter?25:40);
                if(i==source.Count-1) delay=80;
                output.Add(new InputStep(delay,step.Count,step.Keys));
            } else { buffer.AddRange(step.Keys); }
            count=step.Count;
        }
        if(buffer.Count>0) output.Add(new InputStep(15,count,buffer.ToArray()));
        return output;
    }
    public static List<InputStep> Build(string text) { return Build(text,0); }
    public static List<InputStep> Build(string text, int speed) {
        if(speed<0 || speed>3) throw new ArgumentOutOfRangeException("speed");
        if(speed==3) return BuildTurbo(text);
        int before=speed==0?80:(speed==1?20:15);
        int after=speed==0?80:(speed==1?25:15);
        int typed=speed==0?90:(speed==1?35:20);
        int maxGroup=speed==0?1:(speed==1?8:16);
        var steps=new List<InputStep>();
        steps.Add(new InputStep(100,0,K(27),T(Marker),K(37)));
        int count=0;
        for(int i=0;i<text.Length;i++) {
            char c=text[i];
            if(c=='\n') {
                // Escape must be handled before Enter, otherwise Enter may accept a suggestion.
                steps.Add(new InputStep(speed==0?120:60,count,K(27)));
                steps.Add(new InputStep(speed==0?140:80,count,K(46),K(13)));
                // The new line belongs to this run. Select the auto-generated prefix,
                // replacing it with the temporary marker instead of using Backspace.
                count++;
                steps.Add(new InputStep(speed==0?100:60,count,K(27),Select(36),Select(36),T(Marker),K(37)));
            } else {
                steps.Add(new InputStep(before,count,K(27)));
                if(speed>0 && CanGroup(c)) {
                    // Letters/digits/underscores cannot create a bracket pair.
                    // Group these only; dismiss suggestions before each character.
                    var keys=new List<CodeKeyboard.INPUT>();
                    int taken=0;
                    do {
                        keys.AddRange(K(27)); keys.AddRange(T(text[i]));
                        count++; taken++;
                        if(taken>=maxGroup || i+1>=text.Length || !CanGroup(text[i+1])) break;
                        i++;
                    } while(true);
                    steps.Add(new InputStep(typed,count,keys.ToArray()));
                } else if(char.IsHighSurrogate(c) && i+1<text.Length && char.IsLowSurrogate(text[i+1])) {
                    steps.Add(new InputStep(typed,count,T(c),T(text[++i]))); count+=2;
                } else {
                    steps.Add(new InputStep(typed,count,T(c))); count++;
                }
                // Replace only the owned line suffix: marker plus any auto-inserted
                // closing bracket/quote. The source character remains to its left.
                steps.Add(new InputStep(after,count,K(27),Select(35),T(Marker),K(37)));
            }
        }
        steps.Add(new InputStep(120,count,K(27)));
        steps.Add(new InputStep(120,count,K(46)));
        return steps;
    }
}
