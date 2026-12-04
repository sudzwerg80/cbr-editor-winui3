$nupkg='C:\Users\sudzw\.nuget\packages\fluentwpf\0.10.2\fluentwpf.0.10.2.nupkg'
$out='C:\Users\sudzw\AppData\Local\Temp\fluentwpf_extracted_0.10.2'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
Expand-Archive -Path $nupkg -DestinationPath $out -Force
Get-ChildItem -Path $out -Recurse -File | ForEach-Object { Write-Output $_.FullName }
