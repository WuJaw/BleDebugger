$bytes = [System.IO.File]::ReadAllBytes('c:\Users\wuergou\Desktop\BleDebugger\BleDebugger\bin\Debug\net8.0-windows10.0.17763.0\BleDebugger.dll')
$text = [System.Text.Encoding]::UTF8.GetString($bytes)
# 搜索 EnableNotify 方法名和 Func 注册
foreach($pattern in @('EnableNotify', 'EnableIndicate', 'Func.*EnableNotify', 'bleTable.*enableNotify')){
    $matches = [regex]::Matches($text, $pattern)
    foreach($m in $matches){
        $start = [Math]::Max(0, $m.Index - 20)
        $len = [Math]::Min(150, $text.Length - $start)
        Write-Host ("[{0}] {1}" -f $m.Index, $text.Substring($start, $len))
        Write-Host "---"
    }
}
