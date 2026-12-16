param([switch]$PlanOnly)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$lobbyDir = $PSScriptRoot
$fontFamily = 'Segoe UI'
$navy = '#172C48'
$cobalt = '#244FB9'
$aqua = '#45BFC7'
$paper = '#F4F8F8'
function Color($hex) { [System.Drawing.ColorTranslator]::FromHtml($hex) }
function Brush($hex) { New-Object System.Drawing.SolidBrush((Color $hex)) }
function Pen($hex, [single]$width = 2) { New-Object System.Drawing.Pen((Color $hex), $width) }
function TextAt($text, $x, $y, $size = 20, $hex = '#172C48', $bold = $false) {
    $style = [System.Drawing.FontStyle]::Regular
    if ($bold) { $style = [System.Drawing.FontStyle]::Bold }
    $f = New-Object System.Drawing.Font($fontFamily, [single]$size, $style, [System.Drawing.GraphicsUnit]::Pixel)
    $b = Brush $hex
    $script:g.DrawString([string]$text, $f, $b, [single]$x, [single]$y)
    $f.Dispose(); $b.Dispose()
}
function Line($x1,$y1,$x2,$y2,$hex = '#172C48',$width = 2) {
    $p = Pen $hex $width
    $script:g.DrawLine($p,[single]$x1,[single]$y1,[single]$x2,[single]$y2)
    $p.Dispose()
}
function Rect($x,$y,$w,$h,$fill,$stroke = '#172C48',$width = 2) {
    $b = Brush $fill
    $script:g.FillRectangle($b,[single]$x,[single]$y,[single]$w,[single]$h)
    $b.Dispose()
    if ($stroke) { $p = Pen $stroke $width; $script:g.DrawRectangle($p,[single]$x,[single]$y,[single]$w,[single]$h); $p.Dispose() }
}
function Ellipse($x,$y,$w,$h,$fill,$stroke = '#172C48') {
    $b = Brush $fill; $p = Pen $stroke 2
    $script:g.FillEllipse($b,[single]$x,[single]$y,[single]$w,[single]$h)
    $script:g.DrawEllipse($p,[single]$x,[single]$y,[single]$w,[single]$h)
    $b.Dispose(); $p.Dispose()
}
$script:ox = 128.0; $script:oy = 238.0; $script:scale = 48.0
function PX($x) { $script:ox + $x * $script:scale }
function PY($z) { $script:oy + (16 - $z) * $script:scale }
function Item($x,$z,$w,$d,$fill,$stroke = '#172C48') {
    Rect (PX ($x-$w/2)) (PY ($z+$d/2)) ($w*$script:scale) ($d*$script:scale) $fill $stroke
}
function Wall($x1,$z1,$x2,$z2,$glass = $false) {
    if ($glass) { Line (PX $x1) (PY $z1) (PX $x2) (PY $z2) '#81BCC5' 7; Line (PX $x1) (PY $z1) (PX $x2) (PY $z2) '#E5FAFC' 2 }
    else { Line (PX $x1) (PY $z1) (PX $x2) (PY $z2) '#52616E' 10 }
}
function Tag($text,$x,$z,$size = 19,$hex = '#172C48') { TextAt $text (PX $x) (PY $z) $size $hex $true }
function Arrow($x1,$z1,$x2,$z2,$hex = '#45BFC7') {
    $p = Pen $hex 5
    $cap = New-Object System.Drawing.Drawing2D.AdjustableArrowCap(4,5)
    $p.CustomEndCap = $cap
    $script:g.DrawLine($p,[single](PX $x1),[single](PY $z1),[single](PX $x2),[single](PY $z2))
    $p.Dispose(); $cap.Dispose()
}
function Target($x,$z,$label) {
    Item $x $z .6 .3 '#172C48'
    Ellipse ((PX $x)-7) ((PY $z)-7) 14 14 '#172C48'
    Tag $label ($x+.35) ($z+.35) 20
}
function Camera($n,$x,$z,$dx,$dz) {
    Ellipse ((PX $x)-15) ((PY $z)-15) 30 30 '#FFFFFF' '#C7473E'
    TextAt $n ((PX $x)-7) ((PY $z)-12) 18 '#C7473E' $true
    Arrow ($x+$dx*.45) ($z+$dz*.45) ($x+$dx*1.2) ($z+$dz*1.2) '#C7473E'
}
$bmp = New-Object System.Drawing.Bitmap(2560,1536)
$script:g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$g.Clear((Color '#F4F8F8'))
TextAt 'AONAGI / GROUND-FLOOR LOBBY' 124 38 42 $navy $true
TextAt 'TARGET CONCEPT  /  48 x 16 m  /  4 m bays  /  north at top  /  all coordinates in metres' 128 94 23
TextAt 'Clear room height requested: 4.5 m. Kit walls: 4.3 m; add a 0.2 m head infill, do not stretch kit pieces.' 128 128 20
TextAt 'N' 2465 48 29 $navy $true
Line 2480 135 2480 90 $navy 3
Line 2480 90 2470 105 $navy 3; Line 2480 90 2490 105 $navy 3
Rect 128 179 576 40 '#E4EBF2' ''
Rect 704 179 1152 40 '#EAF0F4' ''
Rect 1856 179 576 40 '#E1F2F0' ''
TextAt 'SECURITY TRAINING  /  12 x 16 m' 143 186 22 $navy $true
TextAt 'RECEPTION  /  24 x 16 m' 720 186 22 $navy $true
TextAt 'WELLNESS SUITE  /  12 x 16 m' 1871 186 22 $navy $true
Rect 128 238 2304 768 '#EDF2F4' ''
for ($x = 0; $x -le 48; $x += 4) {
    Line (PX $x) (PY 0) (PX $x) (PY 16) '#D2DDE2' 1
    TextAt $x ((PX $x)-9) 1009 18
}
for ($z = 0; $z -le 16; $z += 4) {
    Line (PX 0) (PY $z) (PX 48) (PY $z) '#D2DDE2' 1
    TextAt $z 88 ((PY $z)-12) 18
}
TextAt 'z' 86 208 20 $navy $true; TextAt 'x' 2460 1008 20 $navy $true
Wall 0 0 0 16; Wall 0 16 48 16; Wall 48 16 48 0
Wall 12 4 12 16; Wall 36 4 36 16 $true
Wall 0 0 22 0 $true; Wall 26 0 48 0 $true
for ($x = 1; $x -lt 48; $x++) { if ($x -lt 22 -or $x -gt 26) { Line (PX $x) (PY -.08) (PX $x) (PY .08) $navy 1 } }
Tag '4 m OPEN' 10.2 2.1 18
Tag '4 m OPEN' 34.3 2.1 18
Line (PX 11.8) (PY .2) (PX 11.8) (PY 3.8) '#45BFC7' 2
Line (PX 35.8) (PY .2) (PX 35.8) (PY 3.8) '#45BFC7' 2
Tag 'NEAR-CLEAR GLASS' 32.0 8.9 17 '#518893'

# Range plan: the labels describe the requested fit-out, not generated artwork.
Item 6 15.65 11 .30 '#B7C2CC'
Tag 'R7  BACKSTOP' 3.2 15.8 18
foreach ($laneX in @(2.75,6,9.25)) {
    Line (PX ($laneX-1.0)) (PY 4.0) (PX ($laneX-1.0)) (PY 14.9) '#A5B6C5' 2
    Line (PX ($laneX+1.0)) (PY 4.0) (PX ($laneX+1.0)) (PY 14.9) '#A5B6C5' 2
}
Target 2.75 7 '3 m'; Target 6 10 '6 m'; Target 9.25 13 '9 m'
Line (PX 5) (PY 13) (PX 7) (PY 13) $aqua 6
Target 6 13 'R6'
Tag 'SLIDER' 4.5 14.1 17
for ($i=0;$i -lt 4;$i++) { Item (3+2*$i) 3.5 2 1 '#FFFFFF' }
Tag 'R1  FIRING COUNTER' 2.2 4.65 18
Tag '2 pistols + 2 rifles' 2.7 2.9 17
Line (PX 2) (PY 4) (PX 10) (PY 4) $cobalt 4
Item .4 2.3 .6 2.4 '#CED9E1'; Tag 'R2' .12 3.9 18
Item .13 5.8 .15 .6 '#FFFFFF'; Tag 'R3' .35 6.3 18
Item .13 4.6 .15 .6 '#FFFFFF'; Tag 'R4' .35 5.1 18
Tag '3 LANES / R5' 5.0 6.2 17

# Reception: two unobstructed lift bays north of the forward-set tailor nook.
for ($i=0;$i -lt 2;$i++) {
    $liftX=14+4*$i
    Item $liftX 15.86 3.9 .24 '#D9E2E8'
    Item $liftX 15.70 1.4 .08 '#B0C4D0'
    Line (PX $liftX) (PY 15.8) (PX $liftX) (PY 15.6) $navy 2
    Tag ('LIFT '+($i+1)) ($liftX-1.0) 15.25 17
}
Tag 'C3  LOGO + LED ABOVE' 21.4 15.8 18
Item 24 13 8 .9 '#FFFFFF'
Item 24 12.58 8 .08 $cobalt
Tag 'C1  RECEPTION DESK' 20.7 13.25 19
Ellipse ((PX 24)-12) ((PY 14.3)-12) 24 24 '#172C48'
Tag 'C2  SECRETARY' 24.4 14.6 17
Item 30.8 15.82 1.2 .12 '#FFFFFF'; Tag 'C6 DIRECTORY' 28.7 15.1 17
Item 33.5 15.82 3 .12 '#172C48'; Tag 'C7 RULES 3 x 1.8' 32.0 14.6 17
foreach ($stand in @(@(21,$cobalt,'C4'),@(29,$aqua,'C5'))) {
    Item $stand[0] 10.5 .65 .5 $stand[1]
    Item $stand[0] 11.2 .9 .08 $stand[1]
    Tag $stand[2] ($stand[0]-.45) 9.9 18
}
Tag 'FIRM SIGN-IN' 22.3 11.0 18
Wall 12 12 18 12
Wall 18 8 18 12 $true
Wall 12 8 14 8 $true; Wall 16 8 18 8 $true
Tag 'C8 TAILOR' 12.7 11.5 18
Item 12.18 10.2 .06 1.2 '#A0C9D5'
Tag 'MIRROR' 12.4 10.4 16
Ellipse ((PX 15)-38.4) ((PY 10)-38.4) 76.8 76.8 '#FFFFFF'
Tag 'PLINTH' 14.35 10.25 16
Item 16.5 11.65 2 .4 '#172C48'
Tag 'SUITS' 15.9 11.25 16
Item 17.45 9 .4 .55 '#FFFFFF'; Tag 'DRAWERS' 16.25 8.8 15
Tag '2 m ENTRY' 14 7.9 16
Tag 'LIFT APPROACH' 13.0 13.8 17 '#607B8D'
foreach ($benchX in @(16.3,31.7)) { Item $benchX 2.2 3.2 .65 '#FFFFFF' }
Tag 'C9 BENCH' 14.9 1.7 17; Tag 'C9 BENCH' 30.2 1.7 17
foreach ($pl in @(@(14.2,4.2),@(18.4,4.2),@(29.8,4.2),@(34,4.2))) {
    Item $pl[0] $pl[1] 1 .45 '#B6D1A5' '#52754D'
}
Tag 'C10 PLANTERS' 14 5.05 16
Tag 'C10' 33.5 5.05 16
foreach ($ch in @(@(16,4.5),@(18,5.5),@(30,5.5),@(32,4.5))) {
    Item $ch[0] $ch[1] .65 .65 '#526B86'
}
Tag 'C11 LOOSE CHAIRS' 15 6.25 16
Tag 'C11' 30.8 5.5 16
foreach ($cabX in @(18.4,29.6)) {
    Item $cabX 3 .4 .55 '#FFFFFF'
    Item $cabX 3 .55 .36 '#A8C7D7'
}
Tag 'C12 CRT + CABINET' 17.5 3.85 16
Tag 'C12 CRT + CABINET' 27.8 3.85 16
Item 12.55 7 .65 .9 '#FFFFFF'; Tag 'C13' 12.9 7.2 17
Item 12.4 5.5 .35 .35 '#A8D3D8'; Tag 'C14' 12.8 5.65 17
Item 13.2 .6 .22 .22 '#BAC6D0'; Tag 'C15' 13.55 .8 17
Arrow 24 2.5 24 7.5 '#ACC0CF'
Tag 'CLEAR ARRIVAL' 22.1 5.5 18 '#607B8D'

# Wellness: a gentle U with its north turn across the raised platform.
foreach ($deskZ in @(4.6,6.4)) { Item 39 $deskZ 1.6 .8 '#FFFFFF' }
Tag 'W1 VAULT DESKS' 36.6 5.8 17
Item 39 8 2 .6 '#FFFFFF'; Tag 'W2 / 1.1 m' 36.7 8.7 17
Item 39 9.5 2 .10 '#BCCBD3'; Tag 'W3 SLIDE BAR' 36.6 10.2 17
Item 43 12 2 4 '#DEE7EB'
for ($z=10.5;$z -le 13.5;$z+=.5) { Line (PX 42) (PY $z) (PX 44) (PY $z) '#B7C9D1' 1 }
Arrow 43 10.4 43 13.5
Tag 'W4' 42.2 12.9 18; Tag '1:4 RAMP' 41.9 11.6 16
Item 43 15 4 2 '#D6E2E8'
Tag 'W5 PLATFORM / +1 m' 41.05 15.75 17
for ($i=0;$i -lt 5;$i++) {
    $stepZ=13.1-2.2*$i
    Item 45.5 $stepZ 1.4 1.4 '#FFFFFF'
    Tag ('S'+($i+1)) 45.12 ($stepZ+.25) 16
}
Tag 'W6' 46.5 12.5 17
Tag '0.8 m GAPS' 45.8 10.8 16
Arrow 39 2.8 39 3.8
Arrow 39 10.1 41 10.1
Arrow 41 10.1 43 9.4
Arrow 43 14.9 45.5 14.9
Arrow 45.5 2.9 40.2 2.9
foreach ($z in @(11.8,9.6,7.4,5.2)) { Arrow 45.5 $z 45.5 ($z-.5) }
Item 36.8 4.35 .9 .35 '#FFFFFF'; Tag 'W7 SLIPPERS' 36.6 3.9 16
Item 47.9 7.5 .1 1.2 '#BDD9E4'; Tag 'W8 STRETCH' 44.65 7.85 16
Tag 'W9 INLAID ROUTE ARROWS' 40.2 1.8 16

Camera '1' 24 1.2 0 1
Camera '2' 34 2 -.8 .6
Camera '3' 6 2.6 0 1
Camera '4' 37.8 1.8 .5 .86
Camera '5' 17.5 6.5 -.6 .8
TextAt 'SOUTH / CLEAR GLASS FRONT TO PLAZA + STREET' 749 1055 25 $navy $true
TextAt '4 m central entry at x22-26' 1074 1093 19
Line 128 1134 2432 1134 '#C8D2D9' 2
TextAt 'KEY / EVERY SMALL PROP IS PLACED ABOVE; EXACT SIZES + COORDINATES IN README' 128 1152 23 $navy $true
$leftLegend=@(
    'R1  Four capsule counters; two pistols, two rifles',
    'R2  Security lockers     R3  First-aid cabinet',
    'R4  Visitor-badge notice on west wall',
    'R5  Three floor lanes; body targets at 3 / 6 / 9 m',
    'R6  Fourth target: 2 m lateral sliding rail',
    'R7  Pale acoustic backstop at north wall',
    'C1-3  Reception desk, secretary, AONAGI + LED',
    'C4  Cobalt Ashcombe & Pryce stand + banner',
    'C5  Cyan Halloran Voss stand + banner',
    'C6  Building directory     C7  House rules board'
)
$middleLegend=@(
    'C8  Tailor: mirror, plinth, suit rail, drawer unit',
    'C9  Two waiting benches',
    'C10  Four low planted boxes',
    'C11  Four loose office task chairs',
    'C12  Two loose CRTs on two loose small cabinets',
    'C13  Vending machine     C14  Water server',
    'C15  Umbrella stand',
    'Light grey grid = 4 m structural bay',
    'Blue double line = near-clear glazing',
    'Red numbered dots = requested camera positions'
)
$rightLegend=@(
    'W1  Two vault desks     W2  1.1 m cover block',
    'W3  Slide bar: 0.75 m clear underneath',
    'W4  2 x 4 m ramp, rises 1 m',
    'W5  4 x 2 m platform, top at 1 m',
    'W6  Five return steps; 1.4 m sq, 0.8 m gaps',
    'W7  Slipper cabinet     W8  Stretching poster',
    'W9  Inlaid arrows, no floor light trails',
    'Welfare equipment is fixed corporate fit-out',
    'Keep tall props against opaque walls',
    'Only frost below 0.35 m and above 2.10 m'
)
for ($i=0;$i -lt 10;$i++) {
    TextAt $leftLegend[$i] 128 (1195+$i*28) 19
    TextAt $middleLegend[$i] 919 (1195+$i*28) 19
    TextAt $rightLegend[$i] 1710 (1195+$i*28) 19
}
TextAt 'Plan controls placement. Perspective views communicate finish; they do not measure distances, lens height or build tolerances.' 128 1492 18 '#607B8D'
$bmp.Save((Join-Path $lobbyDir 'plan.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $bmp.Dispose()
if ($PlanOnly) { return }

$sources = Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $lobbyDir 'selected_sources.json') | ConvertFrom-Json
foreach ($source in $sources.images) {
    $image = [System.Drawing.Image]::FromFile($source.source)
    $out = New-Object System.Drawing.Bitmap(1600,900)
    $script:g = [System.Drawing.Graphics]::FromImage($out)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.DrawImage($image,0,0,1600,900)
    $out.Save((Join-Path $lobbyDir $source.file),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $out.Dispose(); $image.Dispose()
}
if (-not ($sources.images | Where-Object file -eq 'view_3_range.png')) {
    $notice = New-Object System.Drawing.Bitmap(1600,900)
    $script:g = [System.Drawing.Graphics]::FromImage($notice)
    $g.Clear((Color '#E4EBEF'))
    $g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    TextAt '03 / SECURITY TRAINING' 100 160 48 $navy $true
    TextAt 'IMAGE UNAVAILABLE' 100 310 64 $navy $true
    TextAt 'The image tool rejected the armed range request.' 100 425 34
    TextAt 'No unarmed substitute has been approved.' 100 485 34
    TextAt 'Requested equipment and distances remain on plan.png.' 100 590 30
    TextAt 'This notice is not an eye-level concept image.' 100 720 26 '#607B8D'
    $notice.Save((Join-Path $lobbyDir 'view_3_range.png'),[System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $notice.Dispose()
}
$sheet = New-Object System.Drawing.Bitmap(2400,3910)
$script:g = [System.Drawing.Graphics]::FromImage($sheet)
$g.Clear((Color '#F4F8F8'))
$g.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
TextAt 'AONAGI / LOBBY CONCEPT REVIEW' 60 30 44 $navy $true
TextAt '48 x 16 m  |  kit-based target, awaiting selection  |  view 5: tailor corner  |  dimension master: plan + README' 60 89 23
$plan = [System.Drawing.Image]::FromFile((Join-Path $lobbyDir 'plan.png'))
$g.DrawImage($plan,60,150,2280,1368); $plan.Dispose()
$panels=@(
    @('view_1_arrival.png','01 / ARRIVAL - RECEPTION'),
    @('view_2_reception_wide.png','02 / RECEPTION - DIAGONAL'),
    @('view_3_range.png','03 / SECURITY TRAINING'),
    @('view_4_course.png','04 / WELLNESS + FIRE DRILL'),
    @('view_5_rules_and_tailor.png','05 / TAILOR CORNER - CLOSE VIEW')
)
for ($i=0;$i -lt $panels.Count;$i++) {
    $col=$i%2; $row=[math]::Floor($i/2)
    $left=60+$col*1160; $top=1550+$row*735
    TextAt $panels[$i][1] $left $top 26 $navy $true
    $file=Join-Path $lobbyDir $panels[$i][0]
    if (Test-Path -LiteralPath $file) {
        $panel=[System.Drawing.Image]::FromFile($file)
        $g.DrawImage($panel,[int]$left,[int]($top+45),1120,630); $panel.Dispose()
    } else {
        Rect $left ($top+45) 1120 630 '#E4EBEF' '#C8D2D9'
        TextAt 'RANGE VIEW PENDING' ($left+60) ($top+255) 40 $navy $true
        TextAt 'Armed image request rejected by image tool.' ($left+60) ($top+325) 26
        TextAt 'No substitute approved; requested layout remains on plan.' ($left+60) ($top+370) 24
    }
}
TextAt 'BUILD NOTES' 1220 3020 30 $navy $true
TextAt 'Clear glass at body height. Cover about 1.1 m.' 1220 3080 25
TextAt '4 m open wing thresholds at the glass front.' 1220 3125 25
TextAt 'Tailor nook sits forward of the lift approach.' 1220 3170 25
TextAt 'Existing 4.3 m walls need 0.2 m head infill.' 1220 3215 25
TextAt 'Rules and equipment sizes are proposal values.' 1220 3260 25
TextAt 'See README for exact copy and kit / new-prop schedule.' 1220 3305 23
TextAt 'Concept images are review references, not shippable poster art.' 60 3820 24 '#607B8D'
$sheet.Save((Join-Path $lobbyDir 'contact_sheet.png'),[System.Drawing.Imaging.ImageFormat]::Png)
$g.Dispose(); $sheet.Dispose()
