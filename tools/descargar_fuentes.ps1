# Descarga fuentes libres (Google Fonts, licencia OFL/Apache) a la carpeta dist\fuentes
# No instala nada en Windows: la app las carga desde su propia carpeta.
param([string]$Destino = (Join-Path $PSScriptRoot "..\dist\fuentes"))

$lista = [ordered]@{
  "Pop (estilo caja)" = @("Fredoka","Lilita One","Titan One","Luckiest Guy","Baloo 2","Chewy","Bowlby One","Paytone One","Passion One","Sigmar One","Rubik","Nunito","Poppins","Montserrat")
  "Franquicia" = @("Oswald","Bebas Neue","Anton","Archivo Black","League Gothic","Teko","Roboto Condensed","Fjalla One","Big Shoulders Display","Saira Condensed")
  "Anime" = @("Bangers","Dela Gothic One","Reggae One","Rampart One","Potta One","Mochiy Pop One","Zen Dots","DotGothic16","Yusei Magic","Train One","Stick","Kaisei Decol","RocknRoll One","Hachi Maru Pop","Kosugi Maru")
  "Ciencia ficcion" = @("Orbitron","Audiowide","Michroma","Exo 2","Russo One","Oxanium","Aldrich","Turret Road","Syncopate","Wallpoet","Major Mono Display","Quantico","Electrolize","Chakra Petch")
  "Terror" = @("Creepster","Nosifer","Butcherman","Eater","Metal Mania","Frijole","Griffy","Jolly Lodger","Rubik Wet Paint","Sedgwick Ave Display")
  "Fantasia" = @("Cinzel","Cinzel Decorative","MedievalSharp","Uncial Antiqua","Pirata One","UnifrakturMaguntia","Almendra","Metamorphous","New Rocker","Macondo")
  "Comic" = @("Permanent Marker","Comic Neue","Bungee","Bungee Shade","Bungee Inline","Carter One","Sniglet","Rubik Mono One","Shrikhand","Knewave","Racing Sans One","Boogaloo","Gochi Hand","Freckle Face")
  "Retro y gamer" = @("Press Start 2P","VT323","Silkscreen","Pacifico","Lobster","Righteous","Monoton","Faster One","Rubik Glitch","Black Ops One","Special Elite","Abril Fatface","Alfa Slab One","Ultra","Rye","Graduate")
}

New-Item -ItemType Directory -Force $Destino | Out-Null
$cat = @(); $ok = 0; $fail = @()
foreach ($c in $lista.Keys) {
  foreach ($fam in $lista[$c]) {
    $base = ($fam -replace " ","")
    $q = ($fam -replace " ","+")
    foreach ($w in @(400,700,900)) {
      $archivo = Join-Path $Destino ("{0}-{1}.ttf" -f $base,$w)
      if (Test-Path $archivo) { continue }
      $css = (& curl.exe -s -A "curl/8" ("https://fonts.googleapis.com/css2?family={0}:wght@{1}" -f $q,$w)) -join "`n"
      $m = [regex]::Match($css, "url\((https://[^)]+\.ttf)\)")
      if (-not $m.Success -and $w -eq 400) {
        $css = (& curl.exe -s -A "curl/8" ("https://fonts.googleapis.com/css2?family={0}" -f $q)) -join "`n"
        $m = [regex]::Match($css, "url\((https://[^)]+\.ttf)\)")
      }
      if (-not $m.Success) { if ($w -eq 400) { $fail += $fam }; continue }
      & curl.exe -s -L -o $archivo $m.Groups[1].Value
      if ($w -eq 400) { $ok++ }
    }
    $cat += "{0}|{1}" -f $c,$fam
  }
}
$cat | Set-Content -Encoding UTF8 (Join-Path $Destino "categorias.txt")
"Familias descargadas: $ok"
if ($fail.Count) { "Fallaron: " + ($fail -join ", ") }
