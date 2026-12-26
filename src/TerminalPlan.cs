using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Automation;

// In a web terminal Shift+End and Delete become escape sequences. Keep
// the original Unicode text path but do not perform any editor corrections.
internal static class TerminalPlan {
    internal static bool StartsWithSqlcmd(string text) {
        string first=text.TrimStart();
        const string name="sqlcmd";
        return first.StartsWith(name,StringComparison.OrdinalIgnoreCase)
            && (first.Length==name.Length || Char.IsWhiteSpace(first[name.Length]));
    }

    internal static bool UsePlainText(string text, TargetFocus.Kind focus) {
        // Some Chrome versions report just a generic text area for xterm.
        return focus==TargetFocus.Kind.Terminal || StartsWithSqlcmd(text);
    }

    internal static bool NeedsFinalGo(string text) {
        if (!StartsWithSqlcmd(text)) return false;
        int newline=Math.Max(text.LastIndexOf('\n'),text.LastIndexOf('\r'));
        return newline>=0 && text.Substring(newline+1).Trim().Equals("go",StringComparison.OrdinalIgnoreCase);
    }

    // Only complete a separate GO in an explicitly confirmed sqlcmd script.
    // Never submit the last line of an arbitrary shell command.
    internal static string Prepare(string text,bool confirmed) {
        return confirmed && NeedsFinalGo(text) ? text+"\n" : text;
    }

    static readonly Regex databaseChange=new Regex(@"^\s*(?:create|drop|alter|restore)\s+database\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static List<InputStep> Build(string normalized,int speed) {
        if (speed<0 || speed>3) throw new ArgumentOutOfRangeException("speed");
        int batch=new[] {1,3,6,10}[speed];
        int delay=new[] {70,40,25,20}[speed];
        var steps=new List<InputStep>();
        int i=0,lineStart=0;
        bool slowBatch=false;
        while (i<normalized.Length) {
            if (normalized[i]=='\n') {
                string line=normalized.Substring(lineStart,i-lineStart).Trim();
                // The database server may still be creating its files while
                // the terminal echoes keystrokes but sqlcmd isn't reading yet.
                if (databaseChange.IsMatch(line)) slowBatch=true;
                int pause=StartsWithSqlcmd(line) ? 2200 : 140;
                if (line.Equals("go",StringComparison.OrdinalIgnoreCase)) {
                    pause=slowBatch ? 4000 : 1250;
                    slowBatch=false;
                }
                lineStart=++i;
                steps.Add(new InputStep(pause,i,CodeKeyboard.Pair(13,false)));
                continue;
            }
            var buffer=new List<CodeKeyboard.INPUT>();
            for (int n=0;n<batch && i<normalized.Length && normalized[i]!='\n';n++) {
                char c=normalized[i++];
                if (Char.IsControl(c) || c=='\u2028' || c=='\u2029')
                    throw new ArgumentException("不支持的终端控制字符");
                buffer.AddRange(CodeKeyboard.Pair(c,true));
                if (Char.IsHighSurrogate(c) && i<normalized.Length && Char.IsLowSurrogate(normalized[i]))
                    buffer.AddRange(CodeKeyboard.Pair(normalized[i++],true));
            }
            steps.Add(new InputStep(delay,i,buffer.ToArray()));
        }
        return steps;
    }
}

// Inspect only the label and class of the focused control, never its value.
internal static class TargetFocus {
    internal enum Kind { Unknown, Other, Terminal, BrowserBar }

    internal static Kind Classify(string name,string className) {
        string text=(name??"").Trim();
        string css=className??"";
        if (css.IndexOf("Omnibox",StringComparison.OrdinalIgnoreCase)>=0 ||
            text.Contains("地址栏") || text.Contains("地址和搜索栏") ||
            text.Equals("Address and search bar",StringComparison.OrdinalIgnoreCase))
            return Kind.BrowserBar;
        if (text.Equals("Terminal input",StringComparison.OrdinalIgnoreCase) ||
            text=="终端输入" || text=="终端输入框" || text=="命令行终端" ||
            css.IndexOf("xterm-helper-textarea",StringComparison.OrdinalIgnoreCase)>=0)
            return Kind.Terminal;
        return Kind.Other;
    }

    internal static Kind Read() {
        try {
            AutomationElement element=AutomationElement.FocusedElement;
            if (element==null) return Kind.Unknown;
            var current=element.Current;
            if (current.IsPassword) return Kind.BrowserBar;
            return Classify(current.Name,current.ClassName);
        } catch (Exception) { return Kind.Unknown; }
    }
}
