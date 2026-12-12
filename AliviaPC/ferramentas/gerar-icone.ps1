<#
.SYNOPSIS
    Gera o icone do AliviaPC (assets\AliviaPC.ico + previa PNG).

.DESCRIPTION
    Quadrado arredondado verde-azulado com um velocimetro branco e o ponteiro
    na faixa baixa (maquina aliviada). Tamanhos 16 a 256 px.
    Formato compativel com o Windows XP: imagens 16-48 px em DIB (bitmap 32 bits
    com mascara), e so a de 256 px em PNG (o XP ignora essa).
    Rodar uma vez e guardar o .ico; o compilar.cmd so usa o arquivo pronto.
#>
param([string]$Saida = (Join-Path $PSScriptRoot '..\assets'))

Add-Type -AssemblyName System.Drawing
$ErrorActionPreference = 'Stop'
New-Item -ItemType Directory -Force -Path $Saida | Out-Null

function Get-Arredondado([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = 2 * $r
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function New-Icone([int]$t) {
    $bmp = New-Object System.Drawing.Bitmap($t, $t, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.CompositingQuality = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $pequeno = $t -le 24

    # Fundo: quadrado arredondado em degrade verde-azulado
    $m = [Math]::Max(0.5, $t * 0.03)
    $fundo = Get-Arredondado $m $m ($t - 2 * $m) ($t - 2 * $m) ([float]($t * 0.2))
    $rect = New-Object System.Drawing.RectangleF([float]0, [float]0, [float]$t, [float]$t)
    $deg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rect, [System.Drawing.Color]::FromArgb(255, 16, 185, 129), [System.Drawing.Color]::FromArgb(255, 8, 98, 125), 90.0)
    $g.FillPath($deg, $fundo)
    if (-not $pequeno) {
        $rb = New-Object System.Drawing.RectangleF([float]0, [float]0, [float]$t, [float]($t * 0.5))
        $gb = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rb, [System.Drawing.Color]::FromArgb(45, 255, 255, 255), [System.Drawing.Color]::FromArgb(0, 255, 255, 255), 90.0)
        $g.FillPath($gb, $fundo)
    }

    # Velocimetro: arco branco de 180 graus (parte de cima)
    $cx = $t * 0.5; $cy = $t * 0.62
    $r = $t * 0.32
    $esp = [float][Math]::Max(1.6, $t * 0.09)
    $arco = New-Object System.Drawing.Pen([System.Drawing.Color]::White, $esp)
    $arco.StartCap = 'Round'; $arco.EndCap = 'Round'
    $g.DrawArc($arco, [float]($cx - $r), [float]($cy - $r), [float](2 * $r), [float](2 * $r), [float]180, [float]180)

    # Faixa verde-clara na parte baixa (inicio do arco) = carga leve
    if (-not $pequeno) {
        $leve = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 167, 243, 208), $esp)
        $leve.StartCap = 'Round'; $leve.EndCap = 'Flat'
        $g.DrawArc($leve, [float]($cx - $r), [float]($cy - $r), [float](2 * $r), [float](2 * $r), [float]180, [float]55)
        # Marcas da escala
        $marca = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(200, 255, 255, 255), [float][Math]::Max(1.0, $t * 0.025))
        foreach ($a in 210, 240, 270, 300, 330) {
            $rad = $a * [Math]::PI / 180
            $r1 = $r * 0.62; $r2 = $r * 0.74
            $g.DrawLine($marca, [float]($cx + $r1 * [Math]::Cos($rad)), [float]($cy + $r1 * [Math]::Sin($rad)), [float]($cx + $r2 * [Math]::Cos($rad)), [float]($cy + $r2 * [Math]::Sin($rad)))
        }
    }

    # Ponteiro apontando para a faixa baixa (~205 graus)
    $ang = 205 * [Math]::PI / 180
    $comp = $r * 0.82
    $ponteiro = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 254, 240, 138), [float][Math]::Max(1.6, $t * 0.075))
    $ponteiro.StartCap = 'Round'; $ponteiro.EndCap = 'Round'
    $g.DrawLine($ponteiro, [float]$cx, [float]$cy, [float]($cx + $comp * [Math]::Cos($ang)), [float]($cy + $comp * [Math]::Sin($ang)))
    $cubo = [float][Math]::Max(2.0, $t * 0.13)
    $g.FillEllipse([System.Drawing.Brushes]::White, [float]($cx - $cubo / 2), [float]($cy - $cubo / 2), $cubo, $cubo)

    # Seta para baixo (alivio) no canto inferior, so nos tamanhos grandes
    if (-not $pequeno) {
        $s = $t * 0.10; $sx = $cx; $sy = $t * 0.80
        $seta = @(
            (New-Object System.Drawing.PointF([float]($sx - $s), [float]($sy - $s * 0.4))),
            (New-Object System.Drawing.PointF([float]($sx + $s), [float]($sy - $s * 0.4))),
            (New-Object System.Drawing.PointF([float]$sx, [float]($sy + $s * 0.7)))
        )
        $g.FillPolygon((New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(230, 255, 255, 255))), [System.Drawing.PointF[]]$seta)
    }
    $g.Dispose()
    return $bmp
}

# DIB 32 bits (BITMAPINFOHEADER + pixels BGRA de baixo para cima + mascara AND), lido do XP em diante
function Get-Dib([System.Drawing.Bitmap]$b) {
    $t = $b.Width
    $ms = New-Object System.IO.MemoryStream
    $w = New-Object System.IO.BinaryWriter($ms)
    $w.Write([int]40); $w.Write([int]$t); $w.Write([int]($t * 2)); $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0); $w.Write([int]0)
    for ($y = $t - 1; $y -ge 0; $y--) {
        for ($x = 0; $x -lt $t; $x++) {
            $c = $b.GetPixel($x, $y)
            $w.Write([byte]$c.B); $w.Write([byte]$c.G); $w.Write([byte]$c.R); $w.Write([byte]$c.A)
        }
    }
    $linhaMascara = [int]([Math]::Ceiling($t / 32.0) * 4)
    for ($y = $t - 1; $y -ge 0; $y--) {
        $linha = New-Object byte[] $linhaMascara
        for ($x = 0; $x -lt $t; $x++) {
            if ($b.GetPixel($x, $y).A -lt 128) { $linha[[int][Math]::Floor($x / 8)] = $linha[[int][Math]::Floor($x / 8)] -bor (0x80 -shr ($x % 8)) }
        }
        $w.Write($linha)
    }
    $w.Flush()
    return , $ms.ToArray()
}

$tamanhos = 16, 24, 32, 48, 256
$imagens = foreach ($t in $tamanhos) {
    $b = New-Icone $t
    if ($t -eq 256) {
        $ms = New-Object System.IO.MemoryStream
        $b.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
        $b.Save((Join-Path $Saida 'AliviaPC.png'), [System.Drawing.Imaging.ImageFormat]::Png)
        $dados = $ms.ToArray()
    } else { $dados = Get-Dib $b }
    $b.Dispose()
    , $dados
}

$ico = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter($ico)
$w.Write([int16]0); $w.Write([int16]1); $w.Write([int16]$tamanhos.Count)
$deslocamento = 6 + 16 * $tamanhos.Count
for ($i = 0; $i -lt $tamanhos.Count; $i++) {
    $t = $tamanhos[$i]; $lado = if ($t -ge 256) { 0 } else { $t }
    $w.Write([byte]$lado); $w.Write([byte]$lado); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([int16]1); $w.Write([int16]32)
    $w.Write([int]$imagens[$i].Length); $w.Write([int]$deslocamento)
    $deslocamento += $imagens[$i].Length
}
foreach ($img in $imagens) { $w.Write($img) }
$w.Flush()
[System.IO.File]::WriteAllBytes((Join-Path $Saida 'AliviaPC.ico'), $ico.ToArray())
"Icone gerado em " + (Resolve-Path (Join-Path $Saida 'AliviaPC.ico'))
