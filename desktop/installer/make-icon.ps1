<#
    Gera `desktop/src/BolsaMonitor.Desktop/Assets/app.ico` — o ícone do app.

    O desenho repete a marca da barra lateral: quadrado arredondado verde com
    três barras escuras subindo da esquerda para a direita. Desenhado aqui em vez
    de exportado de um editor para o arquivo poder ser regerado a qualquer
    momento, em qualquer tamanho, e para o repositório guardar a receita junto
    do binário.

    O `.ico` sai com todas as medidas que o Windows usa: 16 (árvore), 24/32
    (barra de tarefas), 48/64 (Explorer), 128/256 (visão de ícones grandes,
    painel de apps). Sem o 256 o Windows amplia o 48 e o ícone fica borrado.

    Cada imagem vai como DIB 32bpp (o formato clássico), não como PNG
    comprimido dentro do ICO. O PNG economiza uns 250 KB, mas o
    `System.Drawing.Icon` — usado pelo `NotifyIcon` da bandeja e por
    `Icon.ExtractAssociatedIcon` — não consegue decodificar entrada PNG e
    estoura "intervalo solicitado ultrapassa o fim da matriz". Tamanho não é
    problema aqui; um ícone que a bandeja lê é.
#>
param(
    [string]$OutputPath = ''
)

$ErrorActionPreference = 'Stop'

Add-Type -AssemblyName System.Drawing

if (-not $OutputPath) {
    $OutputPath = Join-Path $PSScriptRoot '..\src\BolsaMonitor.Desktop\Assets\app.ico'
}

$outputFile = [IO.Path]::GetFullPath($OutputPath)
$outputDir = Split-Path -Parent $outputFile

if (-not (Test-Path $outputDir)) {
    New-Item -ItemType Directory -Path $outputDir -Force | Out-Null
}

# Cores da marca, as mesmas do `Resources/Theme.xaml`.
$markColor = [System.Drawing.ColorTranslator]::FromHtml('#10B981')
$barColor = [System.Drawing.ColorTranslator]::FromHtml('#04140E')

function New-RoundedPath {
    param(
        [single]$X, [single]$Y, [single]$Width, [single]$Height, [single]$Radius
    )

    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $diameter = [single]($Radius * 2)

    if ($diameter -le 0) {
        $path.AddRectangle((New-Object System.Drawing.RectangleF($X, $Y, $Width, $Height)))
        return $path
    }

    $path.AddArc($X, $Y, $diameter, $diameter, 180, 90)
    $path.AddArc(($X + $Width - $diameter), $Y, $diameter, $diameter, 270, 90)
    $path.AddArc(($X + $Width - $diameter), ($Y + $Height - $diameter), $diameter, $diameter, 0, 90)
    $path.AddArc($X, ($Y + $Height - $diameter), $diameter, $diameter, 90, 90)
    $path.CloseFigure()

    return $path
}

function New-IconBitmap {
    param([int]$Size)

    $bitmap = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $graphics = [System.Drawing.Graphics]::FromImage($bitmap)

    try {
        $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
        $graphics.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
        $graphics.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality
        $graphics.Clear([System.Drawing.Color]::Transparent)

        # Uma folga de 4% evita que o quadrado encoste na borda do ícone.
        $inset = [single]($Size * 0.04)

        $tile = New-RoundedPath -X $inset -Y $inset `
            -Width ($Size - 2 * $inset) -Height ($Size - 2 * $inset) `
            -Radius ([single]($Size * 0.23))

        $markBrush = New-Object System.Drawing.SolidBrush($markColor)
        $barBrush = New-Object System.Drawing.SolidBrush($barColor)

        try {
            $graphics.FillPath($markBrush, $tile)

            # Três barras: a mais alta define a altura; as outras são frações dela.
            $heights = @(0.42, 0.66, 1.0)
            $barWidth = [single]($Size * 0.115)
            $gap = [single]($Size * 0.075)
            $baseline = [single]($Size * 0.76)
            $tallest = [single]($Size * 0.44)

            $totalWidth = 3 * $barWidth + 2 * $gap
            $startX = [single](($Size - $totalWidth) / 2)

            for ($i = 0; $i -lt 3; $i++) {
                $barHeight = [single]($tallest * $heights[$i])
                $x = [single]($startX + $i * ($barWidth + $gap))
                $y = [single]($baseline - $barHeight)

                $bar = New-RoundedPath -X $x -Y $y -Width $barWidth -Height $barHeight `
                    -Radius ([single]([Math]::Min($barWidth / 2, $Size * 0.05)))

                $graphics.FillPath($barBrush, $bar)
                $bar.Dispose()
            }
        }
        finally {
            $markBrush.Dispose()
            $barBrush.Dispose()
            $tile.Dispose()
        }
    }
    finally {
        $graphics.Dispose()
    }

    return $bitmap
}

<#
    DIB 32bpp como o ICO espera: cabeçalho BITMAPINFOHEADER, pixels BGRA de
    baixo para cima e, no fim, a máscara AND (1bpp, uma linha por linha da
    imagem, alinhada em 4 bytes). Com 32bpp a máscara é ignorada pelo Windows,
    mas o formato a exige — sem ela o ícone é recusado.

    A memória de um `Format32bppArgb` já é BGRA, então os pixels vão direto,
    linha por linha, de baixo para cima — sem converter byte a byte.
#>
function Get-IconDibBytes {
    param([System.Drawing.Bitmap]$Bitmap)

    $width = $Bitmap.Width
    $height = $Bitmap.Height
    $rect = New-Object System.Drawing.Rectangle(0, 0, $width, $height)

    $data = $Bitmap.LockBits(
        $rect,
        [System.Drawing.Imaging.ImageLockMode]::ReadOnly,
        [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)

    try {
        $stride = $data.Stride
        $buffer = New-Object byte[] ($stride * $height)
        [System.Runtime.InteropServices.Marshal]::Copy($data.Scan0, $buffer, 0, $buffer.Length)
    }
    finally {
        $Bitmap.UnlockBits($data)
    }

    $maskStride = [int]([Math]::Floor(($width + 31) / 32) * 4)
    $maskBytes = $maskStride * $height
    $pixelBytes = $width * $height * 4

    $stream = New-Object System.IO.MemoryStream
    $writer = New-Object System.IO.BinaryWriter($stream)

    try {
        $writer.Write([uint32]40)                 # tamanho do BITMAPINFOHEADER
        $writer.Write([int32]$width)
        $writer.Write([int32]($height * 2))       # XOR + AND
        $writer.Write([uint16]1)                  # planos
        $writer.Write([uint16]32)                 # bits por pixel
        $writer.Write([uint32]0)                  # BI_RGB
        $writer.Write([uint32]($pixelBytes + $maskBytes))
        $writer.Write([int32]0)
        $writer.Write([int32]0)
        $writer.Write([uint32]0)
        $writer.Write([uint32]0)

        for ($y = $height - 1; $y -ge 0; $y--) {
            $writer.Write($buffer, $y * $stride, $width * 4)
        }

        $writer.Write((New-Object byte[] $maskBytes))
        $writer.Flush()

        # `-NoEnumerate` é obrigatório: sem ele o PowerShell desmonta o byte[]
        # em um objeto por byte e o ICO sai com 125 bytes.
        Write-Output -NoEnumerate $stream.ToArray()
    }
    finally {
        $writer.Dispose()
        $stream.Dispose()
    }
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$images = @()

foreach ($size in $sizes) {
    $bitmap = New-IconBitmap -Size $size

    try {
        $images += , ([byte[]](Get-IconDibBytes -Bitmap $bitmap))
    }
    finally {
        $bitmap.Dispose()
    }
}

# ICONDIR + ICONDIRENTRY (6 + 16 por imagem) + as imagens em sequência.
$file = New-Object System.IO.MemoryStream
$writer = New-Object System.IO.BinaryWriter($file)

try {
    $writer.Write([uint16]0)             # reservado
    $writer.Write([uint16]1)             # 1 = ícone
    $writer.Write([uint16]$sizes.Count)

    $offset = 6 + 16 * $sizes.Count

    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $size = $sizes[$i]
        $bytes = $images[$i]

        # 256 é gravado como 0 no campo de largura/altura: é o que o formato manda.
        $dimension = if ($size -ge 256) { 0 } else { $size }

        $writer.Write([byte]$dimension)
        $writer.Write([byte]$dimension)
        $writer.Write([byte]0)           # paleta
        $writer.Write([byte]0)           # reservado
        $writer.Write([uint16]1)         # planos
        $writer.Write([uint16]32)        # bits por pixel
        $writer.Write([uint32]$bytes.Length)
        $writer.Write([uint32]$offset)

        $offset += $bytes.Length
    }

    foreach ($bytes in $images) {
        $writer.Write($bytes)
    }

    $writer.Flush()
    [IO.File]::WriteAllBytes($outputFile, $file.ToArray())
}
finally {
    $writer.Dispose()
    $file.Dispose()
}

$info = Get-Item $outputFile
Write-Output ('ico: ' + $info.FullName)
Write-Output ('ico-bytes: ' + $info.Length)
Write-Output ('ico-tamanhos: ' + ($sizes -join ','))

# O instalador (Burn) quer um PNG para o canto da janela: o `.ico` não serve
# porque o ThmUtil carrega a imagem por WIC.
$logoDir = Join-Path $PSScriptRoot 'assets'

if (-not (Test-Path $logoDir)) {
    New-Item -ItemType Directory -Path $logoDir -Force | Out-Null
}

$logoPath = Join-Path $logoDir 'logo.png'
$logoBitmap = New-IconBitmap -Size 96

try {
    $logoBitmap.Save($logoPath, [System.Drawing.Imaging.ImageFormat]::Png)
    Write-Output ('logo: ' + $logoPath)
}
finally {
    $logoBitmap.Dispose()
}
