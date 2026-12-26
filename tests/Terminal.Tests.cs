using System;
using System.Text;
using System.Windows.Forms;

internal static class TerminalTests {
    static void Check(bool result,string error) {
        if (!result) throw new Exception("Terminal: "+error);
    }

    static void Replay(string input, int speed, TextBox editor) {
        string expected=InputPlan.Normalize(input);
        var steps=TerminalPlan.Build(expected,speed);
        var text=new StringBuilder();
        int count=0;
        editor.Clear();
        foreach (var step in steps) {
            Check(step.Keys.Length>0 && step.Keys.Length%2==0,"unpaired keys");
            string batch="";
            for (int i=0;i<step.Keys.Length;i+=2) {
                var k=step.Keys[i].data.key;
                var up=step.Keys[i+1].data.key;
                Check(up.flags==(k.flags|2) && up.vk==k.vk && up.scan==k.scan,"unpaired key release");
                if (k.flags==4 && k.vk==0) {
                    Check(!Char.IsControl((char)k.scan),"unexpected control character");
                    batch+=(char)k.scan;
                } else {
                    Check(k.flags==0 && k.vk==13 && step.Keys.Length==2,"unexpected terminal key");
                    batch+="\n";
                }
            }
            Check(!Char.IsHighSurrogate(batch[batch.Length-1]),"split surrogate");
            text.Append(batch);
            editor.AppendText(batch.Replace("\n","\r\n"));
            count+=batch.Length;
            Check(step.Count==count,"progress");
        }
        Check(text.ToString()==expected && editor.Text.Replace("\r\n","\n")==expected,"unexpected text or extra Enter");
    }

    internal static void Run() {
        string script="sqlcmd -S example\ncreate database ExampleDb\ngo\nuse ExampleDb\ngo\nselect 1\nGo";
        Check(TerminalPlan.Prepare(script,false)==script,"unconfirmed Enter");
        Check(TerminalPlan.Prepare(script,true)==script+"\n","final GO missing Enter");
        foreach (string original in new[] {script+"\n",script+"\r\n","echo ok\ngo","go","sqlcmd\nselect 1","sqlcmd\nselect 'go'"})
            Check(TerminalPlan.Prepare(original,true)==original,"unintended extra Enter");
        for (int speed=0;speed<4;speed++) {
            int count=0;
            foreach (var step in TerminalPlan.Build(TerminalPlan.Prepare(script,true),speed)) {
                if (step.Keys[0].data.key.vk!=13) continue;
                count++;
                if (count==3) Check(step.Delay>=4000,"database creation wait too short");
                if (count==5) Check(step.Delay>=1000 && step.Delay<4000,"ordinary batch wait");
            }
            Check(count==7,"missing or repeated newline");
        }
        Console.WriteLine("PASS: confirmed final GO, original newline preservation and database waits at all speeds.");
        var current=TargetFocus.Classify("Terminal input","");
        Check(current==TargetFocus.Kind.Terminal && TerminalPlan.UsePlainText("echo ok",current),"xterm label");
        Check(TargetFocus.Classify("","xterm-helper-textarea")==current,"xterm class");
        Check(TargetFocus.Classify("Address and search bar","")==TargetFocus.Kind.BrowserBar,"browser bar");
        Check(TerminalPlan.UsePlainText("  SQLCMD -S example\nselect 1",TargetFocus.Kind.Unknown),"sqlcmd fallback");
        Check(!TerminalPlan.UsePlainText("sqlcmdVersion",TargetFocus.Kind.Other),"sqlcmd false positive");
        Check(!TerminalPlan.UsePlainText("select 1",TargetFocus.Kind.Other),"editor route");
        string[] samples={ "", "select 1", "sqlcmd -S example\r\nselect 1\r\ngo", "A\nB\n", "x\ry\r\nz",
            " \t  abc", "x (N'中文😀 □')", "\n\n\n", "abc_123", " !@#$%^&*()_+-={}|[]:;\"'<>,.?/",
            "sqlcmd -S example\nselect 1\ngo\nselect 2\ngo\n", new string('x',230)+"中\n" };
        using (var box=new TextBox { Multiline=true }) {
            box.CreateControl();
            for (int speed=0;speed<4;speed++) foreach (var sample in samples) Replay(sample,speed,box);
        }
        foreach (char c in "\0\b\t\r\u001B\u007F\u0085\u2028\u2029") {
            bool rejected=false;
            try { TerminalPlan.Build("a"+c+"b",0); } catch (ArgumentException) { rejected=true; }
            Check(rejected,"control character accepted");
        }
        Console.WriteLine("PASS: terminal detection, sqlcmd fallback, 12 samples x 4 speeds in local text box; only original text and explicit Enter keys.");
    }
}
