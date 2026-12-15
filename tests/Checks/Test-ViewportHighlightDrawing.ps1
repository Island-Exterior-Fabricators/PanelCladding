[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$source = Get-Content -Raw -LiteralPath (Join-Path $repo 'src\PanelCladdingEditor\Infrastructure\Rhino\LivePanelViewportHighlight.cs')
[xml]$rhinoDocs = Get-Content -Raw -LiteralPath 'C:\Program Files\Rhino 8\System\RhinoCommon.xml'
$members = $rhinoDocs.doc.members.member
$wire = $members | Where-Object { $_.name -eq 'M:Rhino.Display.DisplayPipeline.DrawBrepWires(Rhino.Geometry.Brep,System.Drawing.Color,System.Int32)' }
$curve = $members | Where-Object { $_.name -eq 'M:Rhino.Display.DisplayPipeline.DrawCurve(Rhino.Geometry.Curve,System.Drawing.Color,System.Int32)' }
if (@($wire.param)[2].name -ne 'wireDensity' -or @($curve.param)[2].name -ne 'thickness') {
    throw 'Rhino API overload semantics changed; review the actual drawing API before updating this test.'
}
if ($source -match 'e\.Display\.DrawBrepWires\(') {
    throw 'Regression: DrawBrepWires accepts wire density, not line thickness.'
}
if ($source -notmatch 'protected override void DrawForeground\(DrawEventArgs e\)' -or
    $source -match 'protected override void PostDrawObjects\(') {
    throw 'The identifying outline must render in the foreground rather than compete with panel depth.'
}
if ($source -notmatch 'foreach \(var edge in brep\.Edges\)' -or
    $source -notmatch 'PrimaryUnderlayColor = Color\.FromArgb\(25, 55, 65\)' -or
    $source -notmatch 'PrimaryColor = Color\.FromArgb\(255, 0, 0\)' -or
    $source -notmatch 'PrimaryUnderlayThickness = 6;' -or
    $source -notmatch 'PrimaryThickness = 3;' -or
    $source -notmatch 'DrawCurve\(edge, PrimaryUnderlayColor, PrimaryUnderlayThickness\)' -or
    $source -notmatch 'DrawCurve\(edge, PrimaryColor, PrimaryThickness\)') {
    throw 'Expected a true pixel-width dark halo under a 3-pixel pure red outline for the edited panel.'
}
if ($source -notmatch 'CompanionColor = Color\.FromArgb\(0, 230, 255\)' -or
    $source -notmatch 'CompanionThickness = 2;' -or
    $source -notmatch 'foreach \(var edge in companion\.Edges\)' -or
    $source -notmatch 'DrawCurve\(edge, CompanionColor, CompanionThickness\)') {
    throw 'Expected same-configuration panels drawn as a thinner 2-pixel cyan outline without a halo.'
}
$companionDraw = $source.IndexOf('DrawCurve(edge, CompanionColor, CompanionThickness)')
$primaryDraw = $source.IndexOf('DrawCurve(edge, PrimaryColor, PrimaryThickness)')
if ($companionDraw -lt 0 -or $primaryDraw -lt $companionDraw) {
    throw 'Same-configuration panels must be drawn before the edited panel so the red outline stays on top.'
}
Write-Output '[OK] Rhino API contract: wireDensity is not thickness; DrawCurve supplies pixel thickness.'
Write-Output '[OK] Foreground outline: edited panel 6-pixel halo and 3-pixel red; same-configuration panels 2-pixel cyan, drawn first.'
Write-Output '[LIMIT] Source/API regression only; native viewport appearance still requires Rhino verification.'
