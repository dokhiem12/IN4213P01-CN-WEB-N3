$ErrorActionPreference = 'Stop'
$watch = [Diagnostics.Stopwatch]::StartNew()
$body = @{ model='embeddinggemma:300m'; input='Warm up DEMO embeddings.'; keep_alive='30m' } | ConvertTo-Json
$result = Invoke-RestMethod 'http://127.0.0.1:11434/api/embed' -Method Post -ContentType 'application/json' -Body ([Text.Encoding]::UTF8.GetBytes($body)) -TimeoutSec 120
if ($result.embeddings[0].Count -ne 768) { throw 'Expected 768 embedding dimensions.' }
Write-Output "Embedding model ready, 768 dimensions, warmup $($watch.ElapsedMilliseconds) ms."
