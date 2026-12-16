using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using Autodesk.Windows;
using SteelStructureSuite.Domain.Models;
using SteelStructureSuite.Ribbon;
using SteelStructureSuite.Services.Interaction;
using SteelStructureSuite.Services.Modeling;
using SteelStructureSuite.Services.Settings;
using Application = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: ExtensionApplication(typeof(SteelStructureSuite.Core.PluginApplication))]

namespace SteelStructureSuite.Core
{
    public class PluginApplication : IExtensionApplication
    {
        private static readonly object OverruleSyncRoot = new object();
        private static SteelGripOverrule _gripOverrule;
        private static SteelOsnapOverrule _osnapOverrule;
        private static bool _gripSolidRegistered;
        private static bool _gripBlockRegistered;
        private static bool _osnapSolidRegistered;
        private static bool _osnapBlockRegistered;
        private static bool _overrulesRegistered;
        private static bool _doubleClickBound;
        private static bool _ribbonAutoLoaded;
        private static readonly System.Collections.Generic.HashSet<Document> CacheHookedDocs =
            new System.Collections.Generic.HashSet<Document>();
        private static bool _hostResolverRegistered;

        public static bool IsOverruleEnabled => _overrulesRegistered;

        /// <summary>
        /// 兼容 AutoCAD 2018 (R22.0) 等低版本宿主：将 AcDbMgd/AcCoreMgd/AcMgd/AdWindows
        /// 按短名转发至当前进程已加载的宿主程序集，避免主版本号差异导致加载失败。
        /// </summary>
        private static void EnsureHostAssemblyResolver()
        {
            if (_hostResolverRegistered) return;
            _hostResolverRegistered = true;
            AppDomain.CurrentDomain.AssemblyResolve += OnResolveHostAssembly;
        }

        private static System.Reflection.Assembly OnResolveHostAssembly(object sender, ResolveEventArgs args)
        {
            try
            {
                string reqName = new System.Reflection.AssemblyName(args.Name).Name;
                if (string.IsNullOrEmpty(reqName)) return null;
                if (string.Equals(reqName, "acdbmgd", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(reqName, "accoremgd", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(reqName, "acmgd", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(reqName, "adwindows", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(reqName, "acdbmgdbrep", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (System.Reflection.Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
                    {
                        if (string.Equals(loaded.GetName().Name, reqName, StringComparison.OrdinalIgnoreCase))
                            return loaded;
                    }
                }
            }
            catch { }
            return null;
        }

        public void Initialize()
        {
            try
            {
                EnsureHostAssemblyResolver();
                EnableOverrules();
                SteelContextMenu.RegisterContextMenu();
                BindDoubleClickEditHandler();

                Application.Idle += OnApplicationIdleAutoLoadRibbon;
                ComponentManager.ItemInitialized += OnComponentManagerItemInitialized;
                Application.SystemVariableChanged += OnSystemVariableChanged;
                if (Application.DocumentManager != null)
                {
                    Application.DocumentManager.DocumentCreated += OnDocumentRibbonCheck;
                    Application.DocumentManager.DocumentActivated += OnDocumentRibbonCheck;
                    Application.DocumentManager.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
                    foreach (Document existingDoc in Application.DocumentManager)
                        HookDocumentCacheCleanup(existingDoc);
                }
                TryLoadRibbonImmediately();
                GitHubUpdateService.StartBackgroundCheckOnLoad();

                Editor ed = Application.DocumentManager.MdiActiveDocument?.Editor;
                ed?.WriteMessage(
                    "\n==================================================================" +
                    "\n[SteelStructureSuite] 参数化钢结构套件已加载 (Ribbon 已自动激活)" +
                    "\n  - 模型管理: SS_MANAGER      截面管理: SS_SECTIONS" +
                    "\n  - 材料统计: SS_BOM          施工详图: SS_DRAWING" +
                    "\n  - 合并图纸: SS_DWGMERGE" +
                    "\n  - 开启复写: SS_OVERRULE_ON  关闭复写: SS_OVERRULE_OFF" +
                    "\n  - 重置设置: SS_RESETSETTINGS  恢复各构件初始预设" +
                    "\n==================================================================\n");
            }
            catch (System.Exception ex)
            {
                Application.DocumentManager.MdiActiveDocument?.Editor.WriteMessage(
                    $"\n[SteelStructureSuite] 初始化异常: {ex.Message}\n");
            }
        }

        public void Terminate()
        {
            GitHubUpdateService.CancelPendingNotification();
            Application.Idle -= OnApplicationIdleAutoLoadRibbon;
            ComponentManager.ItemInitialized -= OnComponentManagerItemInitialized;
            Application.SystemVariableChanged -= OnSystemVariableChanged;
            if (Application.DocumentManager != null)
            {
                Application.DocumentManager.DocumentCreated -= OnDocumentRibbonCheck;
                Application.DocumentManager.DocumentActivated -= OnDocumentRibbonCheck;
                Application.DocumentManager.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
            }
            UnhookAllDocumentCacheCleanups();
            SteelDataStorage.ClearShortLivedCache();
            DisableOverrules();
            SteelContextMenu.UnregisterContextMenu();
        }

        private static void TryLoadRibbonImmediately()
        {
            if (ComponentManager.Ribbon != null && !SteelRibbonBuilder.HasRibbonTab())
            {
                SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                _ribbonAutoLoaded = true;
            }
        }

        private static bool _catalogPrewarmed;

        private static void OnApplicationIdleAutoLoadRibbon(object sender, EventArgs e)
        {
            if (!_catalogPrewarmed)
            {
                _catalogPrewarmed = true;
                try
                {
                    // 空闲时安全预热截面库与标准注册表，加速首次打开参数化窗口（异常隔离不闪退）
                    Services.Catalog.SectionCatalogService.GetByName("HW200x200x8x12");
                    _ = Domain.Standards.ComponentStandardRegistry.AllEntries;
                }
                catch { }
            }

            if (ComponentManager.Ribbon != null)
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                if (!SteelRibbonBuilder.HasRibbonTab())
                {
                    SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                    _ribbonAutoLoaded = true;
                }
            }
        }

        private static void OnComponentManagerItemInitialized(object sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon != null)
            {
                ComponentManager.ItemInitialized -= OnComponentManagerItemInitialized;
                if (!SteelRibbonBuilder.HasRibbonTab())
                {
                    SteelRibbonBuilder.BuildOrShowRibbon(activateTab: !_ribbonAutoLoaded);
                    _ribbonAutoLoaded = true;
                }
            }
        }

        /// <summary>文档新建/激活或工作空间切换导致功能区重建时，自动补挂插件选项卡并同步绑定短生命周期缓存清理。</summary>
        private static void OnDocumentRibbonCheck(object sender, DocumentCollectionEventArgs e)
        {
            if (e?.Document != null)
            {
                HookDocumentCacheCleanup(e.Document);
                SteelDataStorage.ClearShortLivedCache(e.Document.Database);
            }
            if (ComponentManager.Ribbon == null || !SteelRibbonBuilder.HasRibbonTab())
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                Application.Idle += OnApplicationIdleAutoLoadRibbon;
            }
        }

        private static void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e?.Document != null)
            {
                UnhookDocumentCacheCleanup(e.Document);
                SteelDataStorage.ClearShortLivedCache(e.Document.Database);
            }
        }

        private static void HookDocumentCacheCleanup(Document doc)
        {
            if (doc == null) return;
            lock (CacheHookedDocs)
            {
                if (!CacheHookedDocs.Add(doc)) return;
            }
            doc.CommandEnded += OnDocumentCommandClearCache;
            doc.CommandCancelled += OnDocumentCommandClearCache;
            doc.CommandFailed += OnDocumentCommandClearCache;
        }

        private static void UnhookDocumentCacheCleanup(Document doc)
        {
            if (doc == null) return;
            bool removed;
            lock (CacheHookedDocs)
            {
                removed = CacheHookedDocs.Remove(doc);
            }
            if (!removed) return;
            try
            {
                doc.CommandEnded -= OnDocumentCommandClearCache;
                doc.CommandCancelled -= OnDocumentCommandClearCache;
                doc.CommandFailed -= OnDocumentCommandClearCache;
            }
            catch { }
        }

        private static void UnhookAllDocumentCacheCleanups()
        {
            Document[] docs;
            lock (CacheHookedDocs)
            {
                docs = new Document[CacheHookedDocs.Count];
                CacheHookedDocs.CopyTo(docs);
                CacheHookedDocs.Clear();
            }
            for (int i = 0; i < docs.Length; i++)
            {
                try
                {
                    docs[i].CommandEnded -= OnDocumentCommandClearCache;
                    docs[i].CommandCancelled -= OnDocumentCommandClearCache;
                    docs[i].CommandFailed -= OnDocumentCommandClearCache;
                }
                catch { }
            }
        }

        private static void OnDocumentCommandClearCache(object sender, CommandEventArgs e)
        {
            if (sender is Document doc)
                SteelDataStorage.ClearShortLivedCache(doc.Database);
        }

        private static void OnSystemVariableChanged(object sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (e != null && string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            {
                Application.Idle -= OnApplicationIdleAutoLoadRibbon;
                Application.Idle += OnApplicationIdleAutoLoadRibbon;
            }
        }

        public static void EnableOverrules()
        {
            lock (OverruleSyncRoot)
            {
                if (_overrulesRegistered && _gripSolidRegistered && _gripBlockRegistered &&
                    _osnapSolidRegistered && _osnapBlockRegistered)
                {
                    Overrule.Overruling = true;
                    return;
                }

                RXClass solidClass = RXObject.GetClass(typeof(Solid3d));
                RXClass blockClass = RXObject.GetClass(typeof(BlockReference));

                if (_gripOverrule == null)
                    _gripOverrule = new SteelGripOverrule();
                if (!_gripSolidRegistered)
                {
                    Overrule.AddOverrule(solidClass, _gripOverrule, true);
                    _gripSolidRegistered = true;
                }
                if (!_gripBlockRegistered)
                {
                    Overrule.AddOverrule(blockClass, _gripOverrule, true);
                    _gripBlockRegistered = true;
                }

                if (_osnapOverrule == null)
                    _osnapOverrule = new SteelOsnapOverrule();
                if (!_osnapSolidRegistered)
                {
                    Overrule.AddOverrule(solidClass, _osnapOverrule, true);
                    _osnapSolidRegistered = true;
                }
                if (!_osnapBlockRegistered)
                {
                    Overrule.AddOverrule(blockClass, _osnapOverrule, true);
                    _osnapBlockRegistered = true;
                }

                Overrule.Overruling = true;
                _overrulesRegistered = true;
            }
        }

        public static void DisableOverrules()
        {
            lock (OverruleSyncRoot)
            {
                RXClass solidClass = RXObject.GetClass(typeof(Solid3d));
                RXClass blockClass = RXObject.GetClass(typeof(BlockReference));

                if (_gripOverrule != null)
                {
                    if (_gripSolidRegistered)
                    {
                        try { Overrule.RemoveOverrule(solidClass, _gripOverrule); } catch { }
                        _gripSolidRegistered = false;
                    }
                    if (_gripBlockRegistered)
                    {
                        try { Overrule.RemoveOverrule(blockClass, _gripOverrule); } catch { }
                        _gripBlockRegistered = false;
                    }
                    _gripOverrule = null;
                }
                if (_osnapOverrule != null)
                {
                    if (_osnapSolidRegistered)
                    {
                        try { Overrule.RemoveOverrule(solidClass, _osnapOverrule); } catch { }
                        _osnapSolidRegistered = false;
                    }
                    if (_osnapBlockRegistered)
                    {
                        try { Overrule.RemoveOverrule(blockClass, _osnapOverrule); } catch { }
                        _osnapBlockRegistered = false;
                    }
                    _osnapOverrule = null;
                }
                _overrulesRegistered = false;
                SteelDataStorage.ClearShortLivedCache();
            }
        }

        private static void BindDoubleClickEditHandler()
        {
            if (_doubleClickBound) return;
            Application.BeginDoubleClick += OnBeginDoubleClick;
            _doubleClickBound = true;
        }

        private static void OnBeginDoubleClick(object sender, BeginDoubleClickEventArgs e)
        {
            Document doc = Application.DocumentManager.MdiActiveDocument;
            if (doc == null) return;

            try
            {
                PromptSelectionResult psr = doc.Editor.SelectImplied();
                if (psr.Status != PromptStatus.OK || psr.Value == null || psr.Value.Count == 0)
                    return;

                ObjectId id = psr.Value.GetObjectIds()[0];
                using (Transaction tr = doc.Database.TransactionManager.StartTransaction())
                {
                    Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                    if (ent != null &&
                        string.Equals(ent.Layer, Services.Modeling.AxisGridBuilder.LayerName, StringComparison.OrdinalIgnoreCase) &&
                        Services.Modeling.AxisGridStorage.TryReadGridId(ent, out _))
                    {
                        tr.Commit();
                        doc.SendStringToExecute("SS_GRID_EDIT ", true, false, false);
                        return;
                    }

                    if (ent != null && (ent is Solid3d || ent is BlockReference))
                    {
                        bool isConnection = Services.Modeling.ConnectionDataStorage.TryReadConnectionData(tr, ent, out _);
                        bool isBrace = !isConnection && Services.Modeling.BraceDataStorage.TryReadBraceData(tr, ent, out _);
                        bool isSingleStruct = psr.Value.Count == 1 && SteelDataStorage.TryReadParams(ent, out _);
                        if (isConnection || isBrace || isSingleStruct)
                        {
                            doc.SendStringToExecute("SS_EDIT ", true, false, false);
                        }
                    }
                    tr.Commit();
                }
            }
            catch { }
        }
    }
}
