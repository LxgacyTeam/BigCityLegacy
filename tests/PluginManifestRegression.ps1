[CmdletBinding()]
param([Parameter(Mandatory)][string]$AssemblyPath)

$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$recordType = $assembly.GetType('LegacyPluginRecord', $true)
$manifest = $assembly.GetType('LegacyPluginManifest', $true)
$capabilities = $assembly.GetType('LegacyApiCapabilities', $true)
$flags = [Reflection.BindingFlags]'Static, NonPublic'
$attach = $manifest.GetMethod('Attach', $flags)
$extract = $manifest.GetMethods($flags).Where({ $_.Name -eq 'Extract' -and $_.GetParameters().Length -eq 4 })[0]
$encodeCapabilities = $capabilities.GetMethod('EncodeBytes', $flags)
$featureLevel = $assembly.GetType('BigCityLegacy.Api.LegacyPluginFeatureLevel', $true)
$records = [Collections.Generic.List[object]].GetGenericTypeDefinition().MakeGenericType($recordType)::new()

function Assert-Equal($Expected, $Actual, [string]$Label) {
    if ($Expected -ne $Actual) { throw "${Label}: expected '$Expected', got '$Actual'." }
}

function Add-Plugin([string]$Guid, [bool]$SupportsActivation, [bool]$IsEnabled, [bool]$RequiresRestart, [int]$Protocol) {
    $record = [Activator]::CreateInstance($recordType, $true)
    $record.Guid = $Guid
    $record.Name = $Guid
    $record.Version = '1.0.0'
    $record.SupportsActivation = $SupportsActivation
    $record.IsEnabled = $IsEnabled
    $record.RequiresRestart = $RequiresRestart
    if ($Protocol) {
        $record.ApiProtocol = 1
        $record.PluginProtocol = $Protocol
        $record.FeatureLevel = [Enum]::Parse($featureLevel, 'ClientOptional')
    }
    $records.Add($record)
}

function Assert-Rejected([string]$Xml, [string]$ExpectedMessage) {
    [object[]]$argsForExtract = @($Xml, $false, $null, 0)
    try { $null = $extract.Invoke($null, $argsForExtract) }
    catch {
        $errorCause = $_.Exception.GetBaseException()
        if ($errorCause -is [FormatException] -and $errorCause.Message -eq $ExpectedMessage) { return }
        throw
    }
    throw "Manifest was accepted despite invalid metadata: $ExpectedMessage"
}

Add-Plugin 'test.activation.on' $true $true $false 2
Add-Plugin 'test.activation.off' $true $false $true 3
Add-Plugin 'test.api.only' $false $true $false 7
Add-Plugin 'test.installed.only' $false $true $false 0

$xml = $attach.Invoke($null, @('<Player stock="kept" />', $records, '1.5.0-beta1'))
[object[]]$argsForExtract = @($xml, $false, $null, 0)
$read = $extract.Invoke($null, $argsForExtract)

Assert-Equal 4 $read.Count 'Inventory count'
Assert-Equal $true $argsForExtract[1] 'Manifest advertised'
Assert-Equal '1.5.0-beta1' $argsForExtract[2] 'BCL version'
Assert-Equal 1 $argsForExtract[3] 'Transport protocol'
Assert-Equal '<Player stock="kept" />' $argsForExtract[0] 'Original XML'
for ($i = 0; $i -lt $records.Count; $i++) {
    foreach ($field in 'Guid','SupportsActivation','IsEnabled','RequiresRestart','ApiProtocol','PluginProtocol','FeatureLevel') {
        Assert-Equal $records[$i].$field $read[$i].$field "$($records[$i].Guid).$field"
    }
}

[xml]$mismatch = $xml
$records[1].IsEnabled = $true
$payload = $encodeCapabilities.Invoke($null, @($records, 1))
$mismatch.DocumentElement.SetAttribute('BCLApiV1', [Convert]::ToBase64String($payload))
Assert-Rejected $mismatch.OuterXml 'API capability does not match installed plugin state.'

[xml]$invalid = $xml
$report = [Convert]::FromBase64String($invalid.DocumentElement.GetAttribute('BCLActivationV1'))
$report[5] = 2
$invalid.DocumentElement.SetAttribute('BCLActivationV1', [Convert]::ToBase64String($report))
Assert-Rejected $invalid.OuterXml 'Invalid activation flags.'

Write-Output 'PASS: mixed manifest round trip, capability mismatch and invalid activation flags'
