# Builds our variant of the Mission Control mod (see patch.py) and puts it in place of the original in Windhawk.
# Run elevated. -BuildOnly only compiles; -Restore brings the original mod back.
param([switch]$BuildOnly, [switch]$Restore)
$ErrorActionPreference = 'Stop'
$id = 'macos-gestures-mission-control'; $ours = "local@$id"
$wh = 'C:\ProgramData\Windhawk'; $mods = 'HKLM:\SOFTWARE\Windhawk\Engine\Mods'
$compiler = 'C:\Program Files\Windhawk\Compiler\bin\clang++.exe'

function Get-Loaded([string]$Prefix) {   # is a DLL of this mod inside the shell's explorer?
  @(Get-Process explorer -ErrorAction SilentlyContinue | ForEach-Object { $_.Modules } | Where-Object { $_.ModuleName -like "${Prefix}_*" } | ForEach-Object ModuleName | Select-Object -Unique)
}
function Set-ModState([string]$Mod, [int]$Disabled, [bool]$Loaded) {
  Set-ItemProperty "$mods\$Mod" -Name Disabled -Value $Disabled -Type DWord
  for ($i = 0; $i -lt 60; $i++) { if ([bool](Get-Loaded $Mod).Count -eq $Loaded) { return }; [Threading.Thread]::Sleep(250) }
  Write-Warning "$Mod did not change state within 15 s"
}

if ($Restore) {
  if (Test-Path "$mods\$ours") { Set-ModState $ours 1 $false }
  Set-ModState $id 0 $true
  "original mod is back: $(Get-Loaded $id)"
  return
}

$version = (Select-String -Path "$wh\ModsSource\$id.wh.cpp" -Pattern '^// @version\s+(\S+)').Matches[0].Groups[1].Value
$source = "$wh\ModsSource\$ours.wh.cpp"
$options = ((Select-String -Path "$wh\ModsSource\$id.wh.cpp" -Pattern '^// @compilerOptions\s+(.+)$').Matches[0].Groups[1].Value.Trim()) -split '\s+'
& python "$PSScriptRoot\patch.py" "$wh\ModsSource\$id.wh.cpp" $source
if ($LASTEXITCODE) { throw 'patch failed' }

$dll = "${ours}_${version}_$(Get-Random -Minimum 100000 -Maximum 999999).dll"
$engine = (Get-ChildItem 'C:\Program Files\Windhawk\Engine' -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1).FullName.Replace([char]92, [char]47)
$cmd = "$env:TEMP\build-mission-control.cmd"
@"
@echo off
cd /d "C:\Program Files\Windhawk\Compiler\bin"
"$compiler" -std=c++23 -O2 -shared -DUNICODE -D_UNICODE -DWINVER=0x0A00 -D_WIN32_WINNT=0x0A00 -D_WIN32_IE=0x0A00 -DNTDDI_VERSION=0x0A000008 -D__USE_MINGW_ANSI_STDIO=0 -DWH_MOD -DWH_MOD_ID=L\"$ours\" -DWH_MOD_VERSION=L\"$version\" "$engine/64/windhawk.lib" -x c++ - -include windhawk_api.h -target x86_64-w64-mingw32 -Wl,--export-all-symbols -o "C:/ProgramData/Windhawk/Engine/Mods/64/$dll" $($options -join ' ') < "$source"
"@ | Set-Content $cmd -Encoding ascii
$ErrorActionPreference = 'Continue'
cmd /c "`"$cmd`""
$code = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
Remove-Item $cmd -Confirm:$false
if ($code) { throw "compiler: exit $code" }
"built: $dll"
if ($BuildOnly) { Remove-Item "$wh\Engine\Mods\64\$dll" -Confirm:$false; return }

$first = -not (Test-Path "$mods\$ours")
if ($first) {
  foreach ($sub in '', '\Settings') {   # value by value, with the user's settings; enabled only at the very end
    New-Item "$mods\$ours$sub" -Force | Out-Null
    $key = Get-Item "$mods\$id$sub"
    foreach ($n in $key.GetValueNames()) {
      $value = if ($sub -eq '' -and $n -eq 'Disabled') { 1 } else { $key.GetValue($n) }
      New-ItemProperty "$mods\$ours$sub" -Name $n -Value $value -PropertyType $key.GetValueKind($n) -Force | Out-Null
    }
  }
}
else { Set-ModState $ours 1 $false }
Set-ModState $id 1 $false
Set-ItemProperty "$mods\$ours" -Name LibraryFileName -Value $dll
Set-ItemProperty "$mods\$ours" -Name Version -Value $version
Set-ItemProperty "$mods\$ours" -Name SettingsChangeTime -Value ([int][DateTimeOffset]::UtcNow.ToUnixTimeSeconds()) -Type DWord
Set-ModState $ours 0 $true
Get-ChildItem "$wh\Engine\Mods\64" -Filter "${ours}_*.dll" | Where-Object Name -ne $dll | Remove-Item -Confirm:$false -ErrorAction SilentlyContinue
"in explorer now: $((Get-Loaded $ours) + (Get-Loaded $id) -join ', ')"
