using System;

// Model of an editor that accepts suggestions on Enter, inserts matching
// brackets and quotes, and adds indentation. Consumes real planned INPUT events.
// This does not operate a real editor or send real keyboard events.
public static class InputPlanTests {
    class EditorModel {
        public string Value="";
        int cursor=0, anchor=0;
        bool shift=false, suggestions=false;
        public int EnterAcceptedSuggestion=0;
        void Move(int index) { cursor=index; if(!shift) anchor=cursor; }
        void Replace(string value) {
            int begin=Math.Min(cursor,anchor), end=Math.Max(cursor,anchor);
            Value=Value.Substring(0,begin)+value+Value.Substring(end);
            cursor=begin+value.Length; anchor=cursor;
        }
        int Start() { return cursor==0 ? 0 : Value.LastIndexOf('\n',cursor-1)+1; }
        int End() { int n=Value.IndexOf('\n',cursor); return n<0?Value.Length:n; }
        public void Apply(CodeKeyboard.INPUT input) {
            var k=input.data.key;
            bool up=(k.flags&2)!=0;
            if((k.flags&4)!=0) {
                if(up) return;
                char c=(char)k.scan;
                if(suggestions && " .(),;'".IndexOf(c)>=0) Replace("WRONG_COMMIT");
                Replace(c.ToString());
                string open="([{\"'", close=")] }\"'".Replace(" ","");
                int p=open.IndexOf(c);
                if(p>=0) Value=Value.Insert(cursor,close[p].ToString());
                suggestions=true;
                return;
            }
            if(k.vk==16) {shift=!up; return;}
            if(up) return;
            switch(k.vk) {
                case 27: suggestions=false; break;
                case 37: Move(Math.Max(0,cursor-1)); break;
                case 35: Move(End()); break;
                case 36:
                    int start=Start(), first=start;
                    while(first<End() && (Value[first]==' ' || Value[first]=='\t')) first++;
                    if(first==End()) first=start;
                    Move(cursor==first ? start : first);
                    break;
                case 46:
                    if(cursor!=anchor) Replace("");
                    else if(cursor<Value.Length) Value=Value.Remove(cursor,1);
                    break;
                case 13:
                    if(suggestions) { Replace("WRONG_COMPLETION"); suggestions=false; EnterAcceptedSuggestion++; }
                    else {
                        int s=Start(), n=0;
                        while(s+n<Value.Length && Value[s+n]==' ') n++;
                        Replace("\n"+new string(' ',n+4));
                    }
                    break;
                default: throw new Exception("Unexpected test key: "+k.vk);
            }
        }
    }
    public static void Run() {
        string[] supportedTitles={
            "实操3（SQLServer第三章 - 数据的查询（一）） - Google Chrome",
            "实操10 （SQL Server 综合实验四 触发器的创建和使用）",
            "实操 12 - Google Chrome", "SQLServer", "sql server", "头歌实践教学", "EduCoder"
        };
        foreach(string title in supportedTitles)
            if(!CodeKeyboard.IsSupportedTitle(title)) throw new Exception("Supported title rejected: "+title);
        foreach(string title in new string[] {"", "Google", "记事本", "邮箱 - Google Chrome"})
            if(CodeKeyboard.IsSupportedTitle(title)) throw new Exception("Unrelated title accepted: "+title);
        Console.WriteLine("PASS: 11 title matching cases including current SQLServer/实操3 page.");
        string[] cases={
            "", "a", "begin\nif exists(select 1)\n    rollback transaction\nend\ngo\n",
            "insert into score values('1001','2001','89.5')\ngo\nselect * from score",
            "\n\n\n", "    \n  x\n        y\n z", "\tif (x)\r\n\t\tprint '中文';\rgo",
            "([]){}\"quoted\"'quoted'", "select 'it''s a test'\n-- comment\ngo",
            "select N'中文😀';\n", "trailing spaces   \n  ", "marker □ inside text\n",
            "abcdefgh12345678_long_identifier(123456789)\ngo", "七个中文字符测试_中文123\n",
            new string('a',2000)+"('x')\n", new string(' ',250)+"select (((1))), 'x';\n\n\n"
        };
        for(int speed=0;speed<4;speed++) {
        foreach(string sample in cases) {
            string expected=InputPlan.Normalize(sample);
            var model=new EditorModel();
            var steps=InputPlan.Build(expected,speed);
            foreach(var step in steps) foreach(var key in step.Keys) model.Apply(key);
            if(model.Value!=expected || model.EnterAcceptedSuggestion!=0)
                throw new Exception("Plan mismatch at speed "+speed+" for "+sample+"\nACTUAL: "+model.Value);
            if(steps[steps.Count-1].Count!=expected.Length) throw new Exception("Progress count mismatch");
            if(speed==3) {
                var originalKeys=new System.Collections.Generic.List<CodeKeyboard.INPUT>();
                var turboKeys=new System.Collections.Generic.List<CodeKeyboard.INPUT>();
                foreach(var step in InputPlan.Build(expected,2)) originalKeys.AddRange(step.Keys);
                foreach(var step in steps) {
                    if(step.Keys.Length>InputPlan.TurboBatchLimit) throw new Exception("Turbo batch limit exceeded");
                    if(step.Delay<15) throw new Exception("Turbo delay too short");
                    bool heldShift=false;
                    foreach(var key in step.Keys) {
                        if((key.data.key.flags&4)==0 && key.data.key.vk==16)
                            heldShift=(key.data.key.flags&2)==0;
                    }
                    if(heldShift) throw new Exception("Shift left held across a batch boundary");
                    turboKeys.AddRange(step.Keys);
                }
                if(originalKeys.Count!=turboKeys.Count) throw new Exception("Turbo changed event count");
                for(int n=0;n<originalKeys.Count;n++) {
                    var a=originalKeys[n].data.key; var b=turboKeys[n].data.key;
                    if(a.vk!=b.vk || a.scan!=b.scan || a.flags!=b.flags)
                        throw new Exception("Turbo changed event order at "+n);
                }
            }
        }
        }
        string benchmark="create trigger trigger_insert_score\non score\nafter insert\nas\nbegin\n    if exists(select 1)\n        print N'中文 (括号) 测试';\nend\ngo\n";
        long original=0;
        long previous=0;
        for(int speed=0;speed<4;speed++) {
            long total=0;
            var steps=InputPlan.Build(benchmark,speed);
            foreach(var step in steps) total+=step.Delay;
            if(speed==0) original=total;
            else if(total>=original/2) throw new Exception("Fast plan did not reduce scheduled waiting sufficiently");
            if(speed==3 && total>=previous/2) throw new Exception("Turbo did not reduce scheduled waiting sufficiently");
            Console.WriteLine("Speed "+speed+": scheduled waits "+total+" ms, "+steps.Count+" batches (not a measured browser duration).");
            previous=total;
        }
        var old=new EditorModel();
        foreach(char c in "begin\nselect('x')")
            foreach(var key in CodeKeyboard.Pair(c=='\n' ? (ushort)13 : (ushort)c,c!='\n')) old.Apply(key);
        if(old.EnterAcceptedSuggestion==0 || old.Value=="begin\nselect('x')")
            throw new Exception("Regression model did not reproduce old failure");
        Console.WriteLine("PASS: 16 input cases x 4 speeds; turbo event order, batch bounds and Shift release verified; no real keyboard input.");
    }
}
