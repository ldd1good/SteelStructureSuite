using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using SteelStructureSuite.Domain.Enums;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Services.Catalog;

namespace SteelStructureSuite.Services.Modeling
{
    public static class SteelDataStorage
    {
        public const string DictEntryName = "STEEL_STRUCTURE_SUITE_PARAM_V2";

        private static readonly ConcurrentDictionary<long, SteelStructureParams> HandleCache =
            new ConcurrentDictionary<long, SteelStructureParams>();

        private static readonly ConcurrentDictionary<long, SteelStructureParams> PendingEdits =
            new ConcurrentDictionary<long, SteelStructureParams>();

        private static readonly ConcurrentDictionary<long, bool> PendingGeometryRebuilt =
            new ConcurrentDictionary<long, bool>();

        // 记录每个实体上次生成三维 Solid3d 时的理论包围盒中心点，用于自动检测用户是否用 MOVE / COPY / GIZMO 平移了实体
        private static readonly ConcurrentDictionary<long, Point3d> ExpectedExtentsCenterCache =
            new ConcurrentDictionary<long, Point3d>();

        // 当前活跃拖拽会话中的参数备份（供夹点拖拽过程中实时绘制二维/三维快速预览线使用）
        private static volatile SteelStructureParams _activeTransientDragParams;

        /// <summary>
        /// 同命令/同事务内的短生命周期只读缓存条目（按 Database -> ObjectId 隔离，命令或事务结束即清理，不跨图纸常驻）。
        /// 同时缓存负结果（非参数化实体）与预计算的中心捕捉点，避免 OSNAP/夹点高频事件反复开启事务与反序列化。
        /// </summary>
        private sealed class ShortLivedEntityCacheEntry
        {
            public bool IsParametric;
            public SteelStructureParams ReadOnlyParams;
            public Point3d[] EndSnapPoints;
            public Point3d[] MidSnapPoints;
            public bool HasSnapPoints;
            public long TimestampTick;
        }

        private static readonly object ShortLivedCacheLock = new object();
        private static readonly Dictionary<IntPtr, Dictionary<ObjectId, ShortLivedEntityCacheEntry>> ShortLivedCacheByDb =
            new Dictionary<IntPtr, Dictionary<ObjectId, ShortLivedEntityCacheEntry>>();
        private const int ShortLivedCacheMaxEntriesPerDb = 4096;
        private const long ShortLivedCacheTtlMs = 1500L;

        private static IntPtr GetDbKey(Database db)
        {
            if (db == null) return IntPtr.Zero;
            try { return db.UnmanagedObject; }
            catch { return IntPtr.Zero; }
        }

        /// <summary>
        /// 清理短生命周期 ObjectId 缓存（命令结束、事务结束、切换图纸或关闭图纸时调用）。
        /// </summary>
        public static void ClearShortLivedCache(Database db = null)
        {
            lock (ShortLivedCacheLock)
            {
                if (db == null)
                {
                    ShortLivedCacheByDb.Clear();
                    return;
                }
                IntPtr key = GetDbKey(db);
                if (key != IntPtr.Zero)
                    ShortLivedCacheByDb.Remove(key);
            }
        }

        /// <summary>使单个实体的短生命周期缓存失效（在参数写入或夹点修改后调用）。</summary>
        public static void InvalidateShortLivedEntity(DBObject obj)
        {
            if (obj == null) return;
            try
            {
                Database db = obj.Database;
                ObjectId id = obj.ObjectId;
                if (db == null || id.IsNull) return;
                IntPtr key = GetDbKey(db);
                if (key == IntPtr.Zero) return;
                lock (ShortLivedCacheLock)
                {
                    if (ShortLivedCacheByDb.TryGetValue(key, out Dictionary<ObjectId, ShortLivedEntityCacheEntry> map))
                        map.Remove(id);
                }
            }
            catch { }
        }

        private static bool TryGetShortLivedEntry(Database db, ObjectId id, out ShortLivedEntityCacheEntry entry)
        {
            entry = null;
            if (db == null || id.IsNull) return false;
            IntPtr key = GetDbKey(db);
            if (key == IntPtr.Zero) return false;

            long now = Environment.TickCount;
            lock (ShortLivedCacheLock)
            {
                if (ShortLivedCacheByDb.TryGetValue(key, out Dictionary<ObjectId, ShortLivedEntityCacheEntry> map) &&
                    map.TryGetValue(id, out ShortLivedEntityCacheEntry cached) &&
                    cached != null)
                {
                    long elapsed = unchecked(now - cached.TimestampTick);
                    if (elapsed >= 0 && elapsed <= ShortLivedCacheTtlMs)
                    {
                        entry = cached;
                        return true;
                    }
                    map.Remove(id);
                }
            }
            return false;
        }

        private static void StoreShortLivedEntry(Database db, ObjectId id, ShortLivedEntityCacheEntry entry)
        {
            if (db == null || id.IsNull || entry == null) return;
            IntPtr key = GetDbKey(db);
            if (key == IntPtr.Zero) return;

            entry.TimestampTick = Environment.TickCount;
            lock (ShortLivedCacheLock)
            {
                if (!ShortLivedCacheByDb.TryGetValue(key, out Dictionary<ObjectId, ShortLivedEntityCacheEntry> map))
                {
                    map = new Dictionary<ObjectId, ShortLivedEntityCacheEntry>(256);
                    ShortLivedCacheByDb[key] = map;
                }
                else if (map.Count >= ShortLivedCacheMaxEntriesPerDb)
                {
                    map.Clear();
                }
                map[id] = entry;
            }
        }

        /// <summary>
        /// 极速只读判定实体是否为本插件参数化构件（专供 OsnapOverrule / GripOverrule.IsApplicable 高频调用）：
        /// 1) 非 Solid3d/BlockReference 立即早退；
        /// 2) 优先命中同命令/同事务短生命周期 ObjectId 缓存（含负缓存，避免非参数化实体反复开启事务）；
        /// 3) 扩展字典为空且非活跃拖拽/待提交句柄时立即返回 false，零事务开销。
        /// </summary>
        public static bool IsParametricEntityFast(DBObject obj)
        {
            if (obj == null) return false;
            if (!(obj is Solid3d || obj is BlockReference)) return false;

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            if (h != 0 && PendingEdits.ContainsKey(h)) return true;
            if (h == 0 && _activeTransientDragParams != null) return true;

            Database db = obj.Database;
            ObjectId id = obj.ObjectId;
            if (db != null && !id.IsNull && TryGetShortLivedEntry(db, id, out ShortLivedEntityCacheEntry cached))
            {
                return cached.IsParametric;
            }

            if (obj.ExtensionDictionary.IsNull)
            {
                bool inHandleCache = h != 0 && HandleCache.ContainsKey(h);
                if (!inHandleCache && db != null && !id.IsNull)
                {
                    StoreShortLivedEntry(db, id, new ShortLivedEntityCacheEntry { IsParametric = false });
                }
                return inHandleCache;
            }

            // 仅在首次缓存未命中时读取并写入短生命周期缓存（正/负结果均缓存）
            bool ok = TryReadParamsReadOnlyCached(obj, out _);
            return ok;
        }

        /// <summary>
        /// 只读缓存版参数读取（不产生 Clone 分配，专供 OSNAP 等只读高频路径使用；调用方不得修改返回值）。
        /// </summary>
        public static bool TryReadParamsReadOnlyCached(DBObject obj, out SteelStructureParams p)
        {
            p = null;
            if (obj == null) return false;
            if (!(obj is Solid3d || obj is BlockReference)) return false;

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            if (h != 0 && PendingEdits.TryGetValue(h, out SteelStructureParams pending) && pending != null)
            {
                p = pending;
                return true;
            }
            if (h == 0 && _activeTransientDragParams != null)
            {
                p = _activeTransientDragParams;
                return true;
            }

            Database db = obj.Database;
            ObjectId id = obj.ObjectId;
            if (db != null && !id.IsNull && TryGetShortLivedEntry(db, id, out ShortLivedEntityCacheEntry cached))
            {
                if (!cached.IsParametric) return false;
                p = cached.ReadOnlyParams;
                return p != null;
            }

            if (obj.ExtensionDictionary.IsNull)
            {
                if (h != 0 && HandleCache.TryGetValue(h, out SteelStructureParams hc) && hc != null)
                {
                    p = hc;
                    return true;
                }
                if (db != null && !id.IsNull)
                {
                    StoreShortLivedEntry(db, id, new ShortLivedEntityCacheEntry { IsParametric = false });
                }
                return false;
            }

            // 缓存未命中：回退到完整读取（含位置漂移校准），并将结果存入短生命周期缓存
            if (TryReadParams(obj, out SteelStructureParams loaded) && loaded != null)
            {
                if (db != null && !id.IsNull)
                {
                    StoreShortLivedEntry(db, id, new ShortLivedEntityCacheEntry
                    {
                        IsParametric = true,
                        ReadOnlyParams = loaded
                    });
                }
                p = loaded;
                return true;
            }

            if (db != null && !id.IsNull)
            {
                StoreShortLivedEntry(db, id, new ShortLivedEntityCacheEntry { IsParametric = false });
            }
            return false;
        }

        /// <summary>
        /// 获取或计算并缓存实体的截面中心捕捉点（同命令/同事务内复用缓存数组，零重复计算与零每帧列表分配）。
        /// </summary>
        public static bool TryGetOrComputeSnapPoints(
            Entity entity,
            out Point3d[] endCenters,
            out Point3d[] midCenters)
        {
            endCenters = null;
            midCenters = null;
            if (entity == null) return false;
            if (!(entity is Solid3d || entity is BlockReference)) return false;

            long h = 0;
            try { h = entity.Handle.Value; } catch { }

            // 正在夹点拖拽编辑的实体直接基于 PendingEdits/瞬态参数实时计算，不读旧快照
            if ((h != 0 && PendingEdits.ContainsKey(h)) || (h == 0 && _activeTransientDragParams != null))
            {
                if (!TryReadParamsReadOnlyCached(entity, out SteelStructureParams activeP) || activeP == null)
                    return false;
                SteelStructureBuilder.GetCenterSnapPoints(activeP, out List<Point3d> ec, out List<Point3d> mc);
                endCenters = ec != null && ec.Count > 0 ? ec.ToArray() : Array.Empty<Point3d>();
                midCenters = mc != null && mc.Count > 0 ? mc.ToArray() : Array.Empty<Point3d>();
                return true;
            }

            Database db = entity.Database;
            ObjectId id = entity.ObjectId;
            if (db != null && !id.IsNull && TryGetShortLivedEntry(db, id, out ShortLivedEntityCacheEntry cached))
            {
                if (!cached.IsParametric) return false;
                if (cached.HasSnapPoints)
                {
                    endCenters = cached.EndSnapPoints;
                    midCenters = cached.MidSnapPoints;
                    return true;
                }
                if (cached.ReadOnlyParams != null)
                {
                    SteelStructureBuilder.GetCenterSnapPoints(cached.ReadOnlyParams, out List<Point3d> ec, out List<Point3d> mc);
                    cached.EndSnapPoints = ec != null && ec.Count > 0 ? ec.ToArray() : Array.Empty<Point3d>();
                    cached.MidSnapPoints = mc != null && mc.Count > 0 ? mc.ToArray() : Array.Empty<Point3d>();
                    cached.HasSnapPoints = true;
                    endCenters = cached.EndSnapPoints;
                    midCenters = cached.MidSnapPoints;
                    return true;
                }
            }

            if (!TryReadParamsReadOnlyCached(entity, out SteelStructureParams p) || p == null)
                return false;

            SteelStructureBuilder.GetCenterSnapPoints(p, out List<Point3d> endList, out List<Point3d> midList);
            endCenters = endList != null && endList.Count > 0 ? endList.ToArray() : Array.Empty<Point3d>();
            midCenters = midList != null && midList.Count > 0 ? midList.ToArray() : Array.Empty<Point3d>();

            if (db != null && !id.IsNull)
            {
                StoreShortLivedEntry(db, id, new ShortLivedEntityCacheEntry
                {
                    IsParametric = true,
                    ReadOnlyParams = p,
                    EndSnapPoints = endCenters,
                    MidSnapPoints = midCenters,
                    HasSnapPoints = true
                });
            }
            return true;
        }

        public static void SetActiveTransientDragParams(SteelStructureParams p)
        {
            _activeTransientDragParams = p?.Clone();
        }

        public static SteelStructureParams GetActiveTransientDragParams()
        {
            return _activeTransientDragParams;
        }

        public static void ClearActiveTransientDragParams()
        {
            _activeTransientDragParams = null;
        }

        public static void MarkPendingGeometryRebuilt(long handle)
        {
            if (handle != 0)
                PendingGeometryRebuilt[handle] = true;
        }

        public static Point3d? TryGetEntityExtentsCenter(DBObject obj)
        {
            if (obj is Entity ent)
            {
                try
                {
                    Extents3d ext = ent.GeometricExtents;
                    return new Point3d(
                        (ext.MinPoint.X + ext.MaxPoint.X) * 0.5,
                        (ext.MinPoint.Y + ext.MaxPoint.Y) * 0.5,
                        (ext.MinPoint.Z + ext.MaxPoint.Z) * 0.5);
                }
                catch { }
            }
            return null;
        }

        public static void CacheParamsByHandle(DBObject obj, SteelStructureParams p, Point3d? knownExtentsCenter = null)
        {
            if (obj == null || p == null) return;
            try
            {
                long hVal = obj.Handle.Value;
                if (hVal != 0)
                {
                    HandleCache[hVal] = p.Clone();
                    Point3d? c = knownExtentsCenter ?? TryGetEntityExtentsCenter(obj);
                    if (c.HasValue)
                    {
                        ExpectedExtentsCenterCache[hVal] = c.Value;
                    }
                }
            }
            catch { }
        }

        public static void WriteParams(Transaction tr, DBObject obj, SteelStructureParams p)
        {
            if (obj == null || p == null) return;

            Point3d? extCenter = TryGetEntityExtentsCenter(obj);
            CacheParamsByHandle(obj, p, extCenter);
            InvalidateShortLivedEntity(obj);

            if (obj.ExtensionDictionary.IsNull)
            {
                if (!obj.IsWriteEnabled) obj.UpgradeOpen();
                obj.CreateExtensionDictionary();
            }

            DBDictionary extDict = (DBDictionary)tr.GetObject(obj.ExtensionDictionary, OpenMode.ForWrite);
            Xrecord xrec;

            if (extDict.Contains(DictEntryName))
            {
                xrec = (Xrecord)tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForWrite);
            }
            else
            {
                xrec = new Xrecord();
                extDict.SetAt(DictEntryName, xrec);
                tr.AddNewlyCreatedDBObject(xrec, true);
            }

            Point3d anchorCenter = extCenter ?? p.Origin;
            Vector3d localCenterOffset = extCenter.HasValue
                ? (extCenter.Value - p.Origin)
                : Vector3d.ZAxis * (Math.Max(p.Height, 200.0) * 0.5);

            ResultBuffer rb = new ResultBuffer(
                new TypedValue((int)DxfCode.Text, p.Tag ?? "ST-101"),
                new TypedValue((int)DxfCode.Int32, (int)p.StructureType),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, p.Origin),
                new TypedValue((int)DxfCode.Real, p.Span),
                new TypedValue((int)DxfCode.Real, p.Length),
                new TypedValue((int)DxfCode.Real, p.Height),
                new TypedValue((int)DxfCode.Real, p.SubHeight),
                new TypedValue((int)DxfCode.Text, p.ColumnSection ?? "HW200x200x8x12"),
                new TypedValue((int)DxfCode.Text, p.BeamSection ?? "HW200x200x8x12"),
                new TypedValue((int)DxfCode.Text, p.BraceSection ?? "L100x100x8"),
                new TypedValue((int)DxfCode.Text, p.Material ?? "Q355B"),
                new TypedValue((int)DxfCode.Real, p.RotationRad),
                new TypedValue((int)DxfCode.Real, p.EndPointOffsetZ),
                new TypedValue((int)DxfCode.Int32, p.BayCount),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, anchorCenter),
                new TypedValue((int)DxfCode.Int32, p.UseCurveFrame ? 1 : 0),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameX.X, p.FrameX.Y, p.FrameX.Z)),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameY.X, p.FrameY.Y, p.FrameY.Z)),
                new TypedValue((int)DxfCode.ExtendedDataWorldXCoordinate, new Point3d(p.FrameZ.X, p.FrameZ.Y, p.FrameZ.Z)),
                new TypedValue((int)DxfCode.Real, p.TopRadius),
                new TypedValue((int)DxfCode.Int32, p.HelixCounterClockwise ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, p.LockBaseElevation ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, (int)p.SectionAlign),
                new TypedValue((int)DxfCode.Int32, (int)p.BaseType),
                new TypedValue((int)DxfCode.Real, p.BasePlateThickness),
                new TypedValue((int)DxfCode.Real, p.BasePlateMargin),
                new TypedValue((int)DxfCode.Real, p.BaseStiffenerHeight),
                new TypedValue((int)DxfCode.Real, p.AnchorBoltDia),
                new TypedValue((int)DxfCode.Int32, p.AnchorBoltCount),
                new TypedValue((int)DxfCode.Real, p.PedestalWidth),
                new TypedValue((int)DxfCode.Real, p.PedestalLength),
                new TypedValue((int)DxfCode.Real, p.PedestalDepth),
                new TypedValue((int)DxfCode.Int32, (int)p.SupportRoot),
                new TypedValue((int)DxfCode.Int32, p.SupportInverted ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, (int)p.PipeClamp),
                new TypedValue((int)DxfCode.Real, p.PipeNominalDia),
                new TypedValue((int)DxfCode.Int32, p.PipeCount),
                new TypedValue((int)DxfCode.Real, p.PipeSpacing),
                new TypedValue((int)DxfCode.Text, p.AssemblyGroupId ?? string.Empty),
                new TypedValue((int)DxfCode.Text, p.AssemblyGroupName ?? string.Empty),
                new TypedValue((int)DxfCode.Real, localCenterOffset.X),
                new TypedValue((int)DxfCode.Real, localCenterOffset.Y),
                new TypedValue((int)DxfCode.Real, localCenterOffset.Z),
                new TypedValue((int)DxfCode.Text, p.SerializeTrimRecords()),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateShapeMode),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateOrientation),
                new TypedValue((int)DxfCode.Int32, (int)p.PlateSurfaceType),
                new TypedValue((int)DxfCode.Real, p.PlateThickness),
                new TypedValue((int)DxfCode.Text, p.PlateContourSerialized ?? string.Empty),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltEnabled ? 1 : 0),
                new TypedValue((int)DxfCode.Real, p.PlateBoltDiameter),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltRows),
                new TypedValue((int)DxfCode.Int32, p.PlateBoltColumns),
                new TypedValue((int)DxfCode.Real, p.PlateBoltEdgeMargin),
                new TypedValue((int)DxfCode.Real, p.PlateBoltLength),
                new TypedValue((int)DxfCode.Text, p.PlateBoltDesignation ?? "M20"),
                new TypedValue((int)DxfCode.Text, p.PlateBoltGrade ?? "10.9S"),
                new TypedValue((int)DxfCode.Int32, (int)p.SectionOrientation),
                new TypedValue((int)DxfCode.Int32, (int)p.PlanAlign),
                new TypedValue((int)DxfCode.Text, p.PipeClampPositionsSerialized ?? string.Empty),
                new TypedValue((int)DxfCode.Real, p.PlateWaveHeight),
                new TypedValue((int)DxfCode.Real, p.PlateWaveLength),
                new TypedValue((int)DxfCode.Real, p.PlateWeirNotchWidth),
                new TypedValue((int)DxfCode.Real, p.PlateWeirNotchDepth),
                new TypedValue((int)DxfCode.Int32, p.PlateWeirNotchCount),
                new TypedValue((int)DxfCode.Real, p.PlateBottomWidth),
                new TypedValue((int)DxfCode.Real, p.PlateBottomLength),
                new TypedValue((int)DxfCode.Int32, p.SkipStartPost ? 1 : 0),
                new TypedValue((int)DxfCode.Int32, (int)p.StairLayout),
                new TypedValue((int)DxfCode.Int32, p.StairTurnLeft ? 1 : 0),
                new TypedValue((int)DxfCode.Real, p.StairWellGap)
            );

            xrec.Data = rb;
        }

        public static void SetPendingEdit(DBObject obj, SteelStructureParams p, long fallbackHandle = 0)
        {
            SetActiveTransientDragParams(p);
            CacheParamsByHandle(obj, p);
            InvalidateShortLivedEntity(obj);
            try
            {
                long h = obj != null ? obj.Handle.Value : 0;
                if (h == 0) h = fallbackHandle;
                if (h != 0 && p != null)
                {
                    PendingEdits[h] = p.Clone();
                    HandleCache[h] = p.Clone();
                    Point3d? c = TryGetEntityExtentsCenter(obj);
                    if (c.HasValue)
                        ExpectedExtentsCenterCache[h] = c.Value;
                }
            }
            catch { }
        }

        public static void DiscardPendingEdits()
        {
            PendingEdits.Clear();
            PendingGeometryRebuilt.Clear();
            ClearActiveTransientDragParams();
        }

        public static void FlushPendingEdits(Database db)
        {
            ClearActiveTransientDragParams();
            ClearShortLivedCache(db);
            if (db == null || PendingEdits.IsEmpty)
            {
                PendingGeometryRebuilt.Clear();
                return;
            }

            KeyValuePair<long, SteelStructureParams>[] snapshot = PendingEdits.ToArray();
            try
            {
                using (Transaction tr = db.TransactionManager.StartTransaction())
                {
                    foreach (KeyValuePair<long, SteelStructureParams> kv in snapshot)
                    {
                        try
                        {
                            ObjectId id = db.GetObjectId(false, new Handle(kv.Key), 0);
                            if (!id.IsValid || id.IsErased)
                            {
                                PendingEdits.TryRemove(kv.Key, out _);
                                PendingGeometryRebuilt.TryRemove(kv.Key, out _);
                                continue;
                            }
                            DBObject obj = tr.GetObject(id, OpenMode.ForWrite, false);

                            // 若夹点拖拽期间仅使用二维/三维线框快速预览，则在拖拽结束落位时一次性生成最终三维实体
                            if (!PendingGeometryRebuilt.ContainsKey(kv.Key))
                            {
                                if (obj is Solid3d existingSolid)
                                {
                                    using (Solid3d newSolid = SteelStructureBuilder.BuildCombinedSolid(kv.Value))
                                    {
                                        if (newSolid != null)
                                            SteelStructureBuilder.CopySolidKeepingLook(existingSolid, newSolid);
                                    }
                                }
                                else if (obj is BlockReference existingBr)
                                {
                                    SteelStructureBuilder.RewriteWireframe(existingBr, kv.Value);
                                }
                            }


                            WriteParams(tr, obj, kv.Value);
                            PendingEdits.TryRemove(kv.Key, out _);
                            PendingGeometryRebuilt.TryRemove(kv.Key, out _);
                        }
                        catch { }
                    }
                    tr.Commit();
                }
            }
            catch { }
            finally
            {
                PendingGeometryRebuilt.Clear();
            }
        }

        /// <summary>
        /// 轻量快速读取参数（专供 OsnapOverrule 等高频事件使用）：
        /// 若句柄命中内存缓存且实体未发生位置漂移，则直接返回缓存克隆，避免开启事务读取扩展字典。
        /// </summary>
        public static bool TryReadParamsFast(DBObject obj, out SteelStructureParams p)
        {
            p = null;
            if (obj == null) return false;

            if (TryReadParamsReadOnlyCached(obj, out SteelStructureParams cachedRo) && cachedRo != null)
            {
                p = cachedRo.Clone();
                return true;
            }

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            if (h != 0)
            {
                if (PendingEdits.TryGetValue(h, out SteelStructureParams pending) && pending != null)
                {
                    p = pending.Clone();
                    return true;
                }

                if (HandleCache.TryGetValue(h, out SteelStructureParams cached) && cached != null)
                {
                    Point3d? actualCenter = TryGetEntityExtentsCenter(obj);
                    if (actualCenter.HasValue &&
                        ExpectedExtentsCenterCache.TryGetValue(h, out Point3d expectedCenter) &&
                        actualCenter.Value.DistanceTo(expectedCenter) <= 1.0)
                    {
                        p = cached.Clone();
                        return true;
                    }
                }
            }

            return TryReadParams(obj, out p);
        }

        public static bool TryReadParams(DBObject obj, out SteelStructureParams p)
        {
            p = null;
            if (obj == null) return false;

            long h = 0;
            try { h = obj.Handle.Value; } catch { }

            // 1. 优先读取正在进行夹点编辑的 PendingEdits
            if (h != 0 && PendingEdits.TryGetValue(h, out SteelStructureParams pending) && pending != null)
            {
                p = pending.Clone();
                return true;
            }

            // 2. 从实体扩展字典读取最新参数，并自动检测实体是否被 AutoCAD 原生 MOVE / COPY / GIZMO 平移过！
            if (!obj.ExtensionDictionary.IsNull)
            {
                Database db = obj.Database;
                if (db != null)
                {
                    try
                    {
                        Point3d? storedAnchor = null;
                        Vector3d? localCenterOffset = null;
                        Transaction topTr = db.TransactionManager.TopTransaction;
                        bool ok;
                        if (topTr != null)
                        {
                            ok = ReadFromTransaction(topTr, obj, out p, out storedAnchor, out localCenterOffset);
                        }
                        else
                        {
                            using (Transaction tr = db.TransactionManager.StartOpenCloseTransaction())
                            {
                                ok = ReadFromTransaction(tr, obj, out p, out storedAnchor, out localCenterOffset);
                                tr.Commit();
                            }
                        }

                        if (ok && p != null)
                        {
                            AutoCalibrateOriginIfEntityMoved(obj, p, h, storedAnchor, localCenterOffset);
                            CacheParamsByHandle(obj, p);
                            return true;
                        }
                    }
                    catch { }
                }
            }

            // 3. 回退到句柄缓存（处理克隆实体但保留了源 Handle 的情况）
            if (h != 0 && HandleCache.TryGetValue(h, out SteelStructureParams cached) && cached != null)
            {
                p = cached.Clone();
                AutoCalibrateOriginIfEntityMoved(obj, p, h, null);
                return true;
            }

            // 4. 若是 Handle == 0 的夹点拖拽瞬态克隆实体，返回当前活跃拖拽参数
            if (h == 0 && _activeTransientDragParams != null)
            {
                p = _activeTransientDragParams.Clone();
                return true;
            }

            return false;
        }

        private static void AutoCalibrateOriginIfEntityMoved(
            DBObject obj,
            SteelStructureParams p,
            long handle,
            Point3d? xrecAnchorCenter,
            Vector3d? localCenterOffset = null)
        {
            Point3d? actualCenter = TryGetEntityExtentsCenter(obj);
            if (!actualCenter.HasValue) return;

            // 优先使用不受 AutoCAD COPY/MOVE 变换影响的局部中心偏移向量，100% 精确反算当前世界 Origin
            if (localCenterOffset.HasValue)
            {
                Point3d calibrated = actualCenter.Value - localCenterOffset.Value;
                if (calibrated.DistanceTo(p.Origin) > 0.5)
                {
                    p.Origin = calibrated;
                    if (handle != 0)
                    {
                        ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                        HandleCache[handle] = p.Clone();
                    }
                }
                return;
            }

            Point3d expectedCenter;
            if (handle != 0 && ExpectedExtentsCenterCache.TryGetValue(handle, out Point3d cachedCenter))
            {
                expectedCenter = cachedCenter;
            }
            else if (xrecAnchorCenter.HasValue)
            {
                expectedCenter = xrecAnchorCenter.Value;
            }
            else
            {
                return;
            }

            Vector3d drift = actualCenter.Value - expectedCenter;
            if (drift.Length > 1.0 && drift.Length < 1e8)
            {
                p.Origin = p.Origin + drift;
                if (handle != 0)
                {
                    ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                    HandleCache[handle] = p.Clone();
                }
            }
            else if (p.StructureType == ParametricStructureType.SteelColumn &&
                     p.BaseType == ColumnBaseType.None &&
                     (Math.Abs(actualCenter.Value.X - p.Origin.X) > 1.0 ||
                      Math.Abs(actualCenter.Value.Y - p.Origin.Y) > 1.0))
            {
                // 兼容历史图纸：若原生 COPY 同步平移了 anchorCenter 导致 drift 为 0，直接用柱身几何中心反推立柱 Origin
                p.Origin = new Point3d(
                    actualCenter.Value.X,
                    actualCenter.Value.Y,
                    actualCenter.Value.Z - Math.Max(p.Height, 200.0) * 0.5);
                if (handle != 0)
                {
                    ExpectedExtentsCenterCache[handle] = actualCenter.Value;
                    HandleCache[handle] = p.Clone();
                }
            }
        }

        private static bool ReadFromTransaction(
            Transaction tr,
            DBObject obj,
            out SteelStructureParams p,
            out Point3d? storedAnchorCenter,
            out Vector3d? localCenterOffset)
        {
            p = null;
            storedAnchorCenter = null;
            localCenterOffset = null;

            DBDictionary extDict = tr.GetObject(obj.ExtensionDictionary, OpenMode.ForRead) as DBDictionary;
            if (extDict == null || !extDict.Contains(DictEntryName)) return false;

            Xrecord xrec = tr.GetObject(extDict.GetAt(DictEntryName), OpenMode.ForRead) as Xrecord;
            if (xrec?.Data == null) return false;

            TypedValue[] vals = xrec.Data.AsArray();
            if (vals.Length < 11) return false;

            p = new SteelStructureParams
            {
                Tag = vals[0].Value as string ?? "ST-101",
                StructureType = (ParametricStructureType)Convert.ToInt32(vals[1].Value),
                Origin = (Point3d)vals[2].Value,
                Span = Convert.ToDouble(vals[3].Value),
                Length = Convert.ToDouble(vals[4].Value),
                Height = Convert.ToDouble(vals[5].Value),
                SubHeight = Convert.ToDouble(vals[6].Value),
                ColumnSection = vals[7].Value as string ?? "HW200x200x8x12",
                BeamSection = vals[8].Value as string ?? "HW200x200x8x12",
                BraceSection = vals[9].Value as string ?? "L100x100x8",
                Material = MaterialCatalogService.ResolveOrDefault(vals[10].Value as string, MaterialCatalogService.DefaultMaterialName).Name,
                RotationRad = vals.Length >= 12 ? Convert.ToDouble(vals[11].Value) : 0.0,
                EndPointOffsetZ = vals.Length >= 13 ? Convert.ToDouble(vals[12].Value) : 0.0,
                BayCount = vals.Length >= 14 ? Convert.ToInt32(vals[13].Value) : 2
            };

            if (vals.Length >= 15 && vals[14].Value is Point3d anchorPt)
            {
                storedAnchorCenter = anchorPt;
            }
            if (vals.Length >= 16)
                p.UseCurveFrame = Convert.ToInt32(vals[15].Value) != 0;
            if (vals.Length >= 19 &&
                vals[16].Value is Point3d frameX &&
                vals[17].Value is Point3d frameY &&
                vals[18].Value is Point3d frameZ)
            {
                p.FrameX = new Vector3d(frameX.X, frameX.Y, frameX.Z);
                p.FrameY = new Vector3d(frameY.X, frameY.Y, frameY.Z);
                p.FrameZ = new Vector3d(frameZ.X, frameZ.Y, frameZ.Z);
            }
            if (vals.Length >= 20)
                p.TopRadius = Convert.ToDouble(vals[19].Value);
            if (vals.Length >= 21)
                p.HelixCounterClockwise = Convert.ToInt32(vals[20].Value) != 0;
            if (vals.Length >= 22)
                p.LockBaseElevation = Convert.ToInt32(vals[21].Value) != 0;
            if (vals.Length >= 23)
                p.SectionAlign = (SectionAlignment)Convert.ToInt32(vals[22].Value);
            if (vals.Length >= 24)
                p.BaseType = (ColumnBaseType)Convert.ToInt32(vals[23].Value);
            if (vals.Length >= 25)
                p.BasePlateThickness = Convert.ToDouble(vals[24].Value);
            if (vals.Length >= 26)
                p.BasePlateMargin = Convert.ToDouble(vals[25].Value);
            if (vals.Length >= 27)
                p.BaseStiffenerHeight = Convert.ToDouble(vals[26].Value);
            if (vals.Length >= 28)
                p.AnchorBoltDia = Convert.ToDouble(vals[27].Value);
            if (vals.Length >= 29)
                p.AnchorBoltCount = Convert.ToInt32(vals[28].Value);
            if (vals.Length >= 30)
                p.PedestalWidth = Convert.ToDouble(vals[29].Value);
            if (vals.Length >= 31)
                p.PedestalLength = Convert.ToDouble(vals[30].Value);
            if (vals.Length >= 32)
                p.PedestalDepth = Convert.ToDouble(vals[31].Value);
            if (vals.Length >= 33)
                p.SupportRoot = (SupportRootType)Convert.ToInt32(vals[32].Value);
            if (vals.Length >= 34)
                p.SupportInverted = Convert.ToInt32(vals[33].Value) != 0;
            if (vals.Length >= 35)
                p.PipeClamp = (PipeClampType)Convert.ToInt32(vals[34].Value);
            if (vals.Length >= 36)
                p.PipeNominalDia = Convert.ToDouble(vals[35].Value);
            if (vals.Length >= 37)
                p.PipeCount = Convert.ToInt32(vals[36].Value);
            if (vals.Length >= 38)
                p.PipeSpacing = Convert.ToDouble(vals[37].Value);
            if (vals.Length >= 39)
                p.AssemblyGroupId = vals[38].Value as string ?? string.Empty;
            if (vals.Length >= 40)
                p.AssemblyGroupName = vals[39].Value as string ?? string.Empty;
            if (vals.Length >= 43)
            {
                localCenterOffset = new Vector3d(
                    Convert.ToDouble(vals[40].Value),
                    Convert.ToDouble(vals[41].Value),
                    Convert.ToDouble(vals[42].Value));
            }
            if (vals.Length >= 44)
            {
                p.LoadTrimRecordsFromSerialized(vals[43].Value as string);
            }
            if (vals.Length >= 45)
                p.PlateShapeMode = (SteelPlateShapeMode)Convert.ToInt32(vals[44].Value);
            if (vals.Length >= 46)
                p.PlateOrientation = (SteelPlateOrientation)Convert.ToInt32(vals[45].Value);
            if (vals.Length >= 47)
                p.PlateSurfaceType = (SteelPlateSurfaceType)Convert.ToInt32(vals[46].Value);
            if (vals.Length >= 48)
                p.PlateThickness = Convert.ToDouble(vals[47].Value);
            if (vals.Length >= 49)
                p.PlateContourSerialized = vals[48].Value as string ?? string.Empty;
            if (vals.Length >= 50)
                p.PlateBoltEnabled = Convert.ToInt32(vals[49].Value) != 0;
            if (vals.Length >= 51)
                p.PlateBoltDiameter = Convert.ToDouble(vals[50].Value);
            if (vals.Length >= 52)
                p.PlateBoltRows = Convert.ToInt32(vals[51].Value);
            if (vals.Length >= 53)
                p.PlateBoltColumns = Convert.ToInt32(vals[52].Value);
            if (vals.Length >= 54)
                p.PlateBoltEdgeMargin = Convert.ToDouble(vals[53].Value);
            if (vals.Length >= 55)
                p.PlateBoltLength = Convert.ToDouble(vals[54].Value);
            if (vals.Length >= 56 && vals[55].Value is string boltDesig && !string.IsNullOrWhiteSpace(boltDesig))
                p.PlateBoltDesignation = boltDesig;
            if (vals.Length >= 57 && vals[56].Value is string boltGrade && !string.IsNullOrWhiteSpace(boltGrade))
                p.PlateBoltGrade = boltGrade;
            if (vals.Length >= 58)
                p.SectionOrientation = (SectionPlacementOrientation)Convert.ToInt32(vals[57].Value);
            if (vals.Length >= 59)
                p.PlanAlign = (PlanBaselineAlignment)Convert.ToInt32(vals[58].Value);
            if (vals.Length >= 60)
                p.PipeClampPositionsSerialized = vals[59].Value as string ?? string.Empty;
            if (vals.Length >= 61)
                p.PlateWaveHeight = Convert.ToDouble(vals[60].Value);
            if (vals.Length >= 62)
                p.PlateWaveLength = Convert.ToDouble(vals[61].Value);
            if (vals.Length >= 63)
                p.PlateWeirNotchWidth = Convert.ToDouble(vals[62].Value);
            if (vals.Length >= 64)
                p.PlateWeirNotchDepth = Convert.ToDouble(vals[63].Value);
            if (vals.Length >= 65)
                p.PlateWeirNotchCount = Convert.ToInt32(vals[64].Value);
            if (vals.Length >= 66)
                p.PlateBottomWidth = Convert.ToDouble(vals[65].Value);
            if (vals.Length >= 67)
                p.PlateBottomLength = Convert.ToDouble(vals[66].Value);
            if (vals.Length >= 68)
                p.SkipStartPost = Convert.ToInt32(vals[67].Value) != 0;
            if (vals.Length >= 69)
                p.StairLayout = (StairLayoutMode)Convert.ToInt32(vals[68].Value);
            if (vals.Length >= 70)
                p.StairTurnLeft = Convert.ToInt32(vals[69].Value) != 0;
            if (vals.Length >= 71)
                p.StairWellGap = Convert.ToDouble(vals[70].Value);
            return true;
        }
    }
}
