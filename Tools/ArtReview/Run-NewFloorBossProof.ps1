#requires -Version 7
# Stills of the new floors' gate bosses in the scene: -Boss Nine | Astronomer; of the floors: ChoirHall | ObservatoryHall; of their enemies (docs/72): ChoirEnemies | ObservatoryEnemies. PNGs in TestResults/new-floor-boss.
param([ValidateSet('Nine','Astronomer','ChoirHall','ObservatoryHall','ChoirEnemies','ObservatoryEnemies')][string]$Boss='Nine',[string]$UnityEditor='E:/Unity/Editors/6000.0.65f1/Editor/Unity.exe')
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$target=Join-Path $root 'Assets/_Project/Tests/PlayMode/NewFloorBossCapture.cs'
$results=Join-Path $root 'TestResults/new-floor-boss.xml'
if((Get-Process Unity -ErrorAction SilentlyContinue) -or (Test-Path "$root/Temp/UnityLockfile")){throw 'Unity is in use.'}
if((Test-Path $target) -or (Test-Path "$target.meta")){throw 'A temporary capture exists; inspect it first.'}
try {
    Copy-Item -LiteralPath "$PSScriptRoot/NewFloorBossCapture.cs" -Destination $target
    Set-Content -LiteralPath "$target.meta" -Value "fileFormatVersion: 2`nguid: $([guid]::NewGuid().ToString('N'))"
    if(Test-Path $results){Remove-Item -LiteralPath $results}
    $process=Start-Process -FilePath $UnityEditor -ArgumentList @('-batchmode','-buildTarget','Android','-projectPath',"`"$root`"",'-runTests','-testPlatform','PlayMode','-testFilter',"Cryptforge.Tests.NewFloorBossCapture.$Boss",'-testResults',"`"$results`"",'-logFile',"`"$root/TestResults/new-floor-boss.log`"") -PassThru -WindowStyle Hidden
    $process.WaitForExit()
    if(!(Test-Path $results)){throw 'The capture failed; see TestResults/new-floor-boss.log.'}
    $run=([xml](Get-Content -LiteralPath $results)).'test-run'
    python -I -c "import glob,os,sys; from PIL import Image
for f in glob.glob(sys.argv[1]+'/*.rgb'):
    Image.frombytes('RGB',(2160 if '-whole' in f else 1080,2340),open(f,'rb').read()).transpose(Image.FLIP_TOP_BOTTOM).save(f[:-3]+'png'); os.remove(f)" "$root/TestResults/new-floor-boss"
    Write-Output "Capture ${Boss}: $($run.result), $($run.passed) passed."
} finally {
    Remove-Item -LiteralPath $target,"$target.meta" -ErrorAction SilentlyContinue
}
