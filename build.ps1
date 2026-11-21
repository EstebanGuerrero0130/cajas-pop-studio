# Compila Cajas Pop Studio con el compilador C# que ya trae Windows (.NET Framework 4).
# No requiere instalar nada.  Uso:  powershell -ExecutionPolicy Bypass -File build.ps1
$ErrorActionPreference = "Stop"
$raiz = $PSScriptRoot
$dist = Join-Path $raiz "dist"
$csc  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
New-Item -ItemType Directory -Force $dist | Out-Null

# Fuentes (solo si faltan)
if (-not (Test-Path (Join-Path $dist "fuentes\categorias.txt"))) { & (Join-Path $raiz "tools\descargar_fuentes.ps1") }

# Icono nuevo (logo violeta de la app) en varios tamanos dentro de un .ico
$ico = Join-Path $raiz "tools\icono-v2.ico"
if (-not (Test-Path $ico)) {
  Add-Type -AssemblyName System.Drawing
  $tamanos = @(16, 24, 32, 48, 64, 128, 256)
  $pngs = @()
  foreach ($t in $tamanos) {
    $bmp = New-Object System.Drawing.Bitmap $t, $t
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = "AntiAlias"; $g.PixelOffsetMode = "HighQuality"
    $g.Clear([System.Drawing.Color]::Transparent)
    $k = $t / 256.0
    # cuadro violeta con esquinas redondas y degradado
    $r = New-Object System.Drawing.RectangleF (8*$k), (8*$k), (240*$k), (240*$k)
    $rad = 56 * $k; $d2 = $rad * 2
    $gp = New-Object System.Drawing.Drawing2D.GraphicsPath
    $gp.AddArc($r.X, $r.Y, $d2, $d2, 180, 90); $gp.AddArc($r.Right - $d2, $r.Y, $d2, $d2, 270, 90)
    $gp.AddArc($r.Right - $d2, $r.Bottom - $d2, $d2, $d2, 0, 90); $gp.AddArc($r.X, $r.Bottom - $d2, $d2, $d2, 90, 90); $gp.CloseFigure()
    $grad = New-Object System.Drawing.Drawing2D.LinearGradientBrush ((New-Object System.Drawing.RectangleF 0, 0, $t, $t)), ([System.Drawing.Color]::FromArgb(146,120,255)), ([System.Drawing.Color]::FromArgb(98,64,232)), 90
    $g.FillPath($grad, $gp)
    # caja: ventana (blanco translucido) + banda del nombre (blanca)
    $ventana = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(110,255,255,255))
    $blanco  = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
    $vr = New-Object System.Drawing.RectangleF (64*$k), (52*$k), (128*$k), (100*$k)
    $g.FillRectangle($ventana, $vr)
    $g.FillRectangle($blanco, (56*$k), (172*$k), (144*$k), (28*$k))
    if ($t -ge 32) { $g.FillEllipse($blanco, (100*$k), (70*$k), (56*$k), (56*$k)) }
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $pngs += ,($ms.ToArray())
    $g.Dispose(); $bmp.Dispose()
  }
  $fs = [System.IO.File]::Create($ico); $w = New-Object System.IO.BinaryWriter $fs
  $w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$tamanos.Count)
  $offset = 6 + 16 * $tamanos.Count
  for ($i = 0; $i -lt $tamanos.Count; $i++) {
    $t = $tamanos[$i]; $lado = if ($t -ge 256) { 0 } else { $t }
    $w.Write([Byte]$lado); $w.Write([Byte]$lado); $w.Write([Byte]0); $w.Write([Byte]0)
    $w.Write([UInt16]1); $w.Write([UInt16]32); $w.Write([UInt32]$pngs[$i].Length); $w.Write([UInt32]$offset)
    $offset += $pngs[$i].Length
  }
  foreach ($p in $pngs) { $w.Write($p) }
  $w.Close()
}

$fuentesCs = Get-ChildItem (Join-Path $raiz "src") -Filter *.cs | ForEach-Object { $_.FullName }
$exe = Join-Path $dist "CajasPopStudio.exe"
# Si la app esta abierta, no se cierra: se renombra el exe en uso (Windows lo permite) y se crea el nuevo
Get-ChildItem $dist -Filter "CajasPopStudio.anterior*.exe" -ErrorAction SilentlyContinue | ForEach-Object { try { Remove-Item $_.FullName -Force -ErrorAction Stop } catch {} }
if (Test-Path $exe) {
  try { [System.IO.File]::Open($exe, 'Open', 'ReadWrite', 'None').Close() }
  catch { Rename-Item $exe ("CajasPopStudio.anterior-" + (Get-Date -Format "HHmmss") + ".exe") }
}
$argumentos = @("/nologo", "/target:winexe", "/optimize+", "/codepage:65001", "/win32icon:$ico", "/out:$exe",
  "/r:System.Drawing.dll", "/r:System.Windows.Forms.dll", "/r:System.Runtime.Serialization.dll", "/r:System.Core.dll") + $fuentesCs
& $csc $argumentos
if ($LASTEXITCODE -ne 0) { throw "Error de compilacion" }
"OK -> $dist\CajasPopStudio.exe"
