<#
.SYNOPSIS
    一键编译插件、启动 AutoCAD 2021 自动生成并更新所有文档图片（Ribbon、79 类构件与 12 类深化节点三维图、施工详图、材料表、主要 UI 界面）及 HTML 速查手册。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1
    pwsh -ExecutionPolicy Bypass -File tools\Update-DocImages.ps1 -SkipComponents
#>
[CmdletBinding()]
param(
    [string]$AutoCADDir = 'C:\Program Files\Autodesk\AutoCAD 2021',
    [switch]$SkipComponents,
    [switch]$SkipConnections,
    [int]$TimeoutSeconds = 360
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
$docsDir = Join-Path $repoRoot 'docs'
$imagesDir = Join-Path $docsDir 'images'
$compDir = Join-Path $imagesDir 'components'
$connDir = Join-Path $imagesDir 'connections'
$galleryDir = Join-Path $repoRoot '_gallery'
$bundle21 = 'C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle\Contents\2021'
$releaseDir = Join-Path $repoRoot 'SteelStructureSuite\bin\Release'

New-Item -ItemType Directory -Force -Path $imagesDir, $compDir, $connDir, $galleryDir | Out-Null

# ============================================================================
# 固定渲染设置（唯一事实来源，后续任何图库截图都以此为准，不再逐项覆盖）
#   1) _GRIDMODE 0      关闭栅格显示
#   2) SS_GALLERY_LIGHT_BG  浅色背景 #F8FAFC（由插件命令切换并可恢复）
#   3) _-VIEW _SWISO    轴测（西南等轴测）视图，全局固定
#   4) _VSCURRENT _Realistic  着色模式（真实着色，无网格、无棱边）
#      注意：必须使用「全局英文关键字」形式（下划线前缀）。写成数字编号（如 _VSCURRENT 4）
#      在中文 AutoCAD 2021 上会被判为无效选项并吞掉后续脚本行，整批出图卡死且退回二维线框，
#      这正是预览图出现线框的根因，务必不要再改回数字写法。
# ============================================================================
$renderSettings = [string[]]@(
    '_GRIDMODE 0',
    'SS_GALLERY_LIGHT_BG',
    '_-VIEW _SWISO',
    '_VSCURRENT _Realistic',
    '_ZOOM _E'
)

Write-Host '[1/4] 编译 SteelStructureSuite (net48 Release) 与测试程序集...' -ForegroundColor Cyan
dotnet build (Join-Path $repoRoot 'SteelStructureSuite\SteelStructureSuite.csproj') -c Release "-p:AutoCADDir=$AutoCADDir" -p:TargetFramework=net48
if ($LASTEXITCODE -ne 0) { throw 'SteelStructureSuite 编译失败' }

dotnet build (Join-Path $repoRoot 'SteelStructureSuite.Tests\SteelStructureSuite.Tests.csproj') -c Release
if ($LASTEXITCODE -ne 0) { throw 'SteelStructureSuite.Tests 编译失败' }

$dllPath = Join-Path $releaseDir 'SteelStructureSuite.dll'
if (Test-Path $bundle21) {
    Copy-Item $dllPath (Join-Path $bundle21 'SteelStructureSuite.dll') -Force
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle21 'images\components') | Out-Null
    Copy-Item "$imagesDir\*.png" (Join-Path $bundle21 'images\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$compDir\*.png" (Join-Path $bundle21 'images\components\') -Force -ErrorAction SilentlyContinue
}

Write-Host '[2/4] 生成 AutoCAD 2021 自动化测试与截图脚本...' -ForegroundColor Cyan
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('_FILEDIA 0')
$lines.Add('_SECURELOAD 0')
$lines.Add('_LOGFILEON')
$lines.Add('SS_RIBBON')
foreach ($renderSetting in $renderSettings) { $lines.Add($renderSetting) }

if (-not $SkipComponents) {
    Remove-Item -Force -ErrorAction SilentlyContinue "$compDir\*.png"
    Set-Content -Path (Join-Path $galleryDir 'gallery_index.txt') -Value '0' -NoNewline
    Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $galleryDir 'gallery_manifest.tsv')

    # 只解析 ParametricStructureType 主枚举，遇到第一个右花括号即停止；
    # 否则紧随其后的 SteelPlateShapeMode / SteelPlateOrientation / SteelPlateSurfaceType
    # 会被误读成构件，导致索引整体错位、图片与文件名对不上。
    $enumText = Get-Content (Join-Path $repoRoot 'SteelStructureSuite\Domain\Enums\ParametricStructureType.cs')
    $inMainEnum = $false
    $enumPairs = @()
    foreach ($line in $enumText) {
        if (-not $inMainEnum) {
            if ($line -match 'enum\s+ParametricStructureType\b') { $inMainEnum = $true }
            continue
        }
        if ($line -match '^\s*\}') { break }
        if ($line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
            $enumPairs += [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
        }
    }
    if ($enumPairs.Count -eq 0) { throw '未能从 ParametricStructureType.cs 解析出任何构件枚举' }
    $orderedNames = ($enumPairs | Sort-Object Id | Select-Object -ExpandProperty Name)

    foreach ($name in $orderedNames) {
        $lines.Add('SS_GALLERY_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_ZOOM 0.85x')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$compDir\$name.png`"")
        $lines.Add('')
    }

    # 额外截取 4 类异形钢板预设真实三维图（三角堰 / 矩形水槽 / 锥形泥斗 / 折板瓦楞）
    Set-Content -Path (Join-Path $galleryDir 'plate_preset_index.txt') -Value '0' -NoNewline
    foreach ($presetName in @('Plate_TriangularWeir', 'Plate_RectangularTrough', 'Plate_ConicalSludgeHopper', 'Plate_PathExtruded')) {
        $lines.Add('SS_GALLERY_PLATE_PRESET_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_ZOOM 0.85x')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$compDir\$presetName.png`"")
        $lines.Add('')
    }
}

if (-not $SkipConnections) {
    Remove-Item -Force -ErrorAction SilentlyContinue "$connDir\*.png"
    Set-Content -Path (Join-Path $galleryDir 'conn_index.txt') -Value '0' -NoNewline

    $connEnumText = Get-Content (Join-Path $repoRoot 'SteelStructureSuite\Domain\Connection\ConnectionEnums.cs')
    $inConnEnum = $false
    $connPairs = @()
    foreach ($line in $connEnumText) {
        if ($line -match 'enum\s+ConnectionType') { $inConnEnum = $true; continue }
        if ($inConnEnum -and $line -match '^\s*\}') { break }
        if ($inConnEnum -and $line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') {
            $connPairs += [PSCustomObject]@{ Name = $Matches[1]; Id = [int]$Matches[2] }
        }
    }
    $orderedConnNames = ($connPairs | Sort-Object Id | Select-Object -ExpandProperty Name)

    foreach ($cname in $orderedConnNames) {
        $lines.Add('SS_GALLERY_CONN_STEP')
        $lines.Add('_ZOOM _E')
        $lines.Add('_ZOOM 0.85x')
        $lines.Add('_REGEN')
        $lines.Add("_PNGOUT `"$connDir\$cname.png`"")
        $lines.Add('')
    }
}

# 全部构件/节点出图完成后，统一由插件做浅色背景 + 按模型范围裁剪（960x640）
$lines.Add('SS_GALLERY_CROP_IMAGES')
$lines.Add('')

# 关闭网格后截取材料统计表与施工详图
$lines.Add('_GRIDMODE 0')
$lines.Add('SS_GALLERY_TAKEOFF_TEST')
$lines.Add('_-VIEW _TOP')
$lines.Add('_VSCURRENT _2')
$lines.Add('_ZOOM _E')
$lines.Add('_REGEN')
$lines.Add("_PNGOUT `"$imagesDir\takeoff-sample.png`"")
$lines.Add('')

$lines.Add('_GRIDMODE 0')
$lines.Add('SS_GALLERY_DETAIL_DRAW')
$lines.Add('_-VIEW _TOP')
$lines.Add('_VSCURRENT _2')
$lines.Add('_ZOOM _E')
$lines.Add('_REGEN')
$lines.Add("_PNGOUT `"$imagesDir\detail-drawing.png`"")
$lines.Add('')

# 截取全部主要 WPF 业务窗口真实 UI
$lines.Add('SS_GALLERY_CAPTURE_UIS')
$lines.Add('SS_GALLERY_RESTORE_BG')
$lines.Add('_LOGFILEOFF')
$lines.Add('_QUIT')
$lines.Add('_N')
$lines.Add('')

$scrPath = Join-Path $galleryDir 'update_doc_images.scr'
Set-Content -Path $scrPath -Value ($lines -join "`r`n") -Encoding ASCII

Write-Host '[3/4] 启动 AutoCAD 2021 执行自动化测试与出图...' -ForegroundColor Cyan
$acadExe = Join-Path $AutoCADDir 'acad.exe'
$dwt = Join-Path $env:LOCALAPPDATA 'Autodesk\AutoCAD 2021\R24.0\chs\Template\acadiso.dwt'
$argsList = @('/nologo')
if (Test-Path $dwt) { $argsList += @('/t', "`"$dwt`"") }
$argsList += @('/b', "`"$scrPath`"")

$env:SS_GALLERY_OUT = $galleryDir
$runStart = Get-Date
$proc = Start-Process -FilePath $acadExe -ArgumentList $argsList -PassThru

# AutoCAD 跑完 .scr 后不一定会自行退出（_QUIT 常停在保存询问），
# 因此以「全部产物已生成且晚于本次启动时间」作为完成信号，再优雅关闭进程。
$sentinel = Join-Path $imagesDir 'ui-help.png'
$deadline = $runStart.AddSeconds($TimeoutSeconds)
$done = $false
while ((Get-Date) -lt $deadline) {
    if ($proc.HasExited) { $done = $true; break }
    if ((Test-Path $sentinel) -and (Get-Item $sentinel).LastWriteTime -gt $runStart) {
        Start-Sleep -Seconds 5
        $done = $true
        break
    }
    Start-Sleep -Seconds 5
}

if (-not $proc.HasExited) {
    if ($done) {
        Write-Host '出图已完成，正在关闭 AutoCAD...'
        $proc.CloseMainWindow() | Out-Null
        if (-not $proc.WaitForExit(15000)) { $proc.Kill() }
    }
    else {
        Write-Warning "AutoCAD 超过 ${TimeoutSeconds}s 未完成出图，已强制结束进程。"
        $proc.Kill()
    }
}

Write-Host '[4/4] 同步图片资源与 HTML 手册（浅色背景裁剪已由插件 SS_GALLERY_CROP_IMAGES 完成）...' -ForegroundColor Cyan
New-Item -ItemType Directory -Force -Path (Join-Path $releaseDir 'images\components'), (Join-Path $releaseDir 'images\connections') | Out-Null
if (-not $SkipComponents) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $releaseDir 'images\components\*.png') }
if (-not $SkipConnections) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $releaseDir 'images\connections\*.png') }
Copy-Item "$imagesDir\*.png" (Join-Path $releaseDir 'images\') -Force -ErrorAction SilentlyContinue
Copy-Item "$compDir\*.png" (Join-Path $releaseDir 'images\components\') -Force -ErrorAction SilentlyContinue
Copy-Item "$connDir\*.png" (Join-Path $releaseDir 'images\connections\') -Force -ErrorAction SilentlyContinue
if (Test-Path $bundle21) {
    New-Item -ItemType Directory -Force -Path (Join-Path $bundle21 'images\components'), (Join-Path $bundle21 'images\connections') | Out-Null
    if (-not $SkipComponents) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $bundle21 'images\components\*.png') }
    if (-not $SkipConnections) { Remove-Item -Force -ErrorAction SilentlyContinue (Join-Path $bundle21 'images\connections\*.png') }
    Copy-Item "$imagesDir\*.png" (Join-Path $bundle21 'images\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$compDir\*.png" (Join-Path $bundle21 'images\components\') -Force -ErrorAction SilentlyContinue
    Copy-Item "$connDir\*.png" (Join-Path $bundle21 'images\connections\') -Force -ErrorAction SilentlyContinue
}

# ---- 出图校验：数量必须与脚本实际驱动的模型数一致 ----
$compCount = (Get-ChildItem "$compDir\*.png" -ErrorAction SilentlyContinue).Count
$connCount = (Get-ChildItem "$connDir\*.png" -ErrorAction SilentlyContinue).Count
$topCount = (Get-ChildItem "$imagesDir\*.png" -ErrorAction SilentlyContinue).Count

if (-not $SkipComponents) {
    $expectedComp = $orderedNames.Count + 4
    if ($compCount -ne $expectedComp) {
        throw "构件预览图数量不符：期望 $expectedComp 张（$($orderedNames.Count) 类构件 + 4 类异形钢板），实际 $compCount 张。"
    }
}
if (-not $SkipConnections) {
    if ($connCount -ne $orderedConnNames.Count) {
        throw "节点预览图数量不符：期望 $($orderedConnNames.Count) 张，实际 $connCount 张。"
    }
}

Write-Host "完成！构件图: $compCount 张，节点图: $connCount 张，顶层文档图: $topCount 张" -ForegroundColor Green
