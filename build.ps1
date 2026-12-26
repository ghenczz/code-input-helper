param([string]$OutputDirectory = (Join-Path $PSScriptRoot 'dist\代码输入助手-v4.3.1'))
$ErrorActionPreference = 'Stop'
$taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $taskCompiler)) { $taskCompiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $taskCompiler)) { throw '未找到 .NET Framework C# 编译器。' }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null
Add-Type -AssemblyName System.Drawing
$taskIconPath = Join-Path $PSScriptRoot 'assets\app.ico'
if (-not (Test-Path -LiteralPath $taskIconPath)) {
    Add-Type 'public static class IconResource { [System.Runtime.InteropServices.DllImport("user32.dll")] public static extern bool DestroyIcon(System.IntPtr icon); }'
    $taskBitmap = New-Object Drawing.Bitmap(64,64)
    $taskGraphics = [Drawing.Graphics]::FromImage($taskBitmap)
    $taskPen = New-Object Drawing.Pen([Drawing.Color]::White,5)
    try {
        $taskGraphics.Clear([Drawing.Color]::FromArgb(37,99,235))
        $taskGraphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $taskGraphics.DrawLines($taskPen, [Drawing.Point[]]@((New-Object Drawing.Point(14,19)),(New-Object Drawing.Point(28,32)),(New-Object Drawing.Point(14,45))))
        $taskGraphics.DrawLine($taskPen,34,45,51,45)
        $taskHandle=$taskBitmap.GetHicon()
        $taskIcon=[Drawing.Icon]::FromHandle($taskHandle)
        $taskStream=[IO.File]::Create($taskIconPath)
        try { $taskIcon.Save($taskStream) } finally { $taskStream.Dispose();$taskIcon.Dispose();[IconResource]::DestroyIcon($taskHandle) | Out-Null }
    } finally { $taskPen.Dispose();$taskGraphics.Dispose();$taskBitmap.Dispose() }
}
$taskExe=Join-Path $OutputDirectory '代码输入助手.exe'
$taskArgs=@('/nologo','/target:winexe','/platform:anycpu','/optimize+',('/out:'+$taskExe),('/win32icon:'+$taskIconPath),('/win32manifest:'+(Join-Path $PSScriptRoot 'app.manifest')),'/reference:System.dll','/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll')
$taskArgs += '/codepage:65001'
$wpf = Join-Path (Split-Path -Parent $taskCompiler) 'WPF'
foreach ($library in @('UIAutomationClient.dll','UIAutomationTypes.dll','WindowsBase.dll')) {
    $taskArgs += '/reference:' + (Join-Path $wpf $library)
}
foreach ($file in @('src\KeyboardCore.cs', 'src\TerminalPlan.cs', 'src\UiControls.cs', 'src\MainForm.cs', 'src\Program.cs',
                   'tests\InputPlan.Tests.cs', 'tests\MainForm.Tests.cs', 'tests\Terminal.Tests.cs')) {
    $taskArgs += Join-Path $PSScriptRoot $file
}
& $taskCompiler @taskArgs
if ($LASTEXITCODE -ne 0) { throw 'C# 编译失败。' }
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'App.config') -Destination ($taskExe+'.config') -Force
foreach($taskName in @('先看这里-使用说明.txt','测试样例.txt','版本说明.txt')) {
    if(Test-Path -LiteralPath (Join-Path $PSScriptRoot $taskName)) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $taskName) -Destination $OutputDirectory -Force }
}
Write-Output $taskExe
