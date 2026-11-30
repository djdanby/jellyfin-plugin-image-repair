# Generates logo.png (640x360) for the Image Repair plugin.
param([string]$Out = (Join-Path $PSScriptRoot '..\logo.png'))

Add-Type -AssemblyName System.Drawing
$W = 640; $H = 360
$bmp = New-Object System.Drawing.Bitmap $W, $H
$g = [System.Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = 'AntiAlias'
$g.TextRenderingHint = 'AntiAliasGridFit'
$g.InterpolationMode = 'HighQualityBicubic'

function New-RoundRect([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}

function Add-Silhouette($gr, [float]$cx, [float]$top, [float]$s, $brush) {
    $gr.FillEllipse($brush, $cx - 22 * $s, $top, 44 * $s, 44 * $s)
    $body = New-Object System.Drawing.Drawing2D.GraphicsPath
    $body.AddArc($cx - 40 * $s, $top + 52 * $s, 80 * $s, 70 * $s, 180, 180)
    $body.AddLine($cx + 40 * $s, $top + 87 * $s, $cx + 40 * $s, $top + 100 * $s)
    $body.AddLine($cx + 40 * $s, $top + 100 * $s, $cx - 40 * $s, $top + 100 * $s)
    $body.CloseFigure()
    $gr.FillPath($brush, $body)
}

# Background: deep navy -> Jellyfin purple/blue
$bg = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 0, 0), (New-Object System.Drawing.Point $W, $H), ([System.Drawing.Color]::FromArgb(255, 16, 18, 38)), ([System.Drawing.Color]::FromArgb(255, 58, 32, 110))
$g.FillRectangle($bg, 0, 0, $W, $H)
$glow = New-Object System.Drawing.Drawing2D.GraphicsPath
$glow.AddEllipse(-120, 120, 520, 360)
$pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush $glow
$pgb.CenterColor = [System.Drawing.Color]::FromArgb(110, 0, 164, 220)
$pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 0, 164, 220))
$g.FillPath($pgb, $glow)

# Back card: broken / grey tile
$back = New-RoundRect 70 70 130 190 14
$g.TranslateTransform(135, 165); $g.RotateTransform(-9); $g.TranslateTransform(-135, -165)
$g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 58, 58, 66))), $back)
$dash = New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(160, 140, 140, 150)), 3
$dash.DashStyle = 'Dash'
$g.DrawPath($dash, $back)
$g.ResetTransform()

# Front card: repaired actor tile
$front = New-RoundRect 150 60 140 205 16
$shadow = New-RoundRect 156 70 140 205 16
$g.FillPath((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 0, 0, 0))), $shadow)
$fb = New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.Point 150, 60), (New-Object System.Drawing.Point 290, 265), ([System.Drawing.Color]::FromArgb(255, 0, 164, 220)), ([System.Drawing.Color]::FromArgb(255, 170, 92, 195))
$g.FillPath($fb, $front)
$g.SetClip($front)
Add-Silhouette $g 220 98 1.45 (New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(235, 255, 255, 255)))
$g.ResetClip()

# Green check badge
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(90, 0, 0, 0))), 249, 205, 76, 76)
$g.FillEllipse((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 67, 160, 71))), 245, 200, 76, 76)
$g.DrawEllipse((New-Object System.Drawing.Pen ([System.Drawing.Color]::FromArgb(255, 16, 18, 38)), 5), 245, 200, 76, 76)
$ck = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 9
$ck.StartCap = 'Round'; $ck.EndCap = 'Round'; $ck.LineJoin = 'Round'
$g.DrawLines($ck, [System.Drawing.PointF[]]@((New-Object System.Drawing.PointF 264, 240), (New-Object System.Drawing.PointF 278, 254), (New-Object System.Drawing.PointF 303, 223)))

# Title
$white = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::White)
$soft = New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(200, 200, 210, 235))
$f1 = New-Object System.Drawing.Font 'Segoe UI Semibold', 40, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$f2 = New-Object System.Drawing.Font 'Segoe UI', 18, ([System.Drawing.FontStyle]::Regular), ([System.Drawing.GraphicsUnit]::Pixel)
$g.DrawString('Image', $f1, $white, 352, 115)
$g.DrawString('Repair', $f1, $white, 352, 160)
$g.FillRectangle((New-Object System.Drawing.SolidBrush ([System.Drawing.Color]::FromArgb(255, 0, 164, 220))), 356, 216, 60, 4)
$g.DrawString('Cast & crew images', $f2, $soft, 354, 232)

$g.Dispose()
$bmp.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
Write-Output "Logo written: $Out"
