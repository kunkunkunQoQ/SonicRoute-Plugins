$ErrorActionPreference = 'Stop'
$pipe = $env:SR_PLUGIN_PIPE
$tx = [IO.Pipes.NamedPipeClientStream]::new('.', $pipe, 'InOut')
try {
    $tx.Connect(4000)
    $writer = [IO.StreamWriter]::new($tx, [Text.UTF8Encoding]::new($false))
    $writer.NewLine = "`n"
    $writer.AutoFlush = $true
    $writer.WriteLine((@{ type='hello'; api=1; token=$env:SR_PLUGIN_TOKEN; verb='split' } | ConvertTo-Json -Compress))
    $ack = [IO.StreamReader]::new($tx).ReadLine() | ConvertFrom-Json
    if ($ack.type -ne 'split' -or $ack.map -ne "$pipe.rx") { throw 'Expected split' }

    $rx = [IO.Pipes.NamedPipeClientStream]::new('.', $ack.map, 'In', 'Asynchronous')
    $rx.Connect(4000)
    $reader = [IO.StreamReader]::new($rx)
    if (($reader.ReadLine() | ConvertFrom-Json).type -ne 'configure') { throw 'Expected configure' }
    $writer.WriteLine('{"type":"register","nodes":[]}')
    $writer.WriteLine('{"type":"osd.show","id":"ready","text":"PowerShell ready"}')
    $line = $reader.ReadLineAsync()
    $tick = [Threading.Tasks.Task]::Delay(4000)
    while ($true) {
        if ([Threading.Tasks.Task]::WaitAny($tick, $line) -eq 0) {
            $writer.WriteLine('{"type":"heartbeat"}')
            $tick = [Threading.Tasks.Task]::Delay(4000)
        } else {
            $message = $line.GetAwaiter().GetResult()
            if (!$message -or ($message | ConvertFrom-Json).type -eq 'shutdown') { break }
            $line = $reader.ReadLineAsync()
        }
    }
} finally {
    if ($rx) { $rx.Dispose() }
    $tx.Dispose()
}
