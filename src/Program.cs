using System;
using System.IO;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;
using System.Reflection;

[assembly: AssemblyTitle("代码输入助手")]
[assembly: AssemblyDescription("将本机剪贴板文本逐步输入到 Chrome 实操编辑区的便携工具")]
[assembly: AssemblyProduct("代码输入助手")]
[assembly: AssemblyVersion("4.3.1.0")]
[assembly: AssemblyFileVersion("4.3.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public static class AppLog {
    public static readonly string DirectoryPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CodeInputHelper");
    public static void Record(Exception error) {
        try {Directory.CreateDirectory(DirectoryPath);File.AppendAllText(Path.Combine(DirectoryPath,"error.log"),DateTime.Now.ToString("s")+"\r\n"+error+"\r\n\r\n");} catch {}
    }
}
internal static class Program {
    [STAThread]
    static int Main(string[] args) {
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Length==2&&args[0]=="--self-test") {
                Directory.CreateDirectory(args[1]);
                using(var output=new StreamWriter(Path.Combine(args[1],"self-test.txt"),false,System.Text.Encoding.UTF8)) {
                    Console.SetOut(output);CodeKeyboard.SelfTest();InputPlanTests.Run();TerminalTests.Run();
                    using(var form=new MainForm()) {form.RunUiChecks();}
                    output.WriteLine("PASS: compiled executable core and form checks. No keyboard events sent.");
                }
                return 0;
            }
            if(args.Length==2&&args[0]=="--smoke-test") {
                Directory.CreateDirectory(args[1]);int exitCode=1;
                using(var form=new MainForm()) {
                    var timer=new System.Windows.Forms.Timer {Interval=350};
                    form.Shown+=delegate {timer.Start();};
                    timer.Tick+=delegate {
                        timer.Stop();
                        try {
                            form.Refresh();Application.DoEvents();
                            form.ValidateUi();if(!form.Visible) throw new Exception("窗口没有显示");
                            using(var bitmap=new Bitmap(form.Width,form.Height)) {
                                form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
                                bitmap.Save(Path.Combine(args[1],"软件界面.png"),System.Drawing.Imaging.ImageFormat.Png);
                            }
                            File.WriteAllText(Path.Combine(args[1],"startup-test.txt"),"PASS: executable window shown, rendered and closed normally. No keyboard events sent.");exitCode=0;
                        } catch(Exception ex) {File.WriteAllText(Path.Combine(args[1],"startup-test.txt"),ex.ToString());}
                        finally {timer.Dispose();form.Close();}
                    };
                    Application.Run(form);
                }
                return exitCode;
            }
            bool created;
            using(var mutex=new Mutex(true,@"Local\CodeInputHelperPortable",out created)) {
                if(!created) {MessageBox.Show("已有助手正在运行。若正在升级，请先保留预览中的代码，关闭旧版后重新打开 4.3.1。","代码输入助手 4.3.1");return 0;}
                Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e) {
                    AppLog.Record(e.Exception);MessageBox.Show("程序发生错误，请关闭后重新打开。\r\n日志位置："+AppLog.DirectoryPath,"代码输入助手");Application.Exit();
                };
                Application.Run(new MainForm());
            }
            return 0;
        } catch(Exception ex) {
            AppLog.Record(ex);
            if(args.Length>0) {try {File.WriteAllText(Path.Combine(args[args.Length-1],"failure.txt"),ex.ToString());} catch {} }
            else MessageBox.Show("启动失败："+ex.Message+"\r\n日志位置："+AppLog.DirectoryPath,"代码输入助手");
            return 1;
        }
    }
}
