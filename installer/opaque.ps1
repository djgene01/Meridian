# WixUI lays its words, see-through, over a picture the size of the whole page. Here the picture is cut to the strip
# at the left and the words are made opaque on the plain page, so that nothing can lie over them. Run by the project
# after binding and before validation; running it twice changes nothing.
param([Parameter(Mandatory)][string]$Msi)
$ErrorActionPreference = 'Stop'
$installer = New-Object -ComObject WindowsInstaller.Installer
$database = $installer.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $installer, @($Msi, 1))

function Call($target, $name, $values) { $target.GetType().InvokeMember($name, 'InvokeMethod', $null, $target, $values) }
function Field($record, [int]$n) { $record.GetType().InvokeMember('StringData', 'GetProperty', $null, $record, [object[]]@($n)) }
function Rows([string]$sql, [int]$columns) {
    $view = Call $database 'OpenView' @($sql)
    [void](Call $view 'Execute' $null)
    while ($record = Call $view 'Fetch' $null) { , @(foreach ($c in 1..$columns) { Field $record $c }) }
    [void](Call $view 'Close' $null)
}
function Change([string]$sql) {
    $view = Call $database 'OpenView' @($sql)
    [void](Call $view 'Execute' $null)
    [void](Call $view 'Close' $null)
}

# 370 by 234 dialog units is the whole of the page above its buttons; 123 units is the 164 pixels of our strip.
$pages = @(Rows "SELECT ``Dialog_``, ``Control``, ``Width``, ``Height`` FROM ``Control`` WHERE ``Type``='Bitmap'" 4 |
    Where-Object { $_[3] -eq '234' -and ($_[2] -eq '370' -or $_[2] -eq '123') })
if ($pages.Count -eq 0) { throw 'No page with a full picture was found: WixUI has changed.' }
foreach ($page in $pages) {
    $dialog = $page[0]
    Change "UPDATE ``Control`` SET ``Width``=123 WHERE ``Dialog_``='$dialog' AND ``Control``='$($page[1])'"
    foreach ($text in Rows "SELECT ``Control``, ``Attributes`` FROM ``Control`` WHERE ``Dialog_``='$dialog' AND ``Type``='Text'" 2) {
        $opaque = [int]$text[1] -band -bnot 0x10000
        Change "UPDATE ``Control`` SET ``Attributes``=$opaque WHERE ``Dialog_``='$dialog' AND ``Control``='$($text[0])'"
    }
}
[void](Call $database 'Commit' $null)
[void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
"opaque text beside the picture on: " + (($pages | ForEach-Object { $_[0] }) -join ', ')
