Add-Type -AssemblyName System.Drawing

function New-IconBitmap([int]$size) {
  $bmp = New-Object System.Drawing.Bitmap($size, $size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
  $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
  $g.Clear([System.Drawing.Color]::Transparent)
  [single]$s = $size

  # 圆角方形渐变背景
  $path = New-Object System.Drawing.Drawing2D.GraphicsPath
  [single]$d = $s * 0.45
  $path.AddArc(0, 0, $d, $d, 180, 90)
  $path.AddArc($s - $d, 0, $d, $d, 270, 90)
  $path.AddArc($s - $d, $s - $d, $d, $d, 0, 90)
  $path.AddArc(0, $s - $d, $d, $d, 90, 90)
  $path.CloseFigure()
  $rectF = New-Object System.Drawing.RectangleF(0, 0, $s, $s)
  $lg = New-Object System.Drawing.Drawing2D.LinearGradientBrush($rectF, [System.Drawing.Color]::FromArgb(255, 148, 88), [System.Drawing.Color]::FromArgb(255, 82, 30), 90)
  $g.FillPath($lg, $path)

  $white = [System.Drawing.Color]::White
  $wb = New-Object System.Drawing.SolidBrush($white)

  # 胶囊
  $p1 = New-Object System.Drawing.Drawing2D.GraphicsPath
  [single]$x = 0.395 * $s; [single]$y = 0.18 * $s; [single]$w = 0.21 * $s; [single]$h = 0.40 * $s; [single]$dd = 0.21 * $s
  $p1.AddArc($x, $y, $dd, $dd, 180, 90)
  $p1.AddArc($x + $w - $dd, $y, $dd, $dd, 270, 90)
  $p1.AddArc($x + $w - $dd, $y + $h - $dd, $dd, $dd, 0, 90)
  $p1.AddArc($x, $y + $h - $dd, $dd, $dd, 90, 90)
  $p1.CloseFigure()
  $g.FillPath($wb, $p1)

  # 弧形支架
  $pen = New-Object System.Drawing.Pen($white, [single]($s * 0.048))
  $pen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
  $pen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
  [single]$arcR = 0.185 * $s
  [single]$ax = 0.5 * $s - $arcR
  [single]$ay = 0.44 * $s - $arcR
  $g.DrawArc($pen, $ax, $ay, $arcR * 2, $arcR * 2, 24, 132)

  # 支杆
  $p2 = New-Object System.Drawing.Drawing2D.GraphicsPath
  [single]$x2 = 0.476 * $s; [single]$y2 = 0.625 * $s; [single]$w2 = 0.048 * $s; [single]$h2 = 0.16 * $s; [single]$dd2 = 0.048 * $s
  $p2.AddArc($x2, $y2, $dd2, $dd2, 180, 90)
  $p2.AddArc($x2 + $w2 - $dd2, $y2, $dd2, $dd2, 270, 90)
  $p2.AddArc($x2 + $w2 - $dd2, $y2 + $h2 - $dd2, $dd2, $dd2, 0, 90)
  $p2.AddArc($x2, $y2 + $h2 - $dd2, $dd2, $dd2, 90, 90)
  $p2.CloseFigure()
  $g.FillPath($wb, $p2)

  # 底座
  $p3 = New-Object System.Drawing.Drawing2D.GraphicsPath
  [single]$x3 = 0.385 * $s; [single]$y3 = 0.775 * $s; [single]$w3 = 0.23 * $s; [single]$h3 = 0.05 * $s; [single]$dd3 = 0.05 * $s
  $p3.AddArc($x3, $y3, $dd3, $dd3, 180, 90)
  $p3.AddArc($x3 + $w3 - $dd3, $y3, $dd3, $dd3, 270, 90)
  $p3.AddArc($x3 + $w3 - $dd3, $y3 + $h3 - $dd3, $dd3, $dd3, 0, 90)
  $p3.AddArc($x3, $y3 + $h3 - $dd3, $dd3, $dd3, 90, 90)
  $p3.CloseFigure()
  $g.FillPath($wb, $p3)

  $g.Dispose()
  return $bmp
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$pngs = @()
foreach ($sz in $sizes) {
  $bmp = New-IconBitmap -size $sz
  $ms = New-Object System.IO.MemoryStream
  $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
  $pngs += , $ms.ToArray()
  $bmp.Dispose()
  $ms.Dispose()
}

$outPath = Join-Path $PSScriptRoot '..\app.ico'
$fs = [System.IO.File]::Create($outPath)
$bw = New-Object System.IO.BinaryWriter($fs)
$bw.Write([UInt16]0)
$bw.Write([UInt16]1)
$bw.Write([UInt16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
  $sz = $sizes[$i]
  $data = $pngs[$i]
  [byte]$b = if ($sz -ge 256) { 0 } else { $sz }
  $bw.Write($b)
  $bw.Write($b)
  $bw.Write([byte]0)
  $bw.Write([byte]0)
  $bw.Write([UInt16]1)
  $bw.Write([UInt16]32)
  $bw.Write([UInt32]$data.Length)
  $bw.Write([UInt32]$offset)
  $offset += $data.Length
}
foreach ($data in $pngs) { $bw.Write($data) }
$bw.Flush()
$fs.Close()
Write-Host "icon written: $outPath"
