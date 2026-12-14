<#
.SYNOPSIS
    专门用于在本地 AutoCAD 中按 6 大节点构造类别的正确三维局部视角重新截取全部 32 类节点缩略图（docs/images/connections/*.png），
    并支持仅执行缩略图命名与完整性审计（-AuditOnly）。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-ConnectionThumbnails.ps1
    pwsh -ExecutionPolicy Bypass -File tools\Update-ConnectionThumbnails.ps1 -AuditOnly
    pwsh -ExecutionPolicy Bypass -File tools\Update-ConnectionThumbnails.ps1 -SkipBuild -AutoCADDir "C:\Program Files\Autodesk\AutoCAD 2026"
#>
[CmdletBinding()]
param(
    [string]$AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2021',
    [switch]$SkipBuild,
    [switch]$AuditOnly,
    [int]$TimeoutSeconds = 300
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$docsDir = Join-Path $repoRoot 'docs'
$imagesDir = Join-Path $docsDir 'images'
$connDir = Join-Path $imagesDir 'connections'
$galleryDir = Join-Path $repoRoot '_gallery'
$releaseDir = Join-Path $repoRoot 'SteelStructureSuite\bin\Release'
$bundle21 = 'C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\Contents\2021'

# 1. 解析 ConnectionEnums.cs 中的全部 32 类 ConnectionType（按枚举值升序，与 SS_GALLERY_CONN_STEP 索引严格一致）
$connEnumPath = Join-Path $repoRoot 'SteelStructureSuite\Domain\Connection\ConnectionEnums.cs'
if (-not (Test-Path $connEnumPath)) {
    throw "未找到节点枚举定义文件: $connEnumPath"
}

$connEnumLines = Get-Content -Path $connEnumPath -Encoding UTF8
$inConnEnum = $false
$connPairs = @()
foreach ($line in $connEnumLines) {
    if ($line -match 'enum\s+ConnectionType\b') { $inConnEnum = $true; continue }
    if ($inConnEnum -and $line -match '^\s*\}') { break }
    if ($inConnEnum -and $line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
        $connPairs += [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
    }
}
$orderedConnNames = ($connPairs | Sort-Object Id | Select-Object -ExpandProperty Name)
if ($orderedConnNames.Count -ne 46) {
    Write-Warning "解析到的 ConnectionType 数量为 $($orderedConnNames.Count)（预期 46 类），请核对 ConnectionEnums.cs。"
}

# 2. 按 6 大节点构造家族配置专属三维局部视角（_-VPOINT）与缩放系数，避免单一 _SWISO 造成柱脚底板/端板螺栓/斜撑节点板遮挡
$viewProfiles = @{
    # 一、柱脚与预埋锚固（7 类）：低仰角西南等轴测，清晰呈现水平底板(+Z法向)、竖柱(+Z)、锚栓/抗剪键(-Z)
    'ColumnBasePlate'             = @{ Group = '柱脚(7类)'; VPoint = '-1.35,-1.45,0.75'; Zoom = '0.84x' }
    'ColumnBasePinned'            = @{ Group = '柱脚(7类)'; VPoint = '-1.35,-1.45,0.75'; Zoom = '0.84x' }
    'ColumnBaseShearKey'          = @{ Group = '柱脚(7类)'; VPoint = '-1.35,-1.45,0.68'; Zoom = '0.84x' }
    'ColumnBaseEmbedded'          = @{ Group = '柱脚(7类)'; VPoint = '-1.40,-1.40,0.72'; Zoom = '0.82x' }
    'ColumnBaseEncased'           = @{ Group = '柱脚(7类)'; VPoint = '-1.35,-1.45,0.75'; Zoom = '0.84x' }
    'ColumnBaseSocket'            = @{ Group = '柱脚(7类)'; VPoint = '-1.35,-1.45,0.78'; Zoom = '0.84x' }
    'EmbeddedAnchorPlate'         = @{ Group = '柱脚(7类)'; VPoint = '-1.30,-1.45,0.82'; Zoom = '0.84x' }

    # 二、梁柱节点（7 类）：东南斜前视角，清晰呈现竖柱(+Z)、横梁(+X)、竖直端板/剪力板与水平螺栓群
    'BeamColumnEndPlateMoment'    = @{ Group = '梁柱(7类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamColumnFlushEndPlate'     = @{ Group = '梁柱(7类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamColumnWeldedBoltedMoment'= @{ Group = '梁柱(7类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamColumnFlangePlateMoment' = @{ Group = '梁柱(7类)'; VPoint = '1.25,-1.50,0.78'; Zoom = '0.86x' }
    'BeamColumnRbsDogbone'        = @{ Group = '梁柱(7类)'; VPoint = '1.20,-1.45,0.82'; Zoom = '0.85x' }
    'BeamColumnDoubleAngleShear'  = @{ Group = '梁柱(7类)'; VPoint = '1.30,-1.55,0.62'; Zoom = '0.86x' }
    'CantileverCorbelBracket'     = @{ Group = '梁柱(7类)'; VPoint = '1.20,-1.60,0.58'; Zoom = '0.85x' }

    # 三、梁梁/屋脊/檩条/吊车/加劲肋（10 类）：略高仰角三维斜视，清晰展示主次梁切角、屋脊坡度、檩条搭接、制动板与车挡
    'BeamToBeamShearPlate'        = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.45,0.92'; Zoom = '0.85x' }
    'BeamSpliceBolted'            = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.10,-1.50,0.88'; Zoom = '0.85x' }
    'BeamSpliceEndPlate'          = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.50,0.85'; Zoom = '0.85x' }
    'BeamCantileverSplice'        = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.20,-1.50,0.82'; Zoom = '0.85x' }
    'PortalFrameRidgeEndPlate'    = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '0.95,-1.65,0.72'; Zoom = '0.86x' }
    'PurlinCzLapConnection'       = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.10,-1.45,0.95'; Zoom = '0.85x' }
    'PurlinKneeBraceConnection'   = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.55,0.75'; Zoom = '0.85x' }
    'CraneBrakePlateConnection'   = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.35,1.05'; Zoom = '0.85x' }
    'CraneRailClampStop'          = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.40,0.98'; Zoom = '0.85x' }
    'WebStiffenerRibDetail'       = @{ Group = '梁梁/屋脊/檩条/吊车(10类)'; VPoint = '1.15,-1.55,0.78'; Zoom = '0.86x' }

    # 四、支撑（3 类）：正斜视节点板共面方向，清晰呈现斜撑轴线、节点板/耳板与销轴/螺栓群
    'BraceGussetPlate'            = @{ Group = '支撑(3类)'; VPoint = '0.85,-1.75,0.55'; Zoom = '0.85x' }
    'BracePinConnection'          = @{ Group = '支撑(3类)'; VPoint = '0.85,-1.75,0.55'; Zoom = '0.85x' }
    'BraceBrbConnection'          = @{ Group = '支撑(3类)'; VPoint = '0.85,-1.75,0.55'; Zoom = '0.85x' }

    # 五、柱拼接（1 类）：侧斜视上下柱段与翼缘/腹板拼接板
    'ColumnSpliceBolted'          = @{ Group = '柱拼接(1类)'; VPoint = '1.30,-1.40,0.80'; Zoom = '0.84x' }

    # 六、管相贯 / 球节点 / 圆管法兰（4 类）：三维空间斜视，清晰展示主管/斜支管夹角、空间球体与环向法兰螺栓
    'TubularKTJointWelded'        = @{ Group = '管/球/法兰(4类)'; VPoint = '1.05,-1.50,0.78'; Zoom = '0.85x' }
    'TubularYXJointWelded'        = @{ Group = '管/球/法兰(4类)'; VPoint = '1.05,-1.50,0.78'; Zoom = '0.85x' }
    'SpaceGridSphereNode'         = @{ Group = '管/球/法兰(4类)'; VPoint = '1.15,-1.35,0.92'; Zoom = '0.85x' }
    'PipeFlangeBolted'            = @{ Group = '管/球/法兰(4类)'; VPoint = '1.20,-1.40,0.82'; Zoom = '0.85x' }

    # 七、扩展 14 类深化节点（16G519 / 23G518-1 / JGJ 7）
    'BoxColumnThroughDiaphragm'       = @{ Group = '梁柱进阶(14类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BoxColumnInternalDiaphragmESW'   = @{ Group = '梁柱进阶(14类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamColumnWeakAxisMoment'        = @{ Group = '梁柱进阶(14类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamColumnHaunchedMoment'        = @{ Group = '梁柱进阶(14类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'BeamWebOpeningReinforced'        = @{ Group = '梁柱进阶(14类)'; VPoint = '1.15,-1.55,0.78'; Zoom = '0.86x' }
    'CfstColumnRingPlate'             = @{ Group = '梁柱进阶(14类)'; VPoint = '1.25,-1.55,0.65'; Zoom = '0.86x' }
    'ColumnSectionTransitionSplice'   = @{ Group = '梁柱进阶(14类)'; VPoint = '1.30,-1.40,0.80'; Zoom = '0.84x' }
    'RhsDirectWeldedJoint'            = @{ Group = '管/球/法兰(14类)'; VPoint = '1.05,-1.50,0.78'; Zoom = '0.85x' }
    'SpaceGridWeldedHollowSphere'     = @{ Group = '管/球/法兰(14类)'; VPoint = '1.15,-1.35,0.92'; Zoom = '0.85x' }
    'SpaceGridBoltedSphere'           = @{ Group = '管/球/法兰(14类)'; VPoint = '1.15,-1.35,0.92'; Zoom = '0.85x' }
    'BeamToBeamCopeSupport'           = @{ Group = '梁梁/屋脊(14类)'; VPoint = '1.15,-1.45,0.92'; Zoom = '0.85x' }
    'EccentricBraceLinkStiffener'     = @{ Group = '支撑(14类)'; VPoint = '0.85,-1.75,0.55'; Zoom = '0.85x' }
    'SteelBearingPlateSupport'        = @{ Group = '柱脚/支座(14类)'; VPoint = '1.20,-1.60,0.75'; Zoom = '0.85x' }
    'PurlinGirtBracketPlate'          = @{ Group = '檩条/附属(14类)'; VPoint = '1.10,-1.45,0.95'; Zoom = '0.85x' }
}

# 3. 缩略图命名与磁盘覆盖审计
Write-Host '[审计] 检查 docs/images/connections/*.png 与 32 类 ConnectionType 覆盖一致性...' -ForegroundColor Cyan
$missingPngs = @()
$existingPngs = @()
if (Test-Path $connDir) {
    $existingPngs = Get-ChildItem -Path $connDir -Filter '*.png' -File | Select-Object -ExpandProperty BaseName
}
foreach ($name in $orderedConnNames) {
    if ($existingPngs -notcontains $name) {
        $missingPngs += "$name.png"
    }
    if (-not $viewProfiles.ContainsKey($name)) {
        Write-Warning "节点 $name 未配置专属视角，将回退到默认视角。"
    }
}
$extraPngs = $existingPngs | Where-Object { $orderedConnNames -notcontains $_ }

Write-Host "  枚举节点总数: $($orderedConnNames.Count)"
Write-Host "  已有缩略图数: $($existingPngs.Count)"
Write-Host "  缺失缩略图数: $($missingPngs.Count)"
if ($missingPngs.Count -gt 0) {
    Write-Host ("  缺失清单: " + ($missingPngs -join ', ')) -ForegroundColor Yellow
}
if ($extraPngs.Count -gt 0) {
    Write-Host ("  冗余文件: " + (($extraPngs | ForEach-Object { "$_.png" }) -join ', ')) -ForegroundColor Yellow
}

if ($AuditOnly) {
    Write-Host '[完成] 已完成缩略图命名与目录审计（-AuditOnly 模式未启动 AutoCAD）。' -ForegroundColor Green
    exit 0
}

# 4. 创建输出目录并可选编译插件
New-Item -ItemType Directory -Force -Path $imagesDir, $connDir, $galleryDir | Out-Null

if (-not $SkipBuild) {
    Write-Host '[1/3] 编译 SteelStructureSuite (Release)...' -ForegroundColor Cyan
    $isNet8Host = Test-Path (Join-Path $AutoCADDir 'acdbmgd.runtimeconfig.json')
    $tfm = if ($isNet8Host) { 'net8.0-windows' } else { 'net48' }
    dotnet build (Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj') -c Release "-p:AutoCADDir=$AutoCADDir" "-p:TargetFramework=$tfm"
    if ($LASTEXITCODE -ne 0) { throw 'SteelStructureSuite 编译失败' }

    $dllPath = Join-Path $releaseDir 'SteelStructureSuite.dll'
    if (Test-Path $bundle21 -and (Test-Path $dllPath)) {
        Copy-Item $dllPath (Join-Path $bundle21 'SteelStructureSuite.dll') -Force
    }
}

# 5. 生成 AutoCAD 本地三维重绘截图脚本（逐类切换专属 _-VPOINT）
Write-Host '[2/3] 生成 AutoCAD 32 类节点分视角截图脚本并执行...' -ForegroundColor Cyan
Remove-Item -Force -ErrorAction SilentlyContinue "$connDir\*.png"
Set-Content -Path (Join-Path $galleryDir 'conn_index.txt') -Value '0' -NoNewline

$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('_FILEDIA 0')
$lines.Add('_SECURELOAD 0')
$lines.Add('_GRIDMODE 0')
$lines.Add('_LOGFILEON')
$lines.Add('SS_GALLERY_LIGHT_BG')
$lines.Add('_VSCURRENT _Realistic')

foreach ($cname in $orderedConnNames) {
    $profile = if ($viewProfiles.ContainsKey($cname)) { $viewProfiles[$cname] } else { @{ Group = '默认'; VPoint = '1.20,-1.45,0.80'; Zoom = '0.85x' } }
    $lines.Add('SS_GALLERY_CONN_STEP')
    $lines.Add("_-VPOINT $($profile.VPoint)")
    $lines.Add('_ZOOM _E')
    $lines.Add("_ZOOM $($profile.Zoom)")
    $lines.Add('_REGEN')
    $lines.Add("_PNGOUT `"$connDir\$cname.png`"")
    $lines.Add('')
}

$lines.Add('SS_GALLERY_RESTORE_BG')
$lines.Add('_LOGFILEOFF')
$lines.Add('_QUIT')
$lines.Add('_N')
$lines.Add('')

$scrPath = Join-Path $galleryDir 'update_connection_thumbnails.scr'
Set-Content -Path $scrPath -Value ($lines -join "`r`n") -Encoding ASCII

$acadExe = Join-Path $AutoCADDir 'acad.exe'
if (-not (Test-Path $acadExe)) {
    throw "未找到 AutoCAD 可执行文件: $acadExe（可通过 -AutoCADDir 指定安装路径）"
}

$argsList = @('/nologo', '/b', "`"$scrPath`"")
$env:SS_GALLERY_OUT = $galleryDir
$proc = Start-Process -FilePath $acadExe -ArgumentList $argsList -PassThru
if (-not $proc.WaitForExit($TimeoutSeconds * 1000)) {
    Write-Warning "AutoCAD 超过 ${TimeoutSeconds}s 未自动退出，已强制结束进程。"
    $proc.Kill()
}

# 6. 浅色背景统一裁剪并同步到发布目录
Write-Host '[3/3] 浅色背景智能裁剪并同步至发布目录...' -ForegroundColor Cyan
$postScript = @'
param([string]$nDir)
Add-Type -AssemblyName System.Drawing
$csCrop = @"
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

public static class ConnThumbPostProcessor
{
    public static void ConvertToLightCropped(string pngPath)
    {
        if (!File.Exists(pngPath)) return;
        byte[] bytes = File.ReadAllBytes(pngPath);
        using (var ms = new MemoryStream(bytes))
        using (var srcRaw = (Bitmap)Image.FromStream(ms))
        using (var src = srcRaw.PixelFormat == PixelFormat.Format32bppArgb
            ? (Bitmap)srcRaw.Clone()
            : srcRaw.Clone(new Rectangle(0, 0, srcRaw.Width, srcRaw.Height), PixelFormat.Format32bppArgb))
        {
            int w = src.Width, h = src.Height;
            var rect = new Rectangle(0, 0, w, h);
            BitmapData data = src.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = Math.Abs(data.Stride);
            byte[] buf = new byte[stride * h];
            Marshal.Copy(data.Scan0, buf, 0, buf.Length);

            int minX = w, minY = h, maxX = -1, maxY = -1;
            const int darkBgR = 33, darkBgG = 40, darkBgB = 48;
            const int lightBgR = 248, lightBgG = 250, lightBgB = 252;
            for (int y = 0; y < h; y++)
            {
                int row = y * stride;
                for (int x = 0; x < w; x++)
                {
                    int idx = row + x * 4;
                    byte b = buf[idx], g = buf[idx + 1], r = buf[idx + 2];
                    bool isTopRightButtons = x > w - 70 && y < 32;
                    bool isDarkBg = Math.Abs(r - darkBgR) <= 18 && Math.Abs(g - darkBgG) <= 18 && Math.Abs(b - darkBgB) <= 18;
                    bool isLightBg = Math.Abs(r - lightBgR) <= 10 && Math.Abs(g - lightBgG) <= 10 && Math.Abs(b - lightBgB) <= 10;
                    if (isDarkBg || isLightBg || isTopRightButtons)
                    {
                        buf[idx] = 252; buf[idx + 1] = 250; buf[idx + 2] = 248; buf[idx + 3] = 255;
                    }
                    else
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
                }
            }
            Marshal.Copy(buf, 0, data.Scan0, buf.Length);
            src.UnlockBits(data);

            const int outW = 960, outH = 640;
            using (var dst = new Bitmap(outW, outH, PixelFormat.Format32bppArgb))
            using (var g = Graphics.FromImage(dst))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.FromArgb(248, 250, 252));
                if (maxX > minX && maxY > minY)
                {
                    int bw = maxX - minX + 1, bh = maxY - minY + 1;
                    int pad = (int)(Math.Max(bw, bh) * 0.12);
                    int cx0 = Math.Max(0, minX - pad), cy0 = Math.Max(0, minY - pad);
                    int cx1 = Math.Min(w - 1, maxX + pad), cy1 = Math.Min(h - 1, maxY + pad);
                    int cw = cx1 - cx0 + 1, ch = cy1 - cy0 + 1;
                    double scale = Math.Min((outW - 32.0) / cw, (outH - 32.0) / ch);
                    int dw = Math.Max(1, (int)(cw * scale)), dh = Math.Max(1, (int)(ch * scale));
                    int dx = (outW - dw) / 2, dy = (outH - dh) / 2;
                    g.DrawImage(src, new Rectangle(dx, dy, dw, dh), new Rectangle(cx0, cy0, cw, ch), GraphicsUnit.Pixel);
                }
                dst.Save(pngPath, ImageFormat.Png);
            }
        }
    }
}
"@
Add-Type -TypeDefinition $csCrop -ReferencedAssemblies System.Drawing
Get-ChildItem "$nDir\*.png" -ErrorAction SilentlyContinue | ForEach-Object {
    [ConnThumbPostProcessor]::ConvertToLightCropped($_.FullName)
}
'@

$postPs1 = Join-Path $galleryDir 'post_crop_connections.ps1'
Set-Content -Path $postPs1 -Value $postScript -Encoding UTF8
powershell.exe -NoProfile -ExecutionPolicy Bypass -File $postPs1 $connDir
if ($LASTEXITCODE -ne 0) { throw '节点缩略图浅色背景裁剪失败' }

$releaseConnDir = Join-Path $releaseDir 'images\connections'
New-Item -ItemType Directory -Force -Path $releaseConnDir | Out-Null
Copy-Item "$connDir\*.png" $releaseConnDir -Force -ErrorAction SilentlyContinue

if (Test-Path $bundle21) {
    $bundleConnDir = Join-Path $bundle21 'images\connections'
    New-Item -ItemType Directory -Force -Path $bundleConnDir | Out-Null
    Copy-Item "$connDir\*.png" $bundleConnDir -Force -ErrorAction SilentlyContinue
}

$finalCount = (Get-ChildItem "$connDir\*.png" -ErrorAction SilentlyContinue).Count
Write-Host "完成！已重新生成节点缩略图数量: $finalCount / $($orderedConnNames.Count)" -ForegroundColor Green
