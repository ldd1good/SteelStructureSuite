using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Interop;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using SteelStructureSuite.Domain.Connection;
using SteelStructureSuite.Domain.Engineering;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Domain.Standards;
using SteelStructureSuite.Services.Connection;
using SteelStructureSuite.Services.Drawing;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Takeoff;
using SteelStructureSuite.Views;

[assembly: CommandClass(typeof(SteelStructureSuite.Commands.GalleryCommands))]

namespace SteelStructureSuite.Commands
{
    /// <summary>
    /// 构件图库自动化命令：由外部脚本按索引逐件驱动，真实调用三维造型管线，
    /// 不生成任何示例贴图或伪造示意图。
    /// </summary>
    public class GalleryCommands
    {
        private const string GalleryLayerName = "SS_GALLERY";

        /// <summary>
        /// 图库预览统一外形色：项目强调色 #2F6F9F（蓝色），
        /// 固定不变，保证所有构件/节点预览图均为同一种蓝色着色外形。
        /// </summary>
        private static Autodesk.AutoCAD.Colors.Color GalleryBlue =>
            Autodesk.AutoCAD.Colors.Color.FromRgb(0x2F, 0x6F, 0x9F);
        private const string DefaultOutputDirectory = @"D:\workspace\inventor\SteelStructureSuite\_gallery";

        private static string OutputDirectory =>
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SS_GALLERY_OUT"))
                ? DefaultOutputDirectory
                : Environment.GetEnvironmentVariable("SS_GALLERY_OUT");

        private static string IndexPath => Path.Combine(OutputDirectory, "gallery_index.txt");

        private static string PlatePresetIndexPath => Path.Combine(OutputDirectory, "plate_preset_index.txt");

        /// <summary>
        /// 依次生成 4 类异形钢板预设三维实体（三角堰、矩形水槽、锥形泥斗、折板/瓦楞钢板），
        /// 供 tools/Update-DocImages.ps1 自动截取真实三维图库图片。
        /// </summary>
        [CommandMethod("SS_GALLERY_PLATE_PRESET_STEP", CommandFlags.Modal | CommandFlags.Session)]
        public static void BuildPlatePresetStep()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Directory.CreateDirectory(OutputDirectory);
            int idx = 0;
            try
            {
                if (File.Exists(PlatePresetIndexPath))
                    int.TryParse(File.ReadAllText(PlatePresetIndexPath).Trim(), out idx);
            }
            catch { idx = 0; }

            string[] presetNames =
            {
                "Plate_TriangularWeir",
                "Plate_RectangularTrough",
                "Plate_ConicalSludgeHopper",
                "Plate_PathExtruded"
            };
            var presets = new[]
            {
                new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    PlateShapeMode = SteelPlateShapeMode.TriangularWeir,
                    Span = 1200.0, Height = 400.0, PlateThickness = 10.0,
                    PlateWeirNotchWidth = 120.0, PlateWeirNotchDepth = 60.0, PlateWeirNotchCount = 5
                },
                new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    PlateShapeMode = SteelPlateShapeMode.RectangularTrough,
                    Span = 2000.0, Length = 600.0, Height = 450.0, PlateThickness = 10.0
                },
                new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    PlateShapeMode = SteelPlateShapeMode.ConicalSludgeHopper,
                    Span = 1600.0, Length = 1600.0, Height = 1200.0, PlateThickness = 12.0,
                    PlateBottomWidth = 400.0, PlateBottomLength = 400.0
                },
                new SteelStructureParams
                {
                    StructureType = ParametricStructureType.SteelPlate,
                    PlateShapeMode = SteelPlateShapeMode.PathExtruded,
                    Span = 2000.0, Height = 800.0, PlateThickness = 8.0,
                    PlateWaveHeight = 45.0, PlateWaveLength = 180.0,
                    PlateContourSerialized = "0,0;2000,0"
                }
            };

            if (idx < 0 || idx >= presets.Length) return;
            LastBuiltTypeName = presetNames[idx];
            SteelStructureParams prm = presets[idx];
            File.WriteAllText(PlatePresetIndexPath, (idx + 1).ToString(CultureInfo.InvariantCulture));

            using (DocumentLock dl = doc.LockDocument())
            using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
            {
                BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                foreach (ObjectId id in ms)
                {
                    if (id.IsValid && !id.IsErased)
                        tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                }
                EnsureGalleryLayer(doc.Database, tr);
                using (Solid3d solid = SteelStructureBuilder.BuildCombinedSolid(prm))
                {
                    if (solid != null)
                    {
                        Solid3d clone = (Solid3d)solid.Clone();
                        clone.SetDatabaseDefaults(doc.Database);
                        clone.Layer = GalleryLayerName;
                        clone.Color = GalleryBlue;
                        ms.AppendEntity(clone);
                        tr.AddNewlyCreatedDBObject(clone, true);
                    }
                }
                tr.Commit();
            }
        }

        private static string ConnIndexPath => Path.Combine(OutputDirectory, "conn_index.txt");

        private static string ManifestPath => Path.Combine(OutputDirectory, "gallery_manifest.tsv");

        private static uint? _savedBgColor;
        private static object _savedVsBg;

        /// <summary>切换为浅色模型空间背景（#F8FAFC）并关闭三维渐变背景，供图库截图使用。</summary>
        [CommandMethod("SS_GALLERY_LIGHT_BG", CommandFlags.Modal | CommandFlags.Session)]
        public static void SetLightGalleryBackground()
        {
            try
            {
                object prefs = Application.Preferences;
                object disp = prefs.GetType().InvokeMember("Display", BindingFlags.GetProperty, null, prefs, null);
                object cur = disp.GetType().InvokeMember("GraphicsWinModelBackgrndColor", BindingFlags.GetProperty, null, disp, null);
                _savedBgColor = Convert.ToUInt32(cur, CultureInfo.InvariantCulture);
                uint lightOle = (uint)ColorTranslator.ToOle(Color.FromArgb(248, 250, 252));
                disp.GetType().InvokeMember("GraphicsWinModelBackgrndColor", BindingFlags.SetProperty, null, disp, new object[] { lightOle });
            }
            catch { }

            try
            {
                _savedVsBg = Application.GetSystemVariable("VSBACKGROUNDS");
                Application.SetSystemVariable("VSBACKGROUNDS", 0);
            }
            catch { }
        }

        /// <summary>恢复原始模型空间背景色与三维渐变设置。</summary>
        [CommandMethod("SS_GALLERY_RESTORE_BG", CommandFlags.Modal | CommandFlags.Session)]
        public static void RestoreGalleryBackground()
        {
            try
            {
                if (_savedBgColor.HasValue)
                {
                    object prefs = Application.Preferences;
                    object disp = prefs.GetType().InvokeMember("Display", BindingFlags.GetProperty, null, prefs, null);
                    disp.GetType().InvokeMember("GraphicsWinModelBackgrndColor", BindingFlags.SetProperty, null, disp, new object[] { _savedBgColor.Value });
                }
            }
            catch { }

            try
            {
                if (_savedVsBg != null)
                    Application.SetSystemVariable("VSBACKGROUNDS", _savedVsBg);
            }
            catch { }
        }

        /// <summary>
        /// 对已截取的构件/节点预览图做「浅色背景 + 按模型范围裁剪」后处理，
        /// 统一输出 960x640 浅底图片。
        /// 该步骤原先由 PowerShell 脚本调用 Windows PowerShell 5.1 的 System.Drawing 完成，
        /// 而本项目强制使用 PowerShell 7（无 System.Drawing），故改到插件内执行。
        /// </summary>
        [CommandMethod("SS_GALLERY_CROP_IMAGES", CommandFlags.Modal | CommandFlags.Session)]
        public static void CropGalleryImages()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            string imagesRoot = @"D:\workspace\inventor\SteelStructureSuite\docs\images";
            int processed = 0;
            foreach (string sub in new[] { "components", "connections" })
            {
                string dir = Path.Combine(imagesRoot, sub);
                if (!Directory.Exists(dir)) continue;
                foreach (string png in Directory.GetFiles(dir, "*.png"))
                {
                    try
                    {
                        if (ConvertToLightCropped(png)) processed++;
                    }
                    catch { }
                }
            }

            doc.Editor.WriteMessage($"\n[SteelStructureSuite 图库] 已裁剪 {processed} 张预览图（浅色背景 960x640）。");
        }

        /// <summary>把深/浅色背景统一替换为 #F8FAFC，并按模型像素范围裁剪缩放到 960x640。</summary>
        private static bool ConvertToLightCropped(string pngPath)
        {
            if (!File.Exists(pngPath)) return false;

            byte[] bytes = File.ReadAllBytes(pngPath);
            using (var ms = new MemoryStream(bytes))
            using (var srcRaw = (Bitmap)System.Drawing.Image.FromStream(ms))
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
                        bool isBg = isDarkBg || isLightBg;
                        if (isBg || isTopRightButtons)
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
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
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

            return true;
        }

        /// <summary>
        /// 构建单个构件并清空当前模型空间，索引来自 &lt;输出目录&gt;\gallery_index.txt。
        /// 索引按 ParametricStructureType 枚举值升序排列。
        /// </summary>
        [CommandMethod("SS_GALLERY_ONE", CommandFlags.Modal | CommandFlags.Session)]
        public static void BuildOne()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Directory.CreateDirectory(OutputDirectory);
            int index = ReadIndex();
            List<StandardCatalogEntry> entries = ComponentStandardRegistry.StructureEntries
                .Where(e => e.StructureType.HasValue)
                .OrderBy(e => (int)e.StructureType.Value)
                .ToList();

            if (index < 0 || index >= entries.Count)
            {
                doc.Editor.WriteMessage($"\n[SteelStructureSuite 图库] 索引 {index} 超出范围 0..{entries.Count - 1}。");
                return;
            }

            StandardCatalogEntry entry = entries[index];
            ParametricStructureType type = entry.StructureType.Value;
            LastBuiltTypeName = type.ToString();
            string status = "ok";
            string error = string.Empty;
            Extents3d extents = default(Extents3d);

            using (DocumentLock dl = doc.LockDocument())
            {
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(
                        bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);

                    foreach (ObjectId id in ms)
                    {
                        if (id.IsValid && !id.IsErased)
                        {
                            tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                        }
                    }

                    EnsureGalleryLayer(doc.Database, tr);

                    try
                    {
                        if (PipeSupportBuilder.IsExtendedPipeSupport(type))
                        {
                            var input = new PipeSupportDesignInput { SupportType = type };
                            List<ObjectId> ids = PipeSupportBuilder.BuildExtendedPipeSupport3D(
                                doc.Database, tr, ms, Point3d.Origin, input);
                            if (ids == null || ids.Count == 0)
                            {
                                status = "empty";
                            }
                            else
                            {
                                foreach (ObjectId id in ids)
                                {
                                    if (tr.GetObject(id, OpenMode.ForWrite) is Entity ent)
                                    {
                                        ent.Layer = GalleryLayerName;
                                        ent.Color = GalleryBlue;
                                        try { extents.AddExtents(ent.GeometricExtents); } catch { }
                                    }
                                }
                            }
                        }
                        else if (SteelStructureBuilder.IsExtendedComponent(type))
                        {
                            var input = ParametricComponentDesignInput.CreateDefaultFor(type);
                            List<ObjectId> ids = SteelStructureBuilder.BuildExtendedComponent3D(
                                doc.Database, tr, ms, Point3d.Origin, input);
                            if (ids == null || ids.Count == 0)
                            {
                                status = "empty";
                            }
                            else
                            {
                                foreach (ObjectId id in ids)
                                {
                                    if (tr.GetObject(id, OpenMode.ForWrite) is Entity ent)
                                    {
                                        ent.Layer = GalleryLayerName;
                                        ent.Color = GalleryBlue;
                                        try { extents.AddExtents(ent.GeometricExtents); } catch { }
                                    }
                                }
                            }
                        }
                        else
                        {
                            SteelStructureParams p = ModelingCommands.CreateDefaultParamsForType(type);
                            p.Origin = Point3d.Origin;
                            p.RotationRad = 0.0;
                            if (type == ParametricStructureType.StairAssembly)
                            {
                                p.StairLayout = StairLayoutMode.DoubleFlightParallel;
                            }

                            Solid3d solid = SteelStructureBuilder.BuildCombinedSolid(p);
                            if (solid == null)
                            {
                                status = "empty";
                            }
                            else
                            {
                                solid.Layer = GalleryLayerName;
                                solid.Color = GalleryBlue;
                                ms.AppendEntity(solid);
                                tr.AddNewlyCreatedDBObject(solid, true);
                                extents = solid.GeometricExtents;
                            }
                        }
                    }
                    catch (System.Exception ex)
                    {
                        status = "failed";
                        error = ex.GetType().Name + ": " + ex.Message;
                    }

                    tr.Commit();
                }
            }

            WriteManifestLine(index, type, entry.DisplayName, entry.Category, status, extents, error);
            doc.Editor.WriteMessage(
                $"\n[SteelStructureSuite 图库] {index:00} {entry.DisplayName} -> {status}" +
                (string.IsNullOrEmpty(error) ? string.Empty : " | " + error));
        }

        /// <summary>
        /// 按当前 gallery_index.txt 构建一个构件，并自动把索引 +1 写回，便于 .scr 脚本连续驱动全部 60 类构件。
        /// </summary>
        [CommandMethod("SS_GALLERY_STEP", CommandFlags.Modal | CommandFlags.Session)]
        public static void BuildStepAndAdvance()
        {
            int current = ReadIndex();
            BuildOne();
            try
            {
                Directory.CreateDirectory(OutputDirectory);
                File.WriteAllText(IndexPath, (current + 1).ToString(CultureInfo.InvariantCulture), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>
        /// 按当前 conn_index.txt 构建一个深化节点三维实体，并把索引 +1 写回，用于截取 12 类节点真实外形图。
        /// </summary>
        [CommandMethod("SS_GALLERY_CONN_STEP", CommandFlags.Modal | CommandFlags.Session)]
        public static void BuildConnectionStepAndAdvance()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            Directory.CreateDirectory(OutputDirectory);
            int index = 0;
            try
            {
                if (File.Exists(ConnIndexPath))
                    int.TryParse(File.ReadAllText(ConnIndexPath).Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out index);
            }
            catch { index = 0; }

            List<StandardCatalogEntry> entries = ComponentStandardRegistry.ConnectionEntries
                .Where(e => e.ConnectionType.HasValue)
                .OrderBy(e => (int)e.ConnectionType.Value)
                .ToList();

            if (index < 0 || index >= entries.Count) return;

            StandardCatalogEntry entry = entries[index];
            ConnectionType ct = entry.ConnectionType.Value;
            LastBuiltTypeName = ct.ToString();

            try
            {
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    foreach (ObjectId id in ms)
                    {
                        if (id.IsValid && !id.IsErased) tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                    }
                    EnsureGalleryLayer(doc.Database, tr);

                    var input = new ConnectionDesignInput { ConnectionType = ct, ConnectionId = $"JD-{index + 1:00}" };
                    ConnectionDetailingPackage pkg = ConnectionDetailingPipeline.Execute(input);
                    Connection3DSolidBuilder.BuildConnectionSolids(
                        doc.Database, tr, ms, Point3d.Origin, Vector3d.ZAxis, Vector3d.XAxis, input, pkg.Calculation);

                    foreach (ObjectId cid in ms)
                    {
                        if (!cid.IsValid || cid.IsErased) continue;
                        if (tr.GetObject(cid, OpenMode.ForWrite) is Entity cent)
                        {
                            cent.Layer = GalleryLayerName;
                            cent.Color = GalleryBlue;
                        }
                    }

                    tr.Commit();
                }

                File.WriteAllText(ConnIndexPath, (index + 1).ToString(CultureInfo.InvariantCulture), new UTF8Encoding(false));
                doc.Editor.WriteMessage($"\n[SteelStructureSuite 图库] 节点 {index:00} {entry.DisplayName} -> ok");
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage($"\n[SteelStructureSuite 图库] 节点 {index:00} {entry.DisplayName} -> failed: {ex.Message}");
            }
        }

        /// <summary>返回构件数量，供外部脚本确定循环范围。</summary>
        [CommandMethod("SS_GALLERY_COUNT", CommandFlags.Modal | CommandFlags.Session)]
        public static void Count()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            int count = ComponentStandardRegistry.StructureEntries.Count(e => e.StructureType.HasValue);
            Directory.CreateDirectory(OutputDirectory);
            File.WriteAllText(Path.Combine(OutputDirectory, "gallery_count.txt"),
                count.ToString(CultureInfo.InvariantCulture), new UTF8Encoding(true));
            doc.Editor.WriteMessage($"\n[SteelStructureSuite 图库] 共 {count} 类参数化构件。");
        }

        private static string LastBuiltTypeName = "Component";

        /// <summary>截取当前 AutoCAD 绘图视口为 PNG，文件名取自上次构建的构件枚举名。</summary>
        [CommandMethod("SS_GALLERY_SNAPSHOT", CommandFlags.Modal | CommandFlags.Session)]
        public static void CaptureViewportSnapshot()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            try
            {
                doc.Editor.UpdateScreen();
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(180);

                IntPtr hwnd = doc.Window.Handle;
                if (!GetWindowRect(hwnd, out RECT rect)) return;

                int width = rect.Right - rect.Left;
                int height = rect.Bottom - rect.Top;
                if (width <= 20 || height <= 20) return;

                // 裁掉文档窗口外框与底部命令行/状态栏微边缘
                int cropLeft = rect.Left + 4;
                int cropTop = rect.Top + 4;
                int cropW = Math.Max(100, width - 8);
                int cropH = Math.Max(100, height - 8);

                string outDir = Path.Combine(@"D:\workspace\inventor\SteelStructureSuite\docs\images\components");
                Directory.CreateDirectory(outDir);
                string outPath = Path.Combine(outDir, LastBuiltTypeName + ".png");

                using (var bmp = CaptureWindowBitmap(hwnd, width, height))
                {
                    if (bmp == null) return;
                    using (var cropped = bmp.Clone(new Rectangle(4, 4, cropW, cropH), bmp.PixelFormat))
                    {
                        cropped.Save(outPath, ImageFormat.Png);
                    }
                }
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite 图库] 截图失败: " + ex.Message);
            }
        }

        /// <summary>截取 AutoCAD 主窗口顶部 Ribbon 功能区。</summary>
        [CommandMethod("SS_GALLERY_RIBBON", CommandFlags.Modal | CommandFlags.Session)]
        public static void CaptureRibbonSnapshot()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(250);

                string outDir = @"D:\workspace\inventor\SteelStructureSuite\docs\images";
                Directory.CreateDirectory(outDir);
                string outPath = Path.Combine(outDir, "ribbon-compact.png");

                // 优先直接用 WPF RenderTargetBitmap 渲染 RibbonControl 本体，避免 PrintWindow 对底层 MDI 区域的遮挡裁切
                var ribbon = Autodesk.Windows.ComponentManager.Ribbon;
                if (ribbon != null && ribbon.ActualWidth > 100 && ribbon.ActualHeight > 40)
                {
                    var source = System.Windows.PresentationSource.FromVisual(ribbon);
                    double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
                    double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
                    int pxW = (int)Math.Ceiling(ribbon.ActualWidth * dpiX);
                    int pxH = (int)Math.Ceiling(ribbon.ActualHeight * dpiY);

                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(
                        pxW, pxH, 96.0 * dpiX, 96.0 * dpiY, System.Windows.Media.PixelFormats.Pbgra32);
                    rtb.Render(ribbon);

                    var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var fs = File.Create(outPath))
                    {
                        encoder.Save(fs);
                    }
                    return;
                }

                IntPtr hwnd = Application.MainWindow.Handle;
                if (!GetWindowRect(hwnd, out RECT rect)) return;

                int width = rect.Right - rect.Left;
                int fullHeight = rect.Bottom - rect.Top;
                int height = Math.Min(245, fullHeight);
                if (width <= 200 || height <= 80) return;

                using (var bmp = CaptureWindowBitmap(hwnd, width, fullHeight))
                {
                    if (bmp == null) return;
                    using (var cropped = bmp.Clone(new Rectangle(0, 0, width, height), bmp.PixelFormat))
                    {
                        cropped.Save(outPath, ImageFormat.Png);
                    }
                }
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite 图库] Ribbon 截图失败: " + ex.Message);
            }
        }

        /// <summary>清空模型空间并生成悬臂托架的真实二维施工详图（含三视图、尺寸标注、零件表与图框）。</summary>
        [CommandMethod("SS_GALLERY_DETAIL_DRAW", CommandFlags.Modal | CommandFlags.Session)]
        public static void BuildSampleDetailDrawing()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                using (DocumentLock dl = doc.LockDocument())
                {
                    using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                        foreach (ObjectId id in ms)
                        {
                            if (id.IsValid && !id.IsErased) tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                        }
                        tr.Commit();
                    }

                    SteelStructureParams p = ModelingCommands.CreateDefaultParamsForType(ParametricStructureType.CantileverBracket);
                    SteelHlrDrawingService.GenerateDetailDrawingSheet(doc.Database, p, Point3d.Origin);
                }
                doc.Editor.WriteMessage("\n[SteelStructureSuite 测试] 已生成施工详图。");
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite 测试] 施工详图失败: " + ex);
            }
        }

        /// <summary>清空模型空间，运行材料统计服务并插入真实 CAD 材料汇总表。</summary>
        [CommandMethod("SS_GALLERY_TAKEOFF_TEST", CommandFlags.Modal | CommandFlags.Session)]
        public static void TestMaterialTakeoff()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;
            try
            {
                using (DocumentLock dl = doc.LockDocument())
                {
                    using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                    {
                        BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                        BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                        foreach (ObjectId id in ms)
                        {
                            if (id.IsValid && !id.IsErased) tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                        }
                        tr.Commit();
                    }

                    SteelStructureParams p1 = ModelingCommands.CreateDefaultParamsForType(ParametricStructureType.PortalFrame);
                    SteelStructureParams p2 = ModelingCommands.CreateDefaultParamsForType(ParametricStructureType.SpacePlatform);
                    List<MemberPartBillItem> items = MaterialTakeoffService.BuildDetailedPartList(new[] { p1, p2 });
                    List<SectionSummaryRow> summary = MaterialTakeoffService.BuildSectionSummary(items);
                    double totalKg = summary.Sum(r => r.TotalWeightKg);

                    MaterialTakeoffService.CreateCadBomTableInModelSpace(doc.Database, Point3d.Origin, summary);

                    Directory.CreateDirectory(OutputDirectory);
                    File.WriteAllText(
                        Path.Combine(OutputDirectory, "takeoff_test.txt"),
                        $"parts={items.Count}\tsummaryRows={summary.Count}\ttotalWeightKg={totalKg:F2}",
                        new UTF8Encoding(false));

                    doc.Editor.WriteMessage($"\n[SteelStructureSuite 测试] 材料统计完成：零件 {items.Count} 项，汇总 {summary.Count} 类截面，总重 {totalKg:F2} kg。");
                }
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite 测试] 材料统计失败: " + ex);
            }
        }

        /// <summary>依次打开并截取主要 WPF 业务窗口的真实 UI 界面图到 docs/images/ui-*.png。</summary>
        [CommandMethod("SS_GALLERY_CAPTURE_UIS", CommandFlags.Modal | CommandFlags.Session)]
        public static void CaptureMainUiScreenshots()
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            string outDir = @"D:\workspace\inventor\SteelStructureSuite\docs\images";
            Directory.CreateDirectory(outDir);

            try
            {
                // 确保图中有示例构件，便于“材料统计”窗口显示真实数据
                using (DocumentLock dl = doc.LockDocument())
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    BlockTable bt = (BlockTable)tr.GetObject(doc.Database.BlockTableId, OpenMode.ForRead);
                    BlockTableRecord ms = (BlockTableRecord)tr.GetObject(bt[BlockTableRecord.ModelSpace], OpenMode.ForWrite);
                    foreach (ObjectId id in ms)
                    {
                        if (id.IsValid && !id.IsErased) tr.GetObject(id, OpenMode.ForWrite, false, true)?.Erase();
                    }

                    SteelStructureParams p1 = ModelingCommands.CreateDefaultParamsForType(ParametricStructureType.PortalFrame);
                    Solid3d s1 = SteelStructureBuilder.BuildCombinedSolid(p1);
                    if (s1 != null)
                    {
                        ms.AppendEntity(s1);
                        tr.AddNewlyCreatedDBObject(s1, true);
                        SteelDataStorage.WriteParams(tr, s1, p1);
                    }
                    tr.Commit();
                }

                CaptureWpfWindow(() => new ParametricCatalogWindow("GRP_FRAMES_TRUSSES"), Path.Combine(outDir, "ui-catalog.png"), 450);
                CaptureWpfWindow(() => new StructureEditWindow(
                    ModelingCommands.CreateDefaultParamsForType(ParametricStructureType.PortalFrame),
                    isEditMode: false, lockStructureType: true), Path.Combine(outDir, "ui-structure-edit.png"), 450);
                CaptureWpfWindow(() => new ConnectionDetailEditWindow(), Path.Combine(outDir, "ui-connection-detail.png"), 450);
                CaptureWpfWindow(() => new SectionCatalogWindow(), Path.Combine(outDir, "ui-sections.png"), 450);
                CaptureWpfWindow(() => new MaterialTakeoffWindow(doc.Database), Path.Combine(outDir, "ui-takeoff.png"), 450);
                CaptureWpfWindow(() => new HelpManualWindow(), Path.Combine(outDir, "ui-help.png"), 900);

                doc.Editor.WriteMessage("\n[SteelStructureSuite 测试] 已完成 6 个主要 UI 窗口真实截图。");
            }
            catch (System.Exception ex)
            {
                doc.Editor.WriteMessage("\n[SteelStructureSuite 测试] UI 截图失败: " + ex);
            }
        }

        private static void CaptureWpfWindow(Func<System.Windows.Window> factory, string outPath, int settleMs)
        {
            System.Windows.Window win = null;
            try
            {
                win = factory();
                win.WindowStartupLocation = System.Windows.WindowStartupLocation.CenterScreen;
                win.Show();

                win.Dispatcher.Invoke(DispatcherPriority.Render, new Action(() => { }));
                System.Windows.Forms.Application.DoEvents();
                System.Threading.Thread.Sleep(settleMs);
                System.Windows.Forms.Application.DoEvents();

                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd != IntPtr.Zero && GetWindowRect(hwnd, out RECT rect))
                {
                    int w = rect.Right - rect.Left;
                    int h = rect.Bottom - rect.Top;
                    if (w > 40 && h > 40)
                    {
                        using (var bmp = CaptureWindowBitmap(hwnd, w, h))
                        {
                            bmp?.Save(outPath, ImageFormat.Png);
                        }
                    }
                }
            }
            finally
            {
                try { win?.Close(); } catch { }
            }
        }

        private static Bitmap CaptureWindowBitmap(IntPtr hwnd, int width, int height)
        {
            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                IntPtr hdc = g.GetHdc();
                try
                {
                    bool ok = PrintWindow(hwnd, hdc, 2);
                    if (!ok) PrintWindow(hwnd, hdc, 0);
                }
                finally
                {
                    g.ReleaseHdc(hdc);
                }
            }
            if (!HasViewportContent(bmp))
            {
                bmp.Dispose();
                return CaptureFromScreen(width, height);
            }
            return bmp;
        }

        /// <summary>
        /// 判断抓取结果是否只含空白视口。PrintWindow 对 AutoCAD 的 Direct3D 视口
        /// 常返回纯白画面（Ribbon 文字可能仍在），此时需回退为屏幕抓取。
        /// </summary>
        private static bool HasViewportContent(Bitmap bmp)
        {
            int top = Math.Min(bmp.Height / 6, 90);
            int bottom = Math.Max(top + 20, bmp.Height - 40);
            int stepX = Math.Max(1, bmp.Width / 160);
            int stepY = Math.Max(1, (bottom - top) / 120);
            Color first = bmp.GetPixel(Math.Min(bmp.Width - 1, stepX), Math.Min(bmp.Height - 1, top + stepY));
            int total = 0;
            int diff = 0;
            for (int y = top; y < bottom; y += stepY)
            {
                for (int x = 0; x < bmp.Width; x += stepX)
                {
                    total++;
                    Color c = bmp.GetPixel(x, y);
                    if (Math.Abs(c.R - first.R) + Math.Abs(c.G - first.G) + Math.Abs(c.B - first.B) > 18)
                        diff++;
                }
            }
            return total > 0 && diff > total / 200;
        }

        private static Bitmap CaptureFromScreen(int width, int height)
        {
            IntPtr main = Application.MainWindow.Handle;
            SetForegroundWindow(main);
            System.Windows.Forms.Application.DoEvents();
            System.Threading.Thread.Sleep(600);

            var bmp = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            if (GetWindowRect(Application.DocumentManager.MdiActiveDocument.Window.Handle, out RECT rect))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(rect.Left, rect.Top, 0, 0,
                        new System.Drawing.Size(width, height), CopyPixelOperation.SourceCopy);
                }
            }
            return bmp;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private static int ReadIndex()
        {
            try
            {
                if (!File.Exists(IndexPath)) return 0;
                string text = File.ReadAllText(IndexPath).Trim();
                return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int index)
                    ? index
                    : 0;
            }
            catch
            {
                return 0;
            }
        }

        private static void EnsureGalleryLayer(Database db, Transaction tr)
        {
            var galleryColor = GalleryBlue;
            LayerTable lt = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
            if (lt.Has(GalleryLayerName))
            {
                var existing = (LayerTableRecord)tr.GetObject(lt[GalleryLayerName], OpenMode.ForWrite);
                existing.Color = galleryColor;
                return;
            }

            lt.UpgradeOpen();
            var layer = new LayerTableRecord
            {
                Name = GalleryLayerName,
                Color = galleryColor
            };
            lt.Add(layer);
            tr.AddNewlyCreatedDBObject(layer, true);
        }

        private static void WriteManifestLine(
            int index,
            ParametricStructureType type,
            string displayName,
            string category,
            string status,
            Extents3d extents,
            string error)
        {
            try
            {
                Directory.CreateDirectory(OutputDirectory);
                bool writeHeader = !File.Exists(ManifestPath);
                var sb = new StringBuilder();
                if (writeHeader)
                {
                    sb.AppendLine("index\ttype\tdisplayName\tcategory\tstatus\tminX\tminY\tminZ\tmaxX\tmaxY\tmaxZ\terror");
                }

                string Safe(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
                sb.Append(index.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(type.ToString()).Append('\t')
                  .Append(Clean(displayName)).Append('\t')
                  .Append(Clean(category)).Append('\t')
                  .Append(status).Append('\t');

                sb.Append(Safe(extents.MinPoint.X)).Append('\t')
                  .Append(Safe(extents.MinPoint.Y)).Append('\t')
                  .Append(Safe(extents.MinPoint.Z)).Append('\t')
                  .Append(Safe(extents.MaxPoint.X)).Append('\t')
                  .Append(Safe(extents.MaxPoint.Y)).Append('\t')
                  .Append(Safe(extents.MaxPoint.Z)).Append('\t');

                sb.AppendLine(Clean(error));
                File.AppendAllText(ManifestPath, sb.ToString(), new UTF8Encoding(true));
            }
            catch
            {
                // 图库清单仅用于自动化定位，写入失败不影响主流程。
            }
        }

        private static string Clean(string text)
        {
            return (text ?? string.Empty)
                .Replace('\t', ' ')
                .Replace('\r', ' ')
                .Replace('\n', ' ');
        }
    }
}
