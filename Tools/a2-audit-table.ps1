<#
.SYNOPSIS
  Prints the A2 audit table (R82) from the A2AUDIT lines a capture run left in the editor log.

.DESCRIPTION
  Assets/Editor/A2AuditCheck.cs writes, for every capture:
    A2AUDIT screen_<Name>@<W>x<H>.png texts=N small=K min=S targets=M smalltargets=J mintarget=T truncated=X overlaps=Y
  and one A2AUDIT-TEXT, A2AUDIT-TARGET, A2AUDIT-TRUNC or A2AUDIT-OVERLAP line per finding. This script keeps the last
  summary per capture file, prints one row per capture, then every finding grouped by screen with the sizes it was seen at.
  Exit 0 always: it reports, it does not gate. The check itself is editor only.

.EXAMPLE
  powershell -NoProfile -File Tools/a2-audit-table.ps1 -Logs D:\...\capture-batch-a-launch1.log -OutFile audit.md
#>
param(
    [Parameter(Mandatory = $true)][string[]]$Logs,
    [string]$OutFile = ''
)

$Logs = @($Logs | ForEach-Object { $_ -split ',' } | Where-Object { $_ })
$rows = [ordered]@{}
$finds = @{}
foreach ($log in $Logs) {
    foreach ($line in [IO.File]::ReadLines($log)) {
        $i = $line.IndexOf('A2AUDIT')
        if ($i -lt 0) { continue }
        $rest = $line.Substring($i)
        $m = [regex]::Match($rest, '^A2AUDIT screen_(?<f>\S+)\.png texts=(?<t>\d+) small=(?<s>\d+) min=(?<m>\d+) targets=(?<g>\d+) smalltargets=(?<sg>\d+) mintarget=(?<mg>\d+) truncated=(?<tr>\d+) overlaps=(?<o>\d+)')
        if ($m.Success) { $rows[$m.Groups['f'].Value] = $m; continue }
        $k = [regex]::Match($rest, '^A2AUDIT-(?<kind>TEXT|TARGET|TRUNC|OVERLAP) screen_(?<n>[^@\s]+)@(?<sz>\d+x\d+)\.png (?<what>.*)$')
        if (-not $k.Success) { continue }
        $key = $k.Groups['n'].Value + ' | ' + $k.Groups['kind'].Value + ' | ' + $k.Groups['what'].Value.Trim()
        if (-not $finds.ContainsKey($key)) { $finds[$key] = New-Object System.Collections.Generic.SortedSet[string] }
        [void]$finds[$key].Add($k.Groups['sz'].Value)
    }
}

$out = New-Object System.Collections.Generic.List[string]
$out.Add('| Capture | Texts | Under 22 | Smallest text | Targets | Under 48 | Smallest target | Truncated | Overlaps |')
$out.Add('|---|---|---|---|---|---|---|---|---|')
foreach ($f in $rows.Keys) {
    $m = $rows[$f]
    $out.Add('| ' + $f + ' | ' + $m.Groups['t'].Value + ' | ' + $m.Groups['s'].Value + ' | ' + $m.Groups['m'].Value + ' | ' + $m.Groups['g'].Value + ' | ' + $m.Groups['sg'].Value + ' | ' + $m.Groups['mg'].Value + ' | ' + $m.Groups['tr'].Value + ' | ' + $m.Groups['o'].Value + ' |')
}
$out.Add('')
$out.Add('Findings (screen | kind | detail | sizes seen):')
foreach ($key in ($finds.Keys | Sort-Object)) { $out.Add('- ' + $key + ' | ' + (@($finds[$key]) -join ' ')) }
$out.Add('')
$out.Add('captures=' + $rows.Count + ' findings=' + $finds.Count)

if ($OutFile) { [IO.File]::WriteAllLines($OutFile, $out, (New-Object System.Text.UTF8Encoding($false))) }
$out | ForEach-Object { Write-Output $_ }
exit 0
