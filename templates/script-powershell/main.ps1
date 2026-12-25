$ErrorActionPreference = 'Stop'
$pipe = $env:SR_PLUGIN_PIPE
$tx = [IO.Pipes.NamedPipeClientStream]::new('.', $pipe, 'InOut')
$rx = $null
try {
    $tx.Connect(4000)
    $writer = [IO.StreamWriter]::new($tx, [Text.UTF8Encoding]::new($false))
    $writer.NewLine = "`n"
    $writer.AutoFlush = $true
    $writer.WriteLine((@{ type = 'hello'; api = 1; token = $env:SR_PLUGIN_TOKEN; verb = 'split' } | ConvertTo-Json -Compress))
    $ackLine = [IO.StreamReader]::new($tx).ReadLine()
    if (!$ackLine) { return }
    $ack = $ackLine | ConvertFrom-Json
    if ($ack.type -ne 'split' -or $ack.map -ne "$pipe.rx") { throw 'Expected split' }

    $rx = [IO.Pipes.NamedPipeClientStream]::new('.', $ack.map, 'In', 'Asynchronous')
    $rx.Connect(4000)
    $reader = [IO.StreamReader]::new($rx)
    $registered = $false
    $line = $reader.ReadLineAsync()
    $tick = [Threading.Tasks.Task]::Delay(4000)
    while ($true) {
        if ([Threading.Tasks.Task]::WaitAny($tick, $line) -eq 0) {
            if ($registered) { $writer.WriteLine('{"type":"heartbeat"}') }
            $tick = [Threading.Tasks.Task]::Delay(4000)
        } else {
            $raw = $line.GetAwaiter().GetResult()
            if ($null -eq $raw) { break }
            if ($raw.Trim().Length -gt 0) {
                $message = $raw | ConvertFrom-Json
                if ($message.type -eq 'shutdown') { break }
                if ($message.type -eq 'configure' -and !$registered) {
                    $registered = $true
                    $writer.WriteLine('{"type":"register","nodes":[]}')
                    $writer.WriteLine('{"type":"osd.show","id":"ready","text":"PowerShell ready"}')
                }
            }
            $line = $reader.ReadLineAsync()
        }
    }
} catch [IO.IOException] {
    # Pipe closed by host during shutdown.
} finally {
    if ($rx) { $rx.Dispose() }
    $tx.Dispose()
}
