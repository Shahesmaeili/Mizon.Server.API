[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Dataset,
    [Parameter(Mandatory)] [string] $Applio,
    [Parameter(Mandatory)] [string] $Python,
    [ValidatePattern('^[A-Za-z0-9_-]+$')] [string] $ModelName = 'Mansour-v1',
    [ValidateRange(1, 2000)] [int] $Epochs = 40,
    [ValidateRange(1, 16)] [int] $BatchSize = 2,
    [ValidatePattern('^(?:[0-9]+|-)$')] [string] $Device = '0'
)
$ErrorActionPreference = 'Stop'
$datasetPath = (Resolve-Path -LiteralPath $Dataset).Path
$engine = (Resolve-Path -LiteralPath $Applio).Path
$pythonPath = (Resolve-Path -LiteralPath $Python).Path
if (!(Get-ChildItem -LiteralPath $datasetPath -File -Filter '*.wav' | Select-Object -First 1)) {
    throw 'The dataset must contain whole, prepared vocal WAV files.'
}

function Invoke-Applio {
    & $pythonPath core.py @args
    if ($LASTEXITCODE -ne 0) { throw "Applio $($args[0]) failed with exit code $LASTEXITCODE." }
}

Push-Location $engine
try {
    Invoke-Applio preprocess --model-name $ModelName --dataset-path $datasetPath --sample-rate 40000 --cpu-cores 3 --cut-preprocess Simple
    Invoke-Applio extract --model-name $ModelName --sample-rate 40000 --f0-method rmvpe --embedder-model contentvec --include-mutes 0 --cpu-cores 3 --gpu $Device
    Invoke-Applio train --model-name $ModelName --sample-rate 40000 --total-epoch $Epochs --batch-size $BatchSize --gpu $Device --save-only-latest
    Invoke-Applio index --model-name $ModelName --index-algorithm Faiss
}
finally { Pop-Location }
