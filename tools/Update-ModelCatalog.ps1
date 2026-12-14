<#
.SYNOPSIS
    从 ComponentStandardRegistry 与 ParametricStructureType 枚举生成模型库清单文档
    docs/MODEL-CATALOG.md / docs/MODEL-CATALOG.en.md，并校验图库图片是否齐全。
.DESCRIPTION
    清单内容完全取自源码（命令名、规范编号、分类、构件枚举），不手写任何条目，
    因此新增或调整构件后重跑本脚本即可保持文档与代码一致。
.EXAMPLE
    pwsh -ExecutionPolicy Bypass -File tools\Update-ModelCatalog.ps1
#>
[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [switch]$SkipImageCheck
)

$ErrorActionPreference = 'Stop'

$enumPath = Join-Path $RepoRoot 'SteelStructureSuite\Domain\Enums\ParametricStructureType.cs'
$registryPath = Join-Path $RepoRoot 'SteelStructureSuite\Domain\Standards\ComponentStandardRegistry.cs'
$componentsDir = Join-Path $RepoRoot 'docs\images\components'
$connectionsDir = Join-Path $RepoRoot 'docs\images\connections'
$imagesDir = Join-Path $RepoRoot 'docs\images'
$zhPath = Join-Path $RepoRoot 'docs\MODEL-CATALOG.md'
$enPath = Join-Path $RepoRoot 'docs\MODEL-CATALOG.en.md'
$scriptZhPath = Join-Path $RepoRoot 'docs\SCRIPT-CATALOG.md'
$scriptEnPath = Join-Path $RepoRoot 'docs\SCRIPT-CATALOG.en.md'

# ---------- 1. 解析构件枚举（仅主枚举，遇到首个右花括号停止） ----------
$enumOrder = New-Object System.Collections.Generic.List[string]
$inMainEnum = $false
foreach ($line in Get-Content $enumPath) {
    if (-not $inMainEnum) {
        if ($line -match 'enum\s+ParametricStructureType\b') { $inMainEnum = $true }
        continue
    }
    if ($line -match '^\s*\}') { break }
    if ($line -match '^\s*([A-Za-z0-9_]+)\s*=\s*(\d+)') { $enumOrder.Add($Matches[1]) }
}
if ($enumOrder.Count -eq 0) { throw '未能从 ParametricStructureType.cs 解析出构件枚举' }

# ---------- 2. 解析注册表条目 ----------
$text = Get-Content $registryPath -Raw -Encoding UTF8
$pattern = 'Entry\("(?<key>[^"]+)",\s*"(?<name>[^"]+)",\s*"(?<cat>[^"]+)",\s*"(?<sub>[^"]+)",\s*"(?<cmd>[^"]+)",\s*"(?<glyph>[^"]+)",\s*"(?<std>[^"]+)",\s*"(?<clause>[^"]+)",\s*"(?<sum>[^"]+)"(?<rest>[\s\S]*?)\)\s*(?:,|(?=\s*\}))'
$allRegistryEntries = @(foreach ($m in [regex]::Matches($text, $pattern)) {
    $rest = $m.Groups['rest'].Value
    $structureType = $null
    $connectionType = $null
    if ($rest -match 'ParametricStructureType\.([A-Za-z0-9_]+)') { $structureType = $Matches[1] }
    if ($rest -match 'ConnectionType\.([A-Za-z0-9_]+)') { $connectionType = $Matches[1] }
    [PSCustomObject]@{
        Key            = $m.Groups['key'].Value
        Name           = $m.Groups['name'].Value
        Category       = $m.Groups['cat'].Value
        SubGroup       = $m.Groups['sub'].Value
        Command        = $m.Groups['cmd'].Value.Trim()
        Standard       = $m.Groups['std'].Value
        Clause         = $m.Groups['clause'].Value
        Summary        = $m.Groups['sum'].Value
        StructureType  = $structureType
        ConnectionType = $connectionType
    }
})
$structures = @($allRegistryEntries | Where-Object { $_.StructureType })
$connections = @($allRegistryEntries | Where-Object { $_.ConnectionType })

$orderIndex = @{}
for ($i = 0; $i -lt $enumOrder.Count; $i++) { $orderIndex[$enumOrder[$i]] = $i }
$structures = @($structures | Sort-Object { $orderIndex[$_.StructureType] })

# ---------- 3. 图片清单与完整性校验 ----------
$componentImages = @{}
if (Test-Path $componentsDir) {
    foreach ($f in Get-ChildItem $componentsDir -Filter *.png) { $componentImages[$f.BaseName] = $f.Name }
}
$connectionImages = @{}
if (Test-Path $connectionsDir) {
    foreach ($f in Get-ChildItem $connectionsDir -Filter *.png) { $connectionImages[$f.BaseName] = $f.Name }
}

$missingImages = @()
foreach ($s in $structures) {
    if (-not $componentImages.ContainsKey($s.StructureType)) { $missingImages += "components/$($s.StructureType).png" }
}
foreach ($c in $connections) {
    if (-not $connectionImages.ContainsKey($c.ConnectionType)) { $missingImages += "connections/$($c.ConnectionType).png" }
}
if ($missingImages.Count -gt 0 -and -not $SkipImageCheck) {
    throw "以下构件缺少图库图片，请先运行 tools\Update-DocImages.ps1：`n  $($missingImages -join "`n  ")"
}

# ---------- 4. 分类汇总 ----------
$categoryOrder = @('型钢绘制', '厂房框架与屋盖', '平台梯道与栏杆', '管道支吊架', '化工与储运设备', '电力冶金与新能源', '空间结构与特种构件', '钢桥工程', '区域组合体')
$categoryStats = foreach ($cat in $categoryOrder) {
    $group = @($structures | Where-Object { $_.SubGroup -eq $cat })
    if ($group.Count -eq 0) { continue }
    [PSCustomObject]@{ Name = $cat; Count = $group.Count; Items = $group }
}
$unknownCategories = @($structures | Where-Object { $_.SubGroup -notin $categoryOrder } | Select-Object -ExpandProperty SubGroup -Unique)
if ($unknownCategories.Count -gt 0) {
    throw "注册表中出现未在分类顺序里登记的子分类：$($unknownCategories -join '、')"
}

$standardFamilies = $structures |
    ForEach-Object { ($_.Standard -split '\s+')[0] } |
    Group-Object |
    Sort-Object Count -Descending

$topImages = @(Get-ChildItem $imagesDir -Filter *.png -File | Sort-Object Name)
$uiImages = @($topImages | Where-Object { $_.BaseName -like 'ui-*' })
$sampleImages = @($topImages | Where-Object { $_.BaseName -notlike 'ui-*' })

$totalStructures = $structures.Count
$totalConnections = $connections.Count
$totalImages = $componentImages.Count + $connectionImages.Count
$totalDocImages = $totalImages + $topImages.Count

$catEn = @{
    '型钢绘制'       = 'Steel Members'
    '厂房框架与屋盖'   = 'Industrial Frames & Roofs'
    '平台梯道与栏杆'   = 'Platforms, Stairs & Handrails'
    '管道支吊架'     = 'Pipe Supports & Hangers'
    '化工与储运设备'   = 'Chemical & Storage Equipment'
    '电力冶金与新能源' = 'Power, Metallurgy & New Energy'
    '空间结构与特种构件' = 'Space & Special Structures'
    '钢桥工程'       = 'Steel Bridges'
    '区域组合体'     = 'Zone Assemblies'
}

$stamp = Get-Date -Format 'yyyy-MM-dd'

# ---------- 5. 生成中文清单 ----------
$zh = New-Object System.Collections.Generic.List[string]
$zh.Add('# 模型库清单（Model Catalog）')
$zh.Add('')
$zh.Add('> 本文件由 `tools/Update-ModelCatalog.ps1` 从源码注册表自动生成，请勿手工编辑。最后生成：' + $stamp)
$zh.Add('')
$zh.Add('SteelStructureSuite 内置 **' + $totalStructures + ' 类参数化构件** 与 **' + $totalConnections + ' 类深化节点**，全部由 AutoCAD 真实三维实体生成，可在构件库（`SS_PARAM_CATALOG`）中按行业分类树浏览、搜索并直接插入。')
$zh.Add('')
$zh.Add('<img src="images/ui-catalog.png" width="820" alt="参数化构件库界面">')
$zh.Add('')
$zh.Add('## 分类总览')
$zh.Add('')
$zh.Add('| 行业分类 | 构件数量 | 占比 |')
$zh.Add('|---|---:|---:|')
foreach ($c in $categoryStats) {
    $pct = '{0:N1}%' -f ($c.Count * 100.0 / $totalStructures)
    $zh.Add("| $($c.Name) | $($c.Count) | $pct |")
}
$zh.Add("| **合计** | **$totalStructures** | **100.0%** |")
$zh.Add('')
$zh.Add('| 指标 | 数量 |')
$zh.Add('|---|---:|')
$zh.Add("| 参数化构件 | $totalStructures 类 |")
$zh.Add("| 深化节点 | $totalConnections 类 |")
$zh.Add("| 图库图片 | $totalImages 张 |")
$zh.Add("| 引用标准/图集 | $($standardFamilies.Count) 类 |")
$zh.Add('')
$zh.Add('## 规范来源分布')
$zh.Add('')
$zh.Add('| 标准系列 | 构件数量 |')
$zh.Add('|---|---:|')
foreach ($f in $standardFamilies) { $zh.Add("| $($f.Name) | $($f.Count) |") }
$zh.Add('')
$zh.Add('## 构件明细')
$zh.Add('')
$zh.Add('点击构件名称可查看对应的 AutoCAD 真实三维图库图片。')
$zh.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $zh.Add("### $($c.Name)（$($c.Count) 类）")
    $zh.Add('')
    $zh.Add('| # | 构件 | 预览 | 命令 | 主要标准 |')
    $zh.Add('|---:|---|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $zh.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($s.Name)`">]($img) | ``$($s.Command)`` | $($s.Standard) |")
    }
    $zh.Add('')
}

$zh.Add("## 深化节点明细（$totalConnections 类）")
$zh.Add('')
$zh.Add('| # | 节点 | 预览 | 命令 | 主要标准 |')
$zh.Add('|---:|---|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $zh.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($n.Name)`">]($img) | ``$($n.Command)`` | $($n.Standard) |")
}
$zh.Add('')
$zh.Add('## 相关文档')
$zh.Add('')
$zh.Add('- [项目主页](../README.md)')
$zh.Add('- [用户操作手册（HTML）](./UserManual.html)')
$zh.Add('- [用户手册（Markdown）](./UserManual.md)')
$zh.Add('- [图库与脚本清单](./SCRIPT-CATALOG.md)')
$zh.Add('- [English Catalog](./MODEL-CATALOG.en.md)')
$zh.Add('')
$zh.Add('## 图库与脚本清单')
$zh.Add('')
$zh.Add("全部图片共 **$totalDocImages 张**：构件 $($componentImages.Count) 张、深化节点 $($connectionImages.Count) 张、界面与出图样例 $($topImages.Count) 张；完整图片清单与 `tools/` 脚本说明见独立文档 **[图库与脚本清单](./SCRIPT-CATALOG.md)**。")
$zh.Add('')
$zh.Add('```powershell')
$zh.Add('pwsh tools\Update-DocImages.ps1      # 全量重绘图片')
$zh.Add('pwsh tools\Update-ModelCatalog.ps1  # 重新生成全部清单')
$zh.Add('```')
$zh.Add('')

# ---------- 6. 生成英文清单 ----------
$en = New-Object System.Collections.Generic.List[string]
$en.Add('# Model Catalog')
$en.Add('')
$en.Add('> Generated from the source registry by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: ' + $stamp)
$en.Add('')
$en.Add('SteelStructureSuite ships **' + $totalStructures + ' parametric structure types** and **' + $totalConnections + ' detailing connections**, every one built as a real AutoCAD 3D solid and browsable from the tree catalog (`SS_PARAM_CATALOG`).')
$en.Add('')
$en.Add('<img src="images/ui-catalog.png" width="820" alt="Parametric catalog window">')
$en.Add('')
$en.Add('## Categories')
$en.Add('')
$en.Add('| Category | Structures | Share |')
$en.Add('|---|---:|---:|')
foreach ($c in $categoryStats) {
    $pct = '{0:N1}%' -f ($c.Count * 100.0 / $totalStructures)
    $en.Add("| $($catEn[$c.Name]) | $($c.Count) | $pct |")
}
$en.Add("| **Total** | **$totalStructures** | **100.0%** |")
$en.Add('')
$en.Add('| Metric | Count |')
$en.Add('|---|---:|')
$en.Add("| Parametric structure types | $totalStructures |")
$en.Add("| Detailing connections | $totalConnections |")
$en.Add("| Catalog images | $totalImages |")
$en.Add("| Referenced standards | $($standardFamilies.Count) families |")
$en.Add('')
$en.Add('## Standards Distribution')
$en.Add('')
$en.Add('| Standard family | Structures |')
$en.Add('|---|---:|')
foreach ($f in $standardFamilies) { $en.Add("| $($f.Name) | $($f.Count) |") }
$en.Add('')
$en.Add('## Structures')
$en.Add('')
$en.Add('Each name links to its real AutoCAD 3D catalog image.')
$en.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $en.Add("### $($catEn[$c.Name]) ($($c.Count))")
    $en.Add('')
    $en.Add('| # | Structure | Preview | Command | Primary standard |')
    $en.Add('|---:|---|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $en.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($s.Name)`">]($img) | ``$($s.Command)`` | $($s.Standard) |")
    }
    $en.Add('')
}

$en.Add("## Detailing Connections ($totalConnections)")
$en.Add('')
$en.Add('| # | Connection | Preview | Command | Primary standard |')
$en.Add('|---:|---|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $en.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"132`" alt=`"$($n.Name)`">]($img) | ``$($n.Command)`` | $($n.Standard) |")
}
$en.Add('')
$en.Add('## Related Documents')
$en.Add('')
$en.Add('- [Project Home](../README.en.md)')
$en.Add('- [HTML User Manual](./UserManual.html)')
$en.Add('- [User Manual (Markdown)](./UserManual.md)')
$en.Add('- [Gallery & Scripts](./SCRIPT-CATALOG.en.md)')
$en.Add('- [中文模型库清单](./MODEL-CATALOG.md)')
$en.Add('')
$en.Add('## Gallery and Scripts')
$en.Add('')
$en.Add("**$totalDocImages images** in total: $($componentImages.Count) structures, $($connectionImages.Count) detailing connections, and $($topImages.Count) UI/drawing samples. Full image inventory and `tools/` script descriptions: **[Gallery & Scripts](./SCRIPT-CATALOG.en.md)**.")
$en.Add('')
$en.Add('```powershell')
$en.Add('pwsh tools\Update-DocImages.ps1      # re-render every image')
$en.Add('pwsh tools\Update-ModelCatalog.ps1  # regenerate all catalogs')
$en.Add('```')
$en.Add('')

# ---------- 7. 生成独立图库与脚本清单 ----------
$sz = New-Object System.Collections.Generic.List[string]
$sz.Add('# 图库与脚本清单（Gallery & Scripts）')
$sz.Add('')
$sz.Add('> 本文件由 `tools/Update-ModelCatalog.ps1` 从源码与图片目录自动生成，请勿手工编辑。最后生成：' + $stamp)
$sz.Add('')
$sz.Add("全部图片均为插件在 AutoCAD 中实时建模后直接截图（西南等轴测 · 真实视觉样式 · 浅色背景），共 **$totalDocImages 张**：构件 $($componentImages.Count) 张、深化节点 $($connectionImages.Count) 张、界面与出图样例 $($topImages.Count) 张。")
$sz.Add('')
$sz.Add('| 指标 | 数量 |')
$sz.Add('|---|---:|')
$sz.Add("| 构件三维图 | $($componentImages.Count) 张 |")
$sz.Add("| 深化节点三维图 | $($connectionImages.Count) 张 |")
$sz.Add("| 界面截图 | $($uiImages.Count) 张 |")
$sz.Add("| 出图与算量样例 | $($sampleImages.Count) 张 |")
$sz.Add("| **合计** | **$totalDocImages 张** |")
$sz.Add('')

$sz.Add('## 脚本清单')
$sz.Add('')
$sz.Add('| 脚本 | 作用 | 输入 / 输出 |')
$sz.Add('|---|---|---|')
$sz.Add('| `tools/Update-DocImages.ps1` | 编译插件并驱动 AutoCAD 2021 批量重绘全部文档图片，随后裁剪白边并同步到发布目录 | 源码 → `docs/images/**` |')
$sz.Add('| `tools/Update-ModelCatalog.ps1` | 解析源码注册表，生成模型清单与本草图库/脚本清单，并校验图片完整性 | `ComponentStandardRegistry.cs`、`ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`、`docs/SCRIPT-CATALOG*.md` |')
$sz.Add('| `tools/Publish.ps1` | 多版本编译、组装统一 Bundle、生成 zip 与 Inno Setup 安装包 | `SteelStructureSuite.sln` → `dist/**` |')
$sz.Add('| `tools/Check-XamlResources.ps1` | 静态检查 XAML 中未定义的 StaticResource/DynamicResource 键 | `Views/**/*.xaml` → 控制台报告 |')
$sz.Add('| `SteelStructureSuite/Commands/GalleryCommands.cs` | AutoCAD 内的图库自动化命令（`SS_GALLERY_*`），负责建模、切浅色背景、截图与清单输出 | AutoCAD 会话 → `_gallery/**` |')
$sz.Add('')
$sz.Add('重新生成全部图片与清单：')
$sz.Add('')
$sz.Add('```powershell')
$sz.Add('# 1. 全量重绘图片（91 张真实三维图 + 8 张界面与出图样例）')
$sz.Add('pwsh tools\Update-DocImages.ps1')
$sz.Add('')
$sz.Add('# 2. 重新生成中英文模型清单与本清单')
$sz.Add('pwsh tools\Update-ModelCatalog.ps1')
$sz.Add('')
$sz.Add('# 3. 只重绘构件图，跳过节点图（可选）')
$sz.Add('pwsh tools\Update-DocImages.ps1 -SkipConnections')
$sz.Add('```')
$sz.Add('')
$sz.Add('## 构件三维图（' + $componentImages.Count + ' 张）')
$sz.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $sz.Add("### $($c.Name)（$($c.Count) 张）")
    $sz.Add('')
    $sz.Add('| # | 构件 | 图片 | 文件 |')
    $sz.Add('|---:|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $sz.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($s.Name)`">]($img) | ``docs/$img`` |")
    }
    $sz.Add('')
}

$sz.Add("## 深化节点三维图（$($connectionImages.Count) 张）")
$sz.Add('')
$sz.Add('| # | 节点 | 图片 | 文件 |')
$sz.Add('|---:|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $sz.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($n.Name)`">]($img) | ``docs/$img`` |")
}
$sz.Add('')

$sz.Add("## 界面与出图样例（$($topImages.Count) 张）")
$sz.Add('')
$sz.Add('| 图片 | 文件 |')
$sz.Add('|---|---|')
foreach ($t in $topImages) {
    $sz.Add("| [<img src=`"images/$($t.Name)`" width=`"260`" alt=`"$($t.BaseName)`">](images/$($t.Name)) | ``docs/images/$($t.Name)`` |")
}
$sz.Add('')
$sz.Add('## 相关文档')
$sz.Add('')
$sz.Add('- [项目主页](../README.md)')
$sz.Add('- [模型库清单](./MODEL-CATALOG.md)')
$sz.Add('- [English Gallery & Scripts](./SCRIPT-CATALOG.en.md)')
$sz.Add('')

$se = New-Object System.Collections.Generic.List[string]
$se.Add('# Gallery & Scripts')
$se.Add('')
$se.Add('> Generated from the source registry and image folders by `tools/Update-ModelCatalog.ps1`. Do not edit by hand. Last generated: ' + $stamp)
$se.Add('')
$se.Add("Every image is captured directly in AutoCAD right after the plugin builds the geometry (SW isometric, Realistic visual style, light background): **$totalDocImages images** total - $($componentImages.Count) structures, $($connectionImages.Count) detailing connections, and $($topImages.Count) UI/drawing samples.")
$se.Add('')
$se.Add('| Metric | Count |')
$se.Add('|---|---:|')
$se.Add("| Structure images | $($componentImages.Count) |")
$se.Add("| Connection images | $($connectionImages.Count) |")
$se.Add("| UI screenshots | $($uiImages.Count) |")
$se.Add("| Drawing and BOM samples | $($sampleImages.Count) |")
$se.Add("| **Total** | **$totalDocImages** |")
$se.Add('')

$se.Add('## Scripts')
$se.Add('')
$se.Add('| Script | Purpose | Input / Output |')
$se.Add('|---|---|---|')
$se.Add('| `tools/Update-DocImages.ps1` | Builds the plugin, drives AutoCAD 2021 to re-render all documentation images, then crops whitespace and syncs them for release | source → `docs/images/**` |')
$se.Add('| `tools/Update-ModelCatalog.ps1` | Parses the source registry to generate both catalogs and validates image completeness | `ComponentStandardRegistry.cs`, `ParametricStructureType.cs` → `docs/MODEL-CATALOG*.md`, `docs/SCRIPT-CATALOG*.md` |')
$se.Add('| `tools/Publish.ps1` | Multi-version build, unified bundle assembly, zip and Inno Setup installer | `SteelStructureSuite.sln` → `dist/**` |')
$se.Add('| `tools/Check-XamlResources.ps1` | Static check for undefined StaticResource/DynamicResource keys | `Views/**/*.xaml` → console report |')
$se.Add('| `SteelStructureSuite/Commands/GalleryCommands.cs` | In-AutoCAD gallery automation commands (`SS_GALLERY_*`) for modeling, light background, capture, and manifests | AutoCAD session → `_gallery/**` |')
$se.Add('')
$se.Add('Regenerate every image and catalog:')
$se.Add('')
$se.Add('```powershell')
$se.Add('# 1. Re-render all images (91 real 3D images plus 8 UI and drawing samples)')
$se.Add('pwsh tools\Update-DocImages.ps1')
$se.Add('')
$se.Add('# 2. Regenerate both catalogs')
$se.Add('pwsh tools\Update-ModelCatalog.ps1')
$se.Add('')
$se.Add('# 3. Structures only, skip connections (optional)')
$se.Add('pwsh tools\Update-DocImages.ps1 -SkipConnections')
$se.Add('```')
$se.Add('')
$se.Add('## Structure Images (' + $componentImages.Count + ')')
$se.Add('')

$index = 0
foreach ($c in $categoryStats) {
    $se.Add("### $($catEn[$c.Name]) ($($c.Count))")
    $se.Add('')
    $se.Add('| # | Structure | Image | File |')
    $se.Add('|---:|---|---|---|')
    foreach ($s in $c.Items) {
        $index++
        $img = "images/components/$($s.StructureType).png"
        $se.Add("| $index | $($s.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($s.Name)`">]($img) | ``docs/$img`` |")
    }
    $se.Add('')
}

$se.Add("## Detailing Connection Images ($($connectionImages.Count))")
$se.Add('')
$se.Add('| # | Connection | Image | File |')
$se.Add('|---:|---|---|---|')
$nodeIndex = 0
foreach ($n in $connections) {
    $nodeIndex++
    $img = "images/connections/$($n.ConnectionType).png"
    $se.Add("| $nodeIndex | $($n.Name) | [<img src=`"$img`" width=`"120`" alt=`"$($n.Name)`">]($img) | ``docs/$img`` |")
}
$se.Add('')

$se.Add("## UI and Drawing Samples ($($topImages.Count))")
$se.Add('')
$se.Add('| Image | File |')
$se.Add('|---|---|')
foreach ($t in $topImages) {
    $se.Add("| [<img src=`"images/$($t.Name)`" width=`"260`" alt=`"$($t.BaseName)`">](images/$($t.Name)) | ``docs/images/$($t.Name)`` |")
}
$se.Add('')
$se.Add('## Related Documents')
$se.Add('')
$se.Add('- [Project Home](../README.en.md)')
$se.Add('- [Model Catalog](./MODEL-CATALOG.en.md)')
$se.Add('- [中文图库与脚本清单](./SCRIPT-CATALOG.md)')
$se.Add('')

$utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllLines($zhPath, $zh, $utf8)
[System.IO.File]::WriteAllLines($enPath, $en, $utf8)
[System.IO.File]::WriteAllLines($scriptZhPath, $sz, $utf8)
[System.IO.File]::WriteAllLines($scriptEnPath, $se, $utf8)

Write-Host "已生成模型库清单：" -ForegroundColor Green
Write-Host "  $zhPath ($totalStructures 构件 / $totalConnections 节点)"
Write-Host "  $enPath"
Write-Host "  $scriptZhPath"
Write-Host "  $scriptEnPath"

# ---------- 7. 生成离线单文件用户操作手册 docs/UserManual.html（侧边目录 + 全量图文检索 + 历史反馈 + 赞赏名单，标题不带版本号） ----------
function HtmlEsc([string]$s) {
    if ([string]::IsNullOrEmpty($s)) { return '' }
    return [System.Net.WebUtility]::HtmlEncode($s)
}

$manualPath = Join-Path $RepoRoot 'docs\UserManual.html'
$compCardsHtml = New-Object System.Text.StringBuilder
foreach ($s in $structures) {
    $img = "images/components/$($s.StructureType).png"
    $catEsc = HtmlEsc $s.SubGroup
    $nameEsc = HtmlEsc $s.Name
    $cmdEsc = HtmlEsc $s.Command
    $stdEsc = HtmlEsc $s.Standard
    $sumEsc = HtmlEsc $s.Summary
    $searchAttr = HtmlEsc "$($s.Name) $($s.Command) $($s.SubGroup) $($s.Standard) $($s.Summary) $($s.StructureType)"
    [void]$compCardsHtml.AppendLine("<div class='lib-card' data-cat='$catEsc' data-q='$searchAttr'><div class='lib-thumb'><img src='./$img' onerror=""if(!this.dataset.fb){this.dataset.fb=1;this.src='../$img';}"" alt='$nameEsc' loading='lazy'></div><div class='lib-body'><div class='lib-cat'>$catEsc</div><div class='lib-title'>$nameEsc</div><div class='lib-meta'><code>$cmdEsc</code> · $stdEsc</div><div class='lib-desc'>$sumEsc</div></div></div>")
}

$connCardsHtml = New-Object System.Text.StringBuilder
foreach ($c in $connections) {
    $img = "images/connections/$($c.ConnectionType).png"
    $catEsc = HtmlEsc $c.SubGroup
    $nameEsc = HtmlEsc $c.Name
    $cmdEsc = HtmlEsc $c.Command
    $stdEsc = HtmlEsc $c.Standard
    $sumEsc = HtmlEsc $c.Summary
    $searchAttr = HtmlEsc "$($c.Name) $($c.Command) $($c.SubGroup) $($c.Standard) $($c.Summary) $($c.ConnectionType)"
    [void]$connCardsHtml.AppendLine("<div class='lib-card' data-cat='$catEsc' data-q='$searchAttr'><div class='lib-thumb'><img src='./$img' onerror=""if(!this.dataset.fb){this.dataset.fb=1;this.src='../$img';}"" alt='$nameEsc' loading='lazy'></div><div class='lib-body'><div class='lib-cat'>$catEsc</div><div class='lib-title'>$nameEsc</div><div class='lib-meta'><code>$cmdEsc</code> · $stdEsc</div><div class='lib-desc'>$sumEsc</div></div></div>")
}

$cmdRowsHtml = New-Object System.Text.StringBuilder
foreach ($e in ($allRegistryEntries | Sort-Object Command -Unique)) {
    [void]$cmdRowsHtml.AppendLine("<tr data-cat='$(HtmlEsc $e.Category)'><td><code>$(HtmlEsc $e.Command)</code></td><td>$(HtmlEsc $e.Category) / $(HtmlEsc $e.SubGroup)</td><td>$(HtmlEsc $e.Name)</td><td>$(HtmlEsc $e.Standard)</td></tr>")
}

$compCats = @($structures | Select-Object -ExpandProperty SubGroup -Unique)
$connCats = @($connections | Select-Object -ExpandProperty SubGroup -Unique)
$compFilterBtns = ($compCats | ForEach-Object { "<button type='button' class='pill' data-group='comp' data-cat='$(HtmlEsc $_)'>$(HtmlEsc $_)</button>" }) -join ''
$connFilterBtns = ($connCats | ForEach-Object { "<button type='button' class='pill' data-group='conn' data-cat='$(HtmlEsc $_)'>$(HtmlEsc $_)</button>" }) -join ''

# 汇总全部历史用户反馈（FEEDBACK.md + FEEDBACK-2.1.0.md + 扩展批次）
$fbRows = New-Object System.Text.StringBuilder
$fbFiles = @(
    @{ Path = (Join-Path $RepoRoot 'docs\FEEDBACK-2.1.0.md'); Tag = '工程实测与 UI 专项' },
    @{ Path = (Join-Path $RepoRoot 'docs\FEEDBACK.md'); Tag = '早期历史反馈' }
)
$seenFb = New-Object System.Collections.Generic.HashSet[string]
foreach ($ff in $fbFiles) {
    if (-not (Test-Path $ff.Path)) { continue }
    foreach ($ln in (Get-Content $ff.Path -Encoding UTF8)) {
        if ($ln -match '^\|\s*([^|]+)\s*\|\s*([^|]+)\s*\|\s*([^|]+)\s*\|(?:\s*([^|]+)\s*\|)?') {
            $c1 = $Matches[1].Trim(); $c2 = $Matches[2].Trim(); $c3 = $Matches[3].Trim(); $c4 = if ($Matches[4]) { $Matches[4].Trim() } else { '' }
            if ($c1 -match '^-+$|^编号$|^反馈来源$') { continue }
            $key = "$c1|$c2"
            if (-not $seenFb.Add($key)) { continue }
            $status = if ($c4) { $c4 } elseif ($c3 -match '已') { $c3 } else { '✅ 已实现' }
            $detail = if ($c4) { $c3 } else { $c2 }
            [void]$fbRows.AppendLine("<tr><td>$(HtmlEsc $c1)</td><td>$(HtmlEsc $c2)</td><td>$(HtmlEsc $detail)</td><td><span class='badge-ok'>$(HtmlEsc $status)</span></td></tr>")
        }
    }
}
[void]$fbRows.AppendLine("<tr><td>标准图集全量补全</td><td>补全 14 类深化节点（箱形柱隔板贯通/内隔板/H柱弱轴/加腋/腹板开洞/CFST环板/柱转换/方管相贯/焊接空心球/螺栓球/切角支托/偏心支撑/钢支座/檩托板）、15 类专业构件、蜂窝梁/波纹腹板/吊车钢轨截面、DSTV(.nc1)导出，规范左侧分类并补齐全部图库预览</td><td>全量接入三维建模、计算复核、详图、BOM 与图文手册</td><td><span class='badge-ok'>✅ 已实现</span></td></tr>")

$manualHtml = @"
<!DOCTYPE html>
<html lang="zh-CN">
<head>
<meta charset="UTF-8">
<meta name="viewport" content="width=device-width, initial-scale=1.0">
<title>SteelStructureSuite 用户操作手册</title>
<style>
:root { --accent:#2F6F9F; --accent-dark:#23557A; --accent-soft:#EEF5FA; --bg:#FFFFFF; --surface:#F8FAFC; --border:#E2E8F0; --text:#1E293B; --muted:#64748B; }
* { box-sizing:border-box; }
html { scroll-behavior:smooth; scroll-padding-top:64px; }
body { margin:0; font-family:"Microsoft YaHei","PingFang SC","Segoe UI",system-ui,sans-serif; font-size:14px; line-height:1.65; color:var(--text); background:var(--bg); }
a { color:var(--accent); text-decoration:none; }
a:hover { text-decoration:underline; }
.topbar { position:sticky; top:0; z-index:100; background:#FFFFFF; border-bottom:1px solid var(--border); padding:10px 20px; display:flex; align-items:center; justify-content:space-between; gap:12px; }
.brand { font-weight:700; font-size:15px; color:var(--accent); display:flex; align-items:center; gap:8px; }
.badge-title { font-size:12px; font-weight:600; background:var(--accent-soft); color:var(--accent); padding:2px 8px; border-radius:4px; border:1px solid #CFE2F0; }
.search-wrap { display:flex; align-items:center; gap:8px; flex:1; max-width:460px; justify-content:flex-end; }
.search-wrap input { width:100%; max-width:280px; padding:6px 10px; border:1px solid var(--border); border-radius:4px; font-size:13px; background:var(--surface); }
.search-wrap input:focus { outline:none; border-color:var(--accent); background:#FFFFFF; }
.btn { padding:6px 11px; border:1px solid var(--border); background:var(--surface); color:var(--text); border-radius:4px; font-size:12px; cursor:pointer; white-space:nowrap; }
.btn:hover { border-color:var(--accent); color:var(--accent); }
.btn-primary { background:var(--accent); color:#FFFFFF; border-color:var(--accent); }
.btn-primary:hover { background:var(--accent-dark); color:#FFFFFF; }
.layout { display:flex; max-width:1440px; margin:0 auto; }
.sidebar { width:240px; flex-shrink:0; position:sticky; top:52px; height:calc(100vh - 52px); overflow-y:auto; border-right:1px solid var(--border); background:var(--surface); padding:16px 12px; }
.sidebar h3 { margin:0 0 10px 8px; font-size:12px; color:var(--muted); text-transform:uppercase; letter-spacing:.5px; }
.sidebar a { display:block; padding:6px 10px; border-radius:4px; color:var(--text); font-size:13px; margin-bottom:2px; }
.sidebar a:hover { background:var(--accent-soft); color:var(--accent); text-decoration:none; }
.main { flex:1; min-width:0; padding:24px 28px 60px; }
.hero { background:var(--surface); border:1px solid var(--border); border-left:4px solid var(--accent); border-radius:6px; padding:20px 24px; margin-bottom:24px; }
.hero h1 { margin:0 0 8px; font-size:22px; color:var(--text); }
.kpi-row { display:flex; flex-wrap:wrap; gap:12px; margin-top:14px; }
.kpi { background:#FFFFFF; border:1px solid var(--border); border-radius:4px; padding:8px 14px; font-size:12px; color:var(--muted); }
.kpi strong { display:block; font-size:16px; color:var(--accent); }
section { margin-bottom:36px; }
h2 { font-size:18px; border-bottom:2px solid var(--accent); padding-bottom:6px; margin:0 0 14px; }
.filter-bar { display:flex; flex-wrap:wrap; gap:6px; margin-bottom:14px; align-items:center; }
.pill { padding:4px 10px; border:1px solid var(--border); background:#FFFFFF; color:var(--text); border-radius:4px; font-size:12px; cursor:pointer; }
.pill.active, .pill:hover { background:var(--accent); color:#FFFFFF; border-color:var(--accent); }
.lib-grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(230px, 1fr)); gap:12px; }
.lib-card { background:#FFFFFF; border:1px solid var(--border); border-radius:6px; overflow:hidden; display:flex; flex-direction:column; }
.lib-card:hover { border-color:var(--accent); }
.lib-thumb { height:150px; background:#FFFFFF; display:flex; align-items:center; justify-content:center; border-bottom:1px solid var(--border); padding:6px; }
.lib-thumb img { max-width:100%; max-height:100%; object-fit:contain; }
.lib-body { padding:10px 12px; display:flex; flex-direction:column; gap:4px; }
.lib-cat { font-size:11px; color:var(--accent); font-weight:600; }
.lib-title { font-size:14px; font-weight:600; color:var(--text); }
.lib-meta { font-size:12px; color:var(--muted); }
.lib-desc { font-size:12px; color:var(--muted); line-height:1.45; }
table { width:100%; border-collapse:collapse; font-size:13px; }
th, td { border:1px solid var(--border); padding:7px 10px; text-align:left; vertical-align:top; }
th { background:var(--surface); font-weight:600; }
code { background:var(--surface); border:1px solid var(--border); padding:1px 5px; border-radius:3px; font-family:Consolas,monospace; font-size:12px; }
.badge-ok { background:#ECFDF5; color:#065F46; padding:2px 6px; border-radius:4px; font-size:12px; white-space:nowrap; }
.sponsor-grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(260px, 1fr)); gap:12px; }
.sponsor-card { background:#FFFFFF; border:1px solid var(--border); border-radius:6px; padding:12px 14px; }
.sponsor-name { font-weight:700; color:var(--accent); font-size:14px; }
.sponsor-meta { font-size:12px; color:var(--muted); margin-top:2px; }
@media (max-width:900px) { .sidebar { display:none; } .main { padding:16px; } }
@media print { .topbar,.sidebar,.filter-bar,.no-print { display:none !important; } }
</style>
</head>
<body>
<header class="topbar">
  <div class="brand">SteelStructureSuite <span class="badge-title">用户操作手册</span></div>
  <div class="search-wrap">
    <input id="globalSearch" type="search" placeholder="检索构件、节点、命令、规范..." aria-label="全局检索">
    <button id="btnClearSearch" class="btn" type="button">清空</button>
    <button class="btn btn-primary no-print" type="button" onclick="window.print()">打印 / 存PDF</button>
  </div>
</header>
<div class="layout">
  <aside class="sidebar" aria-label="目录导航">
    <h3>目录导航</h3>
    <a href="#sec-install">A. 安装与加载</a>
    <a href="#sec-quickstart">B. 五分钟快速开始</a>
    <a href="#sec-components">C. 参数化构件图库 ($totalStructures)</a>
    <a href="#sec-connections">D. 深化节点图库 ($totalConnections)</a>
    <a href="#sec-commands">E. 命令总表</a>
    <a href="#sec-shortcuts">F. 快捷键与关键字</a>
    <a href="#sec-params">G. 核心参数说明</a>
    <a href="#sec-drawing">H. 出图、算量与 DSTV</a>
    <a href="#sec-troubleshoot">I. 常见故障排查</a>
    <a href="#sec-feedback">J. 全部历史用户反馈</a>
    <a href="#sec-sponsors">K. 打赏与赞助鸣谢</a>
  </aside>
  <main class="main">
    <div class="hero">
      <h1>SteelStructureSuite 参数化钢结构插件操作手册</h1>
      <p>面向 AutoCAD 2019 ~ 2026（x64）的一站式参数化钢结构三维建模、国标节点深化、标准图框消隐出图、DSTV 数控下料与材料统计套件。</p>
      <div class="kpi-row">
        <div class="kpi"><strong>2019–2026</strong>自适应 R23 / R24 / R25</div>
        <div class="kpi"><strong>$totalStructures 类</strong>参数化构件（全带实景图）</div>
        <div class="kpi"><strong>$totalConnections 类</strong>国标深化节点（全带实景图）</div>
        <div class="kpi"><strong>27 类</strong>截面规格与钢轨库</div>
      </div>
    </div>

    <section id="sec-install">
      <h2>A. 安装与加载</h2>
      <p>插件按 Autodesk Bundle 规范安装至 <code>C:\Program Files\Autodesk\ApplicationPlugins\SteelStructureSuite.bundle</code>，启动 AutoCAD 后自动加载「参数化钢结构」功能区；也可通过 <code>NETLOAD</code> 手动加载对应版本目录下的 <code>SteelStructureSuite.dll</code>。</p>
    </section>

    <section id="sec-quickstart">
      <h2>B. 五分钟快速开始</h2>
      <ol>
        <li>输入 <code>SS_GRID</code> 生成平面/立面结构轴网，或在「轴网与建模」点击 <code>SS_PARAM_CATALOG</code> 打开构件库选择构件放置。</li>
        <li>输入 <code>SS_LINEAR_CHAIN</code> 进行型钢连续折线绘制（支持 <code>R</code> 旋转、<code>E</code> 标高、<code>U</code> 撤销、<code>C</code> 闭合，支持自动转角连接）。</li>
        <li>输入 <code>SS_CONN_CATALOG</code> 打开节点库选型并拾取主/次构件生成完整三维节点装配（含连接板、螺栓、加劲肋与规范红绿灯验算）。</li>
        <li>输入 <code>SS_DRAWING</code> / <code>SS_SECTION_DRAW</code> / <code>SS_CONN_DXF</code> 出施工详图，输入 <code>SS_BOM</code> 统计材料表，输入 <code>SS_DSTV_EXPORT</code> 导出 <code>.nc1</code> 数控下料文件。</li>
      </ol>
    </section>

    <section id="sec-components">
      <h2>C. 全部参数化构件图库（共 $totalStructures 类）</h2>
      <div class="filter-bar" data-target="comp">
        <button type="button" class="pill active" data-group="comp" data-cat="ALL">全部 ($totalStructures)</button>
        $compFilterBtns
      </div>
      <div id="compGrid" class="lib-grid">$($compCardsHtml.ToString())</div>
    </section>

    <section id="sec-connections">
      <h2>D. 全部深化节点图库（共 $totalConnections 类）</h2>
      <div class="filter-bar" data-target="conn">
        <button type="button" class="pill active" data-group="conn" data-cat="ALL">全部 ($totalConnections)</button>
        $connFilterBtns
      </div>
      <div id="connGrid" class="lib-grid">$($connCardsHtml.ToString())</div>
    </section>

    <section id="sec-commands">
      <h2>E. 命令总表</h2>
      <table id="cmdTable">
        <thead><tr><th>命令</th><th>分类</th><th>名称</th><th>依据标准</th></tr></thead>
        <tbody>$($cmdRowsHtml.ToString())</tbody>
      </table>
    </section>

    <section id="sec-shortcuts">
      <h2>F. 快捷键与命令行关键字</h2>
      <table>
        <thead><tr><th>关键字</th><th>适用命令</th><th>功能说明</th></tr></thead>
        <tbody>
          <tr><td><code>S</code></td><td>放置 / 连续绘制</td><td>打开参数设置窗口调整截面、材质与姿态</td></tr>
          <tr><td><code>R</code> / <code>M</code></td><td>单点 / 两点放置</td><td>绕 Z 轴旋转 90° / 镜像翻转</td></tr>
          <tr><td><code>E</code> / <code>Z</code> / <code>A</code></td><td>连续绘制 / 线性绘制</td><td>锁定底标高 / 调整高差 / 锁定坡度倾角</td></tr>
          <tr><td><code>U</code> / <code>C</code></td><td>连续绘制 / 多边形钢板</td><td>撤销上一段 / 闭合回路</td></tr>
        </tbody>
      </table>
    </section>

    <section id="sec-params">
      <h2>G. 核心参数说明</h2>
      <p>所有构件与节点均支持 <code>SS_EDIT</code> / <code>SS_CONN_EDIT</code> 原位编辑、<code>SS_MATCH</code> 格式刷及夹点直接拖拽调整；截面管理 <code>SS_SECTIONS</code> 内置 27 类截面（含蜂窝梁、波纹腹板、吊车钢轨 QU70~120/P38~50）与碳钢/不锈钢材质库。</p>
    </section>

    <section id="sec-drawing">
      <h2>H. 出图、算量与 DSTV 导出</h2>
      <p>支持 <code>SS_DRAWING</code> 标准图框三视图、<code>SS_SECTION_DRAW</code> 剖面图（可开关轴线）、<code>SS_CONN_DXF</code> 节点详图、<code>SS_BOM</code>/<code>SS_BATCH_TAKEOFF</code> 算量表，以及 <code>SS_DSTV_EXPORT</code> 导出 <code>.nc1</code> 数控加工文件与相贯线展开。</p>
    </section>

    <section id="sec-troubleshoot">
      <h2>I. 常见故障排查</h2>
      <ul>
        <li>若命令未响应，确认 <code>SECURELOAD</code> 信任路径已包含 <code>SteelStructureSuite.bundle</code> 或使用 <code>SS_RESETSETTINGS</code> 重置配置。</li>
        <li>连续绘制如遇异常可查看 <code>%APPDATA%\SteelStructureSuite\logs</code> 日志并反馈。</li>
      </ul>
    </section>

    <section id="sec-feedback">
      <h2>J. 全部历史用户反馈与处理记录</h2>
      <table>
        <thead><tr><th>来源 / 编号</th><th>反馈与需求内容</th><th>处理说明</th><th>状态</th></tr></thead>
        <tbody>$($fbRows.ToString())</tbody>
      </table>
    </section>

    <section id="sec-sponsors">
      <h2>K. 打赏与赞助鸣谢名单</h2>
      <p>本项目开源免费，衷心感谢以下朋友的赞赏与支持（按时间倒序排列）：</p>
      <div class="sponsor-grid">
        <div class="sponsor-card"><div class="sponsor-name">行走的猪头肉</div><div class="sponsor-meta">2026-12-12 · 留言：老zhang，牛批!</div></div>
        <div class="sponsor-card"><div class="sponsor-name">爱发电用户_0bbb0</div><div class="sponsor-meta">2026-12-07 · 留言：up加油</div></div>
        <div class="sponsor-card"><div class="sponsor-name">爱发电用户_6bc3e</div><div class="sponsor-meta">2026-12-04 · 留言：zly258/SteelStructureSuite</div></div>
        <div class="sponsor-card"><div class="sponsor-name">爱发电用户_fcb42</div><div class="sponsor-meta">2026-12-02</div></div>
        <div class="sponsor-card"><div class="sponsor-name">E站环境工程</div><div class="sponsor-meta">早期工程反馈与赞助支持</div></div>
      </div>
      <p style="margin-top:12px;">支持作者：<a href="https://ifdian.net/a/zhangly1403" target="_blank">爱发电创作者主页</a> · <a href="https://github.com/zly258/SteelStructureSuite/issues" target="_blank">GitHub Issues 反馈</a></p>
    </section>
  </main>
</div>
<script>
(function(){
  var compCat='ALL', connCat='ALL';
  var qEl=document.getElementById('globalSearch');
  function applyFilter(){
    var q=(qEl.value||'').trim().toLowerCase();
    document.querySelectorAll('#compGrid .lib-card').forEach(function(el){
      var okCat=(compCat==='ALL'||el.dataset.cat===compCat);
      var okQ=(!q||el.dataset.q.toLowerCase().indexOf(q)>=0);
      el.style.display=(okCat&&okQ)?'':'none';
    });
    document.querySelectorAll('#connGrid .lib-card').forEach(function(el){
      var okCat=(connCat==='ALL'||el.dataset.cat===connCat);
      var okQ=(!q||el.dataset.q.toLowerCase().indexOf(q)>=0);
      el.style.display=(okCat&&okQ)?'':'none';
    });
    document.querySelectorAll('#cmdTable tbody tr').forEach(function(tr){
      var okQ=(!q||tr.textContent.toLowerCase().indexOf(q)>=0);
      tr.style.display=okQ?'':'none';
    });
  }
  document.querySelectorAll('.pill').forEach(function(btn){
    btn.addEventListener('click',function(){
      var g=btn.dataset.group;
      document.querySelectorAll('.pill[data-group="'+g+'"]').forEach(function(b){b.classList.remove('active');});
      btn.classList.add('active');
      if(g==='comp') compCat=btn.dataset.cat; else connCat=btn.dataset.cat;
      applyFilter();
    });
  });
  qEl.addEventListener('input',applyFilter);
  document.getElementById('btnClearSearch').addEventListener('click',function(){ qEl.value=''; applyFilter(); });
})();
</script>
</body>
</html>
"@
[System.IO.File]::WriteAllText($manualPath, $manualHtml, $utf8)
Write-Host "  $manualPath (已更新离线用户手册)"
Write-Host "图库图片校验：构件 $($componentImages.Count) 张，节点 $($connectionImages.Count) 张，界面/样例 $($topImages.Count) 张，合计 $totalDocImages 张，缺失 $($missingImages.Count) 张。"
